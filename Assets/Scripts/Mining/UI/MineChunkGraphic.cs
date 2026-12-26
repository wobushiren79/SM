using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

/// <summary>地面和空中各用一张网格，按世界列表的前后顺序绘制整层矿块。</summary>
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class MineChunkGraphic : MaskableGraphic
{
    #region 图集与采样
    private readonly Vector4[] uvs = new Vector4[WorkerGear.OreTiers];
    private Texture atlas;
    private Mesh geometry;
    private Vector3[] vertices = System.Array.Empty<Vector3>();
    private Vector2[] coords;
    private Color32[] colors;
    private int[] triangles;
    private float[] offsets;
    private int[] tiers;
    private int? layout;
    private float width;
    private int count;
    private readonly List<int> fading = new();
    private bool positionsDirty, uvsDirty, colorsDirty;

    /// <summary>用矿场共用的像素图集采样所有矿级。</summary>
    public override Texture mainTexture => atlas ? atlas : base.mainTexture;

    /// <summary>缓存各矿级的完整切片范围，点击仍由矿场按实际坐标判断。</summary>
    internal void Initialize(MinePixels pixels)
    {
        raycastTarget = false;
        atlas = pixels.Chunk(1).texture;
        for (int i = 0; i < uvs.Length; ++i)
            uvs[i] = DataUtility.GetOuterUV(pixels.Chunk(i + 1));
        SetMaterialDirty();
        SetVerticesDirty();
    }

    /// <summary>传入地面布局版本时复用原槽位的落点，不传时逐帧采样空中旋转。缓存不持有矿块。</summary>
    internal void Sample(List<MineWorld.Chunk> chunks, float size, int? groundLayout = null)
    {
        if (count == 0 && chunks.Count == 0) return;
        bool moving = !groundLayout.HasValue;
        // 恢复退出淡出的槽位，包括缩短后的尾部，避免再次扩展时继承旧透明度。
        foreach (int index in fading)
            if (moving || index >= chunks.Count || !chunks[index].Fading) SetAlpha(index, 255);
        fading.Clear();
        int previous = count;
        count = chunks.Count;
        if (count * 4 > vertices.Length)
        {
            Reserve(Mathf.NextPowerOfTwo(count));
            previous = 0;
        }
        bool reposition = moving || layout != groundLayout || width != size;
        layout = groundLayout;
        width = size;
        float half = size * 0.5f;
        float x = half, y = 0f;
        for (int i = 0; i < count; ++i)
        {
            var chunk = chunks[i];
            int first = i * 4;
            if (i >= previous || tiers[i] != chunk.Tier)
            {
                tiers[i] = chunk.Tier;
                var uv = uvs[chunk.Tier - 1];
                coords[first] = new Vector2(uv.x, uv.y);
                coords[first + 1] = new Vector2(uv.x, uv.w);
                coords[first + 2] = new Vector2(uv.z, uv.w);
                coords[first + 3] = new Vector2(uv.z, uv.y);
                uvsDirty = true;
            }
            if (!moving && chunk.Fading)
            {
                fading.Add(i);
                SetAlpha(i, Alpha(chunk));
            }
            if (moving)
            {
                float angle = Rotation(chunk) * Mathf.Deg2Rad;
                x = Mathf.Cos(angle) * half;
                y = Mathf.Sin(angle) * half;
            }
            else
            {
                if (!reposition && i < previous && offsets[i] == chunk.GroundOffset) continue;
                offsets[i] = chunk.GroundOffset;
            }
            var center = chunk.Position;
            // 绕中心旋转，向右的半边为 (x, y)，向上的半边为 (-y, x)。
            float a = x - y, b = x + y;
            vertices[first] = new Vector3(center.x - a, center.y - b);
            vertices[first + 1] = new Vector3(center.x - b, center.y + a);
            vertices[first + 2] = new Vector3(center.x + a, center.y + b);
            vertices[first + 3] = new Vector3(center.x + b, center.y - a);
            positionsDirty = true;
        }
        if (previous != count || positionsDirty || uvsDirty || colorsDirty) SetVerticesDirty();
    }

    /// <summary>地面层次未变时只更新正在消失的四边形，跳过相同透明度的帧。</summary>
    internal void UpdateFade(List<MineWorld.Chunk> chunks)
    {
        foreach (int index in fading) SetAlpha(index, Alpha(chunks[index]));
        if (colorsDirty) SetVerticesDirty();
    }

    /// <summary>将地面矿块剩余的不透明度转换为顶点颜色精度。</summary>
    private static byte Alpha(MineWorld.Chunk chunk) => (byte)Mathf.RoundToInt(chunk.Opacity * 255f);

    /// <summary>保持整块矿四个顶点的透明度一致。</summary>
    private void SetAlpha(int index, byte alpha)
    {
        int first = index * 4;
        if (colors[first].a == alpha) return;
        colors[first] = colors[first + 1] = colors[first + 2] = colors[first + 3] = new Color32(255, 255, 255, alpha);
        colorsDirty = true;
    }

    /// <summary>飞行中每秒顺时针一圈，弹跳时从首次触地的角度缓出转正。</summary>
    private static float Rotation(MineWorld.Chunk chunk)
    {
        if (chunk.State != MineWorld.Travel.Bouncing) return -360f * chunk.Time;
        float t = (chunk.Time - chunk.Duration) / MineWorld.SettleTime;
        return Mathf.LerpAngle(-360f * chunk.Duration, 0f, t * (2f - t));
    }
    #endregion

    #region 网格绘制
    /// <summary>超过容量时扩充数组，预建索引并将所有顶点初始化为不透明白色。</summary>
    private void Reserve(int capacity)
    {
        offsets = new float[capacity];
        tiers = new int[capacity];
        vertices = new Vector3[capacity * 4];
        coords = new Vector2[vertices.Length];
        colors = new Color32[vertices.Length];
        System.Array.Fill(colors, new Color32(255, 255, 255, 255));
        triangles = new int[capacity * 6];
        for (int i = 0; i < capacity; ++i)
        {
            int t = i * 6, v = i * 4;
            triangles[t] = triangles[t + 3] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
        }
    }

    /// <summary>位置、图集和颜色按需提交，数量相同时复用索引。转空只需解除上次的画布网格。</summary>
    protected override void UpdateGeometry()
    {
        if (count == 0)
        {
            canvasRenderer.SetMesh(null);
            return;
        }
        if (!geometry)
        {
            geometry = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            geometry.MarkDynamic();
        }
        int length = count * 4;
        bool resized = geometry.vertexCount != length;
        if (resized)
        {
            geometry.Clear();
            if (length > ushort.MaxValue) geometry.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }
        if (resized || positionsDirty) geometry.SetVertices(vertices, 0, length);
        if (resized || uvsDirty) geometry.SetUVs(0, coords, 0, length);
        if (resized) geometry.SetTriangles(triangles, 0, count * 6, 0, false);
        if (resized || positionsDirty) geometry.RecalculateBounds();
        if (resized || colorsDirty) geometry.SetColors(colors, 0, length);
        positionsDirty = uvsDirty = colorsDirty = false;
        canvasRenderer.SetMesh(geometry);
    }

    /// <summary>图层随矿场卸载时回收本层的动态网格，图集由矿场入口持有。</summary>
    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (!geometry) return;
        if (Application.isPlaying) Destroy(geometry);
        else DestroyImmediate(geometry);
    }
    #endregion
}
