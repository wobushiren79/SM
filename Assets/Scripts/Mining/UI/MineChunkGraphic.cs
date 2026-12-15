using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

/// <summary>地面和空中各用一张网格，按世界列表的前后顺序绘制整层矿块。</summary>
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class MineChunkGraphic : MaskableGraphic
{
    #region 图集与采样
    private readonly Vector4[] uvs = new Vector4[5];
    private Texture atlas;
    private Mesh geometry;
    private Vector3[] vertices = System.Array.Empty<Vector3>();
    private Vector2[] coords;
    private Color32[] colors;
    private int[] triangles;
    private int count;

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

    /// <summary>按世界列表顺序直接采样四角和图集坐标。画布延迟提交期间不再读取矿场对象。</summary>
    internal void Sample(List<MineWorld.Chunk> chunks, float size, bool moving)
    {
        if (count == 0 && chunks.Count == 0) return;
        count = chunks.Count;
        if (count * 4 > vertices.Length) Reserve(Mathf.NextPowerOfTwo(count));
        float half = size * 0.5f;
        float x = half, y = 0f;
        for (int i = 0; i < count; ++i)
        {
            var chunk = chunks[i];
            if (moving)
            {
                float angle = Rotation(chunk) * Mathf.Deg2Rad;
                x = Mathf.Cos(angle) * half;
                y = Mathf.Sin(angle) * half;
            }
            var center = chunk.Position;
            int first = i * 4;
            // 绕中心旋转，向右的半边为 (x, y)，向上的半边为 (-y, x)。
            float a = x - y, b = x + y;
            vertices[first] = new Vector3(center.x - a, center.y - b);
            vertices[first + 1] = new Vector3(center.x - b, center.y + a);
            vertices[first + 2] = new Vector3(center.x + a, center.y + b);
            vertices[first + 3] = new Vector3(center.x + b, center.y - a);
            var uv = uvs[chunk.Tier - 1];
            coords[first] = new Vector2(uv.x, uv.y);
            coords[first + 1] = new Vector2(uv.x, uv.w);
            coords[first + 2] = new Vector2(uv.z, uv.w);
            coords[first + 3] = new Vector2(uv.z, uv.y);
        }
        SetVerticesDirty();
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
    /// <summary>只在首次超过容量时扩充数组。两组三角形的连接方式和原图白色顶点始终相同。</summary>
    private void Reserve(int capacity)
    {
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

    /// <summary>整层提交连续数组，同样数量时复用颜色和索引。转空只需解除上次的画布网格。</summary>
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
        geometry.SetVertices(vertices, 0, length);
        geometry.SetUVs(0, coords, 0, length);
        if (resized)
        {
            geometry.SetColors(colors, 0, length);
            geometry.SetTriangles(triangles, 0, count * 6, 0, false);
        }
        geometry.RecalculateBounds();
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
