using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>管理本机帧率、抗锯齿和 Windows 桌面合成。编辑器和其他平台保留普通游戏背景。</summary>
internal sealed class DesktopOverlay : IDisposable
{
    #region 屏幕选择
    /// <summary>当前窗口实际使用的显示器。</summary>
    internal DesktopDisplay Current { get; private set; }
    /// <summary>可切换的独立显示区域数量。编辑器和非 Windows 平台为零。</summary>
    internal int DisplayCount { get; private set; }
    /// <summary>上次切换未成功时，保留当前屏幕供用户重试。</summary>
    internal bool SwitchFailed { get; private set; }
    /// <summary>切换屏幕、显示器布局变化或透明窗口失效后刷新设置页。</summary>
    internal event Action DisplayChanged;

    /// <summary>在当前桌面布局中切换至下一屏，只记住成功切换的设备。</summary>
    internal void SwitchDisplay()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if (window == IntPtr.Zero) return;
        SwitchFailed = !RefreshDisplays(true);
        if (!SwitchFailed && DisplayCount > 1)
        {
            PlayerPrefs.SetString(DisplayPreference, Current.Device);
            PlayerPrefs.Save();
        }
#endif
        DisplayChanged?.Invoke();
    }
    #endregion

    #region 本机帧率
    private const string FrameRatePreference = "ScreenMiner.FrameRate";
    private const int DefaultFrameRate = 60;
    private int previousVSync, previousTarget;
    private bool frameRateInitialized;

    /// <summary>设置页按此顺序展示可选的固定目标帧率。</summary>
    internal static IReadOnlyList<int> FrameRates { get; } = Array.AsReadOnly(new[] { 15, 20, 30, 45, 60, 120 });

    /// <summary>本机当前使用的目标帧率，切换矿场时保持选择。</summary>
    internal int FrameRate { get; private set; } = DefaultFrameRate;

    /// <summary>只接受设置页提供的档位，失效的本机偏好按默认值处理。</summary>
    internal static int NormalizeFrameRate(int fps)
    {
        for (int i = 0; i < FrameRates.Count; ++i)
            if (FrameRates[i] == fps) return fps;
        return DefaultFrameRate;
    }

    /// <summary>运行时保存原始设置并应用本机偏好，独立于透明窗口的创建结果。</summary>
    internal void InitializeFrameRate()
    {
        if (frameRateInitialized || !Application.isPlaying) return;
        previousVSync = QualitySettings.vSyncCount;
        previousTarget = Application.targetFrameRate;
        FrameRate = NormalizeFrameRate(PlayerPrefs.GetInt(FrameRatePreference, DefaultFrameRate));
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = FrameRate;
        frameRateInitialized = true;
    }

    /// <summary>玩家更换档位时立即应用并保存本机偏好，重复选择不写盘。</summary>
    internal void SetFrameRate(int fps)
    {
        if (!frameRateInitialized || !Application.isPlaying) return;
        fps = NormalizeFrameRate(fps);
        if (fps == FrameRate) return;
        FrameRate = fps;
        Application.targetFrameRate = fps;
        PlayerPrefs.SetInt(FrameRatePreference, fps);
        PlayerPrefs.Save();
    }
    #endregion

    #region 本机抗锯齿
    private const string AntiAliasingPreference = "ScreenMiner.MSAA";
    private static readonly Color PreviewBackground = new Color32(38, 46, 63, 255);
    private Camera worldCamera;
    private bool previousAllowMSAA;
    private Color previousBackground;
    private RenderPipelineAsset previousPipeline;
    private UniversalRenderPipelineAsset runtimePipeline;
    private int previousQualitySamples;

    /// <summary>按显示顺序排列的 MSAA 采样数，单采样即关闭。</summary>
    internal static IReadOnlyList<int> AntiAliasingLevels { get; } = Array.AsReadOnly(new[] { 1, 2, 4, 8 });

    /// <summary>矿场相机实际采用的采样档位。</summary>
    internal int AntiAliasing { get; private set; } = 1;

    /// <summary>当前设备和渲染器允许的最高档位。</summary>
    internal int SupportedAntiAliasing { get; private set; } = 1;

    /// <summary>有效偏好按设备上限降档，损坏的偏好或未知的设备能力使用单采样。</summary>
    internal static int ResolveAntiAliasing(int requested, int supported) =>
        requested is 2 or 4 or 8 && supported is 2 or 4 or 8 ? Math.Min(requested, supported) : 1;

    /// <summary>按 URP 正交相机实际使用的 LDR 颜色、深度模板和解析能力查询设备上限。</summary>
    private static int ProbeAntiAliasing(Camera camera)
    {
        if (!SystemInfo.supportsStoreAndResolveAction ||
            GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset pipeline) return 1;
        var renderer = camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)
            ? data.scriptableRenderer : pipeline.GetRenderer(-1);
        if (renderer == null || !renderer.supportedRenderingFeatures.msaa) return 1;
        var descriptor = new RenderTextureDescriptor(Math.Max(1, Screen.width), Math.Max(1, Screen.height))
        {
            graphicsFormat = SystemInfo.GetGraphicsFormat(DefaultFormat.LDR),
            depthStencilFormat = SystemInfo.GetGraphicsFormat(DefaultFormat.DepthStencil),
            msaaSamples = 8
        };
        return ResolveAntiAliasing(8, SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor));
    }

    /// <summary>记录进场前的相机状态。窗口创建前及编辑器中使用普通背景。</summary>
    internal void InitializeAntiAliasing(Camera camera)
    {
        if (worldCamera || !Application.isPlaying) return;
        worldCamera = camera;
        previousAllowMSAA = camera.allowMSAA;
        previousBackground = camera.backgroundColor;
        camera.backgroundColor = PreviewBackground;
        SupportedAntiAliasing = ProbeAntiAliasing(camera);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // 保留无需打开设置页即可重置本机采样档位的入口。
        if (Array.Exists(Environment.GetCommandLineArgs(),
                arg => string.Equals(arg, "-screenminer-reset-msaa", StringComparison.OrdinalIgnoreCase)))
        {
            PlayerPrefs.DeleteKey(AntiAliasingPreference);
            PlayerPrefs.Save();
        }
#endif
        ApplyAntiAliasing(PlayerPrefs.GetInt(AntiAliasingPreference, 1));
    }

    /// <summary>仅保存玩家主动选择且能生效的档位，设备降级不覆盖原偏好。</summary>
    internal void SetAntiAliasing(int samples)
    {
        if (!worldCamera || !Application.isPlaying || samples == AntiAliasing ||
            ResolveAntiAliasing(samples, SupportedAntiAliasing) != samples) return;
        ApplyAntiAliasing(samples);
        if (AntiAliasing != samples) return;
        PlayerPrefs.SetInt(AntiAliasingPreference, samples);
        PlayerPrefs.Save();
    }

    /// <summary>只调整相机和临时 URP 副本的采样，保持窗口透明方式与清屏色不变。</summary>
    private void ApplyAntiAliasing(int requested)
    {
        int samples = ResolveAntiAliasing(requested, SupportedAntiAliasing);
        if (samples > 1)
        {
            if (!runtimePipeline)
            {
                previousPipeline = QualitySettings.renderPipeline;
                previousQualitySamples = QualitySettings.antiAliasing;
                runtimePipeline = UnityEngine.Object.Instantiate((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline);
                runtimePipeline.hideFlags = HideFlags.HideAndDontSave;
                runtimePipeline.msaaSampleCount = samples;
                QualitySettings.renderPipeline = runtimePipeline;
            }
            else runtimePipeline.msaaSampleCount = samples;
        }
        else ReleasePipeline();
        worldCamera.allowMSAA = samples > 1;
        AntiAliasing = samples;
    }

    /// <summary>只还原本场景仍持有的质量覆盖，不改项目中的管线资源或覆盖外部新设置。</summary>
    private void ReleasePipeline()
    {
        if (!runtimePipeline) return;
        if (QualitySettings.renderPipeline == runtimePipeline)
        {
            QualitySettings.renderPipeline = previousPipeline;
            if (QualitySettings.antiAliasing != previousQualitySamples)
                QualitySettings.antiAliasing = previousQualitySamples;
        }
        UnityEngine.Object.Destroy(runtimePipeline);
        runtimePipeline = null;
    }
    #endregion

    #region 窗口生命周期
    /// <summary>所有采样档位都以不透明纯黑清屏，只有 RGB 全零的像素让出桌面。</summary>
    internal static Color ColorKeyBackground => Color.black;

    /// <summary>恢复本机屏幕选择，启用纯黑色键并监听显示器连接和工作区变化。</summary>
    internal async UniTaskVoid Open(GTaskCancel lifetime)
    {
        await GTask.WaitFrame(lifetime);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        IntPtr handle = GetActiveWindow();
        if (handle == IntPtr.Zero)
        {
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            handle = process.MainWindowHandle;
        }
        if (handle == IntPtr.Zero || GetWindowThreadProcessId(handle, out uint pid) == 0 || pid != GetCurrentProcessId())
        {
            Debug.LogWarning("未找到矿场窗口，保留普通游戏视图。");
            return;
        }
        if (!DesktopDisplays.Read(screens)) return;
        int index = DesktopDisplays.Select(screens, PlayerPrefs.GetString(DisplayPreference),
            MonitorFromWindow(handle, 2), false);
        var target = screens[index];
        if (Screen.fullScreenMode != FullScreenMode.Windowed)
        {
            Screen.SetResolution(target.Work.width, target.Work.height, FullScreenMode.Windowed);
            await GTask.WaitFrames(3, lifetime);
        }
        if (!IsWindow(handle) || !GetWindowRect(handle, out initialBounds)) return;
        window = handle;
        initialStyle = GetWindowLong(window, Style);
        initialExtended = GetWindowLong(window, Extended);
        SetWindowLong(window, Style, (initialStyle & ~Decorations) | Popup);
        // 此窗口的逐像素合成会把桌面颜色加到不透明前景上，固定用色键避免依赖交换链 Alpha。
        if (!ApplyWindowStyle() || !SetLayeredWindowAttributes(window, 0, 255, LwaColorKey) || !Place(target))
        {
            RestoreWindow();
            Debug.LogWarning("无法开启透明桌面，已恢复普通窗口。");
            return;
        }
        worldCamera.backgroundColor = ColorKeyBackground;
        Current = target;
        DisplayCount = screens.Count;
        DisplayChanged?.Invoke();
        while (!lifetime.IsCancel && window != IntPtr.Zero)
        {
            await GTask.WaitReal(2f, lifetime);
            if (window == IntPtr.Zero || !IsWindow(window)) return;
            if (IsIconic(window)) continue;
            var before = Current;
            int count = DisplayCount;
            if (!RefreshDisplays(false)) continue;
            if (count == DisplayCount && before.Device == Current.Device && before.Bounds == Current.Bounds &&
                before.Primary == Current.Primary) continue;
            SwitchFailed = false;
            DisplayChanged?.Invoke();
        }
#endif
    }

    /// <summary>失焦后也能判断指针是否返回游戏区域，按钮输入仍由 InputSystem 派发。</summary>
    internal bool Pointer(out Vector2 point)
    {
        point = default;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if (window == IntPtr.Zero || !GetCursorPos(out Point p) || !ScreenToClient(window, ref p) ||
            !GetClientRect(window, out Bounds client) || client.Right <= 0 || client.Bottom <= 0) return false;
        point = new Vector2(p.X * (float)Screen.width / client.Right, Screen.height - p.Y * (float)Screen.height / client.Bottom);
        return true;
#else
        return false;
#endif
    }

    /// <summary>命中区切换时只改变穿透状态，失败时退回普通窗口，避免置顶窗口拦截桌面。</summary>
    internal void Interactive(bool active)
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if (window == IntPtr.Zero || interactive == active) return;
        interactive = active;
        if (ApplyWindowStyle()) return;
        RestoreWindow();
        worldCamera.backgroundColor = PreviewBackground;
        Debug.LogWarning("无法切换桌面穿透，已恢复普通窗口。");
        DisplayChanged?.Invoke();
#endif
    }

    /// <summary>退出场景时还原进入前的帧率、垂直同步、渲染管线、相机及窗口状态。</summary>
    public void Dispose()
    {
        if (frameRateInitialized)
        {
            Application.targetFrameRate = previousTarget;
            QualitySettings.vSyncCount = previousVSync;
            frameRateInitialized = false;
        }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        RestoreWindow();
#endif
        ReleasePipeline();
        if (worldCamera)
        {
            worldCamera.allowMSAA = previousAllowMSAA;
            worldCamera.backgroundColor = previousBackground;
        }
        worldCamera = null;
    }
    #endregion

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    #region 桌面透明合成
    /// <summary>始终保留色键所需的分层样式，空白处额外开启鼠标穿透，写入后读回核对。</summary>
    private bool ApplyWindowStyle()
    {
        const int mask = Layered | Transparent;
        int flags = interactive ? Layered : Layered | Transparent;
        int style = GetWindowLong(window, Extended);
        if ((style & mask) == flags) return true;
        SetWindowLong(window, Extended, (style & ~mask) | flags);
        return (GetWindowLong(window, Extended) & mask) == flags;
    }
    #endregion

    #region 放置与热插拔
    private const string DisplayPreference = "ScreenMiner.DesktopDisplay";
    private readonly List<DesktopDisplay> screens = new();

    /// <summary>还原窗口边框、层级及尺寸，透明模式失败时仍保留本机帧率设置。</summary>
    private void RestoreWindow()
    {
        IntPtr handle = window;
        window = IntPtr.Zero;
        DisplayCount = 0;
        Current = default;
        if (handle == IntPtr.Zero || !IsWindow(handle)) return;
        SetWindowLong(handle, Extended, initialExtended);
        SetWindowLong(handle, Style, initialStyle);
        SetWindowPos(handle, new IntPtr((initialExtended & 8) != 0 ? -1 : -2), initialBounds.Left, initialBounds.Top,
            initialBounds.Right - initialBounds.Left, initialBounds.Bottom - initialBounds.Top, FrameChanged);
    }

    /// <summary>重新查询设备，拔掉当前屏幕后回主屏，保留原有偏好以便下次启动恢复。</summary>
    private bool RefreshDisplays(bool next)
    {
        if (!DesktopDisplays.Read(screens)) return false;
        int index = DesktopDisplays.Select(screens, Current.Device, MonitorFromWindow(window, 2), next);
        var target = screens[index];
        if (!Aligned(target.Work) && !Place(target))
        {
            if (next && screens.Exists(screen => screen.Device == Current.Device)) Place(Current);
            return false;
        }
        DisplayCount = screens.Count;
        Current = target;
        return true;
    }

    /// <summary>按工作区的四条边检查窗口位置，同分辨率的两块屏也能区分。</summary>
    private bool Aligned(RectInt area) =>
        GetWindowRect(window, out var bounds) && bounds.Left == area.x && bounds.Top == area.y &&
        bounds.Right == area.xMax && bounds.Bottom == area.yMax;

    /// <summary>使用目标屏的工作区移动同一透明窗口，跨 DPI 后再次校准系统调整过的边界。</summary>
    private bool Place(DesktopDisplay target)
    {
        var area = target.Work;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (!SetWindowPos(window, new IntPtr(-1), area.x, area.y, area.width, area.height, FrameChanged))
                return false;
            if (Aligned(area)) return true;
        }
        return MonitorFromWindow(window, 2) == target.Handle;
    }
    #endregion

    #region Win32 窗口接口
    private const int Style = -16, Extended = -20;
    private const uint LwaColorKey = 1;
    private const int Layered = 0x80000, Transparent = 0x20, FrameChanged = 0x30;
    private const int Popup = unchecked((int)0x80000000), Decorations = 0x00CF0000;
    private IntPtr window;
    private int initialStyle, initialExtended;
    private bool interactive = true;
    private Bounds initialBounds;

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { internal int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds { internal int Left, Top, Right, Bottom; }

    /// <summary>查询本线程的活动窗口。</summary>
    [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
    /// <summary>读取游戏自身的进程编号。</summary>
    [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
    /// <summary>确认窗口归属进程。</summary>
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint id);
    /// <summary>确认句柄仍然有效。</summary>
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr handle);
    /// <summary>查找窗口所在显示器。</summary>
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr handle, int flags);
    /// <summary>最小化期间不调整窗口，避免打扰用户。</summary>
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr handle);
    /// <summary>读取本程序窗口样式。</summary>
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr handle, int index);
    /// <summary>设置本程序窗口样式。</summary>
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr handle, int index, int value);
    /// <summary>设置色键透明。</summary>
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr handle, uint key, byte alpha, uint flags);
    /// <summary>调整本程序窗口位置和层级。</summary>
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr handle, IntPtr order, int x, int y, int width, int height, uint flags);
    /// <summary>获取窗口外框。</summary>
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr handle, out Bounds bounds);
    /// <summary>获取绘制区域尺寸。</summary>
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr handle, out Bounds bounds);
    /// <summary>读取桌面指针位置。</summary>
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    /// <summary>换算到游戏工作区坐标。</summary>
    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr handle, ref Point point);
    #endregion
#endif
}
