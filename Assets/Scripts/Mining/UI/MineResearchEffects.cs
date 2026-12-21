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
    private static readonly Color32 Ice = new(104, 251, 195, 255);
    private static readonly Color32 Spark = new(255, 229, 132, 255);
    private readonly List<Node> nodes = new();
    private readonly List<Node> visible = new(), badges = new();
    private Rect view;
    private Node hover, purchase;
    private MineGame game;
    private GTaskCancel idleCancel;
    private float clock, travel, age;
    private bool hasArrow;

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

    /// <summary>按卡片外沿和星屑半径扩展裁剪包围盒，支持图层原点以外的远端分支。</summary>
    internal void Include(Node node)
    {
        nodes.Add(node);
        node.hintStart = float.NegativeInfinity;
        CheckView(node);
        Vector2 p = node.border.rectTransform.anchoredPosition;
        var extent = new Vector2(Mathf.Abs(p.x) + 108, Mathf.Abs(p.y) + 56);
        rectTransform.sizeDelta = Vector2.Max(rectTransform.sizeDelta, extent * 2f);
    }

    /// <summary>只在拖动、缩放或自动跟随时重新筛选，避免每帧绘制整棵树。</summary>
    internal void SetView(Rect bounds)
    {
        if (view == bounds) return;
        view = bounds;
        visible.Clear();
        badges.Clear();
        foreach (var node in nodes) CheckView(node);
        SetVerticesDirty();
    }

    /// <summary>保留卡片外扩的星屑范围，轮流闪光只挑选视口内的勾章。</summary>
    private void CheckView(Node node)
    {
        Vector2 p = node.border.rectTransform.anchoredPosition;
        if (!view.Overlaps(new Rect(p.x - 108, p.y - 56, 216, 112))) return;
        visible.Add(node);
        if (node.done && view.Contains(p + new Vector2(64, 13))) badges.Add(node);
    }

    /// <summary>同一次入账只为新跨线的卡片安排一次提示，并限制末张卡片的等待时间。</summary>
    internal void Hint(Node node, int index) => node.hintStart = clock + Mathf.Min(0.115f * index, 0.46f);

    /// <summary>悬停四角独立于卡片状态。</summary>
    internal void Hover(Node node)
    {
        hover = node;
        SetVerticesDirty();
    }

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
        if (!game.Effects) SetVerticesDirty();
        else if (Mathf.FloorToInt(clock * 30f) != Mathf.FloorToInt(previous * 30f) &&
            (hasArrow || Glint(clock) > 0f || Glint(previous) > 0f)) SetVerticesDirty();
    }

    /// <summary>没有可见勾章时，静止期间无需刷新网格。</summary>
    private float Glint(float time) => badges.Count == 0 ? 0f : Beat(time % 4.4f, 1.5f, 1.68f, 1.88f);

    /// <summary>关窗即停止等待，清空暂态，重开时不继续播放上次提示。</summary>
    protected override void OnDisable()
    {
        idleCancel?.Cancel();
        hover = purchase = null;
        clock = 0f;
        base.OnDisable();
    }
    #endregion

    #region 图标灰度缓存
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
    private static readonly string[] Arrow =
    {
        "....c....", "...chc...", "..chwhc..", ".chyhyoc.", "chyyyyyoc",
        "cccoyoccc", "..cyyoc..", "..coorc..", "..ccccc.."
    };

    /// <summary>卡片用当前实际缩放及透明度，新分支淡入时标记同步出现。</summary>
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        buffer = mesh;
        bool motion = game != null && game.Effects;
        var glint = motion && purchase == null && badges.Count > 0
            ? badges[Mathf.FloorToInt(clock / 4.4f) % badges.Count] : null;
        hasArrow = false;
        foreach (var node in visible)
        {
            origin = node.border.rectTransform.anchoredPosition;
            scale = node.border.rectTransform.localScale.x;
            opacity = node.group.alpha;
            bool buying = motion && node == purchase;
            if (buying && age < 0f) continue;
            if (node.done)
            {
                if (motion) Glow(Ice, 0.12f);
                Badge(buying, glint == node);
            }
            else if (node.press.canBuy)
            {
                hasArrow = true;
                Ready(node, motion);
            }
            if (node == hover && !buying) Corners();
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
            Star(73 + 6 * hint, 21 + 12 * hint, 6 * star, Spark, star);
        }
        else if (motion)
        {
            Glow(Amber, 0.12f + 0.29f * Beat(phase, 0.48f, 0.69f, 1f));
            lift = 3 * Beat(phase, 0.56f, 0.65f, 0.73f) + 2 * Beat(phase, 0.73f, 0.81f, 0.88f);
        }
        Box(30, -20, 80, 2, Amber);
        Box(30, -20, 38, 2, Spark);
        DrawArrow(64, 12 + Mathf.Round(lift), size);
    }

    /// <summary>两像素一格，同一行相邻同色像素合为一个矩形。</summary>
    private void DrawArrow(float x, float y, float size)
    {
        for (int row = 0; row < Arrow.Length; ++row)
        {
            string line = Arrow[row];
            for (int col = 0; col < line.Length; ++col)
            {
                char key = line[col];
                if (key == '.') continue;
                Color32 ink = key switch
                {
                    'c' => new Color32(74, 53, 73, 255),
                    'h' => new Color32(255, 239, 155, 255),
                    'w' => Color.white,
                    'y' => new Color32(255, 202, 57, 255),
                    'o' => new Color32(242, 140, 39, 255),
                    _ => new Color32(171, 73, 50, 255)
                };
                int start = col;
                while (col + 1 < line.Length && line[col + 1] == key) ++col;
                Box(x + (start + col - 8) * size, y + (8 - 2 * row) * size, (col - start + 1) * 2 * size, 2 * size, ink);
            }
        }
    }

    /// <summary>完成徽章从大到小盖下并回弹，静止后每次只有一枚徽章闪光。</summary>
    private void Badge(bool buying, bool shine)
    {
        float t = buying ? (age - 0.128f) / 0.245f : 1f;
        if (t <= 0f) return;
        float size = t < 0.64f ? Mathf.Lerp(1.66f, 0.84f, t / 0.64f) :
            t < 0.84f ? Mathf.Lerp(0.84f, 1.07f, (t - 0.64f) / 0.2f) : Mathf.Lerp(1.07f, 1, (t - 0.84f) / 0.16f);
        float alpha = Mathf.Clamp01(t / 0.36f);
        Color32 green = new(18, 113, 75, 255);
        Box(64, 13, 20 * size, 12 * size, green, alpha);
        Box(64, 13 + 7.5f * size, 14 * size, 3 * size, green, alpha);
        Box(64, 13 - 7.5f * size, 14 * size, 3 * size, green, alpha);
        for (int i = -2; i <= 4; ++i)
            Box(64 + (2 * i - 1) * size, 13 + (2 * Mathf.Abs(i) - 4) * size, 4 * size, 4 * size, Color.white, alpha);
        if (!shine) return;
        float flash = Glint(clock);
        Star(73, 21, 5 * flash, Spark, flash);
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
        (-82, 16, -12, 13, 5, true), (-69, 28, -5, 18, 2, false), (-20, 28, -4, 14, 2, false),
        (36, 28, 4, 18, 2, true), (82, 19, 12, 14, 6, true), (82, 7, 16, 4, 2, false),
        (82, -21, 10, -11, 4, false), (51, -28, 7, -14, 2, true), (-20, -28, -5, -14, 2, false),
        (-82, -16, -13, -9, 4, true), (-82, 0, -14, 2, 2, false)
    };

    /// <summary>薄荷外环扩散，斜向扫光逐行裁在卡面内。交错散开十字星与方形碎屑。</summary>
    private void Celebrate()
    {
        Glow(Ice, 0.56f * Beat(age, 0, 0.09f, 0.35f));
        Frame(Mathf.Round(age * 28), 2, Ice, Beat(age, 0, 0.08f, 0.4f));
        float sweep = (age - 0.045f) / 0.46f;
        if (sweep > 0f && sweep < 1f)
        {
            float x = Mathf.SmoothStep(-112f, 112f, sweep);
            for (int y = -23; y <= 23; y += 2)
            {
                float mid = x + y * 0.55f;
                float left = Mathf.Max(-77, mid - 14), right = Mathf.Min(77, mid + 14);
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
        Star(73 + 7 * age, 20 + 12 * age, 7 * flash, Spark, flash);
    }
    #endregion

    #region 像素图元
    private VertexHelper buffer;
    private Vector2 origin;
    private float scale, opacity;

    /// <summary>按起点、峰值、终点生成一次缓入缓出。</summary>
    private static float Beat(float t, float start, float peak, float end) => t < peak
        ? Mathf.SmoothStep(0, 1, (t - start) / (peak - start))
        : Mathf.SmoothStep(1, 0, (t - peak) / (end - peak));

    /// <summary>只在原边框外侧绘制四枚金色折角。</summary>
    private void Corners()
    {
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        {
            Box(x * 80, y * 31, 12, 2, MineHud.Gold);
            Box(x * 85, y * 26, 2, 8, MineHud.Gold);
        }
    }

    /// <summary>三层向外减弱的像素光晕。</summary>
    private void Glow(Color tint, float alpha)
    {
        Frame(0, 2, tint, alpha * 0.7f);
        Frame(2, 2, tint, alpha * 0.35f);
        Frame(4, 3, tint, alpha * 0.14f);
    }

    /// <summary>从原边沿向外扩展，四边不重复混色。</summary>
    private void Frame(float distance, float width, Color tint, float alpha)
    {
        if (alpha <= 0f) return;
        float x = MineResearchPath.Width * 0.5f + distance, y = MineResearchPath.Height * 0.5f + distance;
        for (int side = -1; side <= 1; side += 2)
        {
            Box(0, (y + width * 0.5f) * side, 2 * (x + width), width, tint, alpha);
            Box((x + width * 0.5f) * side, 0, width, 2 * y, tint, alpha);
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

    /// <summary>在卡片局部坐标绘制矩形，分别对齐四边，保证箭头各色块严密拼接。</summary>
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
