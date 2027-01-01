using System;
using System.Collections.Generic;
using Museum.Preview;
using NB9.Settings;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// T7：展品射线拾取。
    ///
    /// 每帧从玩家相机（或 XR 手柄）发 Physics.Raycast（距默认 8 m），命中 Collider 后向上找 ExhibitInfo；
    /// 射线没打中时按视线夹角做小角度兜底（默认 8°，和 DoorInteractor 的宽容思路一致）。
    /// 对准的展品用 MaterialPropertyBlock 叠加琥珀色高亮（不改共享材质），移开后清空恢复。
    /// 按 E / F / 手柄扳机（PlayerInputRouter 的交互键）或鼠标左键（已锁定视角时）打开信息面板。
    ///
    /// 头显性能优化：
    /// - 准星扫描按 scanInterval（默认 0.07 s ≈ 14 Hz）节流，按下交互键或刚关闭面板时立即重扫；
    /// - 兜底候选的展示位置（focus）缓存起来，只有展品数量变化才刷新，不再每帧遍历渲染器求包围盒；
    /// - 夹角比较用点积 + 平方距离，避免每帧开方 / 三角函数。
    /// </summary>
    public class ExhibitInteractor : MonoBehaviour
    {
        [Header("引用")]
        public Camera view;
        [Tooltip("可选：XR 手柄（有则用它的位置与朝向发射线）")]
        public Transform rayOrigin;
        public ExhibitInfoPanel panel;
        public ExhibitInspectController inspect;
        public ExhibitDisassemblyController disassembly;
        public ExhibitWorldUI worldUI;

        [Header("射线")]
        public float distance = 8f;
        public LayerMask mask = ~0;
        [Tooltip("射线未命中时按视线夹角兜底选取；0 关闭")]
        [Range(0f, 45f)] public float assistAngle = 8f;

        [Header("性能")]
        [Tooltip("准星扫描间隔（秒）；0 表示每帧扫描。按下交互键 / 关闭面板时会立即重扫，不受此限制")]
        public float scanInterval = 0.07f;

        [Header("高亮")]
        public Color highlightColor = new Color(1f, 0.68f, 0.22f, 1f);
        [Tooltip("叠加在模型上的暖色自发光强度（只作用于模型本体，不染白展台与铭牌）")]
        [Range(0f, 2f)] public float highlightIntensity = 0.10f;

        public ExhibitInfo Current { get; private set; }
        public string Prompt { get; private set; } = string.Empty;
        /// <summary>当前桌面/通用交互提示（供 PanoramaHUD 等同屏 HUD 避让，避免两条提示叠在同一位置）。</summary>
        public static string ActivePrompt { get; private set; } = string.Empty;

        /// <summary>选中某件展品时触发（T8 放大观察可订阅）。</summary>
        public event Action<ExhibitInfo> Selected;

        struct Target
        {
            public ExhibitInfo info;
            public Vector3 focus;
        }

        static readonly List<Material> matBuffer = new List<Material>(8);

        PlayerInputRouter router;
        Renderer[] highlightedRenderers;
        MaterialPropertyBlock block;
        Target[] targets;
        ExhibitManager manager;
        int cachedLoaded = -1;
        float lastTargetRefresh;
        float lastScanTime = -1f;
        bool panelWasShown;
        bool blockedLastFrame;

        void Awake()
        {
            if (view == null) view = GetComponentInChildren<Camera>(true);
            if (view == null) view = Camera.main;
            router = GetComponent<PlayerInputRouter>();
            if (router == null) router = GetComponentInParent<PlayerInputRouter>();
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();
            if (disassembly == null) disassembly = GetComponent<ExhibitDisassemblyController>();
            if (disassembly == null) disassembly = FindObjectOfType<ExhibitDisassemblyController>();
        }

        void OnEnable()
        {
            if (panel != null) panel.interactor = this;
            if (worldUI != null) worldUI.SetPrompt(Prompt);
            // 重新启用时（例如退出观察 / 关闭场景菜单）立即刷新一次，避免沿用旧目标
            lastScanTime = -1f;
            panelWasShown = false;
        }

        void SetPrompt(string text)
        {
            Prompt = text ?? string.Empty;
            ActivePrompt = Prompt;
            if (worldUI != null) worldUI.SetPrompt(Prompt);
        }

        bool IsXrMode
        {
            get { return router != null && router.mode == InputMode.XR; }
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            // 场景导览菜单打开（及确认传送的同一帧）时暂停拾取，避免菜单操作误选展品
            // R75：左右轮盘 / 快捷面板等世界 UI 打开期间只暂停“重新扫描”，保留 Current 作为打开前的注视目标，
            // 供轮盘「信息卡/语音/放大/拆解」与快捷面板「数字印章」确认时使用；提示条暂时收起，退出 UI 重扫后恢复。
            if (VrSceneMenu.BlocksInteraction)
            {
                if (Prompt.Length > 0) SetPrompt(string.Empty);
                panelWasShown = false;
                blockedLastFrame = true;
                return;
            }

            // UI 刚关闭的这一帧立即重扫，提示条与高亮马上恢复（不等 scanInterval 节流）
            bool rescanNow = blockedLastFrame;
            blockedLastFrame = false;
            bool interactDown = ReadInteractDown();

            if (panel != null && panel.IsShown)
            {
                SetPrompt(string.Empty);
                panelWasShown = true;
                // 头显端 R3：可拆解展品直接进入 T12 实时拆解（桌面走信息面板按钮）
                if (IsXrMode && router.Active != null && router.Active.RightStickClickDown &&
                    disassembly != null && panel.CurrentInfo != null &&
                    GameSettingsController.IsFeatureEnabled("inspect") &&
                    disassembly.CanDisassemble(panel.CurrentInfo.exhibitId))
                {
                    disassembly.Begin(panel.CurrentInfo);
                    return;
                }
                if (interactDown || (IsXrMode && router.Active != null && router.Active.JumpDown))
                {
                    // 面板打开时再按交互键 / A·X：有放大观察控制器就进入观察，否则关闭面板
                    if (inspect != null && panel.CurrentInfo != null) inspect.Begin(panel.CurrentInfo);
                    else panel.Hide();
                }
                return;
            }

            if (panelWasShown)
            {
                // 信息卡刚关闭：立即重扫，提示条马上恢复
                panelWasShown = false;
                Scan();
            }
            else if (rescanNow || interactDown || scanInterval <= 0f || Time.unscaledTime - lastScanTime >= scanInterval)
            {
                Scan();
            }

            if (interactDown && Current != null)
            {
                Select(Current);
            }
        }

        bool ReadInteractDown()
        {
            if (router != null && router.Active != null && router.Active.InteractDown) return true;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Cursor.lockState == CursorLockMode.Locked && Input.GetMouseButtonDown(0)) return true;
#endif
            return false;
        }

        /// <summary>展品数量变化（或找不到管理器时每 1 s）才重建候选缓存。</summary>
        void EnsureTargets()
        {
            if (manager == null) manager = ExhibitManager.Instance;
            if (manager != null)
            {
                // 自由换展不改变 LoadedCount，因此同数量时也按 0.5s 低频刷新焦点（覆盖换上的矮展品）
                bool sameCount = targets != null && manager.LoadedCount == cachedLoaded;
                if (sameCount && Time.unscaledTime - lastTargetRefresh < 0.5f) return;
            }
            else if (targets != null && Time.unscaledTime - lastTargetRefresh < 1f)
            {
                return;
            }

            lastTargetRefresh = Time.unscaledTime;
            cachedLoaded = manager != null ? manager.LoadedCount : -1;
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            if (targets == null || targets.Length != all.Length) targets = new Target[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                ExhibitInfo info = all[i];
                Vector3 focus = info != null ? info.transform.position + Vector3.up * 0.4f : Vector3.zero;
                if (info != null)
                {
                    // 只统计当前激活的模型：自由换展后 Model_Original 会停用，
                    // 若仍取 GetComponentInChildren(true) 的首个渲染器，注视焦点会落在旧模型上，矮展品无法注视。
                    Renderer[] rs = info.GetComponentsInChildren<Renderer>(false);
                    bool has = false;
                    Bounds b = new Bounds(info.transform.position, Vector3.zero);
                    for (int k = 0; k < rs.Length; k++)
                    {
                        Renderer r = rs[k];
                        if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                        if (!has) { b = r.bounds; has = true; }
                        else b.Encapsulate(r.bounds);
                    }
                    if (has) focus = b.center;
                }
                targets[i] = new Target { info = info, focus = focus };
            }
        }

        /// <summary>重新扫描准星对准的展品（立即执行；也便于自动化测试直接调用）。</summary>
        public void Scan()
        {
            lastScanTime = Time.unscaledTime;
            ExhibitInfo next = null;

            if (view != null || rayOrigin != null)
            {
                Vector3 origin = rayOrigin != null ? rayOrigin.position : view.transform.position;
                Vector3 forward = rayOrigin != null ? rayOrigin.forward : view.transform.forward;

                RaycastHit hit;
                if (Physics.Raycast(new Ray(origin, forward), out hit, distance, mask, QueryTriggerInteraction.Ignore))
                {
                    next = hit.collider.GetComponentInParent<ExhibitInfo>();
                }

                if (next == null && assistAngle > 0f)
                {
                    EnsureTargets();
                    next = FindByAssist(origin, forward);
                }
            }

            if (next != Current)
            {
                ClearHighlight();
                Current = next;
                if (Current != null)
                {
                    ApplyHighlight(Current);
                    if (IsXrMode) XrHaptics.Left(0.07f, 0.015f);
                    Nb9Log.V("[Exhibit] 对准 " + Current.exhibitId + "（" + Current.displayName + "）");
                }
            }

            // 即使目标没变也刷新提示文字（关闭信息面板/退出放大观察后能立即恢复提示）
            string desired = Current == null
                ? string.Empty
                : (IsXrMode ? "扳机  查看 · " : "按 E / 扳机 查看 · ") + Current.displayName;
            if (Prompt != desired) SetPrompt(desired);
        }

        ExhibitInfo FindByAssist(Vector3 origin, Vector3 forward)
        {
            if (targets == null || targets.Length == 0) return null;

            float maxDistSqr = distance * distance;
            float bestDot = Mathf.Cos(assistAngle * Mathf.Deg2Rad);
            ExhibitInfo best = null;

            for (int i = 0; i < targets.Length; i++)
            {
                Target t = targets[i];
                ExhibitInfo info = t.info;
                if (info == null) continue;

                Vector3 to = t.focus - origin;
                float sqr = to.sqrMagnitude;
                if (sqr > maxDistSqr || sqr < 0.0025f) continue;

                // 夹角余弦 = dot / |to|；余弦越大夹角越小，免去每帧的 sqrt + 三角函数
                float dot = (to.x * forward.x + to.y * forward.y + to.z * forward.z) / Mathf.Sqrt(sqr);
                if (dot < bestDot) continue;

                // 视线别被其他东西挡住。台面/展台外壳属于展品自身基座，
                // 低矮展品（换展后的碗、盘等）会先被展台 BoxCollider 挡住，不应因此判为不可交互。
                RaycastHit blockHit;
                if (Physics.Linecast(origin, t.focus, out blockHit, mask, QueryTriggerInteraction.Ignore))
                {
                    ExhibitInfo blocking = blockHit.collider.GetComponentInParent<ExhibitInfo>();
                    if (blocking != info)
                    {
                        string cn = blockHit.collider != null ? blockHit.collider.name : string.Empty;
                        bool pedestal = cn.IndexOf("Pedestal", System.StringComparison.OrdinalIgnoreCase) >= 0
                                     || cn.IndexOf("Plaque", System.StringComparison.OrdinalIgnoreCase) >= 0
                                     || blockHit.distance > Mathf.Sqrt(sqr) - 0.85f;
                        if (!pedestal) continue;
                    }
                }
                bestDot = dot;
                best = info;
            }
            return best;
        }

        /// <summary>选中展品：打开信息面板并广播事件。</summary>
        public void Select(ExhibitInfo info)
        {
            if (info == null) return;
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (panel != null) panel.Show(info);
            if (IsXrMode) XrHaptics.Right(0.24f, 0.05f);
            Nb9Log.V("[Exhibit] 选中 " + info.exhibitId + "（" + info.displayName + "）");
            Selected?.Invoke(info);
        }

        // ------------------------------------------------------------------ 高亮
        void ApplyHighlight(ExhibitInfo info)
        {
            if (info == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            // 只高亮展品本体（Model 下的渲染器）。展台、台面、铭牌也在 ExhibitInfo 节点下，
            // 若一并处理会把整座展台和铭牌染成发白的颜色，看起来像“曝光过度”。
            Transform model = info.transform.Find("Model");
            highlightedRenderers = model != null
                ? model.GetComponentsInChildren<Renderer>(true)
                : info.GetComponentsInChildren<Renderer>(true);

            Color emissive = highlightColor * highlightIntensity;

            for (int ri = 0; ri < highlightedRenderers.Length; ri++)
            {
                Renderer r = highlightedRenderers[ri];
                if (r == null) continue;
                block.Clear();
                r.GetPropertyBlock(block);
                // 只叠加暖色自发光，不改 baseColorFactor / _Color。
                // 2026-12-29 走查：glTF 材质把底色写在 baseColorFactor 里，旧实现用近白色 tint 覆盖它，
                // 会把万工轿这类带色模型整件洗白；清空 PropertyBlock 后才恢复原色。
                block.SetColor("emissiveFactor", emissive);
                block.SetColor("_EmissionColor", emissive);
                r.SetPropertyBlock(block);

                // GetSharedMaterials 写入复用列表，避免每次选中都分配 Material[]；
                // 仅首次需要开启 _EMISSION 关键字（已开启不重复设置，减少材质状态切换）
                matBuffer.Clear();
                r.GetSharedMaterials(matBuffer);
                for (int mi = 0; mi < matBuffer.Count; mi++)
                {
                    Material m = matBuffer[mi];
                    if (m == null) continue;
                    if ((m.HasProperty("emissiveFactor") || m.HasProperty("_EmissionColor")) &&
                        !m.IsKeywordEnabled("_EMISSION"))
                    {
                        m.EnableKeyword("_EMISSION");
                    }
                }
            }
        }

        void ClearHighlight()
        {
            if (highlightedRenderers != null)
            {
                for (int i = 0; i < highlightedRenderers.Length; i++)
                {
                    Renderer r = highlightedRenderers[i];
                    if (r != null) r.SetPropertyBlock(null);
                }
                highlightedRenderers = null;
            }
        }

        void OnDisable()
        {
            SetPrompt(string.Empty);
            ClearHighlight();
            Current = null;
        }
    }
}
