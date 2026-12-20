using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>矿场研究树。每个节点表示一次目标等级，矿石节点额外记录各矿点进度。</summary>
public sealed partial class MineHud
{
    #region 研究面板
    private const int NodeWidth = MineResearchPath.Width, NodeHeight = MineResearchPath.Height;
    internal static readonly string[] TalentIcons =
        { "speed", "dig", "ore", "crew", "veins", "pick", "glove", "drop", "shield", "focus", "recovery", "coin", "miner" };
    private readonly Dictionary<(Talent, int), ResearchNode> researchNodes = new();
    private readonly List<ResearchNode> pricedNodes = new(TalentIcons.Length);
    private ResearchNode previewed;
    private bool researching;
    private MineResearchMap researchMap;
    private RectTransform graph, connections;
    private Text popupTitle, popupRank, targetSlot, description, researchCost, researchLabel;
    private Image popupIcon, researchCoin, researchPriceSlot;

    /// <summary>已揭示的节点复用图元，避免入账刷新时重复生成。</summary>
    private sealed class ResearchNode
    {
        public Talent talent;
        public int level;
        public long cost;
        public bool done;
        public RectTransform path, branch;
        public Image[] segments, branchSegments;
        public CanvasGroup group;
        public Color borderColor;
        public bool wasVisible;
        public Image border, coin;
        public Text detail, rank;
        public MineResearchPress press;
    }

    /// <summary>晶洞页眉固定操作提示与缩放键，深色点阵视口内只有研究图层参与缩放。</summary>
    private void BuildTree()
    {
        const int width = 696, height = 326;
        tree = Panel("Research", 724, 398, 1004);
        Label(tree, 132, 7, 204, 21, 14, Gold, TextAnchor.MiddleCenter, game.Text(1105));
        Label(tree, 132, 26, 204, 19, 13, Light, TextAnchor.MiddleCenter, game.Text(1035));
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
        var minus = ZoomButton(434, -1);
        var plus = ZoomButton(528, 1);
        Inset(tree, 468, 11, 58, 30);
        var zoom = Label(tree, 468, 11, 58, 30, 15, Light, TextAnchor.MiddleCenter);
        researchMap.Initialize(graph, zoom, minus, plus, BuildResearchPopup(area.rectTransform), ShowResearchPopup);
        var center = ActionBar(tree, "Center", 570, 11, 94, 32, KeyStyle.Ivory, researchMap.Center);
        Label(center, 4, 1, 86, 28, 15, Ink, TextAnchor.MiddleCenter, game.Text(1074));
    }

    /// <summary>全树共用不拦截射线的浅色详情卡，顶部独立显示报价，下方保留两行说明和矿点、购买状态。</summary>
    private RectTransform BuildResearchPopup(RectTransform area)
    {
        var popup = Place(area, "ResearchPopup", 0, 0, 336, 104);
        popup.anchorMin = popup.anchorMax = popup.pivot = Vector2.one * 0.5f;
        popup.gameObject.SetActive(false);
        Sheet(popup);
        popupIcon = Icon(popup, TalentIcons[0], 12, 7, 32);
        popupTitle = Label(popup, 52, 8, 130, 28, 17, Ink);
        popupRank = Label(popup, 184, 8, 42, 28, 15, Muted);
        researchPriceSlot = Inset(popup, 230, 8, 98, 28);
        researchCoin = Icon(popup, "coin", 238, 14, 16);
        researchCost = Label(popup, 256, 8, 64, 28, 16, Gold, TextAnchor.MiddleRight);
        Block(popup, 14, 39, 308, 1, Rule);
        description = Label(popup, 14, 40, 308, 36, 15, Ink);
        targetSlot = Label(popup, 14, 76, 160, 20, 14, Muted);
        researchLabel = Label(popup, 174, 76, 148, 20, 14, Pine, TextAnchor.MiddleRight);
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
    /// <summary>从亮青回落到暗青灰，确保静止线路在深色视口内仍能辨认。</summary>
    private static Color WireColor => Color.Lerp(Steel, Mint, 0.45f);

    /// <summary>将轴心放在线段起点，解锁时沿延伸方向缩放。两端各多留两像素连接直角。</summary>
    private static Image Segment(RectTransform path, Vector2 start, Vector2 end)
    {
        Vector2 delta = end - start;
        Vector2 direction = delta.normalized;
        var line = Block(path, 0, 0, Mathf.RoundToInt(Mathf.Abs(delta.x)) + 4,
            Mathf.RoundToInt(Mathf.Abs(delta.y)) + 4, WireColor);
        line.rectTransform.pivot = (Vector2.one - direction) * 0.5f;
        line.rectTransform.anchoredPosition = start - direction * 2;
        return line;
    }

    /// <summary>沿编辑器预览的折线逐段创建图元，支持任意方向的前置。</summary>
    private Image[] Connect(RectTransform path, int from, Vector2 point)
    {
        if (from == 0) return System.Array.Empty<Image>();
        var points = MineResearchPath.Build(game.ResearchNode(from).point, point, game.researchCenters);
        var lines = new Image[points.Length - 1];
        for (int i = 0; i < lines.Length; i++) lines[i] = Segment(path, points[i], points[i + 1]);
        return lines;
    }

    /// <summary>装备研究直接展示该级商品，卡片与弹窗读取同一张模型缩略图。</summary>
    private Sprite ResearchIcon(Talent talent, int level) => talent is Talent.Pick or Talent.Glove
        ? pixels.ToolIcon(talent == Talent.Glove, level)
        : pixels.Icon(TalentIcons[(int)talent]);

    /// <summary>搪瓷卡片的深色槽显示价格或进度。根节点判定同卡点击，交互只弹动图标，保留外框解锁动画。</summary>
    private ResearchNode CreateNode(Talent talent, int level)
    {
        var layout = game.ResearchNode(MineGame.StepId(talent, level));
        Vector2 point = layout.point;
        var path = Place(connections, $"{talent}_{level}", 0, 0, 0, 0);
        var branch = layout.parentId == 0 ? null : Place(path, "Branch", 0, 0, 0, 0);
        var border = Block(graph, 0, 0, NodeWidth, NodeHeight, Steel);
        border.rectTransform.pivot = Vector2.one * 0.5f;
        border.rectTransform.anchoredPosition = point;
        var card = ActionBar(border.rectTransform, $"{talent}_{level}", 2, 2, NodeWidth - 4, NodeHeight - 4, KeyStyle.Ivory,
            () => Research(talent, level), out var control, false);
        var press = control.gameObject.AddComponent<MineResearchPress>();
        press.map = researchMap;
        press.key = (talent, level);
        var icon = Paint(Place(card, TalentIcons[(int)talent], 8, 9, 32, 32), Color.white);
        icon.sprite = ResearchIcon(talent, level);
        control.UseIcon(icon.rectTransform);
        Label(card, 46, 3, 108, 22, 15, Ink, TextAnchor.MiddleLeft, TalentName(talent));
        bool showRank = game.MaxLevel(talent) > MineGame.UnlockLevel;
        Inset(card, 66, 25, 88, 22);
        researchMap.Include(point, border.rectTransform);
        return new ResearchNode
        {
            talent = talent,
            level = level,
            press = press,
            path = path,
            segments = Connect(path, layout.Previous, point),
            branch = branch,
            branchSegments = Connect(branch, layout.parentId, point),
            group = border.gameObject.AddComponent<CanvasGroup>(),
            border = border,
            rank = Label(card, 44, 25, 20, 22, 15, Ink, TextAnchor.MiddleCenter,
                showRank ? level.ToString() : ""),
            coin = Icon(card, "coin", 71, 28, 16),
            detail = Label(card, 74, 25, 72, 22, 14, Gold, TextAnchor.MiddleRight)
        };
    }
    #endregion

    #region 研究状态和购买
    /// <summary>按需创建可见等级，数字紧靠金币右对齐，进度或状态单独居中。隐藏前置暂不绘制连线。</summary>
    private void RefreshTree()
    {
        pricedNodes.Clear();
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
                bool redundant = current && game.Redundant(talent);
                long cost = node.cost = current ? game.Cost(talent) : 0;
                if (!done && cost > 0) pricedNodes.Add(node);
                node.press.canBuy = !done && cost > 0 && cost <= game.Gold;
                Highlight(node, node == previewed);
                node.coin.enabled = talent != Talent.Ore && !done && !redundant;
                var detail = node.detail.rectTransform;
                float left = node.coin.enabled ? 89 : 74;
                if (detail.offsetMin.x != left) detail.offsetMin = new Vector2(left, detail.offsetMin.y);
                node.detail.alignment = node.coin.enabled ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
                node.detail.text = talent == Talent.Ore ? $"{game.OreCountAtLeast(level)} / {game.OreSlots}" :
                    redundant ? game.Text(1081) : done ? game.Text(1073) : Amount(cost);
                node.detail.color = done || redundant ? Mint : !current ? Light : cost > game.Gold ? Peach : Gold;
            }
        }
        if (previewed != null) Preview(previewed);
    }

    /// <summary>入账时每条分支只检查当前有报价的节点。跨价位只改购买资格与颜色，不改变按下时的资格。</summary>
    private void RefreshResearchPrices()
    {
        foreach (var node in pricedNodes)
        {
            bool canBuy = game.Gold >= node.cost;
            if (node.press.canBuy == canBuy) continue;
            node.press.canBuy = canBuy;
            node.detail.color = canBuy ? Gold : Peach;
            if (node == previewed) RefreshResearchStatus(node, false);
        }
    }

    /// <summary>悬停使用金边、完成使用绿边，浅底等级文字同步采用对应深色。</summary>
    private void Highlight(ResearchNode node, bool chosen)
    {
        node.borderColor = chosen ? Gold : node.done ? Green : Steel;
        node.border.color = node.borderColor;
        node.rank.color = chosen ? Copper : node.done ? Pine : Ink;
    }

    /// <summary>只高亮当前悬停节点，移出时恢复原来的完成状态。</summary>
    private void ShowResearchPopup(MineResearchPress card)
    {
        if (previewed != null) Highlight(previewed, false);
        previewed = card == null ? null : researchNodes[card.key];
        if (previewed == null) return;
        Highlight(previewed, true);
        Preview(previewed);
    }

    /// <summary>预览悬停等级的变化、单次价格及下一处矿点。成交后仍展示当前等级，无报价时收起整个价格槽。</summary>
    private void Preview(ResearchNode node)
    {
        var talent = node.talent;
        int level = node.level;
        bool current = level == game.NextLevel(talent);
        bool redundant = current && game.Redundant(talent);
        popupIcon.sprite = ResearchIcon(talent, level);
        popupTitle.text = TalentName(talent);
        int limit = game.MaxLevel(talent);
        popupRank.text = limit > MineGame.UnlockLevel ? $"{level} / {limit}" : "";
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
        researchLabel.text = redundant ? game.Text(1081) : node.done ? game.Text(1073) :
            node.cost > 0 ? game.Text(shortfall ? 1015 : 1106) : "";
        researchLabel.color = shortfall ? Coral : Pine;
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
        Vector2 padding = new Vector2(NodeWidth / 2, NodeHeight / 2);
        Vector2 focus = revealed.Count > 0 ? revealed[0].border.rectTransform.anchoredPosition : min;
        researchMap.Reveal(min - padding, max + padding, DrawUnlock, revealed.Count > 0, focus);
    }

    /// <summary>编辑器与游戏按同一组文本编号定位研究标题。</summary>
    internal static int TalentNameId(Talent talent) => talent switch
    {
        Talent.Shop => 1108,
        Talent.Skin => 1130,
        < Talent.Stun => 1017 + (int)talent,
        _ => 1075 + (int)talent - (int)Talent.Stun
    };

    /// <summary>根据研究枚举读取对应的本地化标题。</summary>
    private string TalentName(Talent talent) => game.Text(TalentNameId(talent));

    /// <summary>装备研究预览将上架的单件属性，其他成长项比较前后两级效果。</summary>
    private string EffectText(Talent talent, int level)
    {
        if (talent == Talent.Shop) return game.Text(1109);
        if (talent == Talent.Skin) return game.Text(1131);
        int before = game.Value(talent, level - 1);
        int after = game.Value(talent, level);
        tokens.Clear();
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
    private ResearchNode purchased;
    private readonly List<ResearchNode> revealed = new(5);
    private readonly RectTransform[] glints = new RectTransform[4];

    /// <summary>购买卡片回弹，同项与跨项连线一起展开。限制总错峰时间，确保任意数量的分支均能完整显现。</summary>
    private void DrawUnlock(float progress)
    {
        float pulse = progress < 0.18f ? Mathf.SmoothStep(0, 1, progress / 0.18f) :
            Mathf.SmoothStep(1, 0, (progress - 0.18f) / 0.36f);
        var card = purchased.border.rectTransform;
        card.localScale = Vector3.one * (1f + 0.08f * pulse);
        purchased.border.color = Color.Lerp(purchased.borderColor, Light, pulse);
        DrawGlints(card.anchoredPosition, progress);
        for (int i = 0; i < revealed.Count; ++i)
        {
            var node = revealed[i];
            float t = progress - Mathf.Min(0.04f * i, 0.18f);
            DrawPath(node.segments, Mathf.InverseLerp(0.08f, 0.41f, t), Mathf.InverseLerp(0.43f, 0.80f, t));
            DrawPath(node.branchSegments, Mathf.InverseLerp(0.08f, 0.41f, t), Mathf.InverseLerp(0.43f, 0.80f, t));
            float pop = Mathf.InverseLerp(0.34f, 0.81f, t);
            float scale = pop < 0.62f ? Mathf.SmoothStep(0.72f, 1.05f, pop / 0.62f) :
                Mathf.SmoothStep(1.05f, 1f, (pop - 0.62f) / 0.38f);
            node.group.alpha = Mathf.SmoothStep(0, 1, pop * 2f);
            node.group.blocksRaycasts = pop >= 0.5f;
            node.border.rectTransform.localScale = Vector3.one * scale;
            node.border.color = Color.Lerp(Mint, node.borderColor, pop);
        }
    }

    /// <summary>依次点亮直线或折线，再回到常态颜色。</summary>
    private static void DrawPath(Image[] segments, float progress, float fade)
    {
        for (int i = 0; i < segments.Length; ++i)
        {
            var line = segments[i];
            float amount = Mathf.Clamp01(progress * segments.Length - i);
            var rect = line.rectTransform;
            rect.localScale = rect.sizeDelta.x > rect.sizeDelta.y
                ? new Vector3(amount, 1, 1) : new Vector3(1, amount, 1);
            line.color = Color.Lerp(Mint, WireColor, fade);
        }
    }

    /// <summary>从成交卡片四角向外散出像素星光。全树复用四个图元，关闭特效时跳过。</summary>
    private void DrawGlints(Vector2 center, float progress)
    {
        float t = Mathf.InverseLerp(0.06f, 0.7f, progress);
        bool show = game.Effects && t > 0 && t < 1;
        for (int i = 0; i < glints.Length; ++i)
        {
            var star = glints[i];
            if (show && star == null)
            {
                star = glints[i] = Place(graph, "Glint", 0, 0, 0, 0);
                Block(star, -2, -6, 4, 12, Gold);
                Block(star, -6, -2, 12, 4, Gold);
                Block(star, -2, -2, 4, 4, Light);
            }
            if (star == null) continue;
            if (star.gameObject.activeSelf != show) star.gameObject.SetActive(show);
            if (!show) continue;
            float drift = t * (2f - t);
            star.anchoredPosition = center + new Vector2((i % 2 == 0 ? -1 : 1) * (76 + 18 * drift),
                (i < 2 ? -1 : 1) * (26 + 16 * drift));
            star.localScale = Vector3.one * Mathf.Sin(t * Mathf.PI);
        }
    }
    #endregion
}
