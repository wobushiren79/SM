using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Node = MineHud.ResearchNode;

/// <summary>研究树共用一张受视口裁剪的像素网格。标记、流光和星屑不创建按钮，也不参与命中。</summary>
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class MineResearchEffects : MaskableGraphic
{
    #region 显示与计时
    internal const float Celebration = 0.64f;
    internal static readonly Color32 Amber = new(255, 197, 72, 255);
    internal static readonly Color32 Completed = new(91, 216, 173, 255);
    private static readonly Color32 Ice = new(104, 251, 195, 255);
    private static readonly Color32 Spark = new(255, 229, 132, 255);
    private readonly List<Node> nodes = new();
    private readonly HashSet<Node> ancestors = new();
    private readonly List<Node> visible = new(), badges = new();
    private Rect view;
    private Node hover, purchase;
    private MineGame game;
    private GTaskCancel idleCancel;
    private float clock, travel, age;
    private bool hasArrow, overview;
    private float rankScale = 1f;

    /// <summary>只在打开或进度改变时重建可见清单，回填余额不产生达标提示。</summary>
    internal void BeginTree(MineGame source)
    {
        game = source;
        nodes.Clear();
        visible.Clear();
        badges.Clear();
        SetVerticesDirty();
        if (Application.isPlaying && game.Effects && (idleCancel == null || idleCancel.IsCancel))
            _ = Animate();
    }

    /// <summary>按圆标外沿和星屑半径扩展裁剪包围盒，支持图层原点以外的远端分支。</summary>
    internal void Include(Node node)
    {
        nodes.Add(node);
        node.hintStart = float.NegativeInfinity;
        SizeRank(node);
        CheckView(node);
        Vector2 p = node.border.rectTransform.anchoredPosition;
        var extent = new Vector2(Mathf.Abs(p.x) + 56, Mathf.Abs(p.y) + 56);
        rectTransform.sizeDelta = Vector2.Max(rectTransform.sizeDelta, extent * 2f);
    }

    /// <summary>只在拖动、缩放或自动跟随时重新筛选，避免每帧绘制整棵树。</summary>
    internal void SetView(Rect bounds, float zoom, bool full)
    {
        if (view == bounds && overview == full) return;
        overview = full;
        float next = Mathf.Clamp(0.66f / zoom, 1f, 1.32f);
        if (!Mathf.Approximately(next, rankScale))
        {
            rankScale = next;
            foreach (var node in nodes) SizeRank(node);
        }
        view = bounds;
        visible.Clear();
        badges.Clear();
        foreach (var node in nodes) CheckView(node);
        SetVerticesDirty();
    }

    /// <summary>远看时适当放大数字，沿底边向上扩展，避免挡住下方的连线。</summary>
    private void SizeRank(Node node)
    {
        node.press.rankScale = rankScale;
        if (node.rank) node.rank.transform.parent.localScale = Vector3.one * rankScale;
    }

    /// <summary>保留圆标外扩的星屑范围，轮流闪光只挑选视口内的圆标。</summary>
    private void CheckView(Node node)
    {
        Vector2 p = node.border.rectTransform.anchoredPosition;
        if (!view.Overlaps(new Rect(p.x - 56, p.y - 56, 112, 112))) return;
        visible.Add(node);
        if (node.done && view.Contains(p + new Vector2(19, 19))) badges.Add(node);
    }

    /// <summary>同一次入账只为新跨线的圆标安排一次提示，并限制末张圆标的等待时间。</summary>
    internal void Hint(Node node, int index) => node.hintStart = clock + Mathf.Min(0.115f * index, 0.46f);

    /// <summary>指针切换目标后重新收集前置，保持节点原有的购买颜色。</summary>
    internal void Hover(Node node)
    {
        ancestors.Clear();
        hover = node;
        SetVerticesDirty();
    }

    /// <summary>多条路径到达同一前置时，只沿该前置继续一次。</summary>
    internal bool Trace(Node node) => ancestors.Add(node);

    /// <summary>使用视口解锁时间轴，负时间为沿线传递，零点为流光抵达。</summary>
    internal void Purchase(Node node, float duration, float seconds)
    {
        purchase = node;
        travel = duration;
        age = seconds;
        SetVerticesDirty();
    }

    /// <summary>闲置呼吸和闪光按非缩放时间低频采样，购买动画由视口逐帧推进。</summary>
    private async UniTaskVoid Animate()
    {
        if (idleCancel == null) idleCancel = GTask.NewCancel(gameObject);
        else idleCancel.Reset();
        while (game.Effects)
        {
            await GTask.WaitFrame(idleCancel);
            Advance(Time.unscaledDeltaTime);
        }
        idleCancel.Cancel();
    }

    /// <summary>所有常驻提示共享时钟，关闭特效后保留静态标记。</summary>
    internal void Advance(float dt)
    {
        float previous = clock;
        clock += dt;
        if (overview) return;
        if (!game.Effects) SetVerticesDirty();
        else if (Mathf.FloorToInt(clock * 30f) != Mathf.FloorToInt(previous * 30f) &&
            (hasArrow || Glint(clock) > 0f || Glint(previous) > 0f)) SetVerticesDirty();
    }

    /// <summary>没有可见圆标时，静止期间无需刷新网格。</summary>
    private float Glint(float time) => badges.Count == 0 ? 0f : Beat(time % 4.4f, 1.5f, 1.68f, 1.88f);

    /// <summary>关窗即停止等待，清空暂态，重开时不继续播放上次提示。</summary>
    protected override void OnDisable()
    {
        idleCancel?.Cancel();
        ancestors.Clear();
        hover = purchase = null;
        clock = 0f;
        base.OnDisable();
    }
    #endregion

    #region 圆标与灰度缓存
    private Sprite disc, pill;

    /// <summary>同一面板中的圆形外框与内衬共用一张可着色的圆片。</summary>
    internal Sprite Disc => disc ? disc : disc = Plate(MineResearchPath.Width, MineResearchPath.Height);

    /// <summary>底部数字签及其描边共用一个圆角切片。</summary>
    internal Sprite Pill => pill ? pill : pill = Plate(MineResearchPath.RankWidth, MineResearchPath.RankHeight);

    /// <summary>按到圆心或中线的距离生成抗锯齿轮廓，下沿压暗，避免每个节点各自创建纹理。</summary>
    private static Sprite Plate(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = $"Research {width}x{height}", filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
        };
        var colors = new Color32[width * height];
        float r = height * 0.5f;
        for (int y = 0; y < height; ++y)
        for (int x = 0; x < width; ++x)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - width * 0.5f) - (width - height) * 0.5f);
            float dy = y + 0.5f - r;
            float depth = r - Mathf.Sqrt(dx * dx + dy * dy);
            float value = 1f - Mathf.Clamp01(-dy / r) * (depth < 2.5f ? 0.32f : 0.12f);
            colors[y * width + x] = new Color(value, value, value, Mathf.Clamp01(depth + 0.5f));
        }
        tex.SetPixels32(colors);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, width, height), Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private readonly Dictionary<Texture2D, Texture2D> atlases = new();
    private readonly Dictionary<Sprite, Sprite> grayIcons = new();

    /// <summary>只转换用过的切片，按原图集共享纹理。装备图集会按需补图，不能提前复制整张。</summary>
    internal Sprite Gray(Sprite source)
    {
        if (grayIcons.TryGetValue(source, out var cached)) return cached;
        var original = source.texture;
        if (!atlases.TryGetValue(original, out var atlas))
        {
            atlas = new Texture2D(original.width, original.height, TextureFormat.RGBA32, false)
            {
                name = $"Research Gray {original.name}", filterMode = original.filterMode,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            atlas.SetPixels32(new Color32[atlas.width * atlas.height]);
            atlases.Add(original, atlas);
        }
        Rect r = source.rect;
        int x = (int)r.x, y = (int)r.y, w = (int)r.width, h = (int)r.height;
        var pixels = original.GetPixels(x, y, w, h);
        for (int i = 0; i < pixels.Length; ++i)
        {
            float gray = pixels[i].grayscale * 0.83f;
            pixels[i] = new Color(gray, gray, gray, pixels[i].a);
        }
        atlas.SetPixels(x, y, w, h, pixels);
        atlas.Apply(false, false);
        var icon = Sprite.Create(atlas, r, Vector2.one * 0.5f, source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        icon.name = $"Gray {source.name}";
        icon.hideFlags = HideFlags.HideAndDontSave;
        grayIcons.Add(source, icon);
        return icon;
    }

    /// <summary>仅释放当前 HUD 创建的副本，保留矿场和商店共用的彩色图集。</summary>
    protected override void OnDestroy()
    {
        if (disc) { Release(disc.texture); Release(disc); }
        if (pill) { Release(pill.texture); Release(pill); }
        foreach (var icon in grayIcons.Values) Release(icon);
        foreach (var atlas in atlases.Values) Release(atlas);
        base.OnDestroy();
    }

    /// <summary>兼容运行时切换语言和编辑态临时 HUD。</summary>
    private static void Release(Object asset)
    {
        if (Application.isPlaying) Destroy(asset);
        else DestroyImmediate(asset);
    }
    #endregion

    #region 节点标记
    /// <summary>圆标用当前实际缩放及透明度，新分支淡入时标记同步出现。</summary>
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        buffer = mesh;
        bool motion = game != null && game.Effects;
        var glint = motion && purchase == null && badges.Count > 0
            ? badges[Mathf.FloorToInt(clock / 4.4f) % badges.Count] : null;
        hasArrow = false;
        origin = Vector2.zero;
        scale = opacity = 1f;
        foreach (var node in ancestors)
        {
            if (node == purchase || node.group.alpha < 1f) continue;
            Highlight(node.wire);
            if (node.branch && node.branch.gameObject.activeSelf) Highlight(node.branchWire);
        }
        foreach (var node in visible)
        {
            origin = Vector2.zero;
            scale = 1f;
            opacity = node.group.alpha;
            Color tip = ancestors.Contains(node) ? Spark : Color.Lerp(node.wireColor, Color.white, 0.46f);
            if (!overview)
            {
                Direction(node.wire, tip);
                if (node.branch && node.branch.gameObject.activeSelf) Direction(node.branchWire, tip);
            }
            hasRank = node.press.hasRank;
            origin = node.border.rectTransform.anchoredPosition;
            scale = node.border.rectTransform.localScale.x;
            bool buying = motion && node == purchase;
            if (buying && age < 0f) continue;
            if (overview)
            {
                if (node == hover) Frame(3, 2, Spark, 1f);
                continue;
            }
            if (node.done)
            {
                if (motion) Glow(Ice, 0.12f);
                if (glint == node) Star(19, 19, 5 * Glint(clock), Spark, Glint(clock));
            }
            else if (node.press.canBuy)
            {
                hasArrow = true;
                Ready(node, motion);
            }
            else Lock();
            if (node == hover && !buying) Frame(3, 2, Spark, 1f);
            if (buying && age >= 0f) Celebrate();
        }
        if (motion && purchase != null && travel > 0f && age < 0.1f)
        {
            origin = Vector2.zero;
            scale = opacity = 1f;
            Flow(purchase.wire);
            if (purchase.branch && purchase.branch.gameObject.activeSelf) Flow(purchase.branchWire);
        }
        buffer = null;
    }

    /// <summary>在所有分支上层描出当前前置，避免较远分支的共用横线盖住高亮。</summary>
    private void Highlight(MineHud.ResearchWire wire)
    {
        if (wire == null) return;
        for (int i = 1; i < wire.points.Length; ++i)
        {
            Vector2 a = wire.points[i - 1], b = wire.points[i];
            // 高亮层在数字签上方，端点缩进到圆环或数字签边缘。
            if (i == 1) a = Vector2.MoveTowards(a, b, a.y > b.y ? 8f : 2f);
            if (i == wire.points.Length - 1) b = Vector2.MoveTowards(b, a, b.y > a.y ? 8f : 2f);
            Vector2 mid = (a + b) * 0.5f;
            Box(mid.x, mid.y, Mathf.Abs(a.x - b.x) + 4, Mathf.Abs(a.y - b.y) + 4, Spark);
        }
    }

    /// <summary>最后一段留出等级签的位置，小箭头沿实际入射方向指向目标。</summary>
    private void Direction(MineHud.ResearchWire wire, Color color)
    {
        if (wire == null) return;
        Vector2 end = wire.points[^1], delta = end - wire.points[^2];
        Vector2 d = delta.normalized;
        float gap = d.y > 0 ? 8 : 4;
        if (delta.magnitude < gap + 4) return;
        Vector2 p = end - d * gap;
        for (int i = -3; i <= 3; ++i)
        {
            var q = p - d * Mathf.Abs(i) + new Vector2(-d.y, d.x) * i;
            Box(q.x, q.y, 3, 3, color);
        }
    }

    /// <summary>两个错峰小跳加微弱呼吸。刚好够钱时，金边向外扩散一次，箭头弹入并闪星。</summary>
    private void Ready(Node node, bool motion)
    {
        float hint = clock - node.hintStart;
        float phase = Mathf.Repeat(clock / 3.1f + (int)node.talent * 0.2f, 1f);
        float lift = 0f, size = 1f;
        if (motion && hint >= 0f && hint < 0.72f)
        {
            float flash = Beat(hint, 0f, 0.22f, 0.72f);
            Glow(Amber, 0.16f + 0.48f * flash);
            Frame(-2, 2, new Color32(255, 250, 195, 255), flash);
            Frame(Mathf.Round(hint / 0.525f * 9), 2, Spark, Beat(hint, 0, 0.095f, 0.525f));
            float pop = Beat(hint, 0.035f, 0.19f, 0.34f);
            lift = -4 * Mathf.Clamp01(1f - hint / 0.19f) + 2 * (pop + Beat(hint, 0.34f, 0.43f, 0.55f));
            size = Mathf.Lerp(0.75f, 1f, hint / 0.19f) + 0.18f * pop;
            float star = Beat(hint, 0.11f, 0.29f, 0.62f);
            Star(26 + 6 * hint, 23 + 12 * hint, 6 * star, Spark, star);
        }
        else if (motion)
        {
            Glow(Amber, 0.12f + 0.29f * Beat(phase, 0.48f, 0.69f, 1f));
            lift = 3 * Beat(phase, 0.56f, 0.65f, 0.73f) + 2 * Beat(phase, 0.73f, 0.81f, 0.88f);
        }
        const int x = MineResearchPath.MarkX;
        float y = MineResearchPath.MarkY + Mathf.Round(lift);
        Mark(x, y, size, new Color32(255, 202, 57, 255));
        for (int i = -3; i <= 3; ++i)
            Box(x + i * size, y + (4 - Mathf.Abs(i)) * size, 2 * size, 2 * size, MineHud.Night);
        Box(x, y - size, 2 * size, 7 * size, MineHud.Night);
    }

    /// <summary>灰色圆标用小锁提示暂不可购买，保留主图标的完整轮廓。</summary>
    private void Lock()
    {
        const int x = MineResearchPath.MarkX, y = MineResearchPath.MarkY;
        Mark(x, y, 1, new Color32(75, 92, 115, 255));
        Box(x, y - 2, 8, 6, Color.white);
        Box(x, y + 3, 6, 4, Color.white);
        Box(x, y + 2, 2, 3, MineHud.Night);
        Box(x, y - 2, 2, 2, MineHud.Night);
    }

    /// <summary>用分行的像素圆绘制状态角标，并在深色背景上留一圈描边。</summary>
    private void Mark(float x, float y, float size, Color color)
    {
        for (int row = -4; row <= 4; ++row)
        {
            float width = 2 * Mathf.Round(Mathf.Sqrt(MineResearchPath.MarkRadius * MineResearchPath.MarkRadius - row * row * 4));
            Box(x, y + row * 2 * size, width * size, 2 * size, MineHud.Night);
            if (Mathf.Abs(row) < 4) Box(x, y + row * 2 * size, (width - 3) * size, 2 * size, color);
        }
    }
    #endregion

    #region 成交流光、扫光与星屑
    /// <summary>沿折线等距离采样，尾迹最长 44 像素。抵达后头部再淡出 0.1 秒。</summary>
    private void Flow(MineHud.ResearchWire wire)
    {
        if (wire == null) return;
        float t = Mathf.Clamp01(1f + age / travel);
        float head = wire.length * t;
        float fade = Mathf.Clamp01(1f - age / 0.1f);
        for (int i = 0; i <= 14; ++i)
        {
            float distance = head - i * Mathf.Min(wire.length, 44f) / 14f;
            if (distance < 0f) break;
            Vector2 p = wire.PointAt(distance);
            float alpha = (1f - i / 16f) * fade;
            Box(p.x, p.y, 9, 9, Ice, alpha * 0.12f);
            Box(p.x, p.y, 5, 5, Ice, alpha);
        }
        Vector2 tip = wire.PointAt(head);
        Star(tip.x, tip.y, 4 + 2 * Mathf.Sin(t * Mathf.PI), Spark, fade);
    }

    private static readonly (int x, int y, int dx, int dy, int radius, bool gold)[] Shards =
    {
        (-22, 14, -12, 13, 5, true), (-10, 24, -5, 18, 2, false), (5, 26, 3, 14, 2, false),
        (17, 20, 7, 16, 2, true), (24, 11, 12, 12, 6, true), (26, 2, 16, 4, 2, false),
        (21, -16, 10, -11, 4, false), (12, -23, 7, -14, 2, true), (-10, -24, -5, -14, 2, false),
        (-22, -15, -13, -9, 4, true), (-26, 0, -14, 2, 2, false)
    };

    /// <summary>薄荷外环扩散，斜向扫光逐行裁在圆标内。交错散开十字星与方形碎屑。</summary>
    private void Celebrate()
    {
        Glow(Ice, 0.56f * Beat(age, 0, 0.09f, 0.35f));
        Frame(Mathf.Round(age * 28), 2, Ice, Beat(age, 0, 0.08f, 0.4f));
        float sweep = (age - 0.045f) / 0.46f;
        if (sweep > 0f && sweep < 1f)
        {
            float x = Mathf.SmoothStep(-48f, 48f, sweep);
            for (int y = -23; y <= 23; y += 2)
            {
                float mid = x + y * 0.55f;
                float half = Mathf.Sqrt(24 * 24 - y * y);
                float left = Mathf.Max(-half, mid - 8), right = Mathf.Min(half, mid + 8);
                if (right > left) Box((left + right) * 0.5f, y, right - left, 2, Color.white, 0.33f);
            }
        }
        for (int i = 0; i < Shards.Length; ++i)
        {
            var (x, y, dx, dy, radius, gold) = Shards[i];
            float t = (age - (i * 0.023f % 0.08f)) / (0.45f + 0.018f * (i % 5));
            if (t <= 0 || t >= 1) continue;
            float drift = t * (2 - t);
            float px = x + dx * drift, py = y + dy * drift + 12 * t * (1 - t);
            float alpha = Mathf.Min(1f, Mathf.Min(6f * t, 2.5f * (1f - t)));
            Color tint = gold ? Amber : Ice;
            int side = t < 0.52f ? 4 : 2;
            if (radius > 2) Star(px, py, radius * Mathf.Sin(t * Mathf.PI), tint, alpha);
            else Box(px, py, side, side, tint, alpha);
        }
        float flash = Beat(age, 0.275f, 0.44f, 0.605f);
        Star(17 + 7 * age, 20 + 12 * age, 7 * flash, Spark, flash);
    }
    #endregion

    #region 像素图元
    private VertexHelper buffer;
    private Vector2 origin;
    private float scale, opacity;
    private bool hasRank;

    /// <summary>按起点、峰值、终点生成一次缓入缓出。</summary>
    private static float Beat(float t, float start, float peak, float end) => t < peak
        ? Mathf.SmoothStep(0, 1, (t - start) / (peak - start))
        : Mathf.SmoothStep(1, 0, (t - peak) / (end - peak));

    private static readonly Vector2[] Circle = UnitCircle();

    /// <summary>所有光环复用圆周方向，动画采样无需重复求三角函数。</summary>
    private static Vector2[] UnitCircle()
    {
        var directions = new Vector2[32];
        for (int i = 0; i < directions.Length; i++)
        {
            float angle = i * 2 * Mathf.PI / directions.Length;
            directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        return directions;
    }

    /// <summary>三层向外减弱的像素光晕。</summary>
    private void Glow(Color tint, float alpha)
    {
        Frame(0, 2, tint, alpha * 0.7f);
        Frame(2, 2, tint, alpha * 0.35f);
        Frame(4, 3, tint, alpha * 0.14f);
    }

    /// <summary>内外两圈共享相邻顶点，缩放时光环紧贴圆标。</summary>
    private void Frame(float distance, float width, Color tint, float alpha)
    {
        tint.a *= alpha * opacity;
        if (tint.a <= 0f) return;
        float inner = (MineResearchPath.Radius + distance) * scale;
        float outer = inner + width * scale;
        int first = buffer.currentVertCount;
        foreach (var direction in Circle)
        {
            buffer.AddVert(origin + direction * inner, tint, Vector2.zero);
            buffer.AddVert(origin + direction * outer, tint, Vector2.zero);
        }
        for (int i = 0; i < Circle.Length; ++i)
        {
            // 正下方留出数字签的位置，单级研究始终使用完整圆环。
            if (hasRank && distance < 6 && i is >= 21 and <= 26) continue;
            int a = first + 2 * i, b = first + 2 * ((i + 1) % Circle.Length);
            buffer.AddTriangle(a, b, b + 1);
            buffer.AddTriangle(a, b + 1, a + 1);
        }
    }

    /// <summary>带白色高光的十字星。</summary>
    private void Star(float x, float y, float radius, Color tint, float alpha)
    {
        if (radius < 0.5f) return;
        float size = Mathf.Round(radius) * 2;
        Box(x, y, size, size, tint, alpha * 0.14f);
        Box(x, y, 3, size, tint, alpha);
        Box(x, y, size, 3, tint, alpha);
        Box(x, y, 3, 3, Color.white, alpha);
    }

    /// <summary>在圆标局部坐标绘制矩形，分别对齐四边，保证箭头各色块严密拼接。</summary>
    private void Box(float x, float y, float w, float h, Color tint, float alpha = 1f)
    {
        tint.a *= opacity * alpha;
        if (tint.a <= 0f) return;
        float left = Mathf.Round(origin.x + (x - w * 0.5f) * scale);
        float right = Mathf.Round(origin.x + (x + w * 0.5f) * scale);
        float bottom = Mathf.Round(origin.y + (y - h * 0.5f) * scale);
        float top = Mathf.Round(origin.y + (y + h * 0.5f) * scale);
        int i = buffer.currentVertCount;
        buffer.AddVert(new Vector3(left, bottom), tint, Vector2.zero);
        buffer.AddVert(new Vector3(left, top), tint, Vector2.zero);
        buffer.AddVert(new Vector3(right, top), tint, Vector2.zero);
        buffer.AddVert(new Vector3(right, bottom), tint, Vector2.zero);
        buffer.AddTriangle(i, i + 1, i + 2);
        buffer.AddTriangle(i, i + 2, i + 3);
    }
    #endregion
}
