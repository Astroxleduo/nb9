using UnityEngine;

namespace Museum.Preview
{
    /// <summary>
    /// 预览用轻量 HUD：准星、交互提示、操作说明、鼠标释放提示。
    /// 用 OnGUI + 系统字体绘制，中文不依赖任何字体资源，
    /// 也不会把临时字体对象写进场景。
    /// </summary>
    public class PreviewHUD : MonoBehaviour
    {
        /// <summary>放大观察等沉浸态由外部置 true，隐藏准星与操作提示（不影响其它漫游逻辑）。</summary>
        public static bool CrosshairSuppressed { get; set; }

        public DoorInteractor interactor;

        [Tooltip("操作说明显示多少秒后淡出（0 = 一直显示）")]
        public float hintDuration = 9f;

        Font font;
        GUIStyle promptStyle;
        GUIStyle hintStyle;
        GUIStyle centerStyle;
        Texture2D white;
        float elapsed;

        void Awake()
        {
            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 20);
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
            white.hideFlags = HideFlags.HideAndDontSave;

            promptStyle = new GUIStyle { font = font, fontSize = 20, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 1f, 1f, 0.95f) } };
            hintStyle = new GUIStyle { font = font, fontSize = 15, alignment = TextAnchor.UpperLeft, normal = { textColor = new Color(1f, 1f, 1f, 0.85f) } };
            centerStyle = new GUIStyle { font = font, fontSize = 18, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 0.85f, 0.4f, 0.95f) } };
            elapsed = 0f;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            elapsed += Time.deltaTime;
            if (interactor == null) interactor = GetComponentInChildren<DoorInteractor>();
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;

            float w = Screen.width;
            float h = Screen.height;

            if (CrosshairSuppressed) return;

            // 准星
            float size = 6f;
            GUI.color = new Color(1f, 1f, 1f, 0.75f);
            GUI.DrawTexture(new Rect((w - size) * 0.5f, (h - size) * 0.5f, size, size), white);
            GUI.color = Color.white;

            // 交互提示（先垫一块半透明底，亮墙前也看得清）
            string prompt = interactor != null ? interactor.Prompt : string.Empty;
            if (!string.IsNullOrEmpty(prompt))
            {
                var pr = new Rect(0f, h * 0.5f + 36f, w, 44f);
                DrawBox(new Rect((w - 460f) * 0.5f, pr.y + 4f, 460f, 36f), new Color(0f, 0f, 0f, 0.45f));
                GUI.Label(new Rect(0f, h * 0.5f + 42f, w, 34f), prompt, promptStyle);
            }

            // 操作说明
            float alpha = 1f;
            if (hintDuration > 0f)
                alpha = Mathf.Clamp01(1f - (elapsed - hintDuration) / 1.5f);
            if (alpha > 0.01f)
            {
                var prev = GUI.color;
                var hintRect = new Rect(24f, 20f, Mathf.Min(720f, w - 48f), 100f);
                DrawBox(new Rect(hintRect.x - 8f, hintRect.y - 6f, hintRect.width * 0.72f, 86f),
                    new Color(0f, 0f, 0f, 0.42f * alpha));
                GUI.color = new Color(1f, 1f, 1f, alpha);
                string hint =
                    "WASD 移动    Shift 加速    空格 跳跃\n" +
                    "鼠标 转视角    E / F 开关门（靠近并看向门）\n" +
                    "Esc 释放鼠标（再点击画面重新锁定）";
                GUI.Label(hintRect, hint, hintStyle);
                GUI.color = prev;
            }

            // 鼠标释放提示
            if (Cursor.lockState != CursorLockMode.Locked)
                GUI.Label(new Rect(0f, h - 56f, w, 30f), "鼠标已释放 —— 点击画面继续", centerStyle);
        }

        void DrawBox(Rect rect, Color color)
        {
            var prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, white);
            GUI.color = prev;
        }

        void OnDestroy()
        {
            if (white != null) Destroy(white);
        }
    }
}
