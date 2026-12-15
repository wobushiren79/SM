using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>矿场研究树。每个节点表示一次目标等级，矿石节点额外记录各矿点进度。</summary>
public sealed partial class MineHud
{
    #region 研究面板
    private const int NodeWidth = 164, NodeHeight = 56;
    private static readonly string[] TalentIcons =
        { "speed", "dig", "ore", "crew", "veins", "pick", "glove", "drop", "shield", "focus", "recovery" };
    private readonly Dictionary<(Talent, int), ResearchNode> researchNodes = new();
    private readonly List<ResearchNode> pricedNodes = new(TalentIcons.Length);
    private ResearchNode previewed;
    private bool researching;
    private MineResearchMap researchMap;
    private RectTransform graph, connections;
    private (Talent talent, int level) selected = (Talent.Speed, 2);
    private Text selection, selectedRank, targetSlot, description, researchCost, researchLabel, researchHint;
    private Image selectedIcon, researchCoin;
    private Button researchButton;

    /// <summary>已揭示的节点复用图元，避免入账刷新时重复生成。</summary>
    private sealed class ResearchNode
    {
        public Talent talent;
        public int level;
        public long cost;
        public bool done;
        public RectTransform path;
        public Image[] segments;
        public CanvasGroup group;
        public Color borderColor;
        public bool wasVisible;
        public Image border, coin;
        public Text detail, rank;
        public MineResearchPress press;
    }

    /// <summary>裁剪区独立接收滚轮和拖动，顶部导航与底部预览固定在面板上。</summary>
    private void BuildTree()
    {
        tree = Panel("Research", 724, 398, 1004);
        researchHint = Label(tree, 185, 6, 240, 21, 14, Gold, TextAnchor.MiddleCenter, game.Text(1105));
        Label(tree, 185, 26, 240, 19, 13, Muted, TextAnchor.MiddleCenter, game.Text(1035));
        var area = Block(tree, 14, 58, 696, 248, Ink);
        area.raycastTarget = true;
        area.gameObject.AddComponent<RectMask2D>();
        researchMap = area.gameObject.AddComponent<MineResearchMap>();
        researchMap.holdChanged = ShowHold;
        for (int x = 27; x < 696; x += 64)
            for (int y = 27; y < 248; y += 64) Block(area.rectTransform, x, y, 2, 2, Stone);

        graph = Place(area.rectTransform, "Graph", 0, 0, 0, 0);
        graph.anchorMin = graph.anchorMax = graph.pivot = Vector2.one * 0.5f;
        connections = Place(graph, "Connections", 0, 0, 0, 0);
        var minus = ZoomButton(434, -1);
        var plus = ZoomButton(528, 1);
        var zoom = Label(tree, 468, 11, 58, 30, 15, Light, TextAnchor.MiddleCenter);
        researchMap.Initialize(graph, zoom, minus, plus);
        var center = ActionBar(tree, "Center", 570, 11, 94, 32, Stone, researchMap.Center);
        Label(center, 4, 1, 86, 28, 15, Mint, TextAnchor.MiddleCenter, game.Text(1074));

        Block(tree, 14, 314, 696, 70, Ink);
        Block(tree, 14, 314, 4, 70, Gold);
        selectedIcon = Icon(tree, TalentIcons[0], 28, 333, 32);
        selection = Label(tree, 72, 320, 132, 26, 17, Gold);
        selectedRank = Label(tree, 210, 320, 52, 26, 16, Muted);
        targetSlot = Label(tree, 268, 320, 172, 26, 15, Mint);
        researchCoin = Icon(tree, "coin", 450, 325, 16);
        researchCost = Label(tree, 472, 320, 70, 26, 16, Gold, TextAnchor.MiddleRight);
        description = Label(tree, 72, 346, 470, 30, 15, Light);
        var button = ActionBar(tree, "Research", 556, 323, 144, 52, Mint, Research, false);
        researchButton = button.GetComponent<Button>();
        researchLabel = Label(button, 6, 8, 132, 34, 17, Ink, TextAnchor.MiddleCenter);
    }

    /// <summary>使用像素色块绘制加减号，缩放操作以视口中心为锚点。</summary>
    private Button ZoomButton(int x, int direction)
    {
        var button = ActionBar(tree, direction > 0 ? "ZoomIn" : "ZoomOut", x, 11, 32, 32, Stone,
            () => researchMap.Zoom(direction, Vector2.zero));
        Block(button, 9, 13, 14, 4, Light);
        if (direction > 0) Block(button, 14, 8, 4, 14, Light);
        return button.GetComponent<Button>();
    }
    #endregion

    #region 节点与连线
    /// <summary>以移速二级为原点，左右主干、上方移速和下方两支分别沿独立轨道延伸。</summary>
    private static Vector2 NodePoint(Talent talent, int level)
    {
        int step = level - 1;
        return talent switch
        {
            Talent.Speed => new Vector2(0, 84 * (step - 1)),
            Talent.Dig => new Vector2(-194 * step, 0),
            Talent.Crew => new Vector2(194 * step, 0),
            Talent.Pick => new Vector2(-194, 84 * step),
            Talent.Veins => new Vector2(194, 84 * step),
            Talent.Ore => new Vector2(-102, -84 * step),
            Talent.Glove => new Vector2(102, -84 * step),
            Talent.Drop => new Vector2(-102 - 194 * step, -84),
            Talent.Stun => new Vector2(102 + 194 * step, -84),
            Talent.RestChance => new Vector2(-194 * (step + 1), 84),
            Talent.RestTime => new Vector2(194 * (step + 1), 84),
            _ => throw new System.ArgumentOutOfRangeException(nameof(talent))
        };
    }

    /// <summary>同一分支从上一级延伸，二级入口挂到对应的前置节点。</summary>
    private (Talent, int) Previous(Talent talent, int level)
    {
        return level > MineGame.UnlockLevel ? (talent, level - 1) :
            (game.ParentOf(talent) ?? Talent.Speed, MineGame.UnlockLevel);
    }

    /// <summary>将轴心放在线段起点，解锁时沿延伸方向缩放。两端各多留两像素连接直角。</summary>
    private static Image Segment(RectTransform path, Vector2 start, Vector2 end)
    {
        Vector2 delta = end - start;
        Vector2 direction = delta.normalized;
        var line = Block(path, 0, 0, Mathf.RoundToInt(Mathf.Abs(delta.x)) + 4,
            Mathf.RoundToInt(Mathf.Abs(delta.y)) + 4, Pine);
        line.rectTransform.pivot = (Vector2.one - direction) * 0.5f;
        line.rectTransform.anchoredPosition = start - direction * 2;
        return line;
    }

    /// <summary>按父卡片边缘到子卡片边缘的顺序创建连线。根节点下方两条支路分别拐弯。</summary>
    private Image[] Connect(RectTransform path, Talent talent, int level, Vector2 point)
    {
        if (talent == Talent.Speed && level == 2) return System.Array.Empty<Image>();
        var (parent, rank) = Previous(talent, level);
        Vector2 source = NodePoint(parent, rank);
        if (source.x != point.x && source.y != point.y)
        {
            Vector2 bend = (source + point) * 0.5f;
            Vector2 turn = new Vector2(point.x, bend.y);
            return new[]
            {
                Segment(path, new Vector2(bend.x, source.y - NodeHeight / 2), bend),
                Segment(path, bend, turn),
                Segment(path, turn, point + Vector2.up * (NodeHeight / 2))
            };
        }
        Vector2 edge = (point - source).normalized * (source.x == point.x ? NodeHeight : NodeWidth) * 0.5f;
        return new[] { Segment(path, source + edge, point - edge) };
    }

    /// <summary>卡片复用按钮的同卡点击判定，金色进度沿底边展开。子图元不拦截拖动和滚轮。</summary>
    private ResearchNode CreateNode(Talent talent, int level)
    {
        Vector2 point = NodePoint(talent, level);
        var path = Place(connections, $"{talent}_{level}", 0, 0, 0, 0);
        var border = Block(graph, 0, 0, NodeWidth, NodeHeight, Steel);
        border.rectTransform.pivot = Vector2.one * 0.5f;
        border.rectTransform.anchoredPosition = point;
        var card = ActionBar(border.rectTransform, $"{talent}_{level}", 2, 2, NodeWidth - 4, NodeHeight - 4, Stone,
            () => ClickNode(talent, level), false);
        var press = card.gameObject.AddComponent<MineResearchPress>();
        press.map = researchMap;
        press.progress = Block(card, 0, NodeHeight - 8, NodeWidth - 4, 4, Gold).rectTransform;
        press.progress.localScale = new Vector3(0f, 1f, 1f);
        Icon(card, TalentIcons[(int)talent], 8, 9, 32);
        Label(card, 46, 3, 108, 22, 15, Light, TextAnchor.MiddleLeft, TalentName(talent));
        Block(card, 46, 26, 24, 20, Night);
        researchMap.Include(point, border.rectTransform);
        return new ResearchNode
        {
            talent = talent,
            level = level,
            press = press,
            path = path,
            segments = Connect(path, talent, level, point),
            group = border.gameObject.AddComponent<CanvasGroup>(),
            border = border,
            rank = Label(card, 46, 26, 24, 20, 14, Gold, TextAnchor.MiddleCenter, level.ToString()),
            coin = Icon(card, "coin", 78, 28, 16),
            detail = Label(card, 76, 25, 78, 22, 14, Gold, TextAnchor.MiddleRight)
        };
    }
    #endregion

    #region 研究状态和购买
    /// <summary>长按时底栏先展示本次效果、矿点和单价。松开或取消时恢复原来的预览。</summary>
    private void ShowHold(bool ready)
    {
        researchHint.text = game.Text(ready ? 1106 : 1105);
        researchHint.color = ready ? Mint : Gold;
        if (tree.gameObject.activeInHierarchy) RefreshSelection();
    }

    /// <summary>首次单击预览，再点原卡或长按松开时与底栏共用一次研究流程。</summary>
    private void ClickNode(Talent talent, int level)
    {
        var card = researchNodes[(talent, level)].press;
        if (!researchMap.TakeClick(card, out bool buy)) return;
        selected = (talent, level);
        if (buy) Research();
        else
        {
            game.Click();
            RefreshSelection();
        }
    }

    /// <summary>按需创建可见等级。扩容时保留历史矿级，只暂时隐藏未开始研究的更高一级。</summary>
    private void RefreshTree()
    {
        pricedNodes.Clear();
        previewed = null;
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
                bool done = node.done = game.Completed(talent, level);
                bool current = level == next;
                bool redundant = current && game.Redundant(talent);
                long cost = node.cost = current ? game.Cost(talent) : 0;
                if (!done && cost > 0) pricedNodes.Add(node);
                node.press.canBuy = !done && cost > 0 && cost <= game.Gold;
                Highlight(node, false);
                node.coin.enabled = talent != Talent.Ore && !done && !redundant;
                var detail = node.detail.rectTransform;
                float left = node.coin.enabled ? 96 : 76;
                if (detail.offsetMin.x != left) detail.offsetMin = new Vector2(left, detail.offsetMin.y);
                node.detail.text = talent == Talent.Ore ? $"{game.OreCountAtLeast(level)} / {game.OreSlots}" :
                    redundant ? game.Text(1081) : done ? game.Text(1073) : Amount(cost);
                node.detail.color = done || redundant ? Mint : !current ? Muted : cost > game.Gold ? Coral : Gold;
            }
        }
        RefreshSelection();
    }

    /// <summary>入账时每条分支只检查当前有报价的节点。跨价位只改购买资格与颜色，不改变按下时的资格。</summary>
    private void RefreshResearchPrices()
    {
        foreach (var node in pricedNodes)
        {
            bool canBuy = game.Gold >= node.cost;
            if (node.press.canBuy == canBuy) continue;
            node.press.canBuy = canBuy;
            node.detail.color = canBuy ? Gold : Coral;
            if (node == previewed) RefreshResearchButton(node, false);
        }
    }

    /// <summary>只切换原预览与新预览的边框，保留其余节点的解锁动画。</summary>
    private void Highlight(ResearchNode node, bool chosen)
    {
        bool confirmed = researchMap.Armed == node.press || researchMap.Holding == node.press;
        node.borderColor = chosen ? (confirmed ? Gold : Muted) : node.done ? Mint : Steel;
        node.border.color = node.borderColor;
        node.rank.color = chosen ? Gold : node.done ? Mint : Light;
    }

    /// <summary>长按只会从可购买节点开始，取消后恢复原先选中的卡片和底栏。</summary>
    private void RefreshSelection()
    {
        var node = researchNodes[selected];
        if (researchMap.Holding != null)
        {
            foreach (var candidate in pricedNodes)
                if (candidate.press == researchMap.Holding) { node = candidate; break; }
        }
        if (previewed != null && previewed != node) Highlight(previewed, false);
        previewed = node;
        Highlight(node, true);
        bool current = node.level == game.NextLevel(node.talent);
        bool redundant = current && game.Redundant(node.talent);
        Preview(node.talent, node.level, node.done, current, redundant, node.cost);
        RefreshResearchButton(node, redundant);
    }

    /// <summary>固定栏预览该等级的变化、单次价格及下一处矿点。已研究节点仍然可以查看。</summary>
    private void Preview(Talent talent, int level, bool done, bool current, bool redundant, long cost)
    {
        selectedIcon.sprite = pixels.Icon(TalentIcons[(int)talent]);
        selection.text = TalentName(talent);
        selectedRank.text = $"{level} / {game.MaxLevel(talent)}";
        if (current && talent == Talent.Ore)
        {
            tokens.Clear();
            tokens[TextReplaceEnum.Value] = game.OreSlot.ToString();
            tokens[TextReplaceEnum.ValueRange] = game.OreSlots.ToString();
            targetSlot.text = TextHandler.Instance.GetTextReplace(game.Text(1072), tokens);
        }
        else targetSlot.text = "";
        if (redundant) description.text = game.Text(1082);
        else if (current || done) description.text = EffectText(talent, level);
        else
        {
            tokens.Clear();
            tokens[TextReplaceEnum.Name] = TalentName(talent);
            tokens[TextReplaceEnum.Value] = game.NextLevel(talent).ToString();
            description.text = TextHandler.Instance.GetTextReplace(game.Text(1016), tokens);
        }
        researchCoin.enabled = current && !redundant;
        researchCost.text = researchCoin.enabled ? Amount(cost) : "";
    }

    /// <summary>底栏按最新余额反馈，长按临时预览期间禁用单独购买。</summary>
    private void RefreshResearchButton(ResearchNode node, bool redundant)
    {
        bool shortfall = node.cost > game.Gold;
        researchButton.interactable = node.press.canBuy && researchMap.Holding == null;
        researchCost.color = shortfall ? Coral : Gold;
        researchLabel.text = game.Text(redundant ? 1081 : node.done ? 1073 : shortfall ? 1015 : 1004);
        researchLabel.color = researchButton.interactable ? Ink : node.done ? Mint : Muted;
    }

    /// <summary>成交前记录可见节点。同级矿点可原地续买，自动选中的下一级需要重新点选。</summary>
    private void Research()
    {
        researchMap.CancelPress();
        researchMap.FinishReveal();
        foreach (var node in researchNodes.Values) node.wasVisible = node.border.gameObject.activeSelf;
        var (talent, level) = selected;
        bool upgraded;
        // Upgrade 同步触发 Changed，等确定下一次选中目标后统一更新树。
        researching = true;
        try { upgraded = game.Upgrade(talent, level); }
        finally { researching = false; }
        if (!upgraded)
        {
            RefreshTree();
            return;
        }
        int next = game.NextLevel(talent);
        if (next != level) researchMap.Armed = null;
        if (next <= game.MaxLevel(talent) && game.Visible(talent, next)) selected = (talent, next);
        RefreshTree();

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
        researchMap.Reveal(min - padding, max + padding, DrawUnlock, revealed.Count > 0);
    }

    /// <summary>根据研究枚举读取对应的本地化标题。</summary>
    private string TalentName(Talent talent) => game.Text(talent < Talent.Stun
        ? 1017 + (int)talent : 1075 + (int)talent - (int)Talent.Stun);

    /// <summary>比较所选节点与上一级效果，矿石同时显示耐久和单块价值。</summary>
    private string EffectText(Talent talent, int level)
    {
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
        else tokens[talent == Talent.Pick ? TextReplaceEnum.AttackDamage : TextReplaceEnum.Value] = $"{before} → {after}";
        return TextHandler.Instance.GetTextReplace(game.Text(1025 + (int)talent), tokens);
    }
    #endregion

    #region 研究解锁反馈
    private ResearchNode purchased;
    private readonly List<ResearchNode> revealed = new(5);
    private readonly RectTransform[] glints = new RectTransform[4];

    /// <summary>购买卡片回弹，沿各条新线路错峰揭示下一步。逐点改造与满级时也会反馈本次成交。</summary>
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
            float t = progress - 0.04f * i;
            DrawPath(node.segments, Mathf.InverseLerp(0.08f, 0.41f, t), Mathf.InverseLerp(0.43f, 0.80f, t));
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
            line.color = Color.Lerp(Mint, Pine, fade);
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
