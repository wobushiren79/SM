using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System.Runtime.InteropServices;
#endif

/// <summary>Windows 虚拟桌面上的单个屏幕。保留带符号的左上坐标，工作区不包含任务栏。</summary>
internal readonly struct DesktopDisplay
{
    internal readonly IntPtr Handle;
    internal readonly string Device;
    internal readonly int Number;
    internal readonly bool Primary;
    internal readonly RectInt Bounds, Work;

    /// <summary>从设备名末尾提取显示编号。窗口定位使用完整的设备名和工作区。</summary>
    internal DesktopDisplay(IntPtr handle, string device, bool primary, RectInt bounds, RectInt work)
    {
        Handle = handle;
        Device = device;
        Primary = primary;
        Bounds = bounds;
        Work = work;
        int start = device.Length;
        while (start > 0 && char.IsDigit(device[start - 1])) --start;
        Number = int.TryParse(device.Substring(start), out int number) ? number : 0;
    }
}

/// <summary>只读枚举显示器，把开局恢复、循环切换和断开回退共用的选择规则与窗口移动分开。</summary>
internal static class DesktopDisplays
{
    #region 显示器选择
    /// <summary>按设备编号排序，不依赖系统回调顺序；无编号的显示器按设备名排序。</summary>
    internal static int Compare(DesktopDisplay a, DesktopDisplay b)
    {
        int order = a.Number.CompareTo(b.Number);
        return order != 0 ? order : string.CompareOrdinal(a.Device, b.Device);
    }

    /// <summary>首次使用窗口所在屏，有偏好时按设备名恢复，设备已断开则优先主屏。</summary>
    internal static int Select(List<DesktopDisplay> screens, string device, IntPtr current, bool next)
    {
        if (screens.Count == 0) return -1;
        int primary = 0;
        for (int i = 0; i < screens.Count; ++i)
        {
            var screen = screens[i];
            if (screen.Primary) primary = i;
            bool match = string.IsNullOrEmpty(device) ? screen.Handle == current : screen.Device == device;
            if (match) return next ? (i + 1) % screens.Count : i;
        }
        return primary;
    }
    #endregion

#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
    #region Windows 显示器枚举
    /// <summary>只收集有效工作区，重复的镜像区域只保留一次。</summary>
    internal static bool Read(List<DesktopDisplay> screens)
    {
        screens.Clear();
        var state = GCHandle.Alloc(screens);
        try
        {
            if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, Collect, GCHandle.ToIntPtr(state))) return false;
            screens.Sort(Compare);
            return screens.Count > 0;
        }
        finally
        {
            state.Free();
        }
    }

    /// <summary>记录屏幕尺寸与工作区，静态回调兼容 Windows AOT 构建。</summary>
    [AOT.MonoPInvokeCallback(typeof(MonitorCallback))]
    private static bool Collect(IntPtr handle, IntPtr dc, IntPtr rect, IntPtr state)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(handle, ref info) || string.IsNullOrEmpty(info.Device)) return true;
        var work = info.Work.Rect;
        if (work.width <= 0 || work.height <= 0) return true;
        var display = new DesktopDisplay(handle, info.Device, (info.Flags & 1) != 0, info.Monitor.Rect, work);
        var items = (List<DesktopDisplay>)GCHandle.FromIntPtr(state).Target;
        for (int i = 0; i < items.Count; ++i)
        {
            if (items[i].Bounds != display.Bounds) continue;
            if (display.Primary) items[i] = display;
            return true;
        }
        items.Add(display);
        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        internal int Left, Top, Right, Bottom;
        /// <summary>转换为顶部原点的矩形，保留位于主屏左方或上方的负坐标。</summary>
        internal RectInt Rect => new RectInt(Left, Top, Right - Left, Bottom - Top);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        internal int Size;
        internal NativeRect Monitor, Work;
        internal uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string Device;
    }

    /// <summary>每个虚拟桌面区域对应一次回调。</summary>
    private delegate bool MonitorCallback(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr state);
    /// <summary>枚举当前桌面全部显示区域。</summary>
    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback callback, IntPtr state);
    /// <summary>读取 MONITORINFOEXW 的工作区、主屏标记和设备名。</summary>
    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);
    #endregion
#endif
}
