using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>在编辑态检查帧率、抗锯齿、离屏边缘和色键底色，不操作桌面窗口、玩家偏好或质量资产。</summary>
public static class MineRenderTests
{
    #region 编辑态入口
    /// <summary>验证设置页档位和回退逻辑，逐档对照边缘覆盖率、装备和界面颜色。</summary>
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑态验证渲染设置");
        CheckFrameRates();
        CheckAntiAliasing();
        return $"六档手动帧率、四档抗锯齿、默认值与回退通过。{CheckCoverage()}";
    }
    #endregion

    #region 档位与回退
    /// <summary>核对手动帧率的顺序、初始值和无效偏好的回退结果。</summary>
    private static void CheckFrameRates()
    {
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
    }

    /// <summary>用生产校验方法核对输入档位与预期目标帧率。</summary>
    private static void Check(int fps, int expected)
    {
        int actual = DesktopOverlay.NormalizeFrameRate(fps);
        if (actual != expected) throw new InvalidOperationException($"输入 {fps} 应得到 {expected}，实际为 {actual}");
    }

    /// <summary>交叉检查所有采样请求与设备上限，两侧出现非法档位均应回退到单采样。</summary>
    private static void CheckAntiAliasing()
    {
        int[] expected = { 1, 2, 4, 8 };
        var levels = DesktopOverlay.AntiAliasingLevels;
        if (levels.Count != expected.Length) throw new InvalidOperationException($"抗锯齿档位数量异常，实际为 {levels.Count}");
        if (new DesktopOverlay().AntiAliasing != 1) throw new InvalidOperationException("抗锯齿应默认关闭");
        for (int i = 0; i < expected.Length; ++i)
            if (levels[i] != expected[i])
                throw new InvalidOperationException($"抗锯齿第 {i + 1} 档应为 {expected[i]}，实际为 {levels[i]}");

        int[] inputs = { int.MinValue, -1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 16, int.MaxValue };
        foreach (int requested in inputs)
        foreach (int supported in inputs)
        {
            bool valid = Array.IndexOf(expected, requested) >= 0 && Array.IndexOf(expected, supported) >= 0;
            int wanted = valid ? Math.Min(requested, supported) : 1;
            int actual = DesktopOverlay.ResolveAntiAliasing(requested, supported);
            if (actual != wanted)
                throw new InvalidOperationException($"请求 {requested}×、设备上限 {supported}× 应得到 {wanted}×，实际为 {actual}×");
        }
    }
    #endregion

    #region 离屏采样
    private const int Size = 32;
    private const int Center = Size / 2 * Size + Size / 2;

    /// <summary>用同一斜边逐档检查透明底覆盖率和实际色键背景上的装备、界面颜色。</summary>
    private static string CheckCoverage()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32))
            return "无可用的 ARGB32 图形设备，跳过离屏对照。";
        var desc = new RenderTextureDescriptor(Size, Size, RenderTextureFormat.ARGB32, 24);
        var shader = LoadResourcesUtil.SyncLoadData<Shader>("MineGear");
        if (!shader || !shader.isSupported) throw new InvalidOperationException("缺少可用的装备着色器");
        var previous = RenderTexture.active;
        bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
        var mesh = new Mesh();
        var gear = new Material(shader);
        var ui = new Material(Canvas.GetDefaultCanvasMaterial()) { color = new Color32(0x56, 0x66, 0x81, 255) };
        var pixels = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        var resolved = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            mesh.vertices = new[] { new Vector3(4, 4), new Vector3(9, 27), new Vector3(28, 7) };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back };
            mesh.colors = new[] { Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2, 2, 1, 0 };
            gear.SetColor("_Metal", new Color32(208, 128, 37, 0));
            gear.SetColor("_Leather", Color.clear);
            gear.SetColor("_Trim", Color.clear);
            var counts = new List<string>();
            Color32 gearReference = default, uiReference = default;
            foreach (int samples in DesktopOverlay.AntiAliasingLevels)
            {
                desc.msaaSamples = samples;
                if (samples > 1 && SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc) != samples) continue;
                var clear = DrawTriangle(desc, mesh, gear, resolved, pixels, Color.clear);
                int partial = 0;
                foreach (var color in clear)
                    if (color.a > 0 && color.a < 255) ++partial;
                if (clear[0].a != 0 || clear[Center].a != 255 || (partial > 0) != (samples > 1))
                    throw new InvalidOperationException($"{samples}× 透明底覆盖异常，斜边半覆盖像素为 {partial} 个");
                counts.Add($"{samples}× {partial} 个");
                var metal = DrawTriangle(desc, mesh, gear, resolved, pixels, DesktopOverlay.ColorKeyBackground);
                var steel = DrawTriangle(desc, mesh, ui, resolved, pixels, DesktopOverlay.ColorKeyBackground);
                CheckColorKey(samples, "装备", metal, ref gearReference);
                CheckColorKey(samples, "界面", steel, ref uiReference);
            }
            if (counts.Count == 1) return "1× 色键颜色通过，设备不支持 ARGB32 多重采样，跳过多档对照。";
            return $"离屏斜边半覆盖像素为 {string.Join("、", counts)}。色键底色、装备和界面颜色一致。";
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = asyncCompilation;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(resolved);
            Object.DestroyImmediate(pixels);
            Object.DestroyImmediate(ui);
            Object.DestroyImmediate(gear);
            Object.DestroyImmediate(mesh);
        }
    }

    /// <summary>检查纯黑不透明背景、内部与单采样的色差和黑底斜边的中间色。</summary>
    private static void CheckColorKey(int samples, string label, Color32[] colors, ref Color32 reference)
    {
        var center = colors[Center];
        if (!colors[0].Equals((Color32)Color.black) || Array.Exists(colors, c => c.a != 255))
            throw new InvalidOperationException($"{samples}× {label}未保留不透明纯黑色键背景");
        if (samples == 1) reference = center;
        if (center.g == 0 || center.r == center.b || Math.Abs(center.r - reference.r) > 2 ||
            Math.Abs(center.g - reference.g) > 2 || Math.Abs(center.b - reference.b) > 2)
            throw new InvalidOperationException($"{samples}× {label}内部颜色异常，1× 为 {reference}，实际为 {center}");
        if (samples > 1 && !Array.Exists(colors, c => c.g > 0 && c.g < center.g - 2))
            throw new InvalidOperationException($"{samples}× {label}在色键底上未产生斜边中间色");
    }

    /// <summary>按指定底色绘制不透明三角形，按原尺寸解析到单采样纹理并读回像素。</summary>
    private static Color32[] DrawTriangle(RenderTextureDescriptor desc, Mesh mesh, Material material,
        RenderTexture resolved, Texture2D pixels, Color background)
    {
        using var cmd = new CommandBuffer();
        var target = RenderTexture.GetTemporary(desc);
        try
        {
            target.filterMode = FilterMode.Point;
            cmd.SetRenderTarget(target);
            cmd.ClearRenderTarget(true, true, background);
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0, Size, 0, Size, -5, 5));
            cmd.DrawMesh(mesh, Matrix4x4.identity, material, 0, 0);
            cmd.Blit(target, resolved);
            Graphics.ExecuteCommandBuffer(cmd);
            RenderTexture.active = resolved;
            pixels.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
            return pixels.GetPixels32();
        }
        finally
        {
            RenderTexture.ReleaseTemporary(target);
        }
    }
    #endregion
}
