using System.Collections.Generic;
using Museum.Preview;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// T8：单独放大观察（展品「取出」模式）。
    ///
    /// 信息面板打开时再按交互键（E / 扳机）或点面板「放大观察」按钮进入：
    /// - 暂停转台与拾取、关闭面板、禁用第一人称视角控制；
    /// - 把展品的 Model 节点用约 0.4 s 的 SmoothStep 平滑移到相机视线前方约 0.5 m 的观察位，
    ///   按包围盒自适应距离（过大的展品等比缩小到可观察尺寸），全屏叠加半透明黑遮罩（背景变暗）；
    /// - 观察中：鼠标左键拖动 / A·D / ←→（或 XR 右摇杆左右）左右旋转，鼠标上下拖动 / ↑↓（或 XR 右摇杆上下）上下旋转，
    ///   滚轮 / W·S（或 XR 左摇杆上下）缩放；
    /// - 返回：E / F / 扳机、B 键（XR 副按键）、Esc 或右上角「返回」按钮 → 约 0.35 s 平滑回到原位姿，
    ///   恢复转台、拾取与第一人称控制（信息面板保持收起，可再次对准查看）。
    ///
    /// 头显端：OnGUI 在 VR 中不可见，改为由 ExhibitWorldUI 提供世界空间标题/操作提示，
    /// 旋转与缩放走 PlayerInputRouter 的 XR 输入（右摇杆旋转、左摇杆缩放、握持精细控制、
    /// A/X 复位、右摇杆按下切换自动旋转、左摇杆按下切换快速缩放、扳机或 B/Y 返回）。
    /// 观察锚点在进入时锁定在视线前方，头显里转头不会拖着展品一起甩动。
    ///
    /// 不改场景文件：ExhibitUIAutoSetup 在进入 SampleScene 时自动挂到 _VR_Player 上。
    /// </summary>
    public class ExhibitInspectController : MonoBehaviour
    {
        [Header("引用")]
        public ExhibitInteractor interactor;
        public ExhibitInfoPanel panel;
        public Camera view;
        public PlayerInputRouter router;
        public ExhibitWorldUI worldUI;

        [Header("过渡时长（秒）")]
        public float enterDuration = 0.42f;
        public float exitDuration = 0.35f;

        [Header("观察位")]
        [Tooltip("模型包围盒半径（extents.magnitude）超过该值时等比缩小再观察")]
        public float maxObserveRadius = 0.32f;
        public float minDistance = 0.28f;
        public float maxDistance = 1.2f;
        [Tooltip("包围盒占画面的留边系数，越大离得越远")]
        public float fitMargin = 1.5f;

        [Header("背景遮罩")]
        [Range(0f, 1f)] public float dimAlpha = 0.52f;

        [Header("旋转 / 缩放")]
        public float dragSensitivity = 3.2f;   // 鼠标横向每单位（GetAxis）转多少度
        public float keyRotateSpeed = 110f;    // 键盘 / 右摇杆旋转速度（度/秒）
        public float zoomSpeed = 0.7f;         // W/S 或摇杆 Y 缩放速度
        public float wheelZoomStep = 0.08f;
        public float minZoom = 0.6f;
        public float maxZoom = 1.55f;
        [Tooltip("上下旋转（俯仰）范围，±90° 可翻看展品顶部与底部")]
        public float pitchLimit = 90f;

        [Header("头显观察辅助")]
        [Tooltip("按住握持键时旋转 / 缩放速度的倍率（精细控制）")]
        [Range(0.1f, 1f)] public float xrFineControlScale = 0.35f;
        [Tooltip("右摇杆按下（R3）开启自动旋转时的角速度（度/秒）")]
        public float xrAutoRotateSpeed = 16f;
        [Tooltip("左摇杆按下（L3）快速缩放的档位（倍）")]
        public float xrQuickZoom = 1.4f;

        enum State { Idle, Entering, Inspecting, Exiting }

        State state = State.Idle;
        public bool IsInspecting { get { return state != State.Idle; } }
        public ExhibitInfo CurrentInfo { get { return currentInfo; } }
        public string StateName { get { return state.ToString(); } }

        ExhibitInfo currentInfo;
        Transform target;
        Vector3 savedWorldPos;
        Quaternion savedWorldRot;
        Vector3 savedLocalScale;
        Vector3 centerOffset;       // 缩放后的包围盒中心相对节点原点的世界偏移（随旋转）
        float fitScale = 1f;
        float fitDist = 0.5f;
        float zoom = 1f;
        float rotateY;
        float rotateX;
        bool autoRotate;
        public bool InspectAutoRotate { get { return autoRotate; } }
        // 进入观察时锁定的视线锚点：头显中转头不会拖拽展品，展品固定在视野前方
        Vector3 viewOrigin;
        Vector3 viewForward;
        Vector3 viewRight;
        float t;
        int beginFrame;

        Vector3 exitStartPos;
        Quaternion exitStartRot;
        Vector3 exitStartScale;

        FirstPersonController firstPerson;
        readonly List<Turntable> pausedTurns = new List<Turntable>();
        readonly List<Renderer> hiddenRenderers = new List<Renderer>();

        Font font;
        Texture2D white;
        GUIStyle titleStyle, hintStyle, btnStyle;
        bool stylesReady;

        void Awake()
        {
            if (interactor == null) interactor = GetComponent<ExhibitInteractor>();
            if (interactor == null) interactor = GetComponentInParent<ExhibitInteractor>();
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (view == null && interactor != null) view = interactor.view;
            if (view == null) view = Camera.main;
            if (router == null) router = GetComponent<PlayerInputRouter>();
            if (router == null) router = GetComponentInParent<PlayerInputRouter>();
            if (worldUI == null) worldUI = GetComponent<ExhibitWorldUI>();
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();

            font = ExhibitStyle.Typeface;
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
            white.hideFlags = HideFlags.HideAndDontSave;
        }

        void OnDestroy()
        {
            if (white != null) Destroy(white);
        }

        void RestoreHiddenRenderers()
        {
            for (int i = 0; i < hiddenRenderers.Count; i++)
            {
                if (hiddenRenderers[i] != null) hiddenRenderers[i].enabled = true;
            }
            hiddenRenderers.Clear();
        }

        void OnDisable()
        {
            autoRotate = false;
            if (worldUI != null) worldUI.HideInspect();
            if (ExhibitLighting.Instance != null) ExhibitLighting.Instance.SetInspecting(false);
            // 观察途中被禁用 / 销毁时也要完整还原：模型放回原位、恢复被隐藏的展台渲染器、
            // 恢复转台与第一人称 / 拾取的控制，否则会留下悬在镜头前的模型和被禁用的角色控制器
            if (state != State.Idle) RestoreExhibitPose();
            currentInfo = null;
            target = null;
            state = State.Idle;
            t = 0f;
        }

        /// <summary>还原观察前的展出状态：模型位姿、隐藏的渲染器、暂停的转台、第一人称与拾取组件。</summary>
        void RestoreExhibitPose()
        {
            if (target != null)
            {
                target.position = savedWorldPos;
                target.rotation = savedWorldRot;
                target.localScale = savedLocalScale;
            }
            RestoreHiddenRenderers();
            for (int i = 0; i < pausedTurns.Count; i++)
            {
                if (pausedTurns[i] != null) pausedTurns[i].running = true;
            }
            pausedTurns.Clear();
            if (firstPerson != null) firstPerson.enabled = true;
            if (interactor != null) interactor.enabled = true;
        }

        // ------------------------------------------------------------------ 进入 / 退出
        /// <summary>进入取出观察模式（也可由自动化测试直接调用）。</summary>
        public void Begin(ExhibitInfo info)
        {
            if (state != State.Idle || info == null) return;

            if (interactor == null) interactor = GetComponent<ExhibitInteractor>();
            if (view == null && interactor != null) view = interactor.view;
            if (view == null) view = Camera.main;
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (router == null) router = GetComponent<PlayerInputRouter>();
            if (router == null) router = GetComponentInParent<PlayerInputRouter>();
            if (worldUI == null) worldUI = GetComponent<ExhibitWorldUI>();
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();
            if (view == null)
            {
                Debug.LogWarning("[Exhibit] 没有可用相机，无法进入放大观察");
                return;
            }

            target = info.transform.Find("Model");
            if (target == null) target = info.transform;

            currentInfo = info;
            savedWorldPos = target.position;
            savedWorldRot = target.rotation;
            savedLocalScale = target.localScale;

            // 取出展品本体时，暂隐展台与铭牌（它们留在原地，会从取出的模型背后透出重影文字）
            hiddenRenderers.Clear();
            foreach (Renderer rr in info.GetComponentsInChildren<Renderer>(true))
            {
                if (rr == null) continue;
                if (rr.transform == target || rr.transform.IsChildOf(target)) continue;
                if (!rr.enabled) continue;
                rr.enabled = false;
                hiddenRenderers.Add(rr);
            }

            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                Debug.LogWarning("[Exhibit] " + info.exhibitId + " 没有 Renderer，无法放大观察");
                RestoreHiddenRenderers();
                currentInfo = null;
                target = null;
                return;
            }
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

            float radius = bounds.extents.magnitude;
            fitScale = radius > maxObserveRadius && radius > 0.0001f ? maxObserveRadius / radius : 1f;
            centerOffset = (bounds.center - savedWorldPos) * fitScale;

            // 按相机竖直 / 水平 FOV 让包围盒刚好落在画面中央约 2/3 范围
            float halfV = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfH = halfV * Mathf.Max(0.3f, view.aspect);
            Vector3 ext = bounds.extents * fitScale;
            float distV = ext.y / halfV;
            float distH = Mathf.Max(ext.x, ext.z) / halfH;
            fitDist = Mathf.Clamp(Mathf.Max(distV, distH) * fitMargin, minDistance, maxDistance);
            viewOrigin = view.transform.position;
            viewForward = view.transform.forward;
            viewRight = view.transform.right;

            // 关掉信息面板（它会把转台恢复），再全部暂停；退出时统一恢复
            if (panel != null && panel.IsShown) panel.Hide();

            firstPerson = interactor != null ? interactor.GetComponent<FirstPersonController>() : GetComponent<FirstPersonController>();
            if (firstPerson != null) firstPerson.enabled = false;

            pausedTurns.Clear();
            foreach (Turntable tt in info.GetComponentsInChildren<Turntable>(true))
            {
                if (tt != null)
                {
                    tt.running = false;
                    pausedTurns.Add(tt);
                }
            }
            if (interactor != null) interactor.enabled = false;

            zoom = 1f;
            rotateY = 0f;
            rotateX = 0f;
            autoRotate = false;
            if (worldUI != null) worldUI.ShowInspect(info.displayName);
            if (ExhibitLighting.Instance != null) ExhibitLighting.Instance.SetInspecting(true);
            t = 0f;
            beginFrame = Time.frameCount;
            state = State.Entering;
            Debug.Log("[Exhibit] 进入放大观察 " + info.exhibitId + "（" + info.displayName + "） dist=" +
                      fitDist.ToString("F2") + "m fitScale=" + fitScale.ToString("F2"));
        }

        /// <summary>请求退出（平滑回到原位；过渡结束由 Update 完成恢复）。</summary>
        public void End()
        {
            if (state == State.Idle || state == State.Exiting) return;
            exitStartPos = target.position;
            exitStartRot = target.rotation;
            exitStartScale = target.localScale;
            if (worldUI != null) worldUI.HideInspect();
            if (ExhibitLighting.Instance != null) ExhibitLighting.Instance.SetInspecting(false);
            t = 0f;
            state = State.Exiting;
        }

        void FinishExit()
        {
            RestoreExhibitPose();
            if (interactor != null) interactor.Scan();
            Debug.Log("[Exhibit] 退出放大观察 " + (currentInfo != null ? currentInfo.exhibitId : "?"));
            currentInfo = null;
            target = null;
            autoRotate = false;
            state = State.Idle;
            t = 0f;
        }

        // ------------------------------------------------------------------ 每帧
        void Update()
        {
            if (!Application.isPlaying || state == State.Idle) return;
            // 展出模型在观察途中被销毁 / 场景卸载：按中断处理，直接还原并回到空闲
            if (target == null)
            {
                RestoreExhibitPose();
                if (ExhibitLighting.Instance != null) ExhibitLighting.Instance.SetInspecting(false);
                if (worldUI != null) worldUI.HideInspect();
                currentInfo = null;
                autoRotate = false;
                state = State.Idle;
                t = 0f;
                return;
            }
            float dt = Time.deltaTime;
            bool canReturn = Time.frameCount > beginFrame;

            if (state == State.Entering)
            {
                t += dt / Mathf.Max(0.01f, enterDuration);
                float k = Smooth(t);
                target.position = Vector3.Lerp(savedWorldPos, DesiredPos(), k);
                target.rotation = savedWorldRot; // rotateY 还是 0
                target.localScale = Vector3.Lerp(savedLocalScale, savedLocalScale * fitScale, k);
                if (t >= 1f)
                {
                    t = 0f;
                    state = State.Inspecting;
                }
                else if (canReturn && ReadReturnDown())
                {
                    End();
                }
            }
            else if (state == State.Inspecting)
            {
                HandleInput(dt);
                ApplyPose();
                if (canReturn && ReadReturnDown()) End();
            }
            else if (state == State.Exiting)
            {
                t += dt / Mathf.Max(0.01f, exitDuration);
                float k = Smooth(t);
                target.position = Vector3.Lerp(exitStartPos, savedWorldPos, k);
                target.rotation = Quaternion.Slerp(exitStartRot, savedWorldRot, k);
                target.localScale = Vector3.Lerp(exitStartScale, savedLocalScale, k);
                if (t >= 1f) FinishExit();
            }
        }

        static float Smooth(float x)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));
        }

        Quaternion RotationDelta()
        {
            // 左右绕世界竖直轴转，上下绕进入观察时锁定的视线右轴转（不随头显转头漂移）
            return Quaternion.AngleAxis(rotateY, Vector3.up) * Quaternion.AngleAxis(rotateX, viewRight);
        }

        Vector3 DesiredPos()
        {
            Vector3 anchor = viewOrigin + viewForward * (fitDist * zoom);
            return anchor - RotationDelta() * centerOffset;
        }

        Quaternion DesiredRot()
        {
            return RotationDelta() * savedWorldRot;
        }

        /// <summary>供自动化测试/脚本直接调整观察角度（yaw 左右、pitch 上下，单位度）。</summary>
        public void AddRotation(float yawDeltaDeg, float pitchDeltaDeg)
        {
            rotateY += yawDeltaDeg;
            rotateX = Mathf.Clamp(rotateX + pitchDeltaDeg, -pitchLimit, pitchLimit);
        }

        public float InspectYaw { get { return rotateY; } }
        public float InspectPitch { get { return rotateX; } }
        public float InspectZoom { get { return zoom; } }

        void ApplyPose()
        {
            target.position = DesiredPos();
            target.rotation = DesiredRot();
            target.localScale = savedLocalScale * fitScale;
        }

        void HandleInput(float dt)
        {
            bool xrStyle = router != null && router.overrideInput != null;
            if (router != null && router.Active != null && (router.mode == InputMode.XR || xrStyle))
            {
                // 头显 / 脚本输入：
                // 右摇杆（Look）左右、上下旋转；左摇杆上下（Move.y）缩放；
                // 按住握持键 = 精细控制（降速）；L3 = 快速缩放档位；R3 = 自动旋转；A/X = 复位观察
                var input = router.Active;
                float speed = input.RunHeld ? xrFineControlScale : 1f;
                Vector2 look = input.Look;
                rotateY -= look.x * keyRotateSpeed * speed * dt;
                rotateX = Mathf.Clamp(rotateX - look.y * keyRotateSpeed * speed * dt, -pitchLimit, pitchLimit);
                zoom = Mathf.Clamp(zoom - input.Move.y * zoomSpeed * speed * dt, minZoom, maxZoom);

                if (input.LeftStickClickDown)
                {
                    float quick = Mathf.Clamp(xrQuickZoom, minZoom, maxZoom);
                    zoom = zoom > 1f + (quick - 1f) * 0.5f ? 1f : quick;
                    ExhibitWorldUI.Toast(zoom > 1.05f ? "近看 " + zoom.ToString("0.0") + "×" : "缩放 1.0×");
                }
                if (input.RightStickClickDown)
                {
                    autoRotate = !autoRotate;
                    ExhibitWorldUI.Toast(autoRotate ? "自动旋转：开" : "自动旋转：关");
                }
                if (input.JumpDown)
                {
                    rotateY = 0f;
                    rotateX = 0f;
                    zoom = 1f;
                    autoRotate = false;
                    ExhibitWorldUI.Toast("已复位观察");
                }
                else if (autoRotate && look.sqrMagnitude < 0.01f)
                {
                    // 自动旋转展示（手动推右摇杆时暂停，方便细看局部）
                    rotateY += xrAutoRotateSpeed * dt;
                }
                return;
            }

            // 桌面键鼠：
            // - 鼠标左键拖动：横向左右旋转，纵向上下旋转
            // - A/D 或 ←/→ 左右旋转；↑/↓ 上下旋转；W/S 或滚轮缩放
            if (Input.GetMouseButton(0))
            {
                rotateY += Input.GetAxis("Mouse X") * dragSensitivity;
                rotateX = Mathf.Clamp(rotateX - Input.GetAxis("Mouse Y") * dragSensitivity, -pitchLimit, pitchLimit);
            }

            float yawKey = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) -
                           (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            float pitchKey = (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            rotateY -= yawKey * keyRotateSpeed * dt;
            rotateX = Mathf.Clamp(rotateX - pitchKey * keyRotateSpeed * dt, -pitchLimit, pitchLimit);

            float zoomKey = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.PageUp) ? 1f : 0f) -
                            (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.PageDown) ? 1f : 0f);
            zoom = Mathf.Clamp(zoom - zoomKey * zoomSpeed * dt, minZoom, maxZoom);

            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.001f)
            {
                zoom = Mathf.Clamp(zoom - wheel * wheelZoomStep, minZoom, maxZoom);
            }
        }

        bool ReadReturnDown()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) return true;
            if (Input.GetKeyDown(KeyCode.B)) return true;
            if (router != null && router.Active != null)
            {
                if (router.Active.InteractDown) return true;
                if (router.mode == InputMode.XR && router.Active.BackDown) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ OnGUI
        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;

            titleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            titleStyle.normal.textColor = new Color(1f, 0.90f, 0.76f, 0.98f);

            hintStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.78f);

            btnStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            btnStyle.normal.textColor = new Color(1f, 0.94f, 0.84f, 1f);
            btnStyle.hover.textColor = Color.white;
        }

        void OnGUI()
        {
            if (!Application.isPlaying || state == State.Idle) return;
            if (router != null && router.mode == InputMode.XR) return; // 头显用 ExhibitWorldUI
            EnsureStyles();

            float fade;
            if (state == State.Entering) fade = Smooth(t);
            else if (state == State.Exiting) fade = 1f - Smooth(t);
            else fade = 1f;

            float w = Screen.width;
            float h = Screen.height;
            float s = Mathf.Clamp(h / 1080f, 0.72f, 1.25f);
            float alpha = Mathf.Clamp01(fade);

            // 背景压暗：整体半透明遮罩 + 顶部 / 底部暗带，把视线收拢到中央展品
            DrawRect(new Rect(0f, 0f, w, h), new Color(0.01f, 0.012f, 0.016f, dimAlpha * alpha));
            DrawRect(new Rect(0f, 0f, w, 76f * s), new Color(0f, 0f, 0f, 0.20f * alpha));
            DrawRect(new Rect(0f, h - 72f * s, w, 72f * s), new Color(0f, 0f, 0f, 0.18f * alpha));

            Color prev = GUI.color;

            // 顶部标题胶囊：居中，与右上角「返回」按钮同一基线
            float titleW = Mathf.Min(w - 48f * s, 600f * s);
            float barH = 36f * s;
            float barY = 24f * s;
            Rect titleRect = new Rect((w - titleW) * 0.5f, barY, titleW, barH);
            DrawRect(titleRect, new Color(0.02f, 0.025f, 0.03f, 0.62f * alpha));
            DrawBorder(titleRect, new Color(1f, 0.90f, 0.72f, 0.22f * alpha), 1f * s);
            DrawRect(new Rect(titleRect.x, titleRect.y, 4f * s, barH), new Color(0.92f, 0.62f, 0.22f, 0.95f * alpha));
            titleStyle.fontSize = Mathf.RoundToInt(18f * s);
            titleStyle.normal.textColor = new Color(1f, 0.92f, 0.80f, 0.98f);
            GUI.Label(new Rect(titleRect.x + 8f * s, titleRect.y, titleRect.width - 8f * s, barH),
                "放大观察 · " + (currentInfo != null ? currentInfo.displayName : ""), titleStyle);

            // 右上角「返回」按钮（鼠标解锁后可点）
            Rect btn = new Rect(w - 22f * s - 76f * s, barY, 76f * s, barH);
            bool hover = btn.Contains(Event.current.mousePosition);
            DrawRect(btn, new Color(1f, 1f, 1f, (hover ? 0.24f : 0.08f) * alpha));
            DrawBorder(btn, new Color(1f, 0.90f, 0.72f, (hover ? 0.66f : 0.34f) * alpha), 1f * s);
            btnStyle.fontSize = Mathf.RoundToInt(13f * s);
            GUI.Label(btn, "返回", btnStyle);

            // 底部操作提示条：与信息面板同款深色条 + 左侧琥珀竖条，放在场景导航条上方
            const string hint = "鼠标拖动 / A·D 左右旋转  ·  鼠标上下 / 方向键上下 上下旋转  ·  滚轮 / W·S 缩放  ·  E / 扳机 / Esc 返回";
            hintStyle.fontSize = Mathf.RoundToInt(14f * s);
            float hintW = Mathf.Min(w - 48f * s, 880f * s);
            float hintH = 38f * s;
            Rect hintRect = new Rect((w - hintW) * 0.5f, h - 154f * s, hintW, hintH);
            DrawRect(hintRect, new Color(0.02f, 0.025f, 0.03f, 0.58f * alpha));
            DrawBorder(hintRect, new Color(1f, 1f, 1f, 0.12f * alpha), 1f * s);
            DrawRect(new Rect(hintRect.x, hintRect.y, 4f * s, hintH), new Color(0.92f, 0.62f, 0.22f, 0.95f * alpha));
            GUI.Label(new Rect(hintRect.x + 6f * s, hintRect.y, hintRect.width - 6f * s, hintH), hint, hintStyle);

            GUI.color = prev;

            if (state == State.Inspecting && GUI.Button(btn, GUIContent.none, GUIStyle.none))
            {
                End();
            }
        }

        void DrawRect(Rect r, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, white);
            GUI.color = prev;
        }

        void DrawBorder(Rect r, Color color, float thickness)
        {
            DrawRect(new Rect(r.x, r.y, r.width, thickness), color);
            DrawRect(new Rect(r.x, r.yMax - thickness, r.width, thickness), color);
            DrawRect(new Rect(r.x, r.y, thickness, r.height), color);
            DrawRect(new Rect(r.xMax - thickness, r.y, thickness, r.height), color);
        }
    }
}