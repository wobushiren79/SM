using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>管理本机目标帧率及 Windows 独立版的桌面窗口。编辑器和其他平台保留普通游戏视图。</summary>
internal sealed class DesktopOverlay : IDisposable
{
    #region 屏幕选择
    /// <summary>当前窗口实际使用的显示器。</summary>
    internal DesktopDisplay Current { get; private set; }
    /// <summary>可切换的独立显示区域数量。编辑器和非 Windows 平台为零。</summary>
    internal int DisplayCount { get; private set; }
    /// <summary>上次切换未成功时，保留当前屏幕供用户重试。</summary>
    internal bool SwitchFailed { get; private set; }
    /// <summary>切换完成或显示器布局变化后刷新设置页。</summary>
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

    #region 窗口生命周期
    /// <summary>先切到窗口模式，再恢复本机屏幕选择，监听显示器连接和工作区变化。</summary>
    internal async UniTaskVoid Open(Camera camera, GTaskCancel lifetime)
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
        SetWindowLong(window, Extended, initialExtended | Layered);
        // 纯黑作为透明键。界面与像素描边使用有色深灰，避免误穿透。
        if (!SetLayeredWindowAttributes(window, 0, 255, 1) || !Place(target))
        {
            RestoreWindow();
            Debug.LogWarning("无法开启透明桌面，已恢复窗口模式。");
            return;
        }
        camera.backgroundColor = Color.black;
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

    /// <summary>仅在命中区切换时修改穿透标记，保留被系统或引擎设置的其他样式。</summary>
    internal void Interactive(bool active)
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if (window == IntPtr.Zero || interactive == active) return;
        interactive = active;
        int value = GetWindowLong(window, Extended);
        SetWindowLong(window, Extended, active ? value & ~Transparent : value | Transparent);
#endif
    }

    /// <summary>退出场景时还原进入前的目标帧率、垂直同步和窗口状态。</summary>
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
    }
    #endregion

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    #region 放置与热插拔
    private const string DisplayPreference = "ScreenMiner.DesktopDisplay";
    private readonly List<DesktopDisplay> screens = new();

    /// <summary>还原窗口边框、层级及尺寸，透明模式失败时仍保留本机帧率设置。</summary>
    private void RestoreWindow()
    {
        IntPtr handle = window;
        window = IntPtr.Zero;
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
