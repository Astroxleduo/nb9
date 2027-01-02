using System.Collections.Generic;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展览灯光氛围（运行时自动挂载，不改场景文件）。
    ///
    /// 目标：暖色主光 + 冷灰环境形成色温对比，让展品从较暗的展厅里「亮出来」，
    /// 同时保证 Neo3 的实时光源数量不增加：
    /// 1) 压低环境光并带一点冷调（与暖色聚光形成色温层次），一层大厅泛光按比例调暗并统一暖色温；
    /// 2) 每件展品一盏暖白聚光灯（ExhibitManager 按最近 3 盏点亮，最近一盏投影）；
    /// 3) 在相机左上方挂一盏柔和的冷白随动补光（第 4 盏像素光）：观众注视哪件展品，哪件就有侧面补光，
    ///    远处未轮到聚光灯的展品也不会黑成剪影；放大观察时自动提高强度作为观察主光，避免贴脸发黑。
    /// 像素光总数仍为 4（3 聚光 + 1 补光）。
    /// </summary>
    public class ExhibitLighting : MonoBehaviour
    {
        public static ExhibitLighting Instance { get; private set; }
        public const string ObjectName = "_ExhibitLighting";
        public const string ViewerFillName = "_ViewerFill";

        [Header("展厅氛围")]
        public bool tuneAtmosphere = true;
        [Tooltip("暗部环境光：R100 由偏冷改为中性微暖，避免贴图展品被环境光染成蓝灰")]
        public Color ambientColor = new Color(0.255f, 0.245f, 0.235f, 1f);
        public float ambientIntensity = 1f;

        [Header("一层大厅灯")]
        [Tooltip("按比例调暗一层 InteriorLights 的泛光，让展品聚光更突出；1 = 不调")]
        [Range(0.2f, 1.5f)] public float interiorLightScale = 0.51f;
        [Tooltip("一层大厅灯统一色温（与原色相乘）：略偏暖的室内光")]
        public Color interiorTint = new Color(1f, 0.95f, 0.88f, 1f);

        [Header("观众随动补光")]
        public bool viewerFill = true;
        public float fillIntensity = 0.34f;
        public float fillRange = 12f;
        [Range(20f, 90f)] public float fillAngle = 70f;
        [Tooltip("观察补光：R100 改为中性微暖，与暖色主光一致，不再给展品加蓝灰滤镜")]
        public Color fillColor = new Color(1f, 0.96f, 0.90f, 1f);
        [Tooltip("放大观察时补光强度倍率：展品贴近眼前时提高观察主光，避免取出后变暗")]
        [Range(0.1f, 4f)] public float inspectFillScale = 2.4f;
        [Tooltip("放大观察时补光改为更宽的顶前方柔光角（度），压住屋面高光死白、托起暗部")]
        [Range(30f, 120f)] public float inspectFillAngle = 92f;

        readonly List<Light> dimmedLights = new List<Light>();
        readonly List<float> originalIntensities = new List<float>();
        readonly List<Color> originalColors = new List<Color>();
        Light fillLight;
        Color savedAmbient;
        float savedAmbientIntensity;
        bool applied;
        float aiFillScale = 1f;
        float aiAmbientScale = 1f;
        Color aiTint = Color.white;
        float atmosphereFillScale = 1f;
        float atmosphereAmbientScale = 1f;
        Color atmosphereFillTint = Color.white;
        Color atmosphereAmbientTint = Color.white;
        bool inspectActive;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            Apply();
        }

        void OnDestroy()
        {
            Restore();
            if (Instance == this) Instance = null;
        }

        void Apply()
        {
            if (applied) return;
            applied = true;

            // R100 根因：PICO 画质档位 pixelLightCount 只有 2，场景里又有很多 Auto 点光源/方向光，
            // 展品聚光灯和随动补光经常被 Unity 归为顶点光；Standard/glTF PBR 着色器不支持顶点光，
            // 于是大量带贴图展品只吃到默认天光（蓝色环境），整件呈现均匀蓝灰。
            // 保证至少 4 盏像素光；展品聚光与补光另行设为 ForcePixel。
            if (QualitySettings.pixelLightCount < 4) QualitySettings.pixelLightCount = 4;

            savedAmbient = RenderSettings.ambientLight;
            savedAmbientIntensity = RenderSettings.ambientIntensity;
            if (tuneAtmosphere)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = ambientColor;
                RenderSettings.ambientIntensity = ambientIntensity;
            }

            dimmedLights.Clear();
            originalIntensities.Clear();
            originalColors.Clear();
            bool tintColor = Mathf.Abs(interiorTint.r - 1f) > 0.001f ||
                             Mathf.Abs(interiorTint.g - 1f) > 0.001f ||
                             Mathf.Abs(interiorTint.b - 1f) > 0.001f;
            if (Mathf.Abs(interiorLightScale - 1f) > 0.001f || tintColor)
            {
                foreach (Light l in FindObjectsOfType<Light>())
                {
                    if (l == null || l.type != LightType.Point) continue;
                    if (l.transform.parent == null || l.transform.parent.name != "InteriorLights") continue;
                    dimmedLights.Add(l);
                    originalIntensities.Add(l.intensity);
                    originalColors.Add(l.color);
                    l.intensity *= interiorLightScale;
                    if (tintColor)
                    {
                        Color c = l.color;
                        l.color = new Color(c.r * interiorTint.r, c.g * interiorTint.g, c.b * interiorTint.b, c.a);
                    }
                }
            }

            if (viewerFill) CreateViewerFill();
            ApplyLightingState();
        }

        void CreateViewerFill()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Transform existing = cam.transform.Find(ViewerFillName);
            if (existing != null)
            {
                fillLight = existing.GetComponent<Light>();
            }
            else
            {
                GameObject go = new GameObject(ViewerFillName);
                go.transform.SetParent(cam.transform, false);
                // 相机左上方偏一点：近处观察时形成轻微侧面塑形，平视时是柔和补光
                go.transform.localPosition = new Vector3(-0.14f, 0.11f, 0.02f);
                go.transform.localRotation = Quaternion.identity;
                fillLight = go.AddComponent<Light>();
            }
            if (fillLight == null) return;
            fillLight.type = LightType.Spot;
            fillLight.spotAngle = fillAngle;
            fillLight.range = fillRange;
            fillLight.intensity = fillIntensity;
            fillLight.color = fillColor;
            fillLight.shadows = LightShadows.None;
            fillLight.renderMode = LightRenderMode.ForcePixel;
            fillLight.enabled = true;
        }

        /// <summary>
        /// 放大观察期间提高 / 恢复随动补光，让取出的展品在暗背景里有清楚的主光。
        /// 观察时把补光移到视线前上方并拉宽光锥：形成"展柜灯"式的顶前方柔光，
        /// 避免原来相机左前方小角度聚光把屋面高光打爆、暗部却仍然发黑。
        /// </summary>
        public void SetInspecting(bool inspecting)
        {
            inspectActive = inspecting;
            if (fillLight == null) return;
            fillLight.spotAngle = inspecting ? Mathf.Max(fillAngle, inspectFillAngle) : fillAngle;
            fillLight.transform.localPosition = inspecting ? new Vector3(-0.05f, 0.26f, 0.10f) : new Vector3(-0.14f, 0.11f, 0.02f);
            ApplyLightingState();
        }

        /// <summary>
        /// F-2 运行时 AI 助手灯光预设：只调随动补光与气氛环境光，不修改任何材质/场景资产/4 盏主像素光。
        /// preset: default | bright | dim | warm_inspect；brightness 0.5–1.2。
        /// </summary>
        public void SetAiPreset(string preset, float brightness)
        {
            if (!applied) Apply();
            float b = Mathf.Clamp(brightness, 0.5f, 1.2f);
            float scale = 1f;
            float ambientScale = 1f;
            Color tint = Color.white;
            switch (preset)
            {
                case "bright": scale = 1.25f; ambientScale = 1.15f; tint = new Color(1f, 0.98f, 0.94f, 1f); break;
                case "dim": scale = 0.65f; ambientScale = 0.85f; tint = new Color(0.92f, 0.94f, 1f, 1f); break;
                case "warm_inspect": scale = 1.15f; ambientScale = 1f; tint = new Color(1f, 0.9f, 0.78f, 1f); break;
                default: scale = 1f; ambientScale = 1f; tint = Color.white; break;
            }
            aiFillScale = scale * b;
            aiAmbientScale = ambientScale * b;
            aiTint = tint;
            if (fillLight == null && viewerFill) CreateViewerFill();
            ApplyLightingState();
        }

        /// <summary>多展厅：切换展厅时替换基础环境光颜色/强度（与氛围、AI 灯光叠加层相乘，不改还原基线）。</summary>
        public void SetHallAmbient(Color color, float intensity = 1f)
        {
            if (!applied) Apply();
            ambientColor = color;
            ambientIntensity = Mathf.Clamp(intensity, 0.2f, 2f);
            ApplyLightingState();
        }

        /// <summary>氛围模式叠加层：只调随动补光/环境光的倍率与色调，可逆恢复，不影响 4 盏主像素光。</summary>
        public void SetAtmosphereTint(float ambientScale, Color ambientTint, float fillScale, Color fillTint)
        {
            if (!applied) Apply();
            atmosphereAmbientScale = Mathf.Clamp(ambientScale, 0.4f, 1.3f);
            atmosphereAmbientTint = ambientTint;
            atmosphereFillScale = Mathf.Clamp(fillScale, 0.4f, 1.4f);
            atmosphereFillTint = fillTint;
            if (fillLight == null && viewerFill) CreateViewerFill();
            ApplyLightingState();
        }

        void ApplyLightingState()
        {
            if (!applied) return;
            if (fillLight != null)
            {
                fillLight.intensity = fillIntensity * aiFillScale * atmosphereFillScale * (inspectActive ? inspectFillScale : 1f);
                fillLight.color = Multiply(Multiply(fillColor, aiTint), atmosphereFillTint);
            }
            if (tuneAtmosphere)
            {
                RenderSettings.ambientIntensity = ambientIntensity * aiAmbientScale * atmosphereAmbientScale;
                RenderSettings.ambientLight = Multiply(ambientColor, atmosphereAmbientTint);
            }
        }

        static Color Multiply(Color a, Color b)
        {
            return new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);
        }

        void Restore()
        {
            if (!applied) return;
            applied = false;
            for (int i = 0; i < dimmedLights.Count; i++)
            {
                if (dimmedLights[i] != null)
                {
                    dimmedLights[i].intensity = originalIntensities[i];
                    dimmedLights[i].color = originalColors[i];
                }
            }
            dimmedLights.Clear();
            originalIntensities.Clear();
            originalColors.Clear();
            if (tuneAtmosphere)
            {
                RenderSettings.ambientLight = savedAmbient;
                RenderSettings.ambientIntensity = savedAmbientIntensity;
            }
            if (fillLight != null) Destroy(fillLight.gameObject);
            fillLight = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "SampleScene") return;
            if (FindObjectOfType<ExhibitLighting>() != null) return;
            GameObject go = new GameObject(ObjectName);
            go.AddComponent<ExhibitLighting>();
        }
    }
}
