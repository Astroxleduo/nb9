using System.Diagnostics;

/// <summary>
/// 运行时普通调试日志开关：
/// 仅在编辑器（UNITY_EDITOR）或 Development Build（DEVELOPMENT_BUILD）里输出；
/// Release APK 中 Nb9Log.V(...) 调用连同字符串拼接参数一起被编译器剔除，
/// 避免加载/切换时的日志字符串分配和 logcat 写入开销。
/// 真正的告警/错误仍请直接使用 Debug.LogWarning / Debug.LogError（Release 也保留）。
/// </summary>
public static class Nb9Log
{
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void V(string message)
    {
        UnityEngine.Debug.Log(message);
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void V(object message)
    {
        UnityEngine.Debug.Log(message);
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void V(string message, UnityEngine.Object context)
    {
        UnityEngine.Debug.Log(message, context);
    }
}
