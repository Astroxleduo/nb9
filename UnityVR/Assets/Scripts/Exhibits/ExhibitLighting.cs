using System.Collections.Generic;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展览灯光氛围（运行时自动挂载，不改场景文件）。
    ///
    /// 目标：让展品在较暗的展厅背景里「亮出来」，同时保证 Neo3 的实时光源数量不增加：
    /// 1) 压低环境光与一层大厅泛光（InteriorLights 按比例调暗），提高展品与背景的明暗对比；
    /// 2) 保留每件展品一盏暖白聚光灯（ExhibitManager 按最近 3 盏点亮）；
    /// 3) 在相机上挂一盏很弱的随动补光聚光（第 4 盏像素光），观众注视哪件展品，哪件就有基础照度，
    ///    远处未轮到聚光灯的展品也不会黑成剪影；放大观察时自动减弱，避免贴脸过曝。
    /// 像素光总数仍为 4（3 聚光 + 1 补光），与之前 4 盏展品聚光持平。
    /// </summary>
    public class ExhibitLighting : MonoBehaviour
    {
        public static ExhibitLighting Instance { get; private set; }
        public const string ObjectName = "_ExhibitLighting";
        public const string ViewerFillName = "_ViewerFill";

        [Header("展厅氛围")]
        public bool tuneAtmosphere = true;
        public Color ambientColor = new Color(0.28f, 0.27f, 0.25f, 1f);
        public float ambientIntensity = 1f;

        [Header("一层大厅灯")]
        [Tooltip("按比例调暗一层 InteriorLights 的泛光，让展品聚光更突出；1 = 不调")]
        [Range(0.2f, 1.5f)] public float interiorLightScale = 0.64f;

        [Header("观众随动补光")]
        public bool viewerFill = true;
        public float fillIntensity = 0.5f;
        public float fillRange = 10f;
        [Range(20f, 90f)] public float fillAngle = 64f;
        public Color fillColor = new Color(1f, 0.96f, 0.90f, 1f);
        [Tooltip("放大观察时补光强度倍率：展品贴近眼前时降低，避免过曝")]
        [Range(0f, 1f)] public float inspectFillScale = 0.45f;

        readonly List<Light> dimmedLights = new List<Light>();
        readonly List<float> originalIntensities = new List<float>();
        Light fillLight;
        Color savedAmbient;
        float savedAmbientIntensity;
        bool applied;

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
            if (Mathf.Abs(interiorLightScale - 1f) > 0.001f)
            {
                foreach (Light l in FindObjectsOfType<Light>())
                {
                    if (l == null || l.type != LightType.Point) continue;
                    if (l.transform.parent == null || l.transform.parent.name != "InteriorLights") continue;
                    dimmedLights.Add(l);
                    originalIntensities.Add(l.intensity);
                    l.intensity *= interiorLightScale;
                }
            }

            if (viewerFill) CreateViewerFill();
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
                go.transform.localPosition = new Vector3(0.12f, 0.10f, 0.05f);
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
            fillLight.renderMode = LightRenderMode.Auto;
            fillLight.enabled = true;
        }

        /// <summary>放大观察期间减弱/恢复随动补光。</summary>
        public void SetInspecting(bool inspecting)
        {
            if (fillLight == null) return;
            fillLight.intensity = fillIntensity * (inspecting ? inspectFillScale : 1f);
        }

        void Restore()
        {
            if (!applied) return;
            applied = false;
            for (int i = 0; i < dimmedLights.Count; i++)
            {
                if (dimmedLights[i] != null) dimmedLights[i].intensity = originalIntensities[i];
            }
            dimmedLights.Clear();
            originalIntensities.Clear();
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
