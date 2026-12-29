using UnityEngine;
using UnityEngine.XR;

namespace Museum.Preview
{
    /// <summary>
    /// 头显运行性能配置（仅在进入 XR 模式时自动挂载，桌面编辑器保持原画质不变）。
    ///
    /// 思路：不牺牲展品主光与文字清晰度，只削减头显上代价高、收益低的项目：
    /// 1) 阴影视距 150 m → 14 m、级联 4 → 1、分辨率 High → Medium（场景唯一投影灯是最近展品聚光，
    ///    射程 9 m；方向光只保留近处 14 m 的柔和接触阴影，避免 4 级联全馆阴影图）；
    /// 2) 关闭实时反射探针、软粒子、公告板朝向相机等 Ultra 档才开的额外特性；保持 4 盏像素光（3 聚光 + 1 补光）与 2× MSAA；
    /// 3) 主相机关闭 HDR（Built-in 下省一半以上颜色缓冲带宽，Gamma 空间画面差异很小）；
    /// 4) XR 遮挡网格开启；Android 真机上调用 PICO 固定注视点渲染（FFR，默认 Low，可按需调高）；
    /// 5) 立体渲染改为 Single Pass Instanced（Multiview，见 Assets/XR/Settings/PXR Settings.asset 与自定义着色器），
    ///    相比 MultiPass 每帧少一半绘制提交，是 Neo3 上最直接的 CPU/GPU 收益。
    ///
    /// 与输入相关的运行时优化见 XrInputProvider / DoorInteractor / ExhibitInteractor / PanoramaHUD / ExhibitWorldUI。
    /// </summary>
    public class VrPerformance : MonoBehaviour
    {
        public static VrPerformance Instance { get; private set; }
        public static bool Applied { get; private set; }

        [Header("阴影预算（头显端）")]
        public float shadowDistance = 14f;
        public ShadowResolution shadowResolution = ShadowResolution.Medium;
        public int shadowCascades = 1;

        [Header("渲染预算（头显端）")]
        public int pixelLightCount = 4;
        public int antiAliasing = 2;
        public bool disableHdr = true;

        [Header("PICO 固定注视点渲染")]
        [Tooltip("0=Low 1=Med 2=High 3=TopHigh（仅 Android 真机生效；数值越高外围分辨率越低、越省性能）")]
        [Range(0, 3)] public int foveationLevel = 0;

        public string AppliedSummary { get; private set; } = string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Applied = false;
            qualityBudgetApplied = false;
        }

        static bool qualityBudgetApplied;

        /// <summary>Android 启动最早时机（XR 设备尚未激活前）先套用画质预算，避免开场几帧仍跑在 Ultra 档。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyEarlyBudgetOnAndroid()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            ApplyQualityBudget(14f, ShadowResolution.Medium, 1, 4, 2);
#endif
        }

        static void ApplyQualityBudget(float shadowDist, ShadowResolution shadowRes, int cascades, int lights, int msaa)
        {
            if (qualityBudgetApplied) return;
            qualityBudgetApplied = true;
            QualitySettings.shadows = ShadowQuality.HardOnly;
            QualitySettings.shadowDistance = shadowDist;
            QualitySettings.shadowResolution = shadowRes;
            QualitySettings.shadowCascades = cascades;
            QualitySettings.pixelLightCount = lights;
            QualitySettings.antiAliasing = msaa;
            QualitySettings.realtimeReflectionProbes = false;
            QualitySettings.softParticles = false;
            QualitySettings.billboardsFaceCameraPosition = false;
        }

        public static VrPerformance Ensure()
        {
            if (Instance != null) return Instance;
            GameObject go = GameObject.Find("_VR_Performance");
            if (go == null) go = new GameObject("_VR_Performance");
            VrPerformance vp = go.GetComponent<VrPerformance>();
            if (vp == null) vp = go.AddComponent<VrPerformance>();
            return vp;
        }

        void Awake()
        {
            Instance = this;
            Apply();
        }

        public void Apply()
        {
            if (Applied) return;
            Applied = true;

            // 1) 阴影视距 / 分辨率 / 级联、像素光与 MSAA、Ultra 档额外开销（见 ApplyQualityBudget）
            ApplyQualityBudget(shadowDistance, shadowResolution, shadowCascades, pixelLightCount, antiAliasing);

            // 4) 主相机：关闭 HDR，减少移动端颜色缓冲带宽
            Camera cam = Camera.main;
            if (cam != null && disableHdr) cam.allowHDR = false;

            // 5) XR 运行时：遮挡网格（不绘制被遮挡区域）保持开启
            XRSettings.useOcclusionMesh = true;

            // 6) PICO 固定注视点渲染（仅 Android 真机；编辑器内跳过，避免调用原生插件）
            string ffr = "编辑器/桌面跳过";
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                Unity.XR.PXR.FoveationLevel level = (Unity.XR.PXR.FoveationLevel)Mathf.Clamp(foveationLevel, 0, 3);
                bool ok = Unity.XR.PXR.PXR_FoveationRendering.SetFoveationLevel(level, false);
                ffr = ok ? level.ToString() : "设置失败";
            }
            catch (System.Exception e)
            {
                ffr = "异常: " + e.Message;
            }
#endif

            AppliedSummary = "shadowDistance=" + QualitySettings.shadowDistance +
                             " cascades=" + QualitySettings.shadowCascades +
                             " shadowRes=" + QualitySettings.shadowResolution +
                             " pixelLights=" + QualitySettings.pixelLightCount +
                             " msaa=" + QualitySettings.antiAliasing +
                             " hdr=" + (cam != null && cam.allowHDR) +
                             " occlusionMesh=" + XRSettings.useOcclusionMesh +
                             " FFR=" + ffr;
            Nb9Log.V("[XR] 性能配置已应用：" + AppliedSummary +
                      " | device=" + SystemInfo.deviceModel +
                      " gpu=" + SystemInfo.graphicsDeviceName +
                      " eyeTex=" + XRSettings.eyeTextureWidth + "x" + XRSettings.eyeTextureHeight);
        }
    }
}
