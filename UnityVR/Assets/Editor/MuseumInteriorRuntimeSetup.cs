using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 阶段 3 可选的 Editor 辅助菜单：把 MuseumInteriorController 挂到 _VR_InteriorMood 根，
/// 并补齐 Mood_PanelMounts（12 个空挂点）。运行时也会由 AutoBootstrap 自动挂载控制器，
/// 所以不执行本菜单直接进入 Play 也可工作；本菜单仅用于在编辑器中预置并查看。
/// </summary>
public static class MuseumInteriorRuntimeSetup
{
    const string RootName = "_VR_InteriorMood";

    [MenuItem("Tools/宁波博物馆/⑦c 初始化内部场景运行时（阶段3·控制器与挂点）", false, 42)]
    public static void EnsureRuntime()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[InteriorRuntime] 请先退出 Play 再初始化内部场景运行时。");
            return;
        }
        GameObject root = GameObject.Find(RootName);
        if (root == null)
        {
            Debug.LogError("[InteriorRuntime] 找不到 " + RootName + "，请先执行菜单 ⑦ 生成内部场景层。");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(root, "Setup Interior Runtime");
        MuseumInteriorController controller = root.GetComponent<MuseumInteriorController>();
        if (controller == null) controller = Undo.AddComponent<MuseumInteriorController>(root);
        int mounts = MuseumInteriorController.EnsurePanelMounts(root.transform);

        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        Debug.Log("[InteriorRuntime] 已初始化 " + RootName + "：controller=" + (controller != null) +
                  "，Mood_PanelMounts=" + mounts + "，保存场景=" + saved);
    }

    [MenuItem("Tools/宁波博物馆/⑦d 校验内部场景运行时配置（只读）", false, 43)]
    public static void ValidateRuntime()
    {
        GameObject root = GameObject.Find(RootName);
        if (root == null)
        {
            Debug.LogWarning("[InteriorRuntime] 场景中没有 " + RootName + "（未生成内部场景层，Play 时将自动跳过）。");
            return;
        }
        MuseumInteriorController controller = root.GetComponent<MuseumInteriorController>();
        int zones = 0, placements = 0, visuals = 0, strips = 0, mounts = 0;
        foreach (Transform c in root.transform)
        {
            if (c.name.StartsWith(MuseumInteriorController.ZonePrefix))
            {
                zones++;
                foreach (Transform p in c)
                {
                    if (!p.name.StartsWith("P_")) continue;
                    placements++;
                    foreach (Transform v in p)
                    {
                        if (v.name.StartsWith("Visual_")) visuals++;
                    }
                }
            }
            else if (c.name.StartsWith(MuseumInteriorController.EmissiveStripPrefix))
            {
                strips++;
            }
            else if (c.name == MuseumInteriorController.PanelMountRootName)
            {
                mounts = c.childCount;
            }
        }
        int lights = root.GetComponentsInChildren<Light>(true).Length;
        Debug.Log("[InteriorRuntime] 只读校验：controller=" + (controller != null) +
                  " zones=" + zones + "/7 placements=" + placements + "/47 visuals=" + visuals + "/47" +
                  " strips=" + strips + " lights=" + lights + "/2 panelMounts=" + mounts + "/12" +
                  " preload=14m unload=20m maxActive=2");
    }
}