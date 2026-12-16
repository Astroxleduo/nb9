using System.Threading.Tasks;
using MCPForUnity.Editor.Services;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 编辑器加载时自动拉起 MCP for Unity 的本地 HTTP 桥（127.0.0.1:8080），
/// 方便外部 MCP 客户端（如 Cursor / 本机脚本）直接连接本工程。
/// </summary>
public static class McpBridgeAutoStart
{
    [InitializeOnLoadMethod]
    private static void OnLoad()
    {
        EditorApplication.delayCall += StartBridgeIfNeeded;
    }

    private static async void StartBridgeIfNeeded()
    {
        try
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                // 等编译/导入结束再试一次
                EditorApplication.delayCall += StartBridgeIfNeeded;
                return;
            }
            if (MCPServiceLocator.Bridge.IsRunning) return;
            bool serverStarted = MCPServiceLocator.Server.StartLocalHttpServer(quiet: true);
            bool started = await MCPServiceLocator.Bridge.StartAsync();
            Debug.Log($"[MCP] bridge auto-start: server={serverStarted}, bridge={started}");
            // 若首次连接时 HTTP 服务还在启动中，稍后再试一次
            if (!started)
            {
                await Task.Delay(4000);
                bool started2 = await MCPServiceLocator.Bridge.StartAsync();
                Debug.Log($"[MCP] bridge auto-start retry: bridge={started2}");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[MCP] bridge auto-start failed: " + e.Message);
        }
    }
}