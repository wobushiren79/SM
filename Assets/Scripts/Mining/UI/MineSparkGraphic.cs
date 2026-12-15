using UnityEngine;
using UnityEngine.UI;

/// <summary>矿面短促碎屑。只提交敲击事件，位置与大小由计算着色器写入绘制缓冲，不参与命中或库存。</summary>
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class MineSparkGraphic : Graphic
{
    #region 敲击事件
    private const int MaxHits = 16, PerHit = 16;
    private static readonly Color32 Gold = new(255, 207, 100, 255);
    private readonly Vector4[] hits = new Vector4[MaxHits];
    private int count;
    private float phase;
    private bool visible, initialized;

    /// <summary>碎屑仅作显示，整层不接收任何指针输入。</summary>
    protected override void Awake()
    {
        base.Awake();
        useLegacyMeshGeneration = false;
        raycastTarget = false;
    }

    /// <summary>换屏时旧的敲击中心不再对应矿面，直接结束这批短暂效果。</summary>
    protected override void OnRectTransformDimensionsChange()
    {
        count = 0;
        visible = false;
        base.OnRectTransformDimensionsChange();
    }

    /// <summary>每次只登记一个中心。高频连击时优先显示最新一批，保留落矿本身的全部逻辑。</summary>
    internal void Emit(Vector2 center, bool broken)
    {
        if (count == MaxHits)
        {
            System.Array.Copy(hits, 1, hits, 0, MaxHits - 1);
            --count;
        }
        phase = Mathf.Repeat(phase + 1.71f, 2f * Mathf.PI);
        hits[count++] = new Vector4(center.x, center.y, -1f, (broken ? 1f : -1f) * (phase + 0.1f));
    }

    /// <summary>新事件首帧最多走 1/60 秒，慢帧也能看到火花。空闲时无派发、无网格更新。</summary>
    internal void Advance(float dt, bool effects)
    {
        if (!effects) count = 0;
        int live = 0;
        for (int i = 0; i < count; ++i)
        {
            Vector4 hit = hits[i];
            hit.z = hit.z < 0f ? Mathf.Min(dt, 1f / 60f) : hit.z + dt;
            if (hit.z < (hit.w > 0f ? 0.27f : 0.24f)) hits[live++] = hit;
        }
        count = live;
        if (count == 0)
        {
            if (visible) SetVerticesDirty();
            visible = false;
            return;
        }
        if (!initialized) Prepare();
        if (buffer != null) Dispatch();
        if (!visible || buffer == null) SetVerticesDirty();
        visible = true;
    }
    #endregion

    #region GPU 资源
    private static readonly int Sparks = Shader.PropertyToID("_Sparks");
    private static readonly int Hits = Shader.PropertyToID("_Hits");
    private static readonly int HitCount = Shader.PropertyToID("_HitCount");
    private static readonly int CanvasToClip = Shader.PropertyToID("_CanvasToClip");
    private ComputeShader motion;
    private ComputeBuffer buffer;
    private Material draw;
    private Mesh quads;
    private Vector2 canvasSize;
    private int kernel;

    /// <summary>首次敲击再申请本局缓冲。设备或着色器不支持时直接使用精简网格。</summary>
    private void Prepare()
    {
        initialized = true;
        if (!SystemInfo.supportsComputeShaders || SystemInfo.maxComputeBufferInputsVertex < 1) return;
        try
        {
            motion = LoadResourcesUtil.SyncLoadData<ComputeShader>("MineSparkMotion");
            var shader = LoadResourcesUtil.SyncLoadData<Shader>("MineSparkDraw");
            if (!motion || !motion.HasKernel("Scatter") || !shader || !shader.isSupported) return;
            kernel = motion.FindKernel("Scatter");
            if (!motion.IsSupported(kernel)) return;
            buffer = new ComputeBuffer(MaxHits * PerHit, sizeof(float) * 4);
            draw = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            draw.SetBuffer(Sparks, buffer);
            material = draw;
        }
        catch (System.Exception error)
        {
            FallBack(error);
        }
    }

    /// <summary>一次派发同时更新所有活动碎屑，过期槽位缩成零面积。</summary>
    private void Dispatch()
    {
        try
        {
            motion.SetVectorArray(Hits, hits);
            motion.SetInt(HitCount, count);
            motion.SetBuffer(kernel, Sparks, buffer);
            motion.Dispatch(kernel, MaxHits, 1, 1);
        }
        catch (System.Exception error)
        {
            FallBack(error);
        }
    }

    /// <summary>驱动拒绝计算时切回普通图元，本局后续帧不重复申请。</summary>
    private void FallBack(System.Exception error)
    {
        Release();
        Debug.LogWarning($"矿石碎屑已切换为精简绘制。{error.Message}");
    }

    /// <summary>切档或卸载时释放私有网格、材质和显存，保留共享的着色器资源。</summary>
    private void Release()
    {
        material = null;
        buffer?.Release();
        buffer = null;
        motion = null;
        ReleaseObject(quads);
        ReleaseObject(draw);
        quads = null;
        draw = null;
    }

    /// <summary>兼容编辑器隔离预览和运行时的资源销毁时机。</summary>
    private static void ReleaseObject(Object asset)
    {
        if (!asset) return;
        if (Application.isPlaying) Destroy(asset);
        else DestroyImmediate(asset);
    }

    /// <summary>停用矿物层时同步清理所有未结束的效果。</summary>
    protected override void OnDisable()
    {
        base.OnDisable();
        count = 0;
        visible = initialized = false;
        Release();
    }
    #endregion

    #region 绘制
    /// <summary>GPU 网格只在首次使用和换屏时生成。再次敲击直接绑定缓存，空闲时移除绘制。</summary>
    protected override void UpdateGeometry()
    {
        if (!visible)
        {
            canvasRenderer.SetMesh(null);
            return;
        }
        if (buffer == null)
        {
            base.UpdateGeometry();
            return;
        }
        var size = rectTransform.rect.size;
        if (!quads || canvasSize != size)
        {
            if (!quads) quads = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            canvasSize = size;
            draw.SetVector(CanvasToClip, new Vector4(2f / Mathf.Max(size.x, 1f), 2f / Mathf.Max(size.y, 1f), 0f, 0f));
            using var mesh = new VertexHelper();
            // 两角的占位图元让画布识别整个运动范围，避免与 HUD 错序。
            AddQuad(mesh, size - Vector2.one, Vector2.one, 0);
            for (int i = 1; i < MaxHits * PerHit; ++i) AddQuad(mesh, Vector2.one, Vector2.one, i);
            mesh.FillMesh(quads);
        }
        canvasRenderer.SetMesh(quads);
    }

    /// <summary>不支持计算着色器的设备只绘制少量碎屑，保持相同的层级与时长。</summary>
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        for (int h = 0; h < count; ++h)
        {
            var hit = hits[h];
            int amount = hit.w > 0f ? 8 : 4;
            for (int i = 0; i < amount; ++i)
            {
                float life = 0.15f + i % 5 * 0.03f;
                if (hit.z >= life) continue;
                float angle = Mathf.Abs(hit.w) + i * 2.39996323f;
                float distance = ((hit.w > 0f ? 88f : 54f) + i % 4 * 15f) * hit.z;
                Vector2 center = new(hit.x + Mathf.Cos(angle) * distance,
                    hit.y + Mathf.Sin(angle) * distance - 180f * hit.z * hit.z);
                AddQuad(mesh, center, Vector2.one * (hit.z < life * 0.55f ? 2f : 1f), i);
            }
        }
    }

    /// <summary>用 UV 符号表示四角，横分量绝对值表示从 1 起的缓冲槽号。</summary>
    private static void AddQuad(VertexHelper mesh, Vector2 p, Vector2 half, int index)
    {
        Color32 tint = (index & 1) == 0 ? Gold : new Color32(255, 249, 227, 255);
        int first = mesh.currentVertCount;
        float slot = index + 1;
        mesh.AddVert(p - half, tint, new Vector2(-slot, -1f));
        mesh.AddVert(new Vector2(p.x - half.x, p.y + half.y), tint, new Vector2(-slot, 1f));
        mesh.AddVert(p + half, tint, new Vector2(slot, 1f));
        mesh.AddVert(new Vector2(p.x + half.x, p.y - half.y), tint, new Vector2(slot, -1f));
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }
    #endregion
}
