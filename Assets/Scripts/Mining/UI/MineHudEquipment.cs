using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>工人身边的个人装备页与基地的装备商店。两页共用装备名称、属性和库存规则。</summary>
public sealed partial class MineHud
{
    #region 个人装备
    internal System.Func<MineWorld.Worker, bool, int, bool> RequestEquipment;
    private RectTransform equipment;
    private MineWorld.Worker inspected;
    private Vector2 equipmentAnchor;
    private Text workerName;
    private Image equippedIcon;
    private (Button button, Image icon, Text name, Text effect, Text state, Image mark)[] gearRows;
    private RectTransform hatRack;
    private Text wornHat;
    private readonly (Button button, Image icon, Image mark)[] hatButtons = new (Button, Image, Image)[MineGame.HatCount + 1];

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

    /// <summary>两种职业共用搪瓷工具行与帽架，深色槽标示操作，绿色标记指向当前穿戴。</summary>
    private void BuildEquipment()
    {
        int levels = Mathf.Max(game.MaxLevel(Talent.Pick), game.MaxLevel(Talent.Glove));
        equipment = Panel("Equipment", 352, 112, 1128, out equippedIcon, true);
        Inset(equipment, 184, 11, 110, 30);
        workerName = Label(equipment, 188, 11, 102, 30, 16, Light, TextAnchor.MiddleCenter);
        gearRows = new (Button, Image, Text, Text, Text, Image)[levels];
        for (int i = 0; i < levels; ++i)
        {
            int level = i + 1;
            var face = ActionBar(equipment, $"Level{level}", 14, 60 + 42 * i, 324, 39, KeyStyle.Row,
                () => SelectEquipment(false, level), out var button);
            var mark = Strip(face, 6, 32, 312, 3);
            var icon = Paint(Place(face, "Tool", 10, 2, 32, 32), Color.white);
            var title = Label(face, 50, 4, 98, 28, 15, Ink);
            var effect = Label(face, 150, 4, 72, 28, 14, Muted, TextAnchor.MiddleRight);
            Inset(face, 232, 5, 86, 26);
            var state = Label(face, 234, 6, 82, 24, 14, Mint, TextAnchor.MiddleCenter);
            gearRows[i] = (button, icon, title, effect, state, mark);
        }
        hatRack = Place(equipment, "Hats", 14, 0, 324, 126);
        Label(hatRack, 0, 0, 76, 24, 15, Ink, TextAnchor.MiddleLeft, game.Text(1134));
        wornHat = Label(hatRack, 80, 0, 244, 24, 14, Pine, TextAnchor.MiddleRight);
        for (int i = 0; i < hatButtons.Length; ++i)
        {
            int style = i;
            var face = ActionBar(hatRack, $"Hat{style}", 0, 0, 50, 47, KeyStyle.Ivory,
                () => SelectEquipment(true, style), out var button);
            hatButtons[i] = (button, Paint(Place(face, "Hat", 5, 2, 40, 40), Color.white),
                Strip(face, 5, 40, 40, 3));
        }
        BuildSkinEditor();
    }

    /// <summary>突出实穿工具，派送中弱化其他可用库存。根据帽子和调色区的实际高度重新限位。</summary>
    private void RefreshEquipment()
    {
        bool porter = inspected.Porter;
        int index = inspected.Index;
        var talent = porter ? Talent.Glove : Talent.Pick;
        int equipped = game.EquipmentLevel(porter, index);
        equippedIcon.sprite = pixels.ToolIcon(porter, equipped);
        bool busy = game.HasReservation(porter, index);
        workerName.text = busy ? game.Text(1136) : WithValue(porter ? 1111 : 1110, index + 1);
        int y = 60;
        for (int i = 0; i < gearRows.Length; ++i)
        {
            int level = i + 1;
            var row = gearRows[i];
            bool current = equipped == level;
            bool show = current || game.Available(porter, level) > 0;
            row.button.gameObject.SetActive(show);
            if (!show) continue;
            ((RectTransform)row.button.transform).anchoredPosition = new Vector2(14, -y);
            y += 42;
            row.icon.sprite = pixels.ToolIcon(porter, level);
            row.name.text = WithValue(porter ? 1113 : 1112, level);
            row.effect.text = WithValue(porter ? 1115 : 1114, game.Value(talent, level));
            row.name.color = current ? Pine : busy ? Muted : Ink;
            row.mark.enabled = current;
            row.button.interactable = !current && !busy;
            row.state.color = current ? Mint : busy ? Rule : Light;
            row.state.text = game.Text(current ? 1117 : 1118);
        }
        y += RefreshHatRack(y, busy);
        skinEditor.anchoredPosition = new Vector2(14, -y);
        skinEditor.gameObject.SetActive(game.SkinUnlocked);
        equipment.sizeDelta = new Vector2(352, y + (game.SkinUnlocked ? skinEditor.sizeDelta.y : 10));
        PlaceEquipment(equipmentAnchor);
        DrawPanel();
    }

    /// <summary>没有可选帽子时收起整区。已有外观时保留职业帽，便于免费换回。</summary>
    private int RefreshHatRack(int y, bool busy)
    {
        bool porter = inspected.Porter;
        int equipped = game.HatStyle(porter, inspected.Index);
        int count = 0;
        for (int style = 0; style < hatButtons.Length; ++style)
        {
            var tile = hatButtons[style];
            bool current = style == equipped;
            bool show = style == 0 || current || game.AvailableHats(style) > 0;
            tile.button.gameObject.SetActive(show);
            if (!show) continue;
            ((RectTransform)tile.button.transform).anchoredPosition = new Vector2(54 * (count % 6), -26 - 50 * (count / 6));
            tile.icon.sprite = pixels.HatIcon(porter, style);
            tile.mark.enabled = current;
            tile.button.interactable = !current && !busy;
            ++count;
        }
        hatRack.gameObject.SetActive(count > 1);
        if (count == 1) return 0;
        hatRack.anchoredPosition = new Vector2(14, -y);
        wornHat.text = $"{game.Text(1138)}  ·  {game.Text(equipped == 0 ? 1137 : 1138 + equipped)}";
        return 26 + 50 * ((count + 5) / 6);
    }

    /// <summary>派送成功便收起面板，露出飞行与拾取过程。实际穿戴由矿场在拾取完成后提交。</summary>
    private void SelectEquipment(bool hat, int id)
    {
        if (RequestEquipment?.Invoke(inspected, hat, id) != true) return;
        Close();
        PulseCart(true);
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
    private Text skinHex;
    private Button resetSkin;
    private (Slider slider, Text value)[] skinChannels;

    /// <summary>同一调色区展示色样、深色读数槽和三条彩色滑杆，研究完成后才一起显示。</summary>
    private void BuildSkinEditor()
    {
        skinEditor = Place(equipment, "RGB", 14, 0, 324, 134);
        Block(skinEditor, 0, 2, 324, 1, Rule);
        Block(skinEditor, 0, 3, 324, 1, Light);
        Inset(skinEditor, 0, 12, 28, 28);
        skinPreview = Block(skinEditor, 3, 15, 22, 22, Color.white);
        Label(skinEditor, 38, 11, 96, 30, 16, Ink, TextAnchor.MiddleLeft, game.Text(1116));
        Inset(skinEditor, 148, 12, 108, 28);
        skinHex = Label(skinEditor, 152, 12, 100, 28, 15, Light, TextAnchor.MiddleCenter);
        var reset = ActionBar(skinEditor, "Reset", 264, 12, 60, 28, KeyStyle.Ivory,
            () => game.SetSkin(inspected.Porter, inspected.Index, Color.white), out var button);
        resetSkin = button;
        Label(reset, 2, 0, 56, 25, 14, Ink, TextAnchor.MiddleCenter, game.Text(1084));
        skinChannels = new (Slider, Text)[3];
        BuildChannel(0, "R", Coral, new Color32(255, 101, 85, 255));
        BuildChannel(1, "G", Pine, Green);
        BuildChannel(2, "B", new Color32(39, 76, 147, 255), new Color32(87, 171, 255, 255));
    }

    /// <summary>深色通道字对应亮色填充，滑轨长 255 逻辑像素。回调只替换本人当前颜色中的一个分量。</summary>
    private void BuildChannel(int channel, string key, Color letter, Color tint)
    {
        int y = 46 + 27 * channel;
        Label(skinEditor, 0, y, 16, 22, 15, letter, TextAnchor.MiddleCenter, key);
        var slider = BuildSlider(Place(skinEditor, key, 17, y, 275, 22), 0, 255, true, tint, value =>
        {
            var color = game.SkinColor(inspected.Porter, inspected.Index);
            color[channel] = (byte)value;
            game.SetSkin(inspected.Porter, inspected.Index, color);
        });
        skinChannels[channel] = (slider, Label(skinEditor, 292, y, 32, 22, 14, Ink, TextAnchor.MiddleRight));
    }

    /// <summary>开放调色后无通知回填本人的原始 RGB，近黑色保护只应用于色块。</summary>
    private void RefreshSkin()
    {
        if (!game.SkinUnlocked) return;
        var color = game.SkinColor(inspected.Porter, inspected.Index);
        skinPreview.color = WorkerRig.DisplaySkin(color);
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
    private RectTransform shop, toolShelf, hatShelf;
    private Button toolsTab, hatsTab;
    private Image toolsMark, hatsMark;
    private Text shopGold, shopHint;
    private readonly List<ShopRow> products = new();

    /// <summary>列表与外观卡共用余额、库存和购买状态，余额变化时沿用报价。</summary>
    private sealed class ShopRow
    {
        internal bool porter, hat;
        internal int id;
        internal RectTransform root;
        internal Image icon;
        internal Button buy;
        internal Text count, price, action;
        internal long cost;
        internal bool full;
    }

    /// <summary>开店后创建带余额槽的商店，绿线标识当前货架。没有已研究的工具时优先展示帽子。</summary>
    private void OpenShop()
    {
        if (!game.ShopOpen) return;
        if (shop == null)
        {
            shop = Panel("EquipmentShop", 586, 398, 1108);
            Inset(shop, 360, 11, 170, 30);
            Icon(shop, "coin", 368, 18, 16);
            shopGold = Label(shop, 388, 11, 132, 30, 17, Gold, TextAnchor.MiddleRight);
            var tools = ActionBar(shop, "ToolsTab", 14, 57, 92, 31, KeyStyle.Ivory, () => ShowShelf(false), out var first);
            var hats = ActionBar(shop, "HatsTab", 112, 57, 92, 31, KeyStyle.Ivory, () => ShowShelf(true), out var second);
            toolsTab = first;
            hatsTab = second;
            toolsMark = Strip(tools, 5, 24, 82, 3);
            hatsMark = Strip(hats, 5, 24, 82, 3);
            Label(tools, 4, 0, 84, 26, 16, Ink, TextAnchor.MiddleCenter, game.Text(1133));
            Label(hats, 4, 0, 84, 26, 16, Ink, TextAnchor.MiddleCenter, game.Text(1134));
            shopHint = Label(shop, 212, 57, 358, 28, 14, Muted, TextAnchor.MiddleRight);
            toolShelf = Place(shop, "Tools", 14, 90, 558, 298);
            Label(toolShelf, 12, 0, 162, 24, 14, Muted, TextAnchor.MiddleLeft, game.Text(1128));
            Label(toolShelf, 256, 0, 100, 24, 14, Muted, TextAnchor.MiddleCenter, game.Text(1123));
            Label(toolShelf, 362, 0, 96, 24, 14, Muted, TextAnchor.MiddleCenter, game.Text(1129));
            BuildProducts(Talent.Pick);
            BuildProducts(Talent.Glove);
            BuildHatShop();
            ShowShelf(game.Level(Talent.Pick) < MineGame.UnlockLevel && game.Level(Talent.Glove) < MineGame.UnlockLevel);
        }
        Show(shop);
    }

    /// <summary>切换分类时保留余额和库存，选中的分类不接受重复点击。</summary>
    private void ShowShelf(bool hats)
    {
        toolShelf.gameObject.SetActive(!hats);
        hatShelf.gameObject.SetActive(hats);
        toolsTab.interactable = hats;
        hatsTab.interactable = !hats;
        toolsMark.enabled = !hats;
        hatsMark.enabled = hats;
        if (visible == shop) RefreshShop(true);
    }

    /// <summary>高级工具研究后上架。行内分列属性、库存和金币槽，价格和效果分别来自购买行和研究行。</summary>
    private void BuildProducts(Talent talent)
    {
        bool porter = talent == Talent.Glove;
        for (int i = MineGame.UnlockLevel; i <= game.MaxLevel(talent); ++i)
        {
            int level = i;
            var root = Place(toolShelf, $"{talent}_{level}", 0, 0, 558, 32);
            Sheet(root);
            var icon = Paint(Place(root, "Tool", 6, 0, 32, 32), Color.white);
            Label(root, 48, 2, 102, 28, 15, Ink, TextAnchor.MiddleLeft, WithValue(porter ? 1113 : 1112, level));
            Label(root, 154, 2, 88, 28, 14, Muted, TextAnchor.MiddleLeft,
                WithValue(porter ? 1115 : 1114, game.Value(talent, level)));
            Inset(root, 362, 3, 96, 26);
            Icon(root, "coin", 370, 8, 16);
            var buy = ActionBar(root, "Buy", 466, 2, 88, 30, KeyStyle.Orange, () => game.BuyEquipment(porter, level),
                out var button, false);
            products.Add(new ShopRow
            {
                porter = porter, id = level, root = root, buy = button, icon = icon,
                count = Label(root, 256, 2, 100, 28, 15, Ink, TextAnchor.MiddleCenter),
                price = Label(root, 388, 2, 62, 28, 15, Gold, TextAnchor.MiddleRight),
                action = Label(buy, 3, 1, 82, 25, 15, Light, TextAnchor.MiddleCenter)
            });
        }
    }

    /// <summary>十款帽子在两排浅色陈列卡上显示实穿模型投影，价格与空闲量共用卡片下部的深色槽。</summary>
    private void BuildHatShop()
    {
        hatShelf = Place(shop, "Hats", 14, 92, 558, 294);
        for (int i = 0; i < MineGame.HatCount; ++i)
        {
            int style = i + 1;
            var root = Place(hatShelf, $"Hat{style}", 112 * (i % 5), 150 * (i / 5), 108, 144);
            Sheet(root);
            var icon = Paint(Place(root, "Hat", 22, 0, 64, 64), Color.white);
            Label(root, 4, 61, 100, 22, 15, Ink, TextAnchor.MiddleCenter, game.Text(1138 + style));
            Inset(root, 3, 83, 102, 24);
            var tag = Place(root, "Price", 6, 84, 54, 22);
            Icon(tag, "coin", 0, 3, 16);
            var buy = ActionBar(root, "Buy", 6, 110, 96, 31, KeyStyle.Orange, () => game.BuyHat(style),
                out var button, false);
            products.Add(new ShopRow
            {
                hat = true, id = style, root = root, icon = icon, buy = button,
                count = Label(root, 60, 84, 42, 22, 12, Light, TextAnchor.MiddleRight),
                price = Label(tag, 18, 0, 35, 22, 14, Gold, TextAnchor.MiddleLeft),
                action = Label(buy, 3, 0, 90, 28, 15, Light, TextAnchor.MiddleCenter)
            });
        }
    }

    /// <summary>上架或库存变化时重排。普通入账只更新购买资格与深色槽中的报价颜色。</summary>
    private void RefreshShop(bool restock)
    {
        shopGold.text = coins.text;
        bool hats = hatShelf.gameObject.activeSelf;
        int count = 0;
        foreach (var item in products)
        {
            if (item.hat != hats) continue;
            if (restock)
            {
                int id = item.id;
                item.cost = hats ? game.HatCost(id) : game.EquipmentCost(item.porter, id);
                item.root.gameObject.SetActive(item.cost > 0);
                if (item.cost <= 0) continue;
                if (!item.icon.sprite)
                    item.icon.sprite = hats ? pixels.HatIcon(false, id) : pixels.ToolIcon(item.porter, id);
                if (!hats) item.root.anchoredPosition = new Vector2(0, -24 - 34 * count);
                ++count;
                int owned = hats ? game.OwnedHats(id) : game.Owned(item.porter, id);
                int free = hats ? game.AvailableHats(id) : game.Available(item.porter, id);
                item.full = owned >= (hats ? game.HatLimit : game.EquipmentLimit);
                item.count.text = hats && owned == 0 ? "" : $"{free} / {owned}";
                item.price.text = Amount(item.cost);
                if (hats)
                {
                    var tag = (RectTransform)item.price.transform.parent;
                    tag.anchoredPosition = new Vector2(owned == 0 ? Mathf.Round(45 - item.price.preferredWidth * 0.5f) : 6, -84);
                }
            }
            if (item.cost <= 0) continue;
            bool afford = game.Gold >= item.cost;
            bool canBuy = afford && !item.full;
            if (!restock && canBuy == item.buy.interactable) continue;
            item.buy.interactable = canBuy;
            // 禁用期间让底板接收射线，避免按住期间刚好入账，松手后误购。
            item.buy.GetComponent<Image>().raycastTarget = canBuy;
            item.price.color = item.full ? Light : afford ? Gold : Peach;
            item.action.text = game.Text(item.full ? 1124 : afford ? 1122 : 1015);
        }
        if (!restock) return;
        shopHint.text = game.Text(hats ? 1135 : count == 0 ? 1125 : 1126);
        int height = hats ? 398 : 124 + 34 * count;
        if (shop.sizeDelta.y == height) return;
        shop.sizeDelta = new Vector2(shop.sizeDelta.x, height);
        shop.anchoredPosition = new Vector2(shop.anchoredPosition.x, 150 + height * 0.5f);
        DrawPanel();
    }
    #endregion
}
