using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Museum.Preview
{
    /// <summary>
    /// 头显运行性能配置（仅在进入 XR 模式时自动挂载，桌面编辑器保持原画质不变）。
    ///
    /// 思路：不牺牲展品主光与文字清晰度，只削减头显上代价高、收益低的项目：
    /// 1) 阴影视距 150 m → 8 m、级联 4 → 1、分辨率 High → Low（场景唯一投影灯是最近展品聚光，
    ///    射程 9 m；方向光只保留近处 8 m 的接触阴影，避免 4 级联全馆阴影图）；
    /// 2) 关闭实时反射探针、软粒子、公告板朝向相机、各向异性过滤（头显上收益低、带宽高）；
    /// 3) 像素光 4 → 2 盏（其余交给顶点光/环境光），关闭 MSAA（2× → 0，Adreno 650 上最占填充率），
    ///    主相机关闭 HDR、关闭 MSAA；
    /// 4) 把 XR 渲染视口缩放到 renderScale（默认 0.85，画面略软但 GPU 填充率约降 28%），
    ///    Android 真机调用 PICO 固定注视点渲染（FFR，默认 High，边缘分辨率降低、中心保持清晰）；
    ///    XR 遮挡网格开启；并按 QualitySettings.antiAliasing 同步 XR 显示 MSAA 级别
    ///    （避免画质档位/运行时把 MSAA 又打开）；
    /// 5) 立体渲染沿用 Single Pass Instanced（Multiview，见 Assets/XR/Settings/PXR Settings.asset 与自定义着色器）。
    ///
    /// 与输入相关的运行时优化见 XrInputProvider / DoorInteractor / ExhibitInteractor / PanoramaHUD / ExhibitWorldUI。
    /// </summary>
    public class VrPerformance : MonoBehaviour
    {
        public static VrPerformance Instance { get; private set; }
        public static bool Applied { get; private set; }

        // 启动最早的画质预算与实例默认值共用同一组常量，避免 BeforeSceneLoad 与 Awake 两处不一致
        const float DefaultShadowDistance = 8f;
        const int DefaultShadowCascades = 1;
        const int DefaultPixelLightCount = 2;
        const int DefaultAntiAliasing = 0;

        [Header("阴影预算（头显端）")]
        public float shadowDistance = DefaultShadowDistance;
        public ShadowResolution shadowResolution = ShadowResolution.Low;
        public int shadowCascades = DefaultShadowCascades;

        [Header("渲染预算（头显端）")]
        public int pixelLightCount = DefaultPixelLightCount;
        public int antiAliasing = DefaultAntiAliasing;
        public bool disableHdr = true;
        [Tooltip("关闭各向异性过滤（三线性采样已足够，省带宽）")]
        public bool disableAnisotropic = true;

        [Header("分辨率与注视点（头显端）")]
        [Tooltip("XR 渲染视口缩放：1=原生分辨率，0.85 约降 28% 像素；低于 0.7 文字会明显发虚")]
        [Range(0.5f, 1f)] public float renderScale = 0.85f;
        [Tooltip("PICO 固定注视点渲染：0=Low 1=Med 2=High 3=TopHigh（仅 Android 真机生效；数值越高外围分辨率越低、越省性能）")]
        [Range(0, 3)] public int foveationLevel = 2;

        [Header("自适应分辨率（头显端防卡顿）")]
        [Tooltip("打开后每 1.5 秒统计一次平均帧时间：持续慢于 72fps 档位时把视口缩放往 minRenderScale 降，恢复到 >77fps 后再逐步升回 renderScale")]
        public bool adaptiveRenderScale = true;
        [Tooltip("自适应下调的下限（0.70 约等于像素数降到 renderScale 的 68%）")]
        [Range(0.5f, 1f)] public float minRenderScale = 0.70f;
        [Tooltip("平均帧时间超过该值（秒）判定为需要降分辨率：0.0145 ≈ 低于 69 fps 就降一档（PICO 实测 66fps 时才会真正触发回退）")]
        public float slowFrameSeconds = 0.0145f;
        [Tooltip("平均帧时间低于该值（秒）判定为流畅：0.0130 ≈ 高于 77 fps 才尝试升回")]
        public float smoothFrameSeconds = 0.0130f;

        float adaptiveTimer;
        float adaptiveFrameAccum;
        int adaptiveFrames;
        int smoothWindows;
        float startRealtime;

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
            ApplyQualityBudget(DefaultShadowDistance, ShadowResolution.Low, DefaultShadowCascades, DefaultPixelLightCount, DefaultAntiAliasing, true);
#endif
        }

        static void ApplyQualityBudget(float shadowDist, ShadowResolution shadowRes, int cascades, int lights, int msaa, bool disableAniso)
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
            if (disableAniso) QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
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
            startRealtime = Time.realtimeSinceStartup;
            Apply();
        }

        /// <summary>
        /// 头显端自适应分辨率：只做小步长（0.05）调整，并带滞回与冷却，避免分辨率来回抖动。
        /// 首次启动后 4 秒内（模型首载 / 着色器编译）不参与统计；只在 XR 设备激活时生效，桌面/编辑器完全不走这里。
        /// </summary>
        void Update()
        {
            if (!adaptiveRenderScale || !XRSettings.isDeviceActive) return;
            if (Time.realtimeSinceStartup - startRealtime < 4f) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.25f) return; // 切后台 / 单帧卡死不计入平均
            adaptiveTimer += dt;
            adaptiveFrameAccum += dt;
            adaptiveFrames++;
            if (adaptiveTimer < 1.5f) return;

            float avg = adaptiveFrameAccum / Mathf.Max(1, adaptiveFrames);
            adaptiveTimer = 0f;
            adaptiveFrameAccum = 0f;
            adaptiveFrames = 0;

            float current;
            try { current = XRSettings.renderViewportScale; } catch (Exception) { return; }
            float next = current;
            if (avg > slowFrameSeconds && current > minRenderScale + 0.001f)
            {
                next = Mathf.Max(minRenderScale, current - 0.05f);
                smoothWindows = 0;
            }
            else if (avg < smoothFrameSeconds && current < renderScale - 0.001f)
            {
                smoothWindows++;
                if (smoothWindows >= 2) // 连续两个窗口都流畅才升，防止刚升又掉
                {
                    next = Mathf.Min(renderScale, current + 0.05f);
                    smoothWindows = 0;
                }
            }
            else
            {
                smoothWindows = 0;
            }
            if (Mathf.Abs(next - current) >= 0.001f)
            {
                try
                {
                    XRSettings.renderViewportScale = next;
                    Nb9Log.V("[XR] 自适应分辨率 " + current.ToString("F2") + " → " + next.ToString("F2") +
                             "（平均帧时间 " + (avg * 1000f).ToString("F1") + " ms）");
                }
                catch (Exception) { }
            }
        }

        public void Apply()
        {
            if (Applied) return;
            Applied = true;

            // 1)~2) 阴影视距 / 分辨率 / 级联、像素光与 MSAA、各向异性等额外开销（见 ApplyQualityBudget）
            ApplyQualityBudget(shadowDistance, shadowResolution, shadowCascades, pixelLightCount, antiAliasing, disableAnisotropic);

            // 3) 主相机：关闭 HDR 与 MSAA，减少移动端颜色缓冲带宽
            Camera cam = Camera.main;
            if (cam != null)
            {
                if (disableHdr) cam.allowHDR = false;
                cam.allowMSAA = antiAliasing > 1;
            }

            // 4) XR 运行时：遮挡网格（不绘制被遮挡区域）保持开启
            XRSettings.useOcclusionMesh = true;

            string scale = "未启用";
            string msaa = "未启用";
            if (XRSettings.isDeviceActive)
            {
                // 4a) 渲染视口缩放到 renderScale（不需要重建眼缓冲，切分辨率比改 eyeTextureResolutionScale 更平滑）
                try
                {
                    float s = Mathf.Clamp(renderScale, 0.5f, 1f);
                    XRSettings.renderViewportScale = s;
                    scale = s.ToString("F2");
                }
                catch (Exception e)
                {
                    scale = "异常: " + e.Message;
                }

                // 4b) 把实际 MSAA 级别同步给 XR 显示子系统（QualitySettings 只影响运行时画质档，不一定改到已创建的眼缓冲）
                try
                {
                    var displays = new List<XRDisplaySubsystem>();
                    SubsystemManager.GetInstances(displays);
                    for (int i = 0; i < displays.Count; i++)
                    {
                        if (displays[i] != null && displays[i].running)
                        {
                            displays[i].SetMSAALevel(Mathf.Max(0, antiAliasing));
                            msaa = Mathf.Max(0, antiAliasing).ToString();
                            break;
                        }
                    }
                }
                catch (Exception e)
                {
                    msaa = "异常: " + e.Message;
                }
            }

            // 5) PICO 固定注视点渲染（仅 Android 真机；编辑器内跳过，避免调用原生插件）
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
                             " renderViewportScale=" + scale +
                             " xrMsaa=" + msaa +
                             " FFR=" + ffr;
            Nb9Log.V("[XR] 性能配置已应用：" + AppliedSummary +
                      " | device=" + SystemInfo.deviceModel +
                      " gpu=" + SystemInfo.graphicsDeviceName +
                      " eyeTex=" + XRSettings.eyeTextureWidth + "x" + XRSettings.eyeTextureHeight);
        }
    }
}
