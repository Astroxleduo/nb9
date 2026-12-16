using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展品管理器（T6）：清单驱动地生成展厅里的展品。
    ///
    /// 流程：
    ///   1) GET {baseUrl}/exhibits 拉清单，对比本地缓存 version；网络失败则退回最近一次本地缓存清单；
    ///   2) 逐件确保 /assets/&lt;glb&gt; 已下载到 persistentDataPath/cache/exhibits/v&lt;version&gt;/models/ ，
    ///      已缓存不重复下载；
    ///   3) 用 glTFast 加载并实例化到清单给的 position / rotation / scale，套展台 + 铭牌 + 转台，加 MeshCollider 供 T7 拾取；
    ///   4) 都失败（无网、无缓存、无兜底文件）时输出告警并保持空展厅，不影响漫游。
    ///
    /// 缓存目录与回退策略详见 ExhibitCache.cs 与 docs/exhibit-manager.md。
    /// </summary>
    public class ExhibitManager : MonoBehaviour
    {
        [Header("后端接口")]
        [Tooltip("后端地址。本机调试用 127.0.0.1；PICO 真机联调改成电脑局域网 IP")]
        public string baseUrl = "http://127.0.0.1:8000";
        public string exhibitsPath = "/exhibits";
        [Tooltip("拉取清单与下载单个 glb 的超时时间（秒）")]
        public float requestTimeoutSeconds = 30f;

        [Header("加载")]
        public bool loadOnStart = true;
        [Tooltip("同一时刻最多并行加载的展品数（下载 + 实例化）")]
        [Range(1, 6)]
        public int maxConcurrentLoads = 2;

        [Header("展陈")]
        public bool createPedestals = true;
        [Tooltip("展台高度（米）；清单里的 position 视为展台底面中心的落地坐标")]
        public float pedestalHeight = 0.85f;
        [Tooltip("转台默认转速（rpm，每分钟转数；1 rpm ≈ 6°/s）")]
        public float turntableRpm = 1f;
        public bool addColliders = true;

        [Header("内置兜底（后端与缓存都不可用时）")]
        [Tooltip("兜底展品放在哪里；默认放在入口外广场")]
        public Vector3 fallbackPosition = new Vector3(-0.65f, 0.20f, -68.0f);
        public float fallbackScale = 1f;

        public const string ExhibitRootName = "_Exhibits";

        /// <summary>当前状态（中文短句），方便调试与后续 UI 显示。</summary>
        public string Status { get; private set; }
        public int CurrentVersion { get; private set; }
        public int TotalCount { get; private set; }
        public int LoadedCount { get; private set; }
        public int FailedCount { get; private set; }
        public bool IsRunning { get; private set; }

        Transform _root;
        readonly List<Material> _ownedMaterials = new List<Material>();
        static Font _font;

        void Start()
        {
            if (loadOnStart)
            {
                StartLoad();
            }
        }

        /// <summary>
        /// 场景加载后自动创建 _ExhibitManager（不改场景文件，LoginScene 不创建）。
        /// 进 SampleScene 的方式无论是编辑器直接 Play 还是从 LoginScene 登录后跳转都会触发。
        /// 若场景里已经手工放了 ExhibitManager，则不会重复创建。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "SampleScene") return;
            if (FindObjectOfType<ExhibitManager>() != null) return;
            GameObject go = new GameObject(ExhibitManagerObjectName);
            ExhibitManager manager = go.AddComponent<ExhibitManager>();
            manager.baseUrl = "http://127.0.0.1:8000";
            manager.loadOnStart = true;
            Debug.Log("[Exhibit] 自动创建 " + ExhibitManagerObjectName + "（场景 " + scene.name + "）");
        }

        public const string ExhibitManagerObjectName = "_ExhibitManager";

        /// <summary>开始（或重新开始）一轮加载；正在跑时忽略。</summary>
        public void StartLoad()
        {
            if (IsRunning) return;
            StartCoroutine(LoadRoutine());
        }

        /// <summary>清掉已生成的展品与本地对象。</summary>
        public void ClearExhibits()
        {
            if (_root != null)
            {
                Destroy(_root.gameObject);
                _root = null;
            }
            foreach (Material m in _ownedMaterials)
            {
                if (m != null) Destroy(m);
            }
            _ownedMaterials.Clear();
        }

        Transform GetOrCreateRoot()
        {
            if (_root != null) return _root;
            GameObject go = new GameObject(ExhibitRootName);
            go.transform.SetParent(transform, false);
            _root = go.transform;
            return _root;
        }

        // ------------------------------------------------------------------ 主流程
        IEnumerator LoadRoutine()
        {
            IsRunning = true;
            LoadedCount = 0;
            FailedCount = 0;
            TotalCount = 0;
            CurrentVersion = 0;
            Status = "准备中";
            ClearExhibits();
            Transform root = GetOrCreateRoot();

            // 1) 拉清单
            ExhibitListResponse manifest = null;
            int version = 0;
            string source = "network";
            string json = null;
            string manifestUrl = (baseUrl ?? string.Empty).TrimEnd('/') + exhibitsPath;
            Status = "拉取展品清单…";

            using (UnityWebRequest req = UnityWebRequest.Get(manifestUrl))
            {
                req.timeout = Mathf.Max(3, Mathf.RoundToInt(requestTimeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    json = req.downloadHandler.text;
                }
                else
                {
                    Debug.LogWarning("[Exhibit] 拉取清单失败（" + req.error + "，HTTP " + req.responseCode +
                                     "），改用本地缓存");
                }
            }

            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    manifest = JsonUtility.FromJson<ExhibitListResponse>(json);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Exhibit] 清单 JSON 解析失败：" + ex.Message);
                    manifest = null;
                }
                if (manifest != null && manifest.exhibits != null && manifest.exhibits.Count > 0)
                {
                    version = manifest.version;
                    ExhibitCache.SaveManifest(version, json);
                }
                else
                {
                    manifest = null;
                }
            }

            // 2) 网络失败 → 最近一次本地缓存清单
            if (manifest == null)
            {
                source = "cache";
                if (ExhibitCache.TryLoadLatestManifest(out manifest))
                {
                    version = manifest.version;
                    Debug.Log("[Exhibit] 使用本地缓存清单 version=" + version + " count=" + manifest.exhibits.Count);
                }
            }

            // 3) 连缓存也没有 → 内置兜底 1 件
            if (manifest == null || manifest.exhibits == null || manifest.exhibits.Count == 0)
            {
                Debug.LogWarning("[Exhibit] 无可用清单，启用内置兜底展品");
                yield return SpawnBuiltinFallback(root);
                Status = "离线：仅内置兜底（" + LoadedCount + " 件）";
                Debug.Log("[Exhibit] 总结：离线兜底，成功=" + LoadedCount);
                IsRunning = false;
                yield break;
            }

            CurrentVersion = version;
            TotalCount = manifest.exhibits.Count;
            Debug.Log("[Exhibit] 清单就绪 source=" + source + " version=" + version + " count=" + TotalCount);

            // 4) 逐件加载（顺序执行：先下载/取缓存 → 实例化 → 下一件；maxConcurrentLoads 预留给后续并行化）
            foreach (ExhibitDto dto in manifest.exhibits)
            {
                if (dto == null || string.IsNullOrEmpty(dto.id) || string.IsNullOrEmpty(dto.model_url))
                {
                    FailedCount++;
                    Debug.LogWarning("[Exhibit] 跳过非法条目：" + (dto != null ? dto.id : "null"));
                    continue;
                }
                yield return LoadOne(root, dto, version);
            }

            ExhibitCache.PruneVersions(version, 1);
            Status = "完成 " + LoadedCount + "/" + TotalCount + "（version " + version + "，" + source + "）";
            Debug.Log("[Exhibit] 总结：成功=" + LoadedCount + " 失败=" + FailedCount +
                      " version=" + version + " source=" + source);
            IsRunning = false;
        }

        /// <summary>当前版本目录里没有该模型时，从其他版本的缓存复制一份过来（换展复用）。</summary>
        bool TryReuseFromOtherVersion(string exhibitId, string modelUrl, int version, string localPath)
        {
            try
            {
                if (!ExhibitCache.TryFindModelInOtherVersions(modelUrl, version, out int foundVersion, out string foundPath))
                {
                    return false;
                }
                string dir = Path.GetDirectoryName(localPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = localPath + ".part";
                File.Copy(foundPath, tmp, true);
                if (File.Exists(localPath)) File.Delete(localPath);
                File.Move(tmp, localPath);
                Debug.Log("[Exhibit] 跨版本复用缓存 " + exhibitId + " from v" + foundVersion);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Exhibit] 跨版本复用缓存失败 " + exhibitId + "：" + ex.Message);
                return false;
            }
        }

        IEnumerator LoadOne(Transform root, ExhibitDto dto, int version)
        {
            string localPath = null;
            try
            {
                localPath = ExhibitCache.ModelPath(version, dto.model_url);
            }
            catch (Exception ex)
            {
                FailedCount++;
                Debug.LogError("[Exhibit] " + dto.id + " " + ex.Message);
                yield break;
            }

            if (ExhibitCache.HasModel(version, dto.model_url))
            {
                Debug.Log("[Exhibit] 缓存命中 " + dto.id);
            }
            else if (TryReuseFromOtherVersion(dto.id, dto.model_url, version, localPath))
            {
                // 换展时模型文件没变：直接从旧版本缓存复制过来，不联网下载
            }
            else
            {
                Status = "下载 " + dto.id + "…";
                string downloadUrl = (baseUrl ?? string.Empty).TrimEnd('/') + dto.model_url;
                string error = null;
                byte[] data = null;
                using (UnityWebRequest req = UnityWebRequest.Get(downloadUrl))
                {
                    req.timeout = Mathf.Max(5, Mathf.RoundToInt(requestTimeoutSeconds));
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                    {
                        data = req.downloadHandler.data;
                    }
                    else
                    {
                        error = req.error + " (HTTP " + req.responseCode + ")";
                    }
                }

                if (data != null && data.Length > 0)
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(localPath);
                        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                        string tmp = localPath + ".part";
                        File.WriteAllBytes(tmp, data);
                        if (File.Exists(localPath)) File.Delete(localPath);
                        File.Move(tmp, localPath);
                        Debug.Log("[Exhibit] 下载完成 " + dto.id + " " + data.Length + " 字节 → " + localPath);
                    }
                    catch (Exception ex)
                    {
                        error = "写入缓存失败：" + ex.Message;
                        localPath = null;
                    }
                }
                else
                {
                    localPath = null;
                }

                if (localPath == null)
                {
                    // 单件回退：旧版本缓存里有没有同 model_url 的文件
                    if (ExhibitCache.TryFindOlderModel(dto.model_url, version, out int oldVersion, out string oldPath))
                    {
                        Debug.LogWarning("[Exhibit] " + dto.id + " 下载失败（" + error + "），回退旧缓存 v" + oldVersion);
                        localPath = oldPath;
                    }
                    else
                    {
                        FailedCount++;
                        Debug.LogWarning("[Exhibit] " + dto.id + " 下载失败且无旧缓存可回退：" + error);
                        yield break;
                    }
                }
            }

            yield return InstantiateExhibit(root, dto, version, localPath);
        }

        IEnumerator InstantiateExhibit(Transform root, ExhibitDto dto, int version, string localModelPath)
        {
            Status = "实例化 " + dto.id + "…";
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(localModelPath);
            }
            catch (Exception ex)
            {
                FailedCount++;
                Debug.LogWarning("[Exhibit] " + dto.id + " 读取本地模型失败：" + ex.Message);
                yield break;
            }

            GltfImport gltf = new GltfImport();
            Task<bool> loadTask;
            try
            {
                loadTask = gltf.Load(bytes);
            }
            catch (Exception ex)
            {
                FailedCount++;
                gltf.Dispose();
                Debug.LogWarning("[Exhibit] " + dto.id + " glTF 加载异常：" + ex.Message);
                yield break;
            }
            while (!loadTask.IsCompleted) yield return null;
            if (loadTask.IsFaulted || loadTask.IsCanceled || !loadTask.Result)
            {
                FailedCount++;
                string reason = loadTask.Exception != null ? loadTask.Exception.Message : "Load 返回 false";
                gltf.Dispose();
                Debug.LogWarning("[Exhibit] " + dto.id + " glTF 解析失败：" + reason);
                yield break;
            }

            GameObject holder = new GameObject("Exhibit_" + dto.id);
            holder.transform.SetParent(root, false);
            Vector3 groundPos = dto.Position;
            holder.transform.position = groundPos;
            holder.transform.rotation = Quaternion.Euler(dto.RotationEuler);

            GameObject model = new GameObject("Model");
            model.transform.SetParent(holder.transform, false);
            Task<bool> instTask;
            try
            {
                instTask = gltf.InstantiateMainSceneAsync(model.transform);
            }
            catch (Exception ex)
            {
                FailedCount++;
                Destroy(holder);
                gltf.Dispose();
                Debug.LogWarning("[Exhibit] " + dto.id + " 实例化异常：" + ex.Message);
                yield break;
            }
            while (!instTask.IsCompleted) yield return null;
            if (instTask.IsFaulted || instTask.IsCanceled || !instTask.Result)
            {
                FailedCount++;
                string reason = instTask.Exception != null ? instTask.Exception.Message : "Instantiate 返回 false";
                Destroy(holder);
                gltf.Dispose();
                Debug.LogWarning("[Exhibit] " + dto.id + " 实例化失败：" + reason);
                yield break;
            }
            // 注意：glTFast 的 Dispose() 会销毁它创建的 Mesh / Material 资源，
            // 实例化成功后调用会让模型变成不可见的空壳，所以这里不调用（失败分支才 Dispose）。
            float scale = dto.SafeScale;
            model.transform.localScale = Vector3.one * scale;

            Bounds bounds = ComputeBounds(model);
            float pedH = createPedestals ? Mathf.Max(0f, pedestalHeight) : 0f;
            // 模型原点在底部，缩放后把模型底面对齐到展台顶面（清单 position 视为展台落地点）
            float deltaY = (groundPos.y + pedH) - bounds.min.y;
            model.transform.position += Vector3.up * deltaY;

            if (createPedestals)
            {
                float footprint = Mathf.Max(bounds.size.x, bounds.size.z) * scale;
                float radius = Mathf.Clamp(footprint * 0.62f, 0.18f, 1.6f);
                CreatePedestal(holder.transform, groundPos, radius, pedH, dto);
            }

            if (addColliders)
            {
                AddMeshColliders(model);
            }

            Turntable turntable = model.AddComponent<Turntable>();
            turntable.rpm = turntableRpm;

            ExhibitInfo info = holder.AddComponent<ExhibitInfo>();
            info.Set(dto, version);

            LoadedCount++;
            int triCount = CountTriangles(model);
            Debug.Log("[Exhibit] 实例化完成 " + dto.id + "（" + dto.name + "） tris=" + triCount +
                      " pos=" + groundPos + " scale=" + scale + " pedestal=" + pedH);
        }

        // ------------------------------------------------------------------ 内置兜底
        IEnumerator SpawnBuiltinFallback(Transform root)
        {
            string path = FindBuiltinFallbackFile();
            if (string.IsNullOrEmpty(path))
            {
                Status = "离线：无缓存也无兜底模型";
                Debug.LogWarning("[Exhibit] 未找到内置兜底模型（persistentDataPath/fallback_exhibit.glb 或仓库 assets/models/sedan_chair）");
                yield break;
            }

            ExhibitDto dto = new ExhibitDto
            {
                id = "fallback_sedan_chair",
                name = "万工轿（内置兜底）",
                description = "后端与本地缓存都不可用时的内置兜底展品，仅用于确认展厅仍可进入。",
                model_url = "/assets/fallback_sedan_chair.glb",
                era = "清末民初",
                category = "民俗器物",
                position = new[] { fallbackPosition.x, fallbackPosition.y, fallbackPosition.z },
                rotation = new[] { 0f, 0f, 0f },
                scale = fallbackScale
            };
            Debug.Log("[Exhibit] 内置兜底模型：" + path);
            yield return InstantiateExhibit(root, dto, 0, path);
        }

        static string FindBuiltinFallbackFile()
        {
            string[] candidates =
            {
                Path.Combine(Application.persistentDataPath, "fallback_exhibit.glb"),
                Path.Combine(Application.streamingAssetsPath, "fallback_exhibit.glb"),
                // 编辑器 / 开发机：直接读仓库里的 assets/models（真机上该路径不存在）
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "assets", "models",
                    "sedan_chair", "sedan_chair.glb"))
            };
            foreach (string c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c;
            }
            return null;
        }

        // ------------------------------------------------------------------ 展台 / 铭牌 / 碰撞体 / 统计
        void CreatePedestal(Transform parent, Vector3 groundPos, float radius, float height, ExhibitDto dto)
        {
            GameObject ped = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ped.name = "Pedestal";
            ped.transform.SetParent(parent, false);
            ped.transform.position = new Vector3(groundPos.x, groundPos.y + height * 0.5f, groundPos.z);
            ped.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);

            Renderer r = ped.GetComponent<Renderer>();
            if (r != null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader != null)
                {
                    Material mat = new Material(shader);
                    mat.name = "M_Pedestal";
                    mat.color = new Color(0.16f, 0.17f, 0.19f, 1f);
                    mat.SetFloat("_Glossiness", 0.25f);
                    _ownedMaterials.Add(mat);
                    r.sharedMaterial = mat;
                }
            }

            // 铭牌：展台正面（-Z 侧，朝入口/广场方向）一块 TextMesh，写名称 / 年代 · 类型。
            // TextMesh 在 identity 旋转下从 -Z 方向看是正字（观众从南侧入口走近），
            // 之前绕 Y 转 180° 会让正字朝向展厅纵深、从入口看是镜像反字。
            GameObject plaque = new GameObject("Plaque");
            plaque.transform.SetParent(parent, false);
            plaque.transform.position = new Vector3(groundPos.x, groundPos.y + height * 0.62f, groundPos.z - radius - 0.02f);
            plaque.transform.rotation = Quaternion.identity;
            TextMesh tm = plaque.AddComponent<TextMesh>();
            tm.text = string.IsNullOrEmpty(dto.era) && string.IsNullOrEmpty(dto.category)
                ? (dto.name ?? dto.id)
                : (dto.name ?? dto.id) + "\n" + dto.era + " · " + dto.category;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = Mathf.Clamp(radius * 0.06f, 0.022f, 0.06f);
            tm.color = new Color(0.96f, 0.93f, 0.86f, 1f);
            Font font = GetFont();
            if (font != null)
            {
                tm.font = font;
                MeshRenderer mr = plaque.GetComponent<MeshRenderer>();
                if (mr != null && font.material != null) mr.sharedMaterial = font.material;
            }
        }

        static Font GetFont()
        {
            if (_font != null) return _font;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return _font;
        }

        static void AddMeshColliders(GameObject model)
        {
            MeshFilter[] filters = model.GetComponentsInChildren<MeshFilter>(true);
            foreach (MeshFilter mf in filters)
            {
                if (mf.sharedMesh == null) continue;
                if (mf.GetComponent<MeshCollider>() != null) continue;
                MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
        }

        static Bounds ComputeBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        static int CountTriangles(GameObject root)
        {
            int tris = 0;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (MeshFilter mf in filters)
            {
                if (mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
            }
            return tris;
        }
    }
}