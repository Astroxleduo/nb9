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
    /// - 观察中：鼠标左键拖动或 A / D（XR 摇杆 X）绕竖直轴旋转，滚轮或 W / S 缩放；
    /// - 返回：E / F / 扳机、B 键（XR 副按键）、Esc 或右上角「返回」按钮 → 约 0.35 s 平滑回到原位姿，
    ///   恢复转台、拾取与第一人称控制（信息面板保持收起，可再次对准查看）。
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
        [Range(0f, 1f)] public float dimAlpha = 0.76f;

        [Header("旋转 / 缩放")]
        public float dragSensitivity = 3.2f;   // 鼠标横向每单位（GetAxis）转多少度
        public float keyRotateSpeed = 110f;    // A/D 或摇杆 X 旋转速度（度/秒）
        public float zoomSpeed = 0.7f;         // W/S 或摇杆 Y 缩放速度
        public float wheelZoomStep = 0.08f;
        public float minZoom = 0.6f;
        public float maxZoom = 1.55f;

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
        float t;
        int beginFrame;

        Vector3 exitStartPos;
        Quaternion exitStartRot;
        Vector3 exitStartScale;

        FirstPersonController firstPerson;
        readonly List<Turntable> pausedTurns = new List<Turntable>();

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

            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "SimSun", "Arial" }, 18);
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

            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                Debug.LogWarning("[Exhibit] " + info.exhibitId + " 没有 Renderer，无法放大观察");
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
            t = 0f;
            state = State.Exiting;
        }

        void FinishExit()
        {
            if (target != null)
            {
                target.position = savedWorldPos;
                target.rotation = savedWorldRot;
                target.localScale = savedLocalScale;
            }
            foreach (Turntable tt in pausedTurns)
            {
                if (tt != null) tt.running = true;
            }
            pausedTurns.Clear();

            if (firstPerson != null) firstPerson.enabled = true;
            if (interactor != null)
            {
                interactor.enabled = true;
                interactor.Scan();
            }
            Debug.Log("[Exhibit] 退出放大观察 " + (currentInfo != null ? currentInfo.exhibitId : "?"));
            currentInfo = null;
            target = null;
            state = State.Idle;
            t = 0f;
        }

        // ------------------------------------------------------------------ 每帧
        void Update()
        {
            if (!Application.isPlaying || state == State.Idle) return;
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

        Vector3 DesiredPos()
        {
            Vector3 focus = view.transform.position + view.transform.forward * (fitDist * zoom);
            Quaternion delta = Quaternion.AngleAxis(rotateY, Vector3.up);
            return focus - delta * centerOffset;
        }

        Quaternion DesiredRot()
        {
            return Quaternion.AngleAxis(rotateY, Vector3.up) * savedWorldRot;
        }

        void ApplyPose()
        {
            target.position = DesiredPos();
            target.rotation = DesiredRot();
            target.localScale = savedLocalScale * fitScale;
        }

        void HandleInput(float dt)
        {
            // 鼠标左键拖动（锁定或解锁视角都可用）
            if (Input.GetMouseButton(0))
            {
                rotateY += Input.GetAxis("Mouse X") * dragSensitivity;
            }
            // A/D（桌面）或摇杆 X（XR）旋转；W/S 或摇杆 Y 缩放
            if (router != null && router.Active != null)
            {
                Vector2 mv = router.Active.Move;
                rotateY += -mv.x * keyRotateSpeed * dt;
                zoom = Mathf.Clamp(zoom - mv.y * zoomSpeed * dt, minZoom, maxZoom);
            }
            // 滚轮缩放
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
                if (router.mode == InputMode.XR && router.Active.JumpDown) return true;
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
            EnsureStyles();

            float fade;
            if (state == State.Entering) fade = Smooth(t);
            else if (state == State.Exiting) fade = 1f - Smooth(t);
            else fade = 1f;

            float w = Screen.width;
            float h = Screen.height;
            float s = Mathf.Clamp(h / 1080f, 0.72f, 1.25f);

            // 背景压暗
            DrawRect(new Rect(0f, 0f, w, h), new Color(0.01f, 0.012f, 0.016f, dimAlpha * Mathf.Clamp01(fade)));

            Color prev = GUI.color;
            float textAlpha = Mathf.Clamp01(fade);

            GUI.color = new Color(1f, 1f, 1f, textAlpha);
            titleStyle.fontSize = Mathf.RoundToInt(21f * s);
            string title = "放大观察 · " + (currentInfo != null ? currentInfo.displayName : "");
            GUI.Label(new Rect(0f, 26f * s, w, 36f * s), title, titleStyle);

            hintStyle.fontSize = Mathf.RoundToInt(14f * s);
            // 放在底部导航条上方，避开顶部 HUD 的两行提示
            GUI.Label(new Rect(0f, h - 150f * s, w, 26f * s),
                "拖动 / A·D 旋转  ·  滚轮 / W·S 缩放  ·  E / 扳机 / Esc 返回", hintStyle);

            // 右上角「返回」按钮（鼠标解锁后可点）
            Rect btn = new Rect(w - 124f * s, 28f * s, 88f * s, 34f * s);
            bool hover = btn.Contains(Event.current.mousePosition);
            DrawRect(btn, new Color(1f, 1f, 1f, (hover ? 0.24f : 0.10f) * textAlpha));
            DrawBorder(btn, new Color(1f, 0.9f, 0.72f, 0.40f * textAlpha), 1f * s);
            btnStyle.fontSize = Mathf.RoundToInt(13f * s);
            GUI.Label(btn, "返回", btnStyle);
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