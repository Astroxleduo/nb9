using System;
using System.Collections.Generic;
using Museum.Preview;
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
    /// </summary>
    public class ExhibitInteractor : MonoBehaviour
    {
        [Header("引用")]
        public Camera view;
        [Tooltip("可选：XR 手柄（有则用它的位置与朝向发射线）")]
        public Transform rayOrigin;
        public ExhibitInfoPanel panel;
        public ExhibitInspectController inspect;
        public ExhibitWorldUI worldUI;

        [Header("射线")]
        public float distance = 8f;
        public LayerMask mask = ~0;
        [Tooltip("射线未命中时按视线夹角兜底选取；0 关闭")]
        [Range(0f, 45f)] public float assistAngle = 8f;

        [Header("高亮")]
        public Color highlightColor = new Color(1f, 0.68f, 0.22f, 1f);
        [Tooltip("叠加在模型上的暖色自发光强度（只作用于模型本体，不染白展台与铭牌）")]
        [Range(0f, 2f)] public float highlightIntensity = 0.10f;
        [Tooltip("对模型底色的染色比例，过大会把青瓷 / 青铜染成一片白")]
        [Range(0f, 1f)] public float highlightTint = 0.06f;

        public ExhibitInfo Current { get; private set; }
        public string Prompt { get; private set; } = string.Empty;

        /// <summary>选中某件展品时触发（T8 放大观察可订阅）。</summary>
        public event Action<ExhibitInfo> Selected;

        PlayerInputRouter router;
        Renderer[] highlightedRenderers;
        MaterialPropertyBlock block;
        ExhibitInfo[] allBuffer;

        void Awake()
        {
            if (view == null) view = GetComponentInChildren<Camera>(true);
            if (view == null) view = Camera.main;
            router = GetComponent<PlayerInputRouter>();
            if (router == null) router = GetComponentInParent<PlayerInputRouter>();
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();
        }

        void OnEnable()
        {
            if (panel != null) panel.interactor = this;
            if (worldUI != null) worldUI.SetPrompt(Prompt);
        }

        void SetPrompt(string text)
        {
            Prompt = text ?? string.Empty;
            if (worldUI != null) worldUI.SetPrompt(Prompt);
        }

        bool IsXrMode
        {
            get { return router != null && router.mode == InputMode.XR; }
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            bool interactDown = ReadInteractDown();

            if (panel != null && panel.IsShown)
            {
                SetPrompt(string.Empty);
                if (interactDown)
                {
                    // 面板打开时再按交互键：有取出模式控制器就进入放大观察，否则关闭面板
                    if (inspect != null && panel.CurrentInfo != null) inspect.Begin(panel.CurrentInfo);
                    else panel.Hide();
                }
                return;
            }

            Scan();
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

        /// <summary>重新扫描准星对准的展品（也便于自动化测试直接调用）。</summary>
        public void Scan()
        {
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
                    Debug.Log("[Exhibit] 对准 " + Current.exhibitId + "（" + Current.displayName + "）");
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
            if (allBuffer == null || allBuffer.Length == 0)
            {
                allBuffer = FindObjectsOfType<ExhibitInfo>();
            }

            ExhibitInfo best = null;
            float bestAngle = assistAngle;
            foreach (ExhibitInfo info in allBuffer)
            {
                if (info == null) continue;
                Renderer r = info.GetComponentInChildren<Renderer>(true);
                Vector3 focus = r != null ? r.bounds.center : info.transform.position + Vector3.up * 0.4f;
                Vector3 to = focus - origin;
                float dist = to.magnitude;
                if (dist > distance || dist < 0.05f) continue;
                float angle = Vector3.Angle(forward, to);
                if (angle > bestAngle) continue;

                // 视线别被其他东西挡住
                RaycastHit blockHit;
                if (Physics.Linecast(origin, focus, out blockHit, mask, QueryTriggerInteraction.Ignore))
                {
                    ExhibitInfo blocking = blockHit.collider.GetComponentInParent<ExhibitInfo>();
                    if (blocking != info) continue;
                }
                bestAngle = angle;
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
            Debug.Log("[Exhibit] 选中 " + info.exhibitId + "（" + info.displayName + "）");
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

            Color tint = Color.Lerp(Color.white, highlightColor, highlightTint);
            Color emissive = highlightColor * highlightIntensity;

            foreach (Renderer r in highlightedRenderers)
            {
                if (r == null) continue;
                block.Clear();
                r.GetPropertyBlock(block);
                // glTFast 的 glTF/PbrMetallicRoughness
                block.SetColor("baseColorFactor", tint);
                block.SetColor("emissiveFactor", emissive);
                // Unity 内置 Standard
                block.SetColor("_Color", tint);
                block.SetColor("_EmissionColor", emissive);
                r.SetPropertyBlock(block);

                Material[] mats = r.sharedMaterials;
                foreach (Material m in mats)
                {
                    if (m == null) continue;
                    if (m.HasProperty("emissiveFactor") || m.HasProperty("_EmissionColor"))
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
                foreach (Renderer r in highlightedRenderers)
                {
                    if (r != null) r.SetPropertyBlock(null);
                }
                highlightedRenderers = null;
            }
        }

        void OnDisable()
        {
            if (worldUI != null) worldUI.SetPrompt(string.Empty);
            ClearHighlight();
        }
    }
}