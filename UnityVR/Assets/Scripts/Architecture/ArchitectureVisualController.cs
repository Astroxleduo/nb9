using System.Collections;
using System.Collections.Generic;
using Museum.Preview;
using NB9.Settings;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NB9.Architecture
{
    /// <summary>
    /// 建筑特色可视化拆解运行时组件（全内存/无外部模型/无场景 YAML 依赖）：
    /// - 用 Unity 基础 Cube 在运行时生成 4 个主题的轻量示意模型（示意，非馆方测绘数据）；
    /// - 支持 Open/Close/Toggle/NextLayer/PrevLayer/SelectLayer/SetExploded/Reset 与平滑展开/半透明高亮；
    /// - 临时对象与材质在 Close/OnDestroy 全部清理，不修改场景原有对象与灯光基线；
    /// - 桌面 OnGUI 由 ArchitecturePanel 提供，XR 端可直接调用本组件公开 API。
    /// </summary>
    [DefaultExecutionOrder(40)]
    public class ArchitectureVisualController : MonoBehaviour
    {
        public const string ObjectName = "_ArchitectureVisual";
        public const string RootName = "_ArchitectureVisualRoot";

        public static ArchitectureVisualController Instance { get; private set; }

        [Header("可选锚点覆盖（为空则按热点/安全默认值解析）")]
        public bool useAnchorOverride;
        public Vector3 anchorOverride;

        public bool IsOpen { get; private set; }
        public string CurrentFeatureId { get; private set; } = string.Empty;
        public ArchitectureProfile CurrentProfile { get; private set; }
        public bool Exploded { get; private set; }
        public int CurrentLayerIndex { get; private set; } = -1;
        public int LayerCount { get { return runtimeLayers.Count; } }
        public int GeneratedObjectCount { get { return runtimeLayers.Count; } }
        public Vector3 Anchor { get; private set; }
        public string AnchorSource { get; private set; } = string.Empty;
        public float ExplodeProgress { get { return explodeT; } }
        public Transform Root { get { return root; } }
        public float explodeSeconds = 0.45f;

        class RuntimeLayer
        {
            public ArchitectureLayer config;
            public Transform transform;
            public Renderer renderer;
            public Material material;
            public Vector3 basePos;
            public Vector3 baseScale;
            public Vector3 explodeOffset;
        }

        readonly List<RuntimeLayer> runtimeLayers = new List<RuntimeLayer>();
        readonly List<Material> runtimeMaterials = new List<Material>();
        Transform root;
        float explodeT;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (SceneManager.GetActiveScene().name != "SampleScene") return;
            if (FindObjectOfType<ArchitectureVisualController>() != null) return;
            GameObject go = new GameObject(ObjectName);
            go.AddComponent<ArchitectureVisualController>();
        }

        public static ArchitectureVisualController EnsureExists()
        {
            if (Instance != null) return Instance;
            ArchitectureVisualController existing = FindObjectOfType<ArchitectureVisualController>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            GameObject go = new GameObject(ObjectName);
            ArchitectureVisualController created = go.AddComponent<ArchitectureVisualController>();
            Instance = created;
            return created;
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            CloseInternal();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!Application.isPlaying || !IsOpen) return;
            float target = Exploded ? 1f : 0f;
            if (Mathf.Abs(explodeT - target) < 0.0005f)
            {
                if (explodeT != target)
                {
                    explodeT = target;
                    ApplyVisualState();
                }
                return;
            }
            float step = Time.unscaledDeltaTime / Mathf.Max(0.08f, explodeSeconds);
            explodeT = Mathf.MoveTowards(explodeT, target, step);
            ApplyVisualState();
        }

        public bool Open(string featureIdOrAlias)
        {
            if (!GameSettingsController.IsFeatureEnabled("architecture")) return false;
            ArchitectureProfile profile;
            if (!ArchitectureCatalog.TryParse(featureIdOrAlias, out profile)) return false;
            CloseInternal();
            CurrentProfile = profile;
            CurrentFeatureId = profile.id;
            IsOpen = true;
            Exploded = false;
            CurrentLayerIndex = 0;
            explodeT = 0f;
            Anchor = ResolveAnchor(profile.id, out string source);
            AnchorSource = source;
            BuildRoot(profile);
            ApplyVisualState();
            return true;
        }

        public void Close()
        {
            CloseInternal();
        }

        /// <summary>切换同一主题则关闭；不同主题则切换打开；返回切换后是否处于打开状态。</summary>
        public bool Toggle(string featureIdOrAlias)
        {
            ArchitectureProfile profile;
            if (!ArchitectureCatalog.TryParse(featureIdOrAlias, out profile)) return IsOpen;
            if (IsOpen && CurrentFeatureId == profile.id)
            {
                CloseInternal();
                return false;
            }
            return Open(profile.id);
        }

        public bool NextLayer()
        {
            if (!IsOpen || runtimeLayers.Count == 0) return false;
            CurrentLayerIndex = (CurrentLayerIndex + 1 + runtimeLayers.Count) % runtimeLayers.Count;
            ApplyVisualState();
            return true;
        }

        public bool PrevLayer()
        {
            if (!IsOpen || runtimeLayers.Count == 0) return false;
            CurrentLayerIndex = (CurrentLayerIndex - 1 + runtimeLayers.Count) % runtimeLayers.Count;
            ApplyVisualState();
            return true;
        }

        public bool SelectLayer(int index)
        {
            if (!IsOpen || index < 0 || index >= runtimeLayers.Count) return false;
            CurrentLayerIndex = index;
            ApplyVisualState();
            return true;
        }

        public bool SetExploded(bool value)
        {
            if (!IsOpen) return false;
            Exploded = value;
            if (!Application.isPlaying)
            {
                explodeT = value ? 1f : 0f;
                ApplyVisualState();
            }
            return true;
        }

        public bool Reset()
        {
            if (!IsOpen) return false;
            Exploded = false;
            CurrentLayerIndex = 0;
            explodeT = 0f;
            ApplyVisualState();
            return true;
        }

        public string DescribeCurrent()
        {
            if (!IsOpen || CurrentProfile == null) return "当前没有打开建筑拆解。";
            string layerName = "未选择";
            if (CurrentLayerIndex >= 0 && CurrentLayerIndex < runtimeLayers.Count)
                layerName = runtimeLayers[CurrentLayerIndex].config.displayName;
            return CurrentProfile.displayName + "（示意）：共 " + runtimeLayers.Count + " 层 · " +
                   (Exploded ? "已展开" : "未展开") + " · 当前层：" + layerName;
        }

        public ArchitectureLayer GetCurrentLayer()
        {
            if (CurrentLayerIndex < 0 || CurrentLayerIndex >= runtimeLayers.Count) return null;
            return runtimeLayers[CurrentLayerIndex].config;
        }

        public static bool IsInsideSafeAnchor(Vector3 p)
        {
            return p.x >= -55f && p.x <= 55f && p.z >= -95f && p.z <= 95f && p.y >= 0.2f && p.y <= 24f;
        }

        Vector3 ResolveAnchor(string featureId, out string source)
        {
            if (useAnchorOverride && IsInsideSafeAnchor(anchorOverride))
            {
                source = "override";
                return anchorOverride;
            }
            PanoramaHUD hud = FindObjectOfType<PanoramaHUD>();
            if (hud != null && hud.hotspots != null && hud.hotspots.Length > 0)
            {
                string title;
                Vector3 offset;
                switch (featureId)
                {
                    case "wapan_wall": title = "入口广场"; offset = new Vector3(5.5f, 1.5f, 4f); break;
                    case "shadow_light": title = "中庭连廊"; offset = new Vector3(3.8f, 1.5f, 1.5f); break;
                    case "roof_garden": title = "北观景台"; offset = new Vector3(0f, 1.5f, 0f); break;
                    default: title = "入口广场"; offset = new Vector3(0f, 2.2f, 9f); break;
                }
                for (int i = 0; i < hud.hotspots.Length; i++)
                {
                    PanoramaHUD.Hotspot hs = hud.hotspots[i];
                    if (hs == null || hs.title != title) continue;
                    Vector3 p = ClampSafe(hs.position + offset);
                    source = "hotspot:" + title;
                    return p;
                }
            }
            source = "default";
            switch (featureId)
            {
                case "wapan_wall": return new Vector3(8f, 2f, -68f);
                case "shadow_light": return new Vector3(5f, 2f, 12f);
                case "roof_garden": return new Vector3(-20f, 2f, 84f);
                default: return new Vector3(-1f, 3f, -62f);
            }
        }

        static Vector3 ClampSafe(Vector3 p)
        {
            return new Vector3(Mathf.Clamp(p.x, -55f, 55f), Mathf.Clamp(p.y, 0.5f, 24f), Mathf.Clamp(p.z, -95f, 95f));
        }

        void BuildRoot(ArchitectureProfile profile)
        {
            if (profile == null || profile.layers == null) return;
            GameObject rootGo = new GameObject(RootName);
            root = rootGo.transform;
            root.position = Anchor;
            FirstPersonController player = FindObjectOfType<FirstPersonController>();
            if (player != null)
            {
                Vector3 toPlayer = player.transform.position - Anchor;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f) root.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            }
            for (int i = 0; i < profile.layers.Length; i++)
            {
                ArchitectureLayer layer = profile.layers[i];
                if (layer == null) continue;
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Layer_" + layer.id;
                go.transform.SetParent(root, false);
                go.transform.localPosition = layer.baseOffset;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = layer.size;
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    col.enabled = false;
                    DestroySafe(col);
                }
                Renderer rend = go.GetComponent<Renderer>();
                Material mat = CreateMaterial(layer.color, layer.alpha);
                if (rend != null && mat != null) rend.sharedMaterial = mat;
                runtimeLayers.Add(new RuntimeLayer
                {
                    config = layer,
                    transform = go.transform,
                    renderer = rend,
                    material = mat,
                    basePos = layer.baseOffset,
                    baseScale = layer.size,
                    explodeOffset = layer.explodeOffset
                });
            }
        }

        Material CreateMaterial(Color color, float alpha)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Legacy Shaders/Diffuse");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            Material mat = shader != null ? new Material(shader) : null;
            if (mat != null)
            {
                mat.name = "ArchLayerMat";
                SetMaterialColor(mat, color, alpha);
                runtimeMaterials.Add(mat);
            }
            return mat;
        }

        static void SetMaterialColor(Material mat, Color color, float alpha)
        {
            if (mat == null) return;
            Color c = color;
            c.a = Mathf.Clamp01(alpha);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            bool transparent = c.a < 0.985f;
            if (mat.HasProperty("_Mode"))
            {
                if (transparent)
                {
                    mat.SetFloat("_Mode", 3f);
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.EnableKeyword("_ALPHABLEND_ON");
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = 3000;
                }
                else
                {
                    mat.SetFloat("_Mode", 0f);
                    mat.SetOverrideTag("RenderType", "Opaque");
                    mat.SetInt("_SrcBlend", (int)BlendMode.One);
                    mat.SetInt("_DstBlend", (int)BlendMode.Zero);
                    mat.SetInt("_ZWrite", 1);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.DisableKeyword("_ALPHABLEND_ON");
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = -1;
                }
            }
        }

        void ApplyVisualState()
        {
            for (int i = 0; i < runtimeLayers.Count; i++)
            {
                RuntimeLayer l = runtimeLayers[i];
                if (l == null || l.transform == null) continue;
                bool selected = i == CurrentLayerIndex;
                l.transform.localPosition = l.basePos + l.explodeOffset * explodeT;
                l.transform.localScale = l.baseScale * (selected ? 1.04f : 1f);
                Color c = selected ? Color.Lerp(l.config.color, Color.white, 0.34f) : l.config.color;
                float alpha = selected ? 0.95f : Mathf.Clamp(l.config.alpha - 0.16f, 0.35f, 0.9f);
                SetMaterialColor(l.material, c, alpha);
            }
        }

        void CloseInternal()
        {
            if (root != null)
            {
                DestroySafe(root.gameObject);
                root = null;
            }
            for (int i = 0; i < runtimeMaterials.Count; i++)
            {
                if (runtimeMaterials[i] != null) DestroySafe(runtimeMaterials[i]);
            }
            runtimeMaterials.Clear();
            runtimeLayers.Clear();
            IsOpen = false;
            CurrentFeatureId = string.Empty;
            CurrentProfile = null;
            Exploded = false;
            CurrentLayerIndex = -1;
            explodeT = 0f;
            Anchor = Vector3.zero;
            AnchorSource = string.Empty;
        }

        static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}