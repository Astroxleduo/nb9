using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using GLTFast;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace NB9.EditorTools
{
    /// <summary>
    /// T5 spike：用 glTFast 6.0.1 加载宁波博物馆展品的 .glb 并实例化到当前场景（SampleScene）。
    /// 只在编辑器里用，不参与构建；结果写一份 JSON 报告到系统临时目录，方便写结论文档。
    /// 用法：菜单 NB9/glTF Spike/...，或 execute_menu_item。
    /// </summary>
    public static class GltfSpike
    {
        const string RootName = "GltfSpikeRoot";
        // 入口外广场：玩家出生点 SpawnPos(-0.65, 0.20, -73.5) 与门牌 PlaquePos(-0.65, 4.12, -65.49) 之间
        static readonly Vector3 SpawnPos = new Vector3(-0.65f, 0f, -70.0f);
        const float GroundY = 0.20f; // 广场地面高度（参考 MuseumEntranceSign.SpawnPos.y）
        const float PreviewHeight = 0.8f; // 展品只有 0.1~0.3 m，预览时等比放大到 0.8 m 高便于观察
        static Vector3 _finalRootPos;

        static GltfImport _gltf;
        static Task<bool> _loadTask;
        static Task<bool> _instTask;
        static GameObject _pendingRoot;
        static string _rel;
        static double _t0;
        static double _instT0;
        static double _loadMs;

        [MenuItem("NB9/glTF Spike/Load Bamboo Brushpot (2.7 MB)")]
        public static void MenuLoadBrushpot()
        {
            StartLoad("bamboo_brushpot/bamboo_brushpot.glb");
        }

        [MenuItem("NB9/glTF Spike/Load Sedan Chair (1.2 MB)")]
        public static void MenuLoadSedan()
        {
            StartLoad("sedan_chair/sedan_chair.glb");
        }

        [MenuItem("NB9/glTF Spike/Clear Spike Objects")]
        public static void MenuClear()
        {
            CancelPending();
            ClearRoot();
            Debug.Log("[GltfSpike] cleared.");
        }

        static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        static string ResolveModelPath(string rel)
        {
            return Path.Combine(RepoRoot, "assets", "models", rel.Replace('/', Path.DirectorySeparatorChar));
        }

        static void CancelPending()
        {
            if (_loadTask != null)
            {
                EditorApplication.update -= PollLoad;
                _loadTask = null;
            }
            if (_instTask != null)
            {
                EditorApplication.update -= PollInstantiate;
                _instTask = null;
                _pendingRoot = null;
            }
        }

        static void ClearRoot()
        {
            var old = GameObject.Find(RootName);
            if (old != null)
            {
                UnityEngine.Object.DestroyImmediate(old);
            }
        }

        static void StartLoad(string rel)
        {
            CancelPending();
            ClearRoot();
            if (_gltf != null)
            {
                _gltf.Dispose();
                _gltf = null;
            }

            _rel = rel;
            var full = ResolveModelPath(rel);
            if (!File.Exists(full))
            {
                Debug.LogError($"[GltfSpike] file not found: {full}");
                return;
            }

            _gltf = new GltfImport(deferAgent: new UninterruptedDeferAgent());
            // 说明：默认 defer agent 会创建 DontDestroyOnLoad 的 glTF-StableFramerate 对象，编辑模式下不允许，
            // 所以编辑器内用 UninterruptedDeferAgent（不分帧）；运行时再换回默认的 TimeBudgetPerFrameDeferAgent。
            _t0 = EditorApplication.timeSinceStartup;
            try
            {
                _loadTask = _gltf.Load(new Uri(full).AbsoluteUri);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GltfSpike] Load threw: {ex}");
                return;
            }
            EditorApplication.update += PollLoad;
            Debug.Log($"[GltfSpike] loading {rel} from {full}");
        }

        static void PollLoad()
        {
            if (_loadTask == null || !_loadTask.IsCompleted)
            {
                return;
            }

            EditorApplication.update -= PollLoad;
            var task = _loadTask;
            _loadTask = null;
            var loadMs = (EditorApplication.timeSinceStartup - _t0) * 1000.0;
            _loadMs = loadMs;

            if (task.IsFaulted || task.IsCanceled || !task.Result)
            {
                var err = task.Exception != null ? task.Exception.ToString() : "Load returned false";
                Debug.LogError($"[GltfSpike] load failed after {loadMs:F0} ms: {err}");
                WriteReport(success: false, loadMs: loadMs, instMs: 0, error: err, root: null, rootScale: 1f);
                return;
            }

            var root = new GameObject(RootName);
            root.transform.position = SpawnPos;
            _pendingRoot = root;
            _instT0 = EditorApplication.timeSinceStartup;
            try
            {
                _instTask = _gltf.InstantiateMainSceneAsync(root.transform);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GltfSpike] InstantiateMainSceneAsync threw: {ex}");
                WriteReport(success: false, loadMs: loadMs, instMs: 0, error: ex.ToString(), root: null, rootScale: 1f);
                return;
            }
            EditorApplication.update += PollInstantiate;
        }

        static void PollInstantiate()
        {
            if (_instTask == null || !_instTask.IsCompleted)
            {
                return;
            }

            EditorApplication.update -= PollInstantiate;
            var task = _instTask;
            _instTask = null;
            var root = _pendingRoot;
            _pendingRoot = null;
            var instMs = (EditorApplication.timeSinceStartup - _instT0) * 1000.0;
            var loadMs = _loadMs;

            if (task.IsFaulted || task.IsCanceled || !task.Result)
            {
                var err = task.Exception != null ? task.Exception.ToString() : "InstantiateMainSceneAsync returned false";
                Debug.LogError($"[GltfSpike] instantiate failed after {instMs:F0} ms: {err}");
                WriteReport(success: false, loadMs: loadMs, instMs: instMs, error: err, root: root, rootScale: 1f);
                return;
            }

            // 预览时把很小的展品等比放大到 PreviewHeight，方便截图；报告里同时记录原始尺寸
            var bounds = ComputeBounds(root);
            float scale = 1f;
            if (bounds.size.y > 0.0001f && bounds.size.y < PreviewHeight)
            {
                scale = PreviewHeight / bounds.size.y;
                root.transform.localScale = Vector3.one * scale;
            }
            root.transform.position = SpawnPos;
            // 让模型底部落在广场地面上（上方缩放过的话要重新取包围盒）
            var b2 = ComputeBounds(root);
            root.transform.position = new Vector3(SpawnPos.x, SpawnPos.y + (GroundY - b2.min.y), SpawnPos.z);
            _finalRootPos = root.transform.position;

            WriteReport(success: true, loadMs: loadMs, instMs: instMs, error: null, root: root, rootScale: scale);
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"[GltfSpike] DONE {_rel}: load={loadMs:F0} ms, instantiate={instMs:F0} ms, scale={scale:F2}");
        }

        static Bounds ComputeBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        static string Hex(Color c)
        {
            return $"#{Mathf.RoundToInt(c.r * 255):X2}{Mathf.RoundToInt(c.g * 255):X2}{Mathf.RoundToInt(c.b * 255):X2}";
        }

        static string Esc(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder("\"");
            foreach (var ch in s)
            {
                switch (ch)
                {
                    case '\"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 32) sb.AppendFormat("\\u{0:X4}", (int)ch);
                        else sb.Append(ch);
                        break;
                }
            }
            sb.Append("\"");
            return sb.ToString();
        }

        static string Vec(Vector3 v)
        {
            return $"[{v.x:F4}, {v.y:F4}, {v.z:F4}]";
        }

        static void WriteReport(bool success, double loadMs, double instMs, string error, GameObject root, float rootScale)
        {
            var sb = new StringBuilder();
            var full = ResolveModelPath(_rel);
            var fileBytes = File.Exists(full) ? new FileInfo(full).Length : 0;
            bool lfsPointer = false;
            if (File.Exists(full))
            {
                var head = new byte[Math.Min(64, (int)Math.Min(fileBytes, 64))];
                using (var fs = File.OpenRead(full)) fs.Read(head, 0, head.Length);
                lfsPointer = Encoding.ASCII.GetString(head).StartsWith("version https://git-lfs");
            }

            sb.Append("{\n");
            sb.Append($"  \"rel\": {Esc(_rel)},\n");
            sb.Append($"  \"fullPath\": {Esc(full)},\n");
            sb.Append($"  \"fileBytes\": {fileBytes},\n");
            sb.Append($"  \"lfsPointer\": {(lfsPointer ? "true" : "false")},\n");
            sb.Append($"  \"success\": {(success ? "true" : "false")},\n");
            sb.Append($"  \"loadMs\": {loadMs:F1},\n");
            sb.Append($"  \"instantiateMs\": {instMs:F1},\n");
            sb.Append($"  \"error\": {Esc(error)},\n");
            sb.Append($"  \"rootScale\": {rootScale:F4},\n");
            sb.Append($"  \"spawnPosition\": {Vec(SpawnPos)},\n");
            sb.Append($"  \"rootPosition\": {Vec(_finalRootPos)},\n");

            if (root != null)
            {
                var filters = root.GetComponentsInChildren<MeshFilter>(true);
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                var skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                int tris = 0, verts = 0;
                foreach (var mf in filters)
                {
                    if (mf.sharedMesh == null) continue;
                    verts += mf.sharedMesh.vertexCount;
                    var t = mf.sharedMesh.triangles;
                    tris += t.Length / 3;
                }

                var mats = new List<Material>();
                foreach (var r in renderers)
                {
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m != null && !mats.Contains(m)) mats.Add(m);
                    }
                }

                var allTextures = new List<Texture2D>();
                var matJson = new List<string>();
                foreach (var m in mats)
                {
                    Texture mainTex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
                    Color baseColor = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                    bool transparent = m.renderQueue >= 3000
                        || m.shader.name.IndexOf("transparent", StringComparison.OrdinalIgnoreCase) >= 0
                        || (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f)
                        || m.shaderKeywords.Any(k => k.IndexOf("TRANSPARENT", StringComparison.OrdinalIgnoreCase) >= 0 || k.IndexOf("ALPHABLEND", StringComparison.OrdinalIgnoreCase) >= 0);
                    var texInfo = "null";
                    if (mainTex is Texture2D t2)
                    {
                        if (!allTextures.Contains(t2)) allTextures.Add(t2);
                        texInfo = $"{{\"name\":{Esc(t2.name)},\"width\":{t2.width},\"height\":{t2.height}}}";
                    }
                    matJson.Add(
                        $"{{\"name\":{Esc(m.name)},\"shader\":{Esc(m.shader.name)},\"renderQueue\":{m.renderQueue}," +
                        $"\"transparent\":{(transparent ? "true" : "false")},\"baseColor\":{Esc(Hex(baseColor))},\"mainTex\":{texInfo}," +
                        $"\"keywords\":[{string.Join(",", m.shaderKeywords.Select(Esc))}]}}"
                    );
                }

                var b = ComputeBounds(root);
                sb.Append($"  \"meshRenderers\": {renderers.Length - skinned.Length},\n");
                sb.Append($"  \"skinnedMeshRenderers\": {skinned.Length},\n");
                sb.Append($"  \"meshFilters\": {filters.Length},\n");
                sb.Append($"  \"triangles\": {tris},\n");
                sb.Append($"  \"vertices\": {verts},\n");
                sb.Append($"  \"materialCount\": {mats.Count},\n");
                sb.Append($"  \"textureCount\": {allTextures.Count},\n");
                sb.Append($"  \"boundsSize\": {Vec(b.size)},\n");
                sb.Append($"  \"boundsCenter\": {Vec(b.center)},\n");
                sb.Append("  \"materials\": [\n    " + string.Join(",\n    ", matJson) + "\n  ],\n");
            }
            sb.Append("  \"finishedAt\": " + Esc(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")) + "\n");
            sb.Append("}\n");

            var reportPath = Path.Combine(Path.GetTempPath(), "nb9_gltf_spike_report.json");
            File.WriteAllText(reportPath, sb.ToString(), new UTF8Encoding(false));
            Debug.Log($"[GltfSpike] report written: {reportPath}");
        }
    }
}