using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>矿场研究树。每个节点表示一次目标等级，矿石节点额外记录各矿点进度。</summary>
public sealed partial class MineHud
{
    #region 研究面板
    private const int NodeWidth = MineResearchPath.Width, NodeHeight = MineResearchPath.Height;
    internal static readonly string[] TalentIcons =
        { "speed", "dig", "ore", "crew", "veins", "pick", "glove", "drop", "shield", "focus", "recovery", "coin", "miner", "hat", "body" };
    private readonly Dictionary<(Talent, int), ResearchNode> researchNodes = new();
    private readonly List<ResearchNode> pricedNodes = new(TalentIcons.Length);
    private ResearchNode previewed;
    private bool researching;
    private MineResearchMap researchMap;
    private MineResearchEffects researchEffects;
    private RectTransform graph, connections;
    private Text overviewBalance;
    private Text popupTitle, popupRank, oreProgress, targetSlot, description, researchCost, researchLabel;
    private Image popupIcon, researchCoin, researchPriceSlot;

    /// <summary>已揭示的节点复用图元，避免入账刷新时重复生成。</summary>
    internal sealed class ResearchNode
    {
        public Talent talent;
        public int level;
        public long cost;
        public bool done;
        public RectTransform path, branch;
        public ResearchWire wire, branchWire;
        public CanvasGroup group;
        public Color borderColor, wireColor;
        public float hintStart = float.NegativeInfinity;
        public bool wasVisible;
        public Image border, face, icon, rank;
        public MineResearchPress press;
    }

    /// <summary>晶洞页眉固定操作提示与缩放键，深色点阵视口内只有研究图层参与缩放。</summary>
    private void BuildTree()
    {
        const int width = 696, height = 326;
        tree = Panel("Research", 724, 398, 1004);
        var hint = Label(tree, 132, 7, 204, 21, 14, Gold, TextAnchor.MiddleCenter, game.Text(1105));
        var navigation = Label(tree, 132, 26, 204, 19, 13, Light, TextAnchor.MiddleCenter, game.Text(1035));
        var balance = Inset(tree, 160, 11, 144, 30).rectTransform;
        Icon(balance, "coin", 10, 7, 16);
        overviewBalance = Label(balance, 32, 0, 100, 30, 16, Gold, TextAnchor.MiddleRight);
        Inset(tree, 10, 54, width + 8, height + 8);
        var area = Block(tree, 14, 58, width, height, Night);
        area.raycastTarget = true;
        area.gameObject.AddComponent<RectMask2D>();
        researchMap = area.gameObject.AddComponent<MineResearchMap>();
        var dot = Color.Lerp(Night, Light, 0.18f);
        for (int x = 27; x < width; x += 64)
            for (int y = 27; y < height; y += 64) Block(area.rectTransform, x, y, 2, 2, dot);

        graph = Place(area.rectTransform, "Graph", 0, 0, 0, 0);
        graph.anchorMin = graph.anchorMax = graph.pivot = Vector2.one * 0.5f;
        connections = Place(graph, "Connections", 0, 0, 0, 0);
        var overlay = Place(graph, "ResearchEffects", 0, 0, 0, 0);
        overlay.pivot = Vector2.one * 0.5f;
        researchEffects = overlay.gameObject.AddComponent<MineResearchEffects>();
        researchEffects.raycastTarget = false;
        var minus = ZoomButton(390, -1);
        var plus = ZoomButton(484, 1);
        Inset(tree, 424, 11, 58, 30);
        var zoom = Label(tree, 424, 11, 58, 30, 15, Light, TextAnchor.MiddleCenter);
        var center = ActionBar(tree, "Center", 528, 11, 94, 32, KeyStyle.Ivory, researchMap.Center);
        Label(center, 4, 1, 86, 28, 15, Ink, TextAnchor.MiddleCenter, game.Text(1074));
        var overview = ActionBar(tree, "Overview", 630, 11, 34, 32, KeyStyle.Ivory, researchMap.ToggleOverview);
        var fit = Place(overview, "Fit", 0, 0, 34, 32);
        for (int x = 0; x < 2; ++x)
        for (int y = 0; y < 2; ++y)
        {
            Block(fit, 8 + 11 * x, 6 + 15 * y, 7, 3, Ink);
            Block(fit, 8 + 15 * x, 6 + 11 * y, 3, 7, Ink);
        }
        var back = Icon(overview, "back", 9, 7, 16);
        researchMap.Initialize(graph, researchEffects, zoom, minus, plus, BuildResearchPopup(area.rectTransform),
            ShowResearchPopup, full =>
            {
                fit.gameObject.SetActive(!full);
                back.enabled = full;
                hint.enabled = navigation.enabled = !full;
                balance.gameObject.SetActive(full);
                if (full) overviewBalance.text = Amount(game.Gold);
                if (previewed != null) Preview(previewed);
            });
    }

    /// <summary>共用不拦截射线的详情卡，顶部为两位等级与九位报价留宽，下方保留两行说明和矿点、购买状态。</summary>
    private RectTransform BuildResearchPopup(RectTransform area)
    {
        var popup = Place(area, "ResearchPopup", 0, 0, 336, 104);
        popup.anchorMin = popup.anchorMax = popup.pivot = Vector2.one * 0.5f;
        popup.gameObject.SetActive(false);
        Sheet(popup);
        popupIcon = Icon(popup, TalentIcons[0], 12, 7, 32);
        popupTitle = Label(popup, 50, 8, 110, 28, 17, Ink);
        popupRank = Label(popup, 162, 8, 46, 28, 15, Muted, TextAnchor.MiddleCenter);
        researchPriceSlot = Inset(popup, 212, 8, 116, 28);
        researchCoin = Icon(popup, "coin", 218, 14, 16);
        researchCost = Label(popup, 236, 8, 86, 28, 16, Gold, TextAnchor.MiddleRight);
        Block(popup, 14, 39, 308, 1, Rule);
        description = Label(popup, 14, 40, 308, 36, 14, Ink);
        oreProgress = Label(popup, 14, 76, 50, 20, 14, Pine);
        targetSlot = Label(popup, 68, 76, 124, 20, 14, Muted);
        researchLabel = Label(popup, 192, 76, 130, 20, 14, Pine, TextAnchor.MiddleRight);
        return popup;
    }

    /// <summary>搪瓷键的深色加减号随面层弹动，缩放操作以视口中心为锚点。</summary>
    private Button ZoomButton(int x, int direction)
    {
        var button = ActionBar(tree, direction > 0 ? "ZoomIn" : "ZoomOut", x, 11, 32, 32, KeyStyle.Ivory,
            () => researchMap.Zoom(direction, Vector2.zero), out var zoom);
        Block(button, 9, 13, 14, 4, Ink);
        if (direction > 0) Block(button, 14, 8, 4, 14, Ink);
        return zoom;
    }
    #endregion

    #region 节点与连线
    /// <summary>绘制与流光共用编辑器计算出的折点，距离不含线段接头的重叠部分。</summary>
    internal sealed class ResearchWire
    {
        public readonly Vector2[] points;
        private readonly Image[] segments;
        public readonly float length;
        private readonly bool fromStart;

        /// <summary>沿前置到目标的方向创建连线并累计实际长度。</summary>
        public ResearchWire(RectTransform path, Vector2[] points, bool fromStart)
        {
            this.points = points;
            this.fromStart = fromStart;
            segments = new Image[points.Length - 1];
            for (int i = 0; i < segments.Length; i++)
            {
                segments[i] = Segment(path, points[i], points[i + 1]);
                length += Vector2.Distance(points[i], points[i + 1]);
            }
        }

        /// <summary>沿直角折线按距离取样，光点转弯时保持速度。</summary>
        public Vector2 PointAt(float distance)
        {
            for (int i = 1; i < points.Length; i++)
            {
                float span = Vector2.Distance(points[i - 1], points[i]);
                if (distance <= span) return Vector2.MoveTowards(points[i - 1], points[i], distance);
                distance -= span;
            }
            return points[^1];
        }

        /// <summary>按路径顺序展开新分支，静态刷新只改变颜色。</summary>
        public void Draw(Color tint, float progress = 1f)
        {
            // 起点的多条连接共用横线，避免最后绘制的分支改变整条线的颜色。
            if (fromStart) tint = new Color32(86, 184, 161, 255);
            for (int i = 0; i < segments.Length; ++i)
            {
                var line = segments[i];
                float amount = Mathf.Clamp01(progress * segments.Length - i);
                var rect = line.rectTransform;
                rect.localScale = points[i].x != points[i + 1].x
                    ? new Vector3(amount, 1, 1) : new Vector3(1, amount, 1);
                line.color = tint;
            }
        }
    }

    /// <summary>将轴心放在线段起点，解锁时沿延伸方向缩放。两端各多留两像素连接直角。</summary>
    private static Image Segment(RectTransform path, Vector2 start, Vector2 end)
    {
        Vector2 delta = end - start;
        Vector2 direction = delta.normalized;
        var line = Block(path, 0, 0, Mathf.RoundToInt(Mathf.Abs(delta.x)) + 4,
            Mathf.RoundToInt(Mathf.Abs(delta.y)) + 4, Steel);
        line.rectTransform.pivot = (Vector2.one - direction) * 0.5f;
        line.rectTransform.anchoredPosition = start - direction * 2;
        return line;
    }

    /// <summary>沿编辑器预览的折线逐段创建图元，支持任意方向的前置。</summary>
    private ResearchWire Connect(RectTransform path, int from, Vector2 point)
    {
        if (from == 0) return null;
        var points = MineResearchPath.Build(game.ResearchNode(from).point, point, game.researchCenters);
        return points.Length < 2 ? null : new ResearchWire(path, points, from == game.ResearchStart.Id);
    }

    /// <summary>编辑器、圆标和详情共用矿块、工具、套装帽子或首款身体图标，其他研究使用分支图标。</summary>
    internal static Sprite ResearchIcon(MinePixels pixels, Talent talent, int level) => talent switch
    {
        Talent.Ore => pixels.Chunk(level),
        Talent.Pick or Talent.Glove => pixels.ToolIcon(talent == Talent.Glove, level),
        Talent.Outfit => pixels.HatIcon(false, level),
        Talent.Body => pixels.BodyIcon(false, 1),
        _ => pixels.Icon(TalentIcons[(int)talent])
    };

    /// <summary>圆标只保留图标和等级签。固定命中层接收按压，交互只弹动图标，解锁时外框整体回弹。</summary>
    private ResearchNode CreateNode(Talent talent, int level)
    {
        var layout = game.ResearchNode(MineGame.StepId(talent, level));
        Vector2 point = layout.point;
        var path = Place(connections, $"{talent}_{level}", 0, 0, 0, 0);
        var branch = layout.parentId == 0 ? null : Place(path, "Branch", 0, 0, 0, 0);
        var border = Block(graph, 0, 0, NodeWidth, NodeHeight, Steel);
        border.rectTransform.pivot = Vector2.one * 0.5f;
        border.rectTransform.anchoredPosition = point;
        border.sprite = researchEffects.Disc;
        bool showRank = game.MaxLevel(talent) > MineGame.UnlockLevel;
        var hit = Place(border.rectTransform, $"{talent}_{level}", 0, 0, NodeWidth, NodeHeight + MineResearchPath.RankOverhang);
        var target = Paint(hit, Color.clear);
        target.raycastTarget = true;
        target.raycastPadding = new Vector4(0, 0, -2, -1);
        var face = Paint(Place(hit, "Face", 3, 3, NodeWidth - 6, NodeHeight - 6), Color.white);
        face.sprite = researchEffects.Disc;
        var control = hit.gameObject.AddComponent<MineHudButton>();
        Bind(control, face, () => Research(talent, level), false);
        var press = hit.gameObject.AddComponent<MineResearchPress>();
        press.map = researchMap;
        press.key = (talent, level);
        press.hasRank = showRank;
        var icon = Paint(Place(face.rectTransform, TalentIcons[(int)talent], 8, showRank ? 6 : 8, 32, 32), Color.white);
        icon.sprite = ResearchIcon(pixels, talent, level);
        control.UseIcon(icon.rectTransform);
        Image rank = null;
        if (showRank)
        {
            const int w = MineResearchPath.RankWidth, h = MineResearchPath.RankHeight;
            const int x = (NodeWidth - w) / 2, y = NodeHeight + MineResearchPath.RankOverhang - h;
            var rim = Block(hit, x - 2, y - 2, w + 4, h + 4, Night);
            rim.sprite = researchEffects.Pill;
            rim.rectTransform.pivot = new Vector2(0.5f, 0);
            rim.rectTransform.anchoredPosition = new Vector2(NodeWidth / 2f, -y - h - 2);
            rank = Block(rim.rectTransform, 2, 2, w, h, Color.white);
            rank.sprite = researchEffects.Pill;
            var label = Label(rank.rectTransform, 0, -2, w, h + 4, 14, Night, TextAnchor.MiddleCenter, level.ToString());
            label.fontStyle = FontStyle.Bold;
        }
        researchMap.Include(point, border.rectTransform);
        return new ResearchNode
        {
            talent = talent,
            level = level,
            press = press,
            path = path,
            wire = Connect(path, layout.Previous, point),
            branch = branch,
            branchWire = Connect(branch, layout.parentId, point),
            group = border.gameObject.AddComponent<CanvasGroup>(),
            border = border,
            face = face,
            icon = icon,
            rank = rank
        };
    }
    #endregion

    #region 研究状态和购买
    /// <summary>按需创建可见等级，按进度切换圆标状态。隐藏前置暂不绘制连线。</summary>
    private void RefreshTree()
    {
        if (researchMap.Overview) overviewBalance.text = Amount(game.Gold);
        pricedNodes.Clear();
        researchEffects.BeginTree(game);
        for (int i = 0; i < TalentIcons.Length; i++)
        {
            var talent = (Talent)i;
            int next = game.NextLevel(talent);
            for (int level = 2; level <= game.MaxLevel(talent); level++)
            {
                bool show = game.Visible(talent, level);
                researchNodes.TryGetValue((talent, level), out var node);
                if (node != null && node.border.gameObject.activeSelf != show)
                {
                    node.border.gameObject.SetActive(show);
                    node.path.gameObject.SetActive(show);
                }
                if (!show) continue;
                if (node == null)
                {
                    node = CreateNode(talent, level);
                    researchNodes.Add((talent, level), node);
                }
                if (node.branch != null)
                {
                    var layout = game.ResearchNode(MineGame.StepId(talent, level));
                    var parent = game.ResearchNode(layout.parentId);
                    node.branch.gameObject.SetActive(game.Visible(parent.talent, parent.level));
                }
                bool done = node.done = game.Completed(talent, level);
                bool current = level == next;
                long cost = node.cost = current ? game.Cost(talent) : 0;
                if (!done && cost > 0) pricedNodes.Add(node);
                node.press.canBuy = !done && cost > 0 && cost <= game.Gold;
                if (node != arriving) StyleNode(node);
                researchEffects.Include(node);
            }
        }
        researchEffects.transform.SetAsLastSibling();
        researchMap.RefreshOverview();
        if (previewed != null) ShowResearchPopup(previewed.press);
    }

    /// <summary>仅在报价门槛两侧切换时换肤。新够钱的圆标错峰亮一次，不改变按下时的资格。</summary>
    private void RefreshResearchPrices()
    {
        if (researchMap.Overview) overviewBalance.text = Amount(game.Gold);
        int hints = 0;
        foreach (var node in pricedNodes)
        {
            bool canBuy = game.Gold >= node.cost;
            if (node.press.canBuy == canBuy) continue;
            node.press.canBuy = canBuy;
            if (node != arriving) StyleNode(node);
            if (canBuy && game.Effects) researchEffects.Hint(node, hints++);
            else node.hintStart = float.NegativeInfinity;
            researchEffects.SetVerticesDirty();
            if (node == previewed) RefreshResearchStatus(node, false);
        }
    }

    /// <summary>已研究用薄荷绿，可买用金边，缺钱或暂不可买的节点用灰蓝边框和灰度图标。</summary>
    private void StyleNode(ResearchNode node)
    {
        bool ready = node.press.canBuy, dim = !node.done && !ready;
        node.press.hasMark = !node.done;
        node.borderColor = node.done ? MineResearchEffects.Completed : ready ? MineResearchEffects.Amber :
            new Color32(120, 146, 169, 255);
        node.wireColor = node.done ? new Color32(86, 184, 161, 255) :
            ready ? new Color32(214, 162, 79, 255) : new Color32(81, 104, 128, 255);
        node.face.color = node.done ? new Color32(27, 84, 84, 255) :
            dim ? new Color32(45, 63, 87, 255) : new Color32(83, 61, 49, 255);
        if (node.rank) node.rank.color = node.borderColor;
        node.icon.overrideSprite = dim ? researchEffects.Gray(node.icon.sprite) : null;
        if (revealed.Contains(node)) return;
        if (node != purchased) node.border.color = node.borderColor;
        node.wire?.Draw(node.wireColor);
        node.branchWire?.Draw(node.wireColor);
    }

    /// <summary>按可见前置回溯同项和跨项路径，合流处只高亮一次。</summary>
    private void ShowResearchPopup(MineResearchPress card)
    {
        previewed = card == null ? null : researchNodes[card.key];
        researchEffects.Hover(previewed);
        if (previewed == null) return;
        Trace(MineGame.StepId(previewed.talent, previewed.level));
        Preview(previewed);

        /// <summary>旧档可能已完成某节点而未购买新前置，只沿已显示的圆标继续。</summary>
        void Trace(int id)
        {
            if (id == 0) return;
            var layout = game.ResearchNode(id);
            if (!researchNodes.TryGetValue((layout.talent, layout.level), out var ancestor) ||
                !ancestor.border.gameObject.activeSelf || !researchEffects.Trace(ancestor)) return;
            Trace(layout.Previous);
            Trace(layout.parentId);
        }
    }

    /// <summary>预览悬停等级的变化、单次价格及下一处矿点。成交后仍展示当前等级，无报价时收起整个价格槽。</summary>
    private void Preview(ResearchNode node)
    {
        var talent = node.talent;
        int level = node.level;
        bool current = level == game.NextLevel(talent);
        bool redundant = current && game.Redundant(talent);
        popupIcon.sprite = ResearchIcon(pixels, talent, level);
        popupTitle.text = TalentName(talent);
        int limit = game.MaxLevel(talent);
        popupRank.text = limit > MineGame.UnlockLevel ? $"{level} / {limit}" : "";
        oreProgress.text = talent == Talent.Ore ? $"{game.OreCountAtLeast(level)} / {game.OreSlots}" : "";
        if (current && talent == Talent.Ore)
        {
            tokens.Clear();
            tokens[TextReplaceEnum.Value] = game.OreSlot.ToString();
            tokens[TextReplaceEnum.ValueRange] = game.OreSlots.ToString();
            targetSlot.text = TextHandler.Instance.GetTextReplace(game.Text(1072), tokens);
        }
        else targetSlot.text = "";
        if (redundant) description.text = game.Text(1082);
        else if (current || node.done) description.text = EffectText(talent, level);
        else
        {
            tokens.Clear();
            tokens[TextReplaceEnum.Name] = TalentName(talent);
            tokens[TextReplaceEnum.Value] = game.NextLevel(talent).ToString();
            description.text = TextHandler.Instance.GetTextReplace(game.Text(1016), tokens);
        }
        researchPriceSlot.enabled = researchCoin.enabled = node.cost > 0;
        researchCost.text = researchCoin.enabled ? Amount(node.cost) : "";
        RefreshResearchStatus(node, redundant);
    }

    /// <summary>根据完成状态和余额更新提示，欠款分别在深色报价槽与浅色卡片上用浅红和暗红标明。</summary>
    private void RefreshResearchStatus(ResearchNode node, bool redundant)
    {
        bool shortfall = node.cost > game.Gold;
        researchCost.color = shortfall ? Peach : Gold;
        researchLabel.text = researchMap.Overview ? game.Text(1074) : redundant ? game.Text(1081) : node.done ? game.Text(1073) :
            node.cost > 0 ? game.Text(shortfall ? 1015 : 1106) : "";
        researchLabel.color = shortfall && !researchMap.Overview ? Coral : Pine;
    }

    /// <summary>一次有效单击直接购买对应节点，逐点矿级每次只升级一处。</summary>
    private void Research(Talent talent, int level)
    {
        if (!researchMap.TakeClick(researchNodes[(talent, level)].press)) return;
        researchMap.FinishReveal();
        foreach (var node in researchNodes.Values) node.wasVisible = node.border.gameObject.activeSelf;
        bool upgraded;
        // Upgrade 同步触发 Changed，成交后统一更新一次树和悬停详情。
        researching = true;
        try { upgraded = game.Upgrade(talent, level); }
        finally { researching = false; }
        if (upgraded && game.Effects) arriving = researchNodes[(talent, level)];
        RefreshTree();
        if (!upgraded) return;

        purchased = researchNodes[(talent, level)];
        revealed.Clear();
        Vector2 min = purchased.border.rectTransform.anchoredPosition, max = min;
        foreach (var node in researchNodes.Values)
        {
            if (node.wasVisible || !node.border.gameObject.activeSelf) continue;
            revealed.Add(node);
            Vector2 point = node.border.rectTransform.anchoredPosition;
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        Vector2 padding = Vector2.one * MineResearchPath.Margin;
        Vector2 focus = revealed.Count > 0 ? revealed[0].border.rectTransform.anchoredPosition : min;
        float distance = Mathf.Max(purchased.wire?.length ?? 0f,
            purchased.branch && purchased.branch.gameObject.activeSelf ? purchased.branchWire?.length ?? 0f : 0f);
        travel = distance > 0f ? Mathf.Min(0.29f, 0.145f + distance * 0.00064f) : 0f;
        researchMap.Reveal(min - padding, max + padding, DrawUnlock, revealed.Count > 0, focus,
            game.Effects ? travel + MineResearchEffects.Celebration : 0f);
    }

    /// <summary>编辑器与游戏按同一组文本编号定位研究标题。</summary>
    internal static int TalentNameId(Talent talent) => talent switch
    {
        Talent.Shop => 1108,
        Talent.Skin => 1130,
        Talent.Outfit => 1179,
        Talent.Body => 1198,
        < Talent.Stun => 1017 + (int)talent,
        _ => 1075 + (int)talent - (int)Talent.Stun
    };

    /// <summary>根据研究枚举读取对应的本地化标题。</summary>
    private string TalentName(Talent talent) => game.Text(TalentNameId(talent));

    /// <summary>身体预览上架数量，套装预览帽服名称，工具预览单件属性，其他成长项比较前后两级效果。</summary>
    private string EffectText(Talent talent, int level)
    {
        if (talent == Talent.Shop) return game.Text(1109);
        if (talent == Talent.Skin) return game.Text(1131);
        if (talent == Talent.Body) return WithValue(1199, MineGame.BodyCount);
        int after = game.Value(talent, level);
        tokens.Clear();
        if (talent == Talent.Outfit)
        {
            tokens[TextReplaceEnum.Name] = StyleName(GearSlot.Hat, after);
            tokens[TextReplaceEnum.Value] = StyleName(GearSlot.Suit, after);
            return TextHandler.Instance.GetTextReplace(game.Text(1180), tokens);
        }
        int before = game.Value(talent, level - 1);
        if (talent >= Talent.Stun)
        {
            bool percent = talent == Talent.RestChance;
            tokens[TextReplaceEnum.Value] = percent ? before.ToString() : $"{MineGame.Seconds(before):0.#}";
            tokens[TextReplaceEnum.ValueRange] = percent ? after.ToString() : $"{MineGame.Seconds(after):0.#}";
            return TextHandler.Instance.GetTextReplace(game.Text(1078 + (int)talent - (int)Talent.Stun), tokens);
        }
        if (talent == Talent.Ore)
        {
            tokens[TextReplaceEnum.Name] = $"{game.OreName(before)} → {game.OreName(after)}";
            tokens[TextReplaceEnum.Value] = $"{game.OreHp(before)} → {game.OreHp(after)}";
            tokens[TextReplaceEnum.ValueRange] = $"{game.OreValue(before)} → {game.OreValue(after)}";
        }
        else if (talent == Talent.Pick) tokens[TextReplaceEnum.AttackDamage] = after.ToString();
        else if (talent == Talent.Glove) tokens[TextReplaceEnum.Value] = after.ToString();
        else tokens[TextReplaceEnum.Value] = $"{before} → {after}";
        return TextHandler.Instance.GetTextReplace(game.Text(1025 + (int)talent), tokens);
    }
    #endregion

    #region 研究解锁反馈
    private ResearchNode purchased, arriving;
    private readonly List<ResearchNode> revealed = new(5);
    private float travel;

    /// <summary>先沿前置线路送入流光，再让成交圆标回弹、亮起，向上展开新的分支。</summary>
    private void DrawUnlock(float progress)
    {
        float age = progress * (travel + MineResearchEffects.Celebration) - travel;
        if (arriving != null && age >= 0f)
        {
            StyleNode(arriving);
            arriving = null;
        }
        float pulse = age < 0f ? 0f : age < 0.09f ? Mathf.SmoothStep(-0.02f, 0.055f, age / 0.09f) :
            age < 0.23f ? Mathf.SmoothStep(0.055f, -0.01f, (age - 0.09f) / 0.14f) :
            Mathf.SmoothStep(-0.01f, 0f, (age - 0.23f) / 0.115f);
        purchased.border.rectTransform.localScale = Vector3.one * (1f + pulse);
        purchased.border.color = Color.Lerp(purchased.borderColor, Light, pulse / 0.055f);
        researchMap.CoverPopup(travel > 0f && age < 0.1f ? purchased.press : null);
        researchEffects.Purchase(progress < 1f ? purchased : null, travel, age);

        for (int i = 0; i < revealed.Count; ++i)
        {
            var node = revealed[i];
            float t = age / 0.58f - Mathf.Min(0.04f * i, 0.18f);
            float extend = Mathf.InverseLerp(0.08f, 0.41f, t);
            Color tint = Color.Lerp(Mint, node.wireColor, Mathf.InverseLerp(0.43f, 0.80f, t));
            node.wire?.Draw(tint, extend);
            node.branchWire?.Draw(tint, extend);
            float pop = Mathf.InverseLerp(0.34f, 0.81f, t);
            float scale = pop < 0.62f ? Mathf.SmoothStep(0.72f, 1.05f, pop / 0.62f) :
                Mathf.SmoothStep(1.05f, 1f, (pop - 0.62f) / 0.38f);
            node.group.alpha = Mathf.SmoothStep(0, 1, pop * 2f);
            node.group.blocksRaycasts = pop >= 0.5f;
            node.border.rectTransform.localScale = Vector3.one * scale;
            node.border.color = Color.Lerp(Mint, node.borderColor, pop);
        }
        if (progress < 1f) return;
        purchased = null;
        revealed.Clear();
    }
    #endregion
}
