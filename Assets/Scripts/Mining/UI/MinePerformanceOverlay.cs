#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

/// <summary>矿场测试版的只读性能条，随画布启停，采样由共享框架提供。</summary>
[DisallowMultipleComponent]
internal sealed class MinePerformanceOverlay : MonoBehaviour
{
    #region 性能采样
    private readonly GUIContent content = new();
    private GUIStyle style;
    private float top;
    private float width;
    private double intervalStart;
    private int firstFrame;
    private int fps;

    /// <summary>记录本次平均帧率的起点，启动进程性能采样。</summary>
    private void OnEnable()
    {
        useGUILayout = false;
        intervalStart = Time.realtimeSinceStartupAsDouble;
        firstFrame = Time.frameCount;
        fps = 0;
        PerformanceUtil.Init();
    }

    /// <summary>画布停用时释放采样句柄，换档和重建矿车界面不影响画布。</summary>
    private void OnDisable() => PerformanceUtil.Dispose();

    /// <summary>用实际经过的时间计算一秒平均帧率，其他指标沿用框架的半秒刷新间隔。</summary>
    private void Update()
    {
        PerformanceUtil.CaptureFrame();
        double now = Time.realtimeSinceStartupAsDouble;
        double elapsed = now - intervalStart;
        if (elapsed >= 1.0)
        {
            fps = Mathf.RoundToInt((float)((Time.frameCount - firstFrame) / elapsed));
            firstFrame = Time.frameCount;
            intervalStart = now;
        }
        if (!PerformanceUtil.Refresh()) return;
        string cpu = PerformanceUtil.CpuFrameMs > 0 ? $"{PerformanceUtil.CpuFrameMs:F1}ms" : "-";
        string gpu = PerformanceUtil.HasGpuFrameMs ? $"{PerformanceUtil.GpuFrameMs:F1}ms" : "-";
        string cpuLoad = PerformanceUtil.HasCpuPercent ? $"{PerformanceUtil.CpuPercent:F0}%" : "-";
        string gpuLoad = PerformanceUtil.HasGpuPercent ? $"{PerformanceUtil.GpuPercent:F0}%" : "-";
        content.text = $"FPS: {fps} | CPU: {cpu} {cpuLoad} | GPU: {gpu} {gpuLoad} | MEM: {PerformanceUtil.MemMB}MB";
        width = 0;
    }
    #endregion

    #region 桌面显示
    /// <summary>给顶部矿点和耐久条预留至少 50 个逻辑像素。</summary>
    internal void Align(float canvasScale, float size) => top = Mathf.Ceil(50f * canvasScale * Mathf.Max(1f, size));

    /// <summary>只处理重绘，在透明桌面上用非纯黑底色显示，保持鼠标穿透。</summary>
    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(content.text)) return;
        if (style == null)
        {
            style = new GUIStyle { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = new Color32(255, 249, 237, 255);
        }
        if (width == 0) width = Mathf.Ceil(style.CalcSize(content).x) + 12f;
        var rect = new Rect(Screen.width - width - 8f, top, width, 22f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
            MineHud.Night, 0f, 3f);
        GUI.DrawTexture(new Rect(rect.x, rect.y + 3, 3, rect.height - 6), Texture2D.whiteTexture,
            ScaleMode.StretchToFill, true, 0f, new Color32(255, 113, 27, 255), 0f, 0f);
        GUI.Label(rect, content, style);
    }
    #endregion
}
#endif
