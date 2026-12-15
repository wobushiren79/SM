using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Sprites;
using UnityEngine.UI;

/// <summary>在工人后方合绘全部矿脉，在原画布层合绘耐久条。两个网格都按矿点序号由后向前排列。</summary>
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class MineVeinGraphic : MaskableGraphic
{
    #region 矿点采样
    private struct SampledVein
    {
        internal Vector2 Position;
        internal float Depth;
        internal int Side, Tier, Hp, FullHp;
    }

    private readonly Vector4[] slices = new Vector4[5];
    private SampledVein[] samples = System.Array.Empty<SampledVein>();
    private MeshFilter filter;
    private Mesh geometry;
    private int revision = -1, count, workerCount = -1;
    private float scale;

    /// <summary>模型层持有唯一的矿点绘制对象，材质和图集仍由矿场共享。画布上的耐久条不拦截点击。</summary>
    internal void Initialize(MinePixels pixels, Transform models)
    {
        raycastTarget = false;
        for (int i = 0; i < slices.Length; ++i)
            slices[i] = DataUtility.GetOuterUV(pixels.Vein(i + 1));

        var layer = new GameObject("矿点", typeof(MeshFilter), typeof(MeshRenderer));
        layer.transform.SetParent(models, false);
        geometry = new Mesh { name = "矿点", hideFlags = HideFlags.HideAndDontSave };
        geometry.MarkDynamic();
        filter = layer.GetComponent<MeshFilter>();
        filter.sharedMesh = geometry;
        var renderer = layer.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = pixels.VeinMaterial;
        renderer.sortingOrder = short.MinValue;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        // Sprites/Default 的纹理由原先的 SpriteRenderer 逐对象提供，合绘后只需绑定一次。
        var properties = new MaterialPropertyBlock();
        properties.SetTexture("_MainTex", pixels.Vein(1).texture);
        renderer.SetPropertyBlock(properties);
    }

    /// <summary>人数变化时将矿面移到最后一名工人身后。矿点版本不变时跳过网格和耐久条更新。</summary>
    internal void Sample(MineWorld world, MineGame game)
    {
        // 招募不一定改变矿点版本，排队中的工人也提前留出深度。
        if (workerCount != world.Workers.Count)
        {
            workerCount = world.Workers.Count;
            filter.transform.localPosition = Vector3.forward * Mathf.Max(1f, workerCount * WorkerRig.DepthStep);
        }
        int length = world.Veins.Count;
        if (revision == world.VeinRevision && length == count) return;
        revision = world.VeinRevision;
        bool resized = count != length;
        bool layout = resized || scale != world.Scale;
        scale = world.Scale;
        count = length;
        if (resized) ResizeMesh();

        bool barsChanged = resized;
        int firstPosition = count, lastPosition = -1, firstUv = count, lastUv = -1;
        for (int i = 0; i < count; ++i)
        {
            var vein = world.Veins[i];
            ref var sample = ref samples[i];
            float depth = vein.Depth;
            bool moved = layout || vein.Side != sample.Side || !vein.Position.Equals(sample.Position);
            if (moved || depth != sample.Depth)
            {
                sample.Position = vein.Position;
                sample.Side = vein.Side;
                sample.Depth = depth;
                WritePosition(i * 4, vein, depth, world.OreWidth, world.OreInset);
                if (i < firstPosition) firstPosition = i;
                lastPosition = i;
            }
            bool hadBar = sample.Hp < sample.FullHp;
            bool tierChanged = resized || vein.Tier != sample.Tier;
            if (tierChanged)
            {
                sample.Tier = vein.Tier;
                sample.FullHp = game.OreHp(vein.Tier);
                WriteUv(i * 4, slices[vein.Tier - 1]);
                if (i < firstUv) firstUv = i;
                lastUv = i;
            }
            if (moved || tierChanged || sample.Hp != vein.Hp)
            {
                sample.Hp = vein.Hp;
                barsChanged |= hadBar || vein.Hp < sample.FullHp;
            }
        }
        if (lastPosition >= firstPosition)
        {
            geometry.SetVertexBufferData(positions, firstPosition * 4, firstPosition * 4,
                (lastPosition - firstPosition + 1) * 4, 0);
            geometry.RecalculateBounds();
        }
        if (lastUv >= firstUv)
            geometry.SetVertexBufferData(coords, firstUv * 4, firstUv * 4, (lastUv - firstUv + 1) * 4, 2);
        if (barsChanged) SetVerticesDirty();
    }
    #endregion

    #region 模型层网格
    private static readonly VertexAttributeDescriptor[] Layout =
    {
        new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
        new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 1),
        new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2, 2)
    };
    private Vector3[] positions;
    private Vector2[] coords;
    private Color32[] colors;
    private int[] triangles;

    /// <summary>按需扩容，只有矿点数量变化时重设顶点布局、白色顶点和索引。零矿点时清除旧几何。</summary>
    private void ResizeMesh()
    {
        geometry.Clear();
        if (count == 0) return;
        if (count > samples.Length)
        {
            int capacity = Mathf.NextPowerOfTwo(count);
            samples = new SampledVein[capacity];
            positions = new Vector3[capacity * 4];
            coords = new Vector2[positions.Length];
            colors = new Color32[positions.Length];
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
        if (count * 4 > ushort.MaxValue) geometry.indexFormat = IndexFormat.UInt32;
        geometry.SetVertexBufferParams(count * 4, Layout);
        geometry.SetVertexBufferData(colors, 0, 0, count * 4, 1);
        geometry.SetTriangles(triangles, 0, count * 6, 0, false);
    }

    /// <summary>图案下缘朝向矿场内部。冒出时从屏外滑入，超过原高后保持上缘贴边，按 100 PPU 换算。</summary>
    private void WritePosition(int start, MineWorld.Vein vein, float depth, float width, float inset)
    {
        Vector2 inward = vein.Inward;
        float height = Mathf.Max(inset * 2f, depth);
        Vector2 bottom = (vein.Position + inward * (depth - inset)) * 0.01f;
        Vector2 top = bottom - inward * (height * 0.01f);
        Vector2 right = new Vector2(-inward.y, inward.x) * (width * 0.005f);
        positions[start] = bottom - right;
        positions[start + 1] = top - right;
        positions[start + 2] = top + right;
        positions[start + 3] = bottom + right;
    }

    /// <summary>沿切片的左下、左上、右上、右下依次写入，三条边共用原图集方向。</summary>
    private void WriteUv(int start, Vector4 uv)
    {
        coords[start] = new Vector2(uv.x, uv.y);
        coords[start + 1] = new Vector2(uv.x, uv.w);
        coords[start + 2] = new Vector2(uv.z, uv.w);
        coords[start + 3] = new Vector2(uv.z, uv.y);
    }

    /// <summary>切换矿场时解除模型层引用并回收动态网格。共用图集和材质由矿场入口释放。</summary>
    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (!geometry) return;
        if (filter) filter.sharedMesh = null;
        if (Application.isPlaying) Destroy(geometry);
        else DestroyImmediate(geometry);
    }
    #endregion

    #region 耐久条
    private static readonly Color32 Ink = new(14, 18, 32, 255);
    private static readonly Color32 Mint = new(118, 230, 194, 255);
    private static readonly Color32 Amber = new(255, 207, 100, 255);

    /// <summary>每条先画深色底再画剩余耐久，沿用水平条、两像素边距与三分之一变色阈值。</summary>
    protected override void OnPopulateMesh(VertexHelper stream)
    {
        stream.Clear();
        for (int i = 0; i < count; ++i)
        {
            ref var vein = ref samples[i];
            if (vein.Hp >= vein.FullHp) continue;
            float x = vein.Position.x;
            float y = vein.Position.y + (vein.Side == 0 ? 15f : 32f) * scale;
            float width = Mathf.Max(1f, 40f * scale * vein.Hp / vein.FullHp);
            RectQuad(stream, x - 22f * scale, y - 4f * scale, 44f * scale, 8f * scale, Ink);
            RectQuad(stream, x - 20f * scale, y - 2f * scale, width, 4f * scale, vein.Hp * 3 > vein.FullHp ? Mint : Amber);
        }
    }

    /// <summary>将耐久条的两个对角按当前画布对齐到像素，保留原 Image 的清晰边缘。</summary>
    private void RectQuad(VertexHelper stream, float x, float y, float width, float height, Color32 tint)
    {
        Vector2 min = PixelAdjustPoint(new Vector2(x, y));
        Vector2 max = PixelAdjustPoint(new Vector2(x + width, y + height));
        int first = stream.currentVertCount;
        stream.AddVert(min, tint, Vector2.zero);
        stream.AddVert(new Vector2(min.x, max.y), tint, Vector2.zero);
        stream.AddVert(max, tint, Vector2.zero);
        stream.AddVert(new Vector2(max.x, min.y), tint, Vector2.zero);
        stream.AddTriangle(first, first + 1, first + 2);
        stream.AddTriangle(first, first + 2, first + 3);
    }
    #endregion
}
