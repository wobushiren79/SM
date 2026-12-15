using System;
using UnityEditor;

/// <summary>在内存中检查手动帧率档位，不访问真实窗口、本机偏好或玩家存档。</summary>
public static class MineRenderTests
{
    #region 编辑态入口
    /// <summary>核对设置页的档位顺序、初始值和无效偏好的回退结果。</summary>
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑态验证帧率档位");
        int[] expected = { 15, 20, 30, 45, 60, 120 };
        var rates = DesktopOverlay.FrameRates;
        if (rates.Count != expected.Length) throw new InvalidOperationException($"帧率档位数量异常，实际为 {rates.Count}");
        if (new DesktopOverlay().FrameRate != 60) throw new InvalidOperationException("默认帧率应为 60");
        for (int i = 0; i < expected.Length; ++i)
        {
            if (rates[i] != expected[i])
                throw new InvalidOperationException($"帧率第 {i + 1} 档应为 {expected[i]}，实际为 {rates[i]}");
            Check(rates[i], expected[i]);
        }
        foreach (int fps in new[] { int.MinValue, -1, 0, 10, 14, 24, 59, 61, 90, 121, int.MaxValue })
            Check(fps, 60);
        return "六档手动帧率顺序、默认 60 帧及无效偏好回退通过。";
    }

    /// <summary>用生产校验方法核对输入档位与预期目标帧率。</summary>
    private static void Check(int fps, int expected)
    {
        int actual = DesktopOverlay.NormalizeFrameRate(fps);
        if (actual != expected) throw new InvalidOperationException($"输入 {fps} 应得到 {expected}，实际为 {actual}");
    }
    #endregion
}
