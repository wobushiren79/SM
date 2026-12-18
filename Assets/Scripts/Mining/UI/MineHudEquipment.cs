using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>工人身边的个人装备页与基地的装备商店。两页共用装备名称、属性和库存规则。</summary>
public sealed partial class MineHud
{
    #region 个人装备
    private RectTransform equipment;
    private MineWorld.Worker inspected;
    private Vector2 equipmentAnchor;
    private Text workerName;
    private Image equippedIcon;
    private (Button button, Image icon, Text name, Text effect, Text state, Image mark)[] gearRows;

    /// <summary>右键或刚提起时锁定本人。松手后停在最后的画布位置，便于点击。</summary>
    internal void OpenEquipment(MineWorld.Worker worker, Vector2 center)
    {
        if (equipment == null) BuildEquipment();
        inspected = worker;
        equipmentAnchor = center;
        Show(equipment);
    }

    /// <summary>只移动仍打开的装备页。拖动中按 ESC 关闭时不再打开。</summary>
    internal void FollowWorker(Vector2 center)
    {
        if (equipment != null && visible == equipment && center != equipmentAnchor) PlaceEquipment(center);
    }

    /// <summary>在身体旁边留出抓取空间，按逻辑画布限位。八像素内边距包含开窗回弹的最大增量。</summary>
    private void PlaceEquipment(Vector2 center)
    {
        equipmentAnchor = center;
        var area = ((RectTransform)transform).rect.size;
        var half = equipment.sizeDelta * 0.5f;
        float gap = half.x + 40;
        bool right = center.x + gap + half.x + 8 <= area.x || center.x <= area.x * 0.5f;
        float x = center.x + (right ? gap : -gap);
        equipment.anchoredPosition = new Vector2(
            Mathf.Clamp(Mathf.Round(x), half.x + 8, area.x - half.x - 8),
            Mathf.Clamp(Mathf.Round(center.y), half.y + 8, area.y - half.y - 8));
    }

    /// <summary>两种职业共用一组工具行，按钮始终操作当前选中的工人。</summary>
    private void BuildEquipment()
    {
        int levels = Mathf.Max(game.MaxLevel(Talent.Pick), game.MaxLevel(Talent.Glove));
        int bottom = 60 + levels * 42;
        equipment = Panel("Equipment", 352, bottom + 52, 1128, out equippedIcon, true);
        workerName = Label(equipment, 184, 11, 110, 30, 16, Mint, TextAnchor.MiddleRight);
        gearRows = new (Button, Image, Text, Text, Text, Image)[levels];
        for (int i = 0; i < levels; ++i)
        {
            int level = i + 1;
            var face = ActionBar(equipment, $"Level{level}", 14, 60 + 42 * i, 324, 39, Stone,
                () => SelectEquipment(level), out var button);
            var mark = Block(face, 0, 0, 4, 36, Mint);
            var icon = Paint(Place(face, "Tool", 10, 2, 32, 32), Color.white);
            var title = Label(face, 50, 4, 98, 28, 15, Light);
            var effect = Label(face, 150, 4, 72, 28, 14, Muted, TextAnchor.MiddleRight);
            Block(face, 232, 6, 86, 24, Night);
            var state = Label(face, 234, 6, 82, 24, 14, Mint, TextAnchor.MiddleCenter);
            gearRows[i] = (button, icon, title, effect, state, mark);
        }
        BuildSkinEditor(bottom);
    }

    /// <summary>按研究、持有、空闲和本人穿戴区分选择状态，已占用的单件不能被另一个人取走。</summary>
    private void RefreshEquipment()
    {
        bool porter = inspected.Porter;
        int index = inspected.Index;
        var talent = porter ? Talent.Glove : Talent.Pick;
        int equipped = game.EquipmentLevel(porter, index);
        equippedIcon.sprite = pixels.ToolIcon(porter, equipped);
        workerName.text = WithValue(porter ? 1111 : 1110, index + 1);
        for (int i = 0; i < gearRows.Length; ++i)
        {
            int level = i + 1;
            var row = gearRows[i];
            bool valid = level <= game.MaxLevel(talent);
            row.button.gameObject.SetActive(valid);
            if (!valid) continue;
            bool current = equipped == level;
            bool researched = level <= game.Level(talent);
            bool spare = game.Available(porter, level) > 0;
            bool forSale = game.EquipmentCost(porter, level) > 0;
            row.icon.sprite = pixels.ToolIcon(porter, level);
            row.name.text = WithValue(porter ? 1113 : 1112, level);
            row.effect.text = WithValue(porter ? 1115 : 1114, game.Value(talent, level));
            row.name.color = current ? Mint : researched ? Light : Muted;
            row.mark.enabled = current;
            row.button.interactable = !current && (spare || forSale);
            row.state.color = current || spare ? Mint : forSale ? Gold : Muted;
            row.state.text = game.Text(current ? 1117 : spare ? 1118 : !researched ? 1119 :
                !forSale ? 1127 : game.Owned(porter, level) > 0 ? 1121 : 1120);
        }
    }

    /// <summary>有空闲件时立即换装。未买或全被占用时只进入商店，购买需另点确认。</summary>
    private void SelectEquipment(int level)
    {
        bool porter = inspected.Porter;
        if (level == game.EquipmentLevel(porter, inspected.Index)) return;
        if (game.Available(porter, level) > 0) game.Equip(porter, inspected.Index, level);
        else if (game.EquipmentCost(porter, level) > 0) OpenShop();
    }

    /// <summary>姓名编号、工具档位和实际属性采用当前语言的数值模板。</summary>
    private string WithValue(int id, int value)
    {
        tokens.Clear();
        tokens[TextReplaceEnum.Value] = value.ToString();
        return TextHandler.Instance.GetTextReplace(game.Text(id), tokens);
    }
    #endregion

    #region 个人肤色
    private RectTransform skinEditor;
    private Image skinPreview;
    private Text skinHint, skinHex;
    private Button resetSkin;
    private (Slider slider, Text value)[] skinChannels;

    /// <summary>保留旧档色样。未研究时只显示解锁提示，研究后提供三个 0～255 的整数通道。</summary>
    private void BuildSkinEditor(int top)
    {
        Block(equipment, 14, top + 2, 324, 2, Stone);
        Block(equipment, 14, top + 12, 28, 28, Steel);
        skinPreview = Block(equipment, 16, top + 14, 24, 24, Color.white);
        skinHint = Label(equipment, 52, top + 11, 286, 30, 14, Muted, TextAnchor.MiddleLeft, game.Text(1132));
        skinEditor = Place(equipment, "RGB", 14, top, 324, 134);
        Label(skinEditor, 38, 11, 96, 30, 16, Light, TextAnchor.MiddleLeft, game.Text(1116));
        skinHex = Label(skinEditor, 138, 11, 114, 30, 15, Muted, TextAnchor.MiddleRight);
        var reset = ActionBar(skinEditor, "Reset", 264, 12, 60, 28, Stone,
            () => game.SetSkin(inspected.Porter, inspected.Index, Color.white), out var button);
        resetSkin = button;
        Label(reset, 2, 0, 56, 25, 14, Light, TextAnchor.MiddleCenter, game.Text(1084));
        skinChannels = new (Slider, Text)[3];
        BuildChannel(0, "R", new Color32(255, 126, 123, 255));
        BuildChannel(1, "G", Mint);
        BuildChannel(2, "B", new Color32(124, 186, 255, 255));
    }

    /// <summary>每条滑轨长 255 逻辑像素。回调只替换本人当前颜色中的一个分量。</summary>
    private void BuildChannel(int channel, string key, Color tint)
    {
        int y = 46 + 27 * channel;
        Label(skinEditor, 0, y, 16, 22, 15, tint, TextAnchor.MiddleCenter, key);
        var slider = BuildSlider(Place(skinEditor, key, 17, y, 275, 22), 0, 255, true, tint, value =>
        {
            var color = game.SkinColor(inspected.Porter, inspected.Index);
            color[channel] = (byte)value;
            game.SetSkin(inspected.Porter, inspected.Index, color);
        });
        skinChannels[channel] = (slider, Label(skinEditor, 292, y, 32, 22, 14, Light, TextAnchor.MiddleRight));
    }

    /// <summary>切人或调色时无通知回填，展开调色区后重新限位。数值始终显示存档中的原始 RGB。</summary>
    private void RefreshSkin()
    {
        var color = game.SkinColor(inspected.Porter, inspected.Index);
        skinPreview.color = WorkerRig.DisplaySkin(color);
        bool unlocked = game.SkinUnlocked;
        skinHint.gameObject.SetActive(!unlocked);
        skinEditor.gameObject.SetActive(unlocked);
        float height = -skinEditor.anchoredPosition.y + (unlocked ? skinEditor.sizeDelta.y : 52);
        if (equipment.sizeDelta.y != height)
        {
            equipment.sizeDelta = new Vector2(equipment.sizeDelta.x, height);
            PlaceEquipment(equipmentAnchor);
            DrawPanel();
        }
        if (!unlocked) return;
        skinHex.text = $"#{color.r:X2}{color.g:X2}{color.b:X2}";
        resetSkin.interactable = color.r != 255 || color.g != 255 || color.b != 255;
        for (int i = 0; i < skinChannels.Length; ++i)
        {
            var channel = skinChannels[i];
            channel.slider.SetValueWithoutNotify(color[i]);
            channel.value.text = color[i].ToString();
        }
    }
    #endregion

    #region 装备商店
    private RectTransform shop;
    private Button shopEntry;
    private Text shopTitle, shopGold, shopHint;
    private bool fromEquipment;
    private readonly List<ShopRow> products = new();

    /// <summary>每个等级只有一个购买按钮，余额变化时沿用已查询的单价和持有数。</summary>
    private sealed class ShopRow
    {
        internal bool porter;
        internal int level;
        internal RectTransform root;
        internal Image icon;
        internal Button buy;
        internal Text count, price, action;
        internal long cost;
        internal bool full;
    }

    /// <summary>从个人页进入保留工人和原位置，基地入口则返回管理页。</summary>
    private void OpenShop()
    {
        if (!game.ShopOpen) return;
        fromEquipment = visible == equipment && equipment != null;
        if (shop == null)
        {
            shop = Panel("EquipmentShop", 466, 180, 1108, onBack: () => Show(fromEquipment ? equipment : menu));
            Block(shop, 240, 11, 170, 30, Ink);
            Icon(shop, "coin", 248, 18, 16);
            shopGold = Label(shop, 268, 11, 138, 30, 17, Gold, TextAnchor.MiddleRight);
            Label(shop, 24, 52, 162, 24, 14, Muted, TextAnchor.MiddleLeft, game.Text(1128));
            Label(shop, 210, 52, 90, 24, 14, Muted, TextAnchor.MiddleCenter, game.Text(1123));
            Label(shop, 306, 52, 68, 24, 14, Muted, TextAnchor.MiddleRight, game.Text(1129));
            shopHint = Label(shop, 14, 0, 438, 24, 14, Muted, TextAnchor.MiddleCenter);
            BuildProducts(Talent.Pick);
            BuildProducts(Talent.Glove);
        }
        Show(shop);
    }

    /// <summary>一级工具随招募发放。高级商品在研究后才显示，价格和效果分别来自购买行和研究行。</summary>
    private void BuildProducts(Talent talent)
    {
        bool porter = talent == Talent.Glove;
        for (int i = MineGame.UnlockLevel; i <= game.MaxLevel(talent); ++i)
        {
            int level = i;
            var root = Place(shop, $"{talent}_{level}", 14, 0, 438, 33);
            Paint(root, Stone);
            var icon = Paint(Place(root, "Tool", 5, 0, 32, 32), Color.white);
            Label(root, 42, 2, 86, 28, 15, Light, TextAnchor.MiddleLeft, WithValue(porter ? 1113 : 1112, level));
            Label(root, 142, 2, 72, 28, 14, Muted, TextAnchor.MiddleLeft,
                WithValue(porter ? 1115 : 1114, game.Value(talent, level)));
            var buy = ActionBar(root, "Buy", 368, 2, 68, 30, Pine, () => game.BuyEquipment(porter, level),
                out var button, false);
            products.Add(new ShopRow
            {
                porter = porter, level = level, root = root, buy = button, icon = icon,
                count = Label(root, 200, 2, 82, 28, 15, Light, TextAnchor.MiddleCenter),
                price = Label(root, 288, 2, 72, 28, 15, Gold, TextAnchor.MiddleRight),
                action = Label(buy, 3, 1, 62, 25, 14, Mint, TextAnchor.MiddleCenter)
            });
        }
    }

    /// <summary>按已上架商品紧凑排列，余额跨过单价时刷新购买资格。空商店只提示研究途径。</summary>
    private void RefreshShop(bool restock)
    {
        shopGold.text = coins.text;
        int count = 0;
        foreach (var item in products)
        {
            if (restock)
            {
                item.cost = game.EquipmentCost(item.porter, item.level);
                item.root.gameObject.SetActive(item.cost > 0);
                if (item.cost <= 0) continue;
                if (!item.icon.sprite) item.icon.sprite = pixels.ToolIcon(item.porter, item.level);
                item.root.anchoredPosition = new Vector2(14, -78 - 36 * count++);
                int owned = game.Owned(item.porter, item.level);
                item.full = owned >= game.EquipmentLimit;
                item.count.text = $"{game.Available(item.porter, item.level)} / {owned}";
                item.price.text = Amount(item.cost);
            }
            if (item.cost <= 0) continue;
            bool afford = game.Gold >= item.cost;
            bool canBuy = afford && !item.full;
            if (!restock && canBuy == item.buy.interactable) continue;
            item.buy.interactable = canBuy;
            // 灰色按钮按下时让底板接收射线，避免按住期间刚好入账，松手后误购。
            item.buy.GetComponent<Image>().raycastTarget = canBuy;
            item.price.color = item.full ? Muted : afford ? Gold : Coral;
            item.action.color = canBuy ? Mint : Muted;
            item.action.text = game.Text(item.full ? 1124 : afford ? 1122 : 1015);
        }
        if (!restock) return;
        int height = count == 0 ? 150 : 112 + 36 * count;
        shopHint.text = game.Text(count == 0 ? 1125 : 1126);
        shopHint.rectTransform.anchoredPosition = new Vector2(14, count == 0 ? -93 : 33 - height);
        if (shop.sizeDelta.y == height) return;
        shop.sizeDelta = new Vector2(shop.sizeDelta.x, height);
        shop.anchoredPosition = new Vector2(shop.anchoredPosition.x, 150 + height * 0.5f);
        DrawPanel();
    }
    #endregion
}
