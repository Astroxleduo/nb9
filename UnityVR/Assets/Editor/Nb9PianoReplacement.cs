using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// R87 一次性场景替换：把 _VR_InteriorMood/V4_NorthHall 合并网格里的旧程序化钢琴 + 旧琴凳三角形剔除，
/// 并挂上 grand-piano-light.fbx 新实例。其余 V4 静态装饰（钢琴岛台座/展牌/背景屏/声学云/长椅等）原样保留。
/// 可重复执行：若 V4_NorthHall 下已有 GrandPiano 会先移除再重建；已剔除的网格不会重复扣减。
/// </summary>
public static class Nb9PianoReplacement
{
    public const string ScenePath = "Assets/Scenes/SampleScene.unity";

    // 旧程序化钢琴根（V4_NorthHall 本地坐标）：PianoIsland (-10.5, InteriorFloorY=-0.7, 46.0) + GrandPiano y=0.20
    static readonly Vector3 OldPianoRootLocalPos = new Vector3(-10.5f, -0.5f, 46.0f);
    const float OldPianoYaw = 30f;
    const float OldPianoScale = 1.18f;

    // 旧程序化钢琴 + 琴凳在 GrandPiano 本地坐标下的包围盒（略留余量）
    static readonly Vector3 RemoveBoundsMin = new Vector3(-0.95f, -0.01f, -1.65f);
    static readonly Vector3 RemoveBoundsMax = new Vector3(0.95f, 1.82f, 1.55f);
    const float SmallTriangleExtent = 0.40f;   // 小于此尺寸且位于 y≈0 的三角形是脚轮底盖，不是钢琴岛台面
    const float DeckYThreshold = 0.012f;       // 台面上方此高度以上的三角形属于旧钢琴

    public static void Run()
    {
        AssetDatabase.ImportAsset(Nb9PianoAsset.FbxPath, ImportAssetOptions.ForceUpdate);
        Nb9PianoAsset.EnsureMaterials();

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject v4 = GameObject.Find("_VR_InteriorMood/V4_NorthHall");
        if (v4 == null)
        {
            Debug.LogError("[PianoSwap] 找不到 _VR_InteriorMood/V4_NorthHall");
            return;
        }
        Transform v4t = v4.transform;
        Debug.Log("[PianoSwap] V4 pos=" + v4t.position.ToString("F2") + " rot=" + v4t.eulerAngles.ToString("F1") + " scale=" + v4t.lossyScale.ToString("F2"));

        // 幂等：先移除上次放的新钢琴根节点
        Transform existing = v4t.Find("GrandPiano");
        if (existing != null)
        {
            Object.DestroyImmediate(existing.gameObject);
            Debug.Log("[PianoSwap] 已移除既有 GrandPiano，准备重建");
        }

        Vector3 worldRoot = v4t.TransformPoint(OldPianoRootLocalPos);
        Quaternion worldRot = v4t.rotation * Quaternion.Euler(0f, OldPianoYaw, 0f);
        Vector3 worldScale = v4t.lossyScale * OldPianoScale;
        Matrix4x4 worldToPiano = Matrix4x4.TRS(worldRoot, worldRot, worldScale).inverse;

        // 1) 从 V4_NorthHall 的按材质合并网格中剔除旧钢琴/旧琴凳
        int totalRemoved = 0;
        int totalKept = 0;
        var report = new StringBuilder();
        MeshFilter[] filters = v4.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter mf in filters)
        {
            if (mf == null || mf.sharedMesh == null) continue;
            Mesh mesh = mf.sharedMesh;
            if (!mesh.isReadable)
            {
                report.AppendLine("  skip unreadable " + mf.name + " (" + mesh.name + ")");
                continue;
            }
            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;
            List<int> keep = new List<int>(tris.Length);
            int removed = 0;
            int triCount = tris.Length / 3;
            Vector3[] p = new Vector3[3];
            for (int t = 0; t < triCount; t++)
            {
                int i0 = tris[t * 3], i1 = tris[t * 3 + 1], i2 = tris[t * 3 + 2];
                p[0] = worldToPiano.MultiplyPoint3x4(mf.transform.TransformPoint(verts[i0]));
                p[1] = worldToPiano.MultiplyPoint3x4(mf.transform.TransformPoint(verts[i1]));
                p[2] = worldToPiano.MultiplyPoint3x4(mf.transform.TransformPoint(verts[i2]));
                bool inside = true;
                for (int k = 0; k < 3; k++)
                {
                    if (p[k].x < RemoveBoundsMin.x || p[k].x > RemoveBoundsMax.x ||
                        p[k].y < RemoveBoundsMin.y || p[k].y > RemoveBoundsMax.y ||
                        p[k].z < RemoveBoundsMin.z || p[k].z > RemoveBoundsMax.z)
                    {
                        inside = false; break;
                    }
                }
                bool remove = false;
                if (inside)
                {
                    Vector3 min = Vector3.Min(p[0], Vector3.Min(p[1], p[2]));
                    Vector3 max = Vector3.Max(p[0], Vector3.Max(p[1], p[2]));
                    float extent = Mathf.Max(max.x - min.x, Mathf.Max(max.y - min.y, max.z - min.z));
                    float centroidY = (p[0].y + p[1].y + p[2].y) / 3f;
                    if (centroidY > DeckYThreshold || extent < SmallTriangleExtent) remove = true;
                }
                if (remove) removed++;
                else { keep.Add(i0); keep.Add(i1); keep.Add(i2); }
            }

            if (removed > 0)
            {
                mesh.triangles = keep.ToArray();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                report.AppendLine("  trimmed " + mf.name + " (" + mesh.name + "): -" + removed + " / " + triCount);
            }
            else
            {
                report.AppendLine("  untouched " + mf.name + " (" + mesh.name + "): 0 / " + triCount);
            }
            totalRemoved += removed;
            totalKept += triCount - removed;
        }
        Debug.Log("[PianoSwap] 旧钢琴剔除报告（移除 " + totalRemoved + " 三角形，保留 " + totalKept + "）：\n" + report);

        // 2) 挂新钢琴：沿用旧位置、yaw=30°、scale=1.18
        GameObject piano = Nb9PianoAsset.TrySpawn(v4t, "GrandPiano", OldPianoRootLocalPos, OldPianoYaw, OldPianoScale);
        if (piano == null)
        {
            Debug.LogError("[PianoSwap] 新钢琴生成失败");
            return;
        }

        // 3) 校验：输出新钢琴世界包围盒与参考点
        Bounds wb = new Bounds();
        bool has = false;
        foreach (Renderer r in piano.GetComponentsInChildren<Renderer>(true))
        {
            if (!has) { wb = r.bounds; has = true; } else wb.Encapsulate(r.bounds);
        }
        Debug.Log("[PianoSwap] 新钢琴世界包围盒 min=" + wb.min.ToString("F2") + " max=" + wb.max.ToString("F2") +
                  " size=" + wb.size.ToString("F2") + " 台面中心=" + worldRoot.ToString("F2") +
                  " 南向(键盘)=" + (worldRot * Vector3.back).ToString("F2"));

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[PianoSwap] 完成 saved=" + saved);
    }
}
