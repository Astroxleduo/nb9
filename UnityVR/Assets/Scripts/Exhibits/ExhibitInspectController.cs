using System.Collections.Generic;
using Museum.Preview;
using NB9.Settings;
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
        public ExhibitAudioGuide audioGuide;

        [Header("过渡时长（秒）")]
        public float enterDuration = 0.42f;
        public float exitDuration = 0.35f;

        [Header("观察位")]
        [Tooltip("模型包围盒半径（extents.magnitude）超过该值时等比缩小再观察")]
        public float maxObserveRadius = 0.34f;
        public float minDistance = 0.28f;
        public float maxDistance = 1.2f;
        [Tooltip("安全区之外的留边系数，1.1–1.3 之间；长条形展品会自动取最长边")]
        public float fitMargin = 1.18f;
        [Tooltip("顶部 UI 预留像素（按 1080p 折算，随屏幕高度缩放）")]
        public float safeTop = 92f;
        [Tooltip("底部 UI 预留像素（提示条 + 信息卡）")]
        public float safeBottom = 136f;
        [Tooltip("左右预留像素（避免展品贴边被切）")]
        public float safeSide = 56f;

        [Header("背景渐晕（默认关闭）")]
        [Tooltip("是否在放大观察时叠加全屏渐晕压暗背景；默认 false，不再把整个展厅与展品一起压暗")]
        public bool dimBackground = false;
        [Tooltip("仅在 dimBackground=true 时生效：画面中心亮度保留量")]
        [Range(0f, 0.6f)] public float vignetteCenter = 0.30f;
        [Tooltip("仅在 dimBackground=true 时生效：画面边缘压暗量")]
        [Range(0.4f, 1f)] public float vignetteEdge = 0.82f;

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
        Vector3 viewUp;
        float anchorLift;      // 安全区上下不对称时的锚点抬升（米）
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
        Texture2D vignette;
        GUIStyle titleStyle, hintStyle, btnStyle, cardTitleStyle, cardBodyStyle, badgeStyle, readoutStyle;
        bool stylesReady;
        bool showHelp;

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
            if (vignette != null) Destroy(vignette);
            ReleaseImmersive();
        }

        /// <summary>进入沉浸态：让全景 HUD（顶栏/场景页签/准星）与预览 HUD 准星全部让位。</summary>
        static void EnterImmersive()
        {
            PanoramaHUD.Suppressed = true;
            PreviewHUD.CrosshairSuppressed = true;
        }

        static void ReleaseImmersive()
        {
            PanoramaHUD.Suppressed = false;
            PreviewHUD.CrosshairSuppressed = false;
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
            showHelp = false;
            ReleaseImmersive();
            if (worldUI != null) worldUI.HideInspect();
            if (audioGuide != null) audioGuide.OnInspectExited();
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
            if (!GameSettingsController.IsFeatureEnabled("inspect")) return;
            if (state != State.Idle || info == null) return;

            if (interactor == null) interactor = GetComponent<ExhibitInteractor>();
            if (view == null && interactor != null) view = interactor.view;
            if (view == null) view = Camera.main;
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (router == null) router = GetComponent<PlayerInputRouter>();
            if (router == null) router = GetComponentInParent<PlayerInputRouter>();
            if (worldUI == null) worldUI = GetComponent<ExhibitWorldUI>();
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();
            if (audioGuide == null) audioGuide = FindObjectOfType<ExhibitAudioGuide>();
            if (view == null)
            {
                Debug.LogWarning("[Exhibit] 没有可用相机，无法进入放大观察");
                return;
            }

            target = info.transform.Find("Model");
            if (target == null) target = info.transform;

            // 先收尾入场/聚焦过渡并复位，避免过渡动画与观察位移动争夺同一个 Model 节点
            ExhibitTransitionController.CompleteOn(target);
            ExhibitFocusTransition.CompleteOn(target);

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

            viewOrigin = view.transform.position;
            viewForward = view.transform.forward;
            viewRight = view.transform.right;
            viewUp = view.transform.up;

            ComputeFit(bounds.extents * fitScale);

            // E-4：进入放大观察时保留同一件展品的语音导览；面板关闭但音频继续，世界空间显示音频字幕
            if (audioGuide != null) audioGuide.EnsureAttachedForInspect(info);
            // 关掉信息面板（它会把转台恢复），再全部暂停；退出时统一恢复
            if (panel != null && panel.IsShown) panel.Hide(true);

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
            showHelp = false;
            EnterImmersive();
            if (worldUI != null) worldUI.ShowInspect(info);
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
            ReleaseImmersive();
            if (audioGuide != null) audioGuide.OnInspectExited();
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
                ReleaseImmersive();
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
                if (Input.GetKeyDown(KeyCode.F1)) showHelp = !showHelp;
                if (Input.GetKeyDown(KeyCode.R)) autoRotate = !autoRotate;
                if (Input.GetKeyDown(KeyCode.Home)) ResetView();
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

        /// <summary>UI 统一缩放系数（以 1080p 为基准，限制在 0.72–1.25，窄屏不再放大）。</summary>
        float UIScale
        {
            get { return Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f); }
        }

        /// <summary>
        /// 按「扣掉上下 UI 安全区后的可用画面」计算观察距离：
        /// 竖直方向用包围盒半高、水平方向用 XZ 平面投影半径（旋转后仍然成立），取较大者再乘留边系数；
        /// 安全区上下不对称时把锚点整体抬高，避免展品底部被提示条/信息卡压住。
        /// </summary>
        void ComputeFit(Vector3 ext)
        {
            float s = UIScale;
            float w = Mathf.Max(320f, Screen.width);
            float h = Mathf.Max(240f, Screen.height);
            float fracV = Mathf.Clamp01((h - (safeTop + safeBottom) * s) / h);
            float fracH = Mathf.Clamp01((w - safeSide * 2f * s) / w);

            float tanHalf = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfV = tanHalf * Mathf.Max(0.05f, fracV);
            float halfH = tanHalf * Mathf.Max(0.3f, view.aspect) * Mathf.Max(0.05f, fracH);

            float horiz = Mathf.Sqrt(ext.x * ext.x + ext.z * ext.z);
            float distV = ext.y / halfV;
            float distH = horiz / halfH;
            fitDist = Mathf.Clamp(Mathf.Max(distV, distH) * Mathf.Clamp(fitMargin, 1.02f, 1.6f), minDistance, maxDistance);

            float liftPx = ((safeBottom - safeTop) * s) * 0.5f;
            anchorLift = fitDist * tanHalf * (liftPx / (h * 0.5f));
        }

        Quaternion RotationDelta()
        {
            // 左右绕世界竖直轴转，上下绕进入观察时锁定的视线右轴转（不随头显转头漂移）
            return Quaternion.AngleAxis(rotateY, Vector3.up) * Quaternion.AngleAxis(rotateX, viewRight);
        }

        Vector3 DesiredPos()
        {
            Vector3 anchor = viewOrigin + viewForward * (fitDist * zoom) + viewUp * anchorLift;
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

            // 桌面端自动旋转：手不在拖/按方向键时缓慢自转，方便看背面
            bool dragging = Input.GetMouseButton(0);
            if (autoRotate && !dragging && Mathf.Abs(yawKey) < 0.01f && Mathf.Abs(pitchKey) < 0.01f)
                rotateY += xrAutoRotateSpeed * dt;

            // Tab 释放/锁定鼠标：右上按钮组需要鼠标可点（全景 HUD 在沉浸态已让位，这里自己接管）
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                bool lockNow = Cursor.lockState != CursorLockMode.Locked;
                Cursor.lockState = lockNow ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !lockNow;
            }
        }

        /// <summary>复位观察角度与缩放（右上「复位」按钮 / Home 键共用）。</summary>
        public void ResetView()
        {
            rotateY = 0f;
            rotateX = 0f;
            zoom = 1f;
            if (worldUI != null) ExhibitWorldUI.Toast("已复位观察");
        }

        /// <summary>F-2 白名单工具触发自动旋转开关（与 R 键/R3 语义一致）。</summary>
        public void ToggleInspectAutoRotate()
        {
            if (!IsInspecting) return;
            autoRotate = !autoRotate;
            if (worldUI != null) ExhibitWorldUI.Toast(autoRotate ? "自动旋转：开" : "自动旋转：关");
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

            titleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            titleStyle.normal.textColor = new Color(1f, 0.94f, 0.86f, 0.98f);

            hintStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.72f);

            btnStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            btnStyle.normal.textColor = new Color(1f, 0.95f, 0.86f, 1f);
            btnStyle.hover.textColor = Color.white;

            cardTitleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft, wordWrap = false };
            cardBodyStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, wordWrap = true };
            badgeStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            readoutStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleRight, wordWrap = false };
        }

        /// <summary>可选径向渐晕贴图；仅在 dimBackground=true 时使用，默认不压暗全屏。</summary>
        void EnsureVignette()
        {
            if (vignette != null) return;
            const int size = 128;
            vignette = new Texture2D(size, size, TextureFormat.RGBA32, false);
            vignette.wrapMode = TextureWrapMode.Clamp;
            vignette.filterMode = FilterMode.Bilinear;
            vignette.hideFlags = HideFlags.HideAndDontSave;
            Color[] px = new Color[size * size];
            float cx = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - cx) / cx;
                    float dy = (y - cx) / cx;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 1.15f);
                    float a = Mathf.Lerp(vignetteCenter, vignetteEdge, Mathf.SmoothStep(0f, 1f, d));
                    px[y * size + x] = new Color(0.008f, 0.010f, 0.014f, a);
                }
            }
            vignette.SetPixels(px);
            vignette.Apply();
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
            if (fade <= 0.001f) return;

            float w = Screen.width;
            float h = Screen.height;
            float s = UIScale;
            float a = Mathf.Clamp01(fade);

            Color prevColor = GUI.color;

            // 1) 可选渐晕：默认关闭，保持展厅与取出展品的正常亮度；仅调试/特殊需要时手动开启
            if (dimBackground)
            {
                EnsureVignette();
                GUI.color = new Color(1f, 1f, 1f, a);
                GUI.DrawTexture(new Rect(0f, 0f, w, h), vignette);
            }

            // 2) 顶部单层标题条（不再与全景 HUD 叠成三层）
            DrawRect(new Rect(0f, 0f, w, 64f * s), new Color(0f, 0f, 0f, 0.40f * a));
            DrawRect(new Rect(0f, 64f * s, w, 1f * s), new Color(1f, 1f, 1f, 0.10f * a));
            DrawRect(new Rect(20f * s, 16f * s, 4f * s, 32f * s), new Color(0.92f, 0.62f, 0.22f, 0.95f * a));
            titleStyle.fontSize = Mathf.RoundToInt(19f * s);
            titleStyle.normal.textColor = new Color(1f, 0.94f, 0.86f, 0.98f * a);
            GUI.Label(new Rect(34f * s, 12f * s, w * 0.52f, 40f * s),
                "放大观察 · " + (currentInfo != null ? currentInfo.displayName : ""), titleStyle);

            // 3) 右上：倍率/角度读数 + 自动旋转 / 复位 / 返回
            float bh = 32f * s;
            float by = 16f * s;
            float bw = 84f * s;
            float gap = 8f * s;
            Rect btnReturn = new Rect(w - 20f * s - bw, by, bw, bh);
            Rect btnReset = new Rect(btnReturn.x - gap - bw, by, bw, bh);
            Rect btnAuto = new Rect(btnReset.x - gap - bw, by, bw, bh);

            readoutStyle.fontSize = Mathf.RoundToInt(13f * s);
            readoutStyle.normal.textColor = new Color(1f, 0.93f, 0.82f, 0.70f * a);
            GUI.Label(new Rect(Mathf.Max(0f, btnAuto.x - 250f * s), by, 240f * s, bh),
                string.Format("{0:0.0}×  ·  左右 {1:0}°  上下 {2:0}°",
                    zoom, Mathf.DeltaAngle(0f, rotateY), rotateX), readoutStyle);

            bool canClick = state == State.Inspecting;
            if (DrawButton(btnAuto, autoRotate ? "自动旋转 · 开" : "自动旋转", a, canClick)) autoRotate = !autoRotate;
            if (DrawButton(btnReset, "复位", a, canClick)) ResetView();
            if (DrawButton(btnReturn, "返回", a, canClick)) End();

            // 4) 右下信息卡（含「推测复原」标注）
            DrawInfoCard(w, h, s, a);

            // 5) 底部一行极简提示
            hintStyle.fontSize = Mathf.RoundToInt(13f * s);
            hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.70f * a);
            GUI.Label(new Rect(0f, h - 58f * s, w, 22f * s),
                "拖动 / A·D 旋转  ·  滚轮 / W·S 缩放  ·  R 自动旋转  ·  Home 复位  ·  Tab 释放鼠标  ·  F1 快捷键  ·  Esc / E 返回", hintStyle);

            // 6) F1 帮助面板
            if (showHelp) DrawHelp(w, h, s, a);

            // 7) 鼠标释放提示
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                hintStyle.fontSize = Mathf.RoundToInt(13f * s);
                hintStyle.normal.textColor = new Color(1f, 0.88f, 0.62f, 0.90f * a);
                GUI.Label(new Rect(0f, h - 84f * s, w, 22f * s), "鼠标已释放 —— 点击画面可继续拖动旋转", hintStyle);
            }

            GUI.color = prevColor;
        }

        bool DrawButton(Rect r, string label, float a, bool clickable)
        {
            bool hover = clickable && r.Contains(Event.current.mousePosition);
            DrawRect(r, new Color(1f, 1f, 1f, (hover ? 0.26f : 0.10f) * a));
            DrawBorder(r, new Color(1f, 0.90f, 0.72f, (hover ? 0.72f : 0.34f) * a), 1f);
            btnStyle.fontSize = Mathf.RoundToInt(13f * UIScale);
            btnStyle.normal.textColor = new Color(1f, 0.95f, 0.86f, 0.96f * a);
            GUI.Label(r, label, btnStyle);
            return clickable && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void DrawInfoCard(float w, float h, float s, float a)
        {
            if (currentInfo == null) return;

            bool ext = currentInfo.isExtended;
            float cardW = Mathf.Min(ext ? 388f * s : 360f * s, w * 0.46f);
            float cardH = (ext ? 184f : 128f) * s;
            Rect card = new Rect(w - 20f * s - cardW, h - 20f * s - 34f * s - cardH, cardW, cardH);
            DrawRect(card, new Color(0.02f, 0.025f, 0.03f, 0.76f * a));
            DrawBorder(card, new Color(1f, 0.90f, 0.72f, 0.22f * a), 1f);
            DrawRect(new Rect(card.x, card.y, 3f * s, card.height), new Color(0.92f, 0.62f, 0.22f, 0.90f * a));

            cardTitleStyle.fontSize = Mathf.RoundToInt(16f * s);
            cardTitleStyle.normal.textColor = new Color(1f, 0.94f, 0.86f, 0.98f * a);
            GUI.Label(new Rect(card.x + 12f * s, card.y + 10f * s, card.width - 24f * s, 24f * s),
                currentInfo.displayName, cardTitleStyle);

            string era = string.IsNullOrEmpty(currentInfo.era) ? "—" : currentInfo.era;
            string cat = string.IsNullOrEmpty(currentInfo.category) ? "—" : currentInfo.category;
            cardBodyStyle.fontSize = Mathf.RoundToInt(12f * s);
            cardBodyStyle.normal.textColor = new Color(1f, 1f, 1f, 0.72f * a);
            GUI.Label(new Rect(card.x + 12f * s, card.y + 38f * s, card.width - 24f * s, 40f * s),
                era + "  ·  " + cat + "\n" + currentInfo.exhibitId, cardBodyStyle);

            if (ext)
            {
                string lic = string.IsNullOrEmpty(currentInfo.license) ? "见信息面板" : currentInfo.license;
                string boundary = string.IsNullOrEmpty(currentInfo.teachingLabel) ? "特别展 · 原样展示" : currentInfo.teachingLabel;
                cardBodyStyle.normal.textColor = new Color(1f, 0.86f, 0.62f, 0.92f * a);
                cardBodyStyle.fontSize = Mathf.RoundToInt(11.5f * s);
                GUI.Label(new Rect(card.x + 12f * s, card.y + 82f * s, card.width - 24f * s, 54f * s),
                    "许可：" + lic + "\n" + boundary, cardBodyStyle);
            }

            bool inferred = !string.IsNullOrEmpty(currentInfo.description) && currentInfo.description.Contains("推测复原");
            Rect br = new Rect(card.x + 12f * s, card.y + card.height - 34f * s, card.width - 24f * s, 22f * s);
            bool highlight = ext || inferred;
            DrawRect(br, highlight ? new Color(0.92f, 0.62f, 0.22f, 0.92f * a) : new Color(1f, 1f, 1f, 0.14f * a));
            badgeStyle.fontSize = Mathf.RoundToInt(12f * s);
            badgeStyle.normal.textColor = highlight ? new Color(0.10f, 0.08f, 0.05f, 1f) : new Color(1f, 1f, 1f, 0.88f * a);
            string badgeText = ext ? "特别展 · 遵守许可与署名"
                : (inferred ? "推测复原 · 非文物实测" : "教学示意 · 非馆藏真品");
            GUI.Label(br, badgeText, badgeStyle);
        }

        void DrawHelp(float w, float h, float s, float a)
        {
            float pw = Mathf.Min(560f * s, w - 80f * s);
            float ph = 238f * s;
            Rect r = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);
            DrawRect(r, new Color(0.02f, 0.025f, 0.03f, 0.92f * a));
            DrawBorder(r, new Color(1f, 0.90f, 0.72f, 0.30f * a), 1f);

            cardTitleStyle.fontSize = Mathf.RoundToInt(16f * s);
            cardTitleStyle.normal.textColor = new Color(1f, 0.94f, 0.86f, 0.98f * a);
            GUI.Label(new Rect(r.x + 16f * s, r.y + 12f * s, r.width - 32f * s, 24f * s), "放大观察 · 快捷键", cardTitleStyle);

            cardBodyStyle.fontSize = Mathf.RoundToInt(13f * s);
            cardBodyStyle.normal.textColor = new Color(1f, 1f, 1f, 0.84f * a);
            string body =
                "鼠标左键拖动 / A·D      左右旋转\n" +
                "鼠标上下拖动 / ↑·↓      上下旋转\n" +
                "滚轮 / W·S               缩放\n" +
                "R                         自动旋转开关\n" +
                "Home                      复位角度与缩放\n" +
                "Tab                       释放鼠标（点右上按钮）\n" +
                "F1                        显示 / 隐藏本说明\n" +
                "Esc / E / B               退出观察";
            GUI.Label(new Rect(r.x + 16f * s, r.y + 44f * s, r.width - 32f * s, r.height - 58f * s), body, cardBodyStyle);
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