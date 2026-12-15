using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>在隔离的编辑器预览中验证矿石碎屑，只有测试会从 GPU 读取像素。</summary>
public static class MineSparkGraphicTests
{
    #region 编辑态入口
    /// <summary>检查着色器编译、空闲、慢帧、连续发射、关闭特效及停用回收。</summary>
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请在编辑态验证矿石碎屑");
        var shader = LoadResourcesUtil.SyncLoadData<Shader>("MineSparkDraw");
        var compute = LoadResourcesUtil.SyncLoadData<ComputeShader>("MineSparkMotion");
        if (!shader || !compute) throw new InvalidOperationException("缺少矿石碎屑着色器");
        foreach (var message in ShaderUtil.GetShaderMessages(shader))
            if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                throw new InvalidOperationException(message.message);
        foreach (var message in ShaderUtil.GetComputeShaderMessages(compute))
            if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                throw new InvalidOperationException(message.message);

        var preview = EditorSceneManager.NewPreviewScene();
        GameObject root = null;
        bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            root = EditorUtility.CreateGameObjectWithHideFlags("碎屑预览", HideFlags.HideAndDontSave,
                typeof(RectTransform), typeof(CanvasRenderer));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
            var rect = (RectTransform)root.transform;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(512, 256);
            var sparks = root.AddComponent<MineSparkGraphic>();
            if (sparks.raycastTarget) throw new InvalidOperationException("碎屑拦截了鼠标");
            bool gpu = SystemInfo.supportsComputeShaders && SystemInfo.maxComputeBufferInputsVertex > 0 &&
                shader.isSupported && compute.IsSupported(compute.FindKernel("Scatter"));
            Verify(sparks, gpu);
            if (gpu)
            {
                // 模拟设备无计算能力时的初始化结果，覆盖精简网格的完整生命周期。
                typeof(MineSparkGraphic).GetField("initialized", System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance).SetValue(sparks, true);
                Verify(sparks, false);
            }
            return gpu ? $"矿石碎屑通过。{SystemInfo.graphicsDeviceType} 离屏像素、精简网格、连击上限、换屏、慢帧、关闭和回收正常。"
                : "设备不支持计算碎屑，精简网格通过。";
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = asyncCompilation;
            if (root) Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    /// <summary>通过实际画布网格检查碎屑从可见到完全清空的生命周期。</summary>
    private static void Verify(MineSparkGraphic sparks, bool gpu)
    {
        CheckMesh(sparks, 0);
        sparks.Emit(new Vector2(92, 66), false);
        sparks.Emit(new Vector2(428, 174), true);
        sparks.Advance(0.5f, true);
        var mesh = CheckMesh(sparks, gpu ? 256 : 12);
        if (gpu)
        {
            if (sparks.material == sparks.defaultMaterial || mesh.bounds.max.x < 512 || mesh.bounds.max.y < 256)
                throw new InvalidOperationException("碎屑未走计算着色器或包围盒不完整");
            CheckPixels(sparks.material, mesh);
        }
        sparks.Advance(0.3f, true);
        CheckMesh(sparks, 0);
        for (int i = 0; i < 80; ++i) sparks.Emit(new Vector2(230, 128), true);
        sparks.Advance(0.01f, true);
        CheckMesh(sparks, gpu ? 256 : 128);
        sparks.Advance(0f, false);
        CheckMesh(sparks, 0);
        sparks.Advance(0f, true);
        CheckMesh(sparks, 0);
        sparks.Emit(Vector2.one, false);
        sparks.Advance(0f, true);
        CheckMesh(sparks, gpu ? 256 : 4);
        sparks.rectTransform.sizeDelta = new Vector2(384, 192);
        CheckMesh(sparks, 0);
        sparks.rectTransform.sizeDelta = new Vector2(512, 256);
        sparks.Emit(Vector2.one, true);
        sparks.Advance(0f, true);
        sparks.gameObject.SetActive(false);
        if (sparks.material != sparks.defaultMaterial) throw new InvalidOperationException("停用后残留专用材质");
        sparks.gameObject.SetActive(true);
        CheckMesh(sparks, 0);
    }

    /// <summary>强制提交本图元的待重建内容，不触发其他画布更新。</summary>
    private static Mesh CheckMesh(MineSparkGraphic sparks, int count)
    {
        sparks.Rebuild(CanvasUpdate.PreRender);
        var mesh = sparks.canvasRenderer.GetMesh();
        if ((mesh ? mesh.vertexCount : 0) != count * 4)
            throw new InvalidOperationException($"碎屑预期 {count * 4} 顶点，实际 {(mesh ? mesh.vertexCount : 0)}");
        return mesh;
    }
    #endregion

    #region 离屏绘制
    /// <summary>把两个不对称的敲击点投到半分辨率画布，检测上下颠倒、错位和整屏误绘。</summary>
    private static void CheckPixels(Material draw, Mesh mesh)
    {
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(256, 128, 0, RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(256, 128, TextureFormat.RGBA32, false);
        // CanvasRenderer 的网格由 UI 底层提交。离屏直接绘制需要一份单独上传的顶点和索引。
        var copy = new Mesh();
        GL.PushMatrix();
        try
        {
            copy.vertices = mesh.vertices;
            copy.uv = mesh.uv;
            copy.colors32 = mesh.colors32;
            copy.triangles = mesh.triangles;
            copy.UploadMeshData(false);
            RenderTexture.active = target;
            GL.Clear(true, true, Color.clear);
            GL.LoadPixelMatrix(0, 256, 0, 128);
            if (!draw.SetPass(0)) throw new InvalidOperationException("碎屑绘制通道不可用");
            Graphics.DrawMeshNow(copy, Matrix4x4.identity);
            pixels.ReadPixels(new Rect(0, 0, 256, 128), 0, 0, false);
            int left = 0, right = 0;
            var data = pixels.GetPixels32();
            for (int i = 0; i < data.Length; ++i)
            {
                if (data[i].a == 0) continue;
                int x = i % 256, y = i / 256;
                if (Math.Abs(x - 46) <= 4 && Math.Abs(y - 33) <= 4) ++left;
                else if (Math.Abs(x - 214) <= 4 && Math.Abs(y - 87) <= 4) ++right;
                else throw new InvalidOperationException($"碎屑出现在意外位置 ({x}, {y})");
            }
            if (left == 0 || right == 0) throw new InvalidOperationException($"敲击或破碎缺少可见像素 {left}, {right}");
        }
        finally
        {
            GL.PopMatrix();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(copy);
            Object.DestroyImmediate(pixels);
        }
    }
    #endregion
}
