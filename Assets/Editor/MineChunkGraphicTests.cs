using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>在编辑器预览场景检查散矿合批后的三角形、图集切片和帧间更新。不访问玩家存档。</summary>
public sealed class MineChunkGraphicTests : MineStepInfoCfg
{
    #region 编辑态入口

    private const int Count = 512;
    private static readonly Vector2[] Corners = { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
    private static readonly int[] Triangles = { 0, 1, 2, 0, 2, 3 };

    /// <summary>临时加载成长表和图集，所有检查结束后释放预览对象并还原原有缓存。</summary>
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("仅支持在编辑态检查散矿合批");
        var original = dicData;
        using var pixels = new MinePixels();
        var preview = EditorSceneManager.NewPreviewScene();
        GameObject root = null;
        try
        {
            var table = LoadResourcesUtil.SyncLoadData<TextAsset>($"JsonText/{fileName}");
            if (!table) throw new InvalidOperationException("找不到矿场成长表");
            InitData(JsonUtil.FromJsonByNet<MineStepInfoBean[]>(table.text));
            root = EditorUtility.CreateGameObjectWithHideFlags("散矿网格测试", HideFlags.HideAndDontSave,
                typeof(RectTransform), typeof(CanvasRenderer));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = rect.pivot = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = new Vector2(1920f, 1080f);
            var graphic = root.AddComponent<MineChunkGraphic>();
            graphic.Initialize(pixels);
            if (graphic.raycastTarget || graphic.mainTexture != pixels.Chunk(1).texture)
                throw new InvalidOperationException("合批图元拦截了输入或未使用矿块图集");

            Verify(graphic, pixels);
            return $"散矿合批通过。已检查 {Count} 块散矿的双层绘制、静止跳帧、拾取、重叠顺序、五级图集、三种尺寸、飞行和弹跳角度、清空及复用。";
        }
        finally
        {
            dicData = original;
            if (root) UnityEngine.Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    #endregion

    #region 网格与快照

    /// <summary>同一图元连续采样地面和空中状态，检查重建前世界变化不会改写已经采样的内容。</summary>
    private static void Verify(MineChunkGraphic graphic, MinePixels pixels)
    {
        var stream = new List<UIVertex>(Count * 6);
        var save = new MineSaveBean { freeDropPositions = true };
        for (int i = 0; i < Count; ++i)
            save.stock.Add(new MineSaveBean.Stock { tier = i % 5 + 1, x = (24f + i / 10 * 31f) / 1920f, count = 1 });
        VerifyLayers(graphic.rectTransform, pixels, save);
        var world = new MineWorld(new MineGame(save), save, 1920f, 1080f, 61);
        foreach (float scale in new[] { 0.5f, 1f, 1.5f })
        {
            world.SetSize(scale);
            var surface = world.Surface();
            if (surface.Count != Count) throw new InvalidOperationException("测试库存意外超过分区可见上限");
            graphic.Sample(surface, world.ChunkWidth, false);
            ReadMesh(graphic, stream, Count);
            for (int i = 0; i < Count; ++i)
                CheckQuad(stream, i, pixels.Chunk(surface[i].Tier), surface[i].Position, world.ChunkWidth, 0f);
        }

        world.SetSize(1f);
        var falling = new MineWorld.Chunk { State = MineWorld.Travel.Falling, Tier = 2, Current = new Vector2(89f, 73f), Time = 0.25f };
        var flying = new MineWorld.Chunk { State = MineWorld.Travel.Flying, Tier = 4, Current = new Vector2(550f, 80f), Time = 0.125f };
        var bounce = new MineWorld.Chunk
        {
            State = MineWorld.Travel.Bouncing, Tier = 3, Landing = world.Surface()[0].Landing,
            GroundOffset = 322f, Duration = 0.25f, Time = 0.4f
        };
        var airborne = new List<MineWorld.Chunk> { falling, flying, bounce };
        graphic.Sample(airborne, world.ChunkWidth, true);
        var sampled = falling.Position;
        falling.Current += Vector2.right * 25f;
        falling.Time = 0.5f;
        falling.Tier = 1;
        airborne.Clear();
        ReadMesh(graphic, stream, 3);
        CheckQuad(stream, 0, pixels.Chunk(2), sampled, world.ChunkWidth, -90f);
        CheckQuad(stream, 1, pixels.Chunk(4), flying.Position, world.ChunkWidth, -45f);
        CheckQuad(stream, 2, pixels.Chunk(3), bounce.Position, world.ChunkWidth, -22.5f);

        graphic.Sample(airborne, world.ChunkWidth, true);
        ReadMesh(graphic, stream, 0);
        airborne.Add(falling);
        graphic.Sample(airborne, world.ChunkWidth, true);
        ReadMesh(graphic, stream, 1);
        CheckQuad(stream, 0, pixels.Chunk(1), falling.Position, world.ChunkWidth, -180f);
    }

    /// <summary>用正式显示层验证同位拾取只移动一块矿，空帧不会重复提交地面和空中几何。</summary>
    private static void VerifyLayers(RectTransform parent, MinePixels pixels, MineSaveBean save)
    {
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1920f, 1080f, 61);
        var layer = (RectTransform)new GameObject("显示层", typeof(RectTransform)).transform;
        layer.SetParent(parent, false);
        layer.sizeDelta = parent.rect.size;
        // 首帧工人尚未出洞，不创建模型或收入飘字。
        var view = new MineView(world, game, pixels, layer, null, layer, null);
        view.Draw(0);
        var batches = layer.GetComponentsInChildren<MineChunkGraphic>();
        var sparks = layer.GetComponentInChildren<MineSparkGraphic>();
        if (batches.Length != 2 || !sparks || sparks.raycastTarget ||
            batches[1].transform.GetSiblingIndex() >= sparks.transform.parent.GetSiblingIndex())
            throw new InvalidOperationException("矿块与前景层级错误");
        foreach (var batch in batches)
        {
            if (batch.transform.childCount != 0 || batch.raycastTarget || batch.rectTransform.rect != parent.rect)
                throw new InvalidOperationException("合批层出现多余对象、输入拦截或坐标偏移");
            batch.Rebuild(CanvasUpdate.PreRender);
        }
        int dirty = 0;
        foreach (var batch in batches) batch.RegisterDirtyVerticesCallback(() => ++dirty);
        view.Draw(0);
        if (dirty != 0) throw new InvalidOperationException("静止帧重复刷新矿块网格");
        if (!world.Pointer(world.Surface()[0].Position, true))
            throw new InvalidOperationException("点击重叠矿块失败");
        view.Draw(0);
        foreach (var batch in batches) batch.Rebuild(CanvasUpdate.PreRender);
        if (batches[0].canvasRenderer.GetMesh().vertexCount != (Count - 1) * 4 ||
            batches[1].canvasRenderer.GetMesh().vertexCount != 4 || world.StockCount != Count)
            throw new InvalidOperationException("拾取时地面、空中与库存数量不符");
    }

    /// <summary>只读画布实际提交的网格，按索引还原三角形并确认缩减和清空后没有残留。</summary>
    private static void ReadMesh(MineChunkGraphic graphic, List<UIVertex> stream, int count)
    {
        graphic.Rebuild(CanvasUpdate.PreRender);
        var mesh = graphic.canvasRenderer.GetMesh();
        stream.Clear();
        if (!mesh)
        {
            if (count == 0) return;
            throw new InvalidOperationException($"预期 {count} 块散矿，画布未提交网格");
        }
        var indices = mesh.triangles;
        if (mesh.vertexCount != count * 4 || indices.Length != count * 6)
            throw new InvalidOperationException($"预期 {count} 块，实际 {mesh.vertexCount} 顶点、{indices.Length} 索引");
        if (count == 0) return;
        var vertices = mesh.vertices;
        var uvs = mesh.uv;
        var colors = mesh.colors32;
        if (uvs.Length != vertices.Length || colors.Length != vertices.Length)
            throw new InvalidOperationException("散矿网格缺少图集坐标或顶点颜色");
        foreach (int i in indices)
            stream.Add(new UIVertex { position = vertices[i], uv0 = uvs[i], color = colors[i] });
    }

    /// <summary>用原图切片和绕中心旋转的四角坐标，按绘制次序独立核对两组三角形。</summary>
    private static void CheckQuad(List<UIVertex> stream, int index, Sprite sprite, Vector2 center, float size, float angle)
    {
        var rect = sprite.rect;
        var rotation = Quaternion.Euler(0f, 0f, angle);
        for (int j = 0; j < Triangles.Length; ++j)
        {
            var corner = Corners[Triangles[j]];
            var point = center + (Vector2)(rotation * ((corner - Vector2.one * 0.5f) * size));
            var pixel = rect.position + Vector2.Scale(rect.size, corner);
            var uv = new Vector2(pixel.x / sprite.texture.width, pixel.y / sprite.texture.height);
            var vertex = stream[index * 6 + j];
            if (((Vector2)vertex.position - point).sqrMagnitude > 1e-6f ||
                ((Vector2)vertex.uv0 - uv).sqrMagnitude > 1e-10f || vertex.color.a != 255)
                throw new InvalidOperationException($"第 {index} 块的三角形顶点 {j} 坐标、角度、透明度或图集切片错误");
        }
    }

    #endregion
}
