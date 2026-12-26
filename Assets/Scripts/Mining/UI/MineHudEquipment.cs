using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>工人身边的个人装备页与基地的装备商店。两页共用装备名称、属性和库存规则。</summary>
public sealed partial class MineHud
{
    #region 个人装备
    internal System.Func<MineWorld.Worker, GearSlot, int, bool> RequestEquipment;
    private RectTransform equipment;
    private MineWorld.Worker inspected;
    private Vector2 equipmentAnchor;
    private Text workerName;
    private Image equippedIcon;
    private (Button button, Image icon, Text name, Text effect, Image slot, Text state, Image mark)[] gearRows;
    private CosmeticRack hats, suits, bodies;
    private Text bodyHint;

    /// <summary>帽子、服装和身体独立筛选、排列，零号按钮用于恢复该部位的初始外观。</summary>
    private sealed class CosmeticRack
    {
        internal GearSlot slot;
        internal RectTransform root;
        internal Text title, worn;
        internal (Button button, Image icon, Image mark)[] tiles;
        internal int count, equipped;
    }

    /// <summary>商店和个人页按部位共用标题及款式名称。</summary>
    private static int RackTitle(GearSlot slot) => slot switch
    {
        GearSlot.Hat => 1134,
        GearSlot.Suit => 1152,
        _ => 1197
    };

    /// <summary>每组穿戴状态之前是初始款名称，之后是前十款帽服或八款身体的名称。</summary>
    private static int WornLabel(GearSlot slot) => slot switch
    {
        GearSlot.Hat => 1138,
        GearSlot.Suit => 1155,
        _ => 1203
    };

    /// <summary>焦糖犬和两套英雄保留原文案编号，新动物的两组名称按研究顺序排列。</summary>
    private string StyleName(GearSlot slot, int style)
    {
        bool hat = slot == GearSlot.Hat;
        int id = style switch
        {
            0 => WornLabel(slot) - 1,
            <= 10 => WornLabel(slot) + style,
            11 => hat ? 1182 : 1186,
            <= 15 => (hat ? 1189 : 1193) + (style - 12),
            _ => (hat ? 1183 : 1187) + (style - 16)
        };
        return game.Text(id);
    }

    /// <summary>左键单击或刚提起时查看本人装备。拖动松手后停在最后的画布位置。</summary>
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

    /// <summary>按两职最高工具等级创建共用按钮，三个外观区分别标记当前穿戴。</summary>
    private void BuildEquipment()
    {
        int levels = Mathf.Max(game.MaxLevel(Talent.Pick), game.MaxLevel(Talent.Glove));
        equipment = Panel("Equipment", 352, 112, 1128, out equippedIcon, true);
        Inset(equipment, 184, 11, 110, 30);
        workerName = Label(equipment, 188, 11, 102, 30, 16, Light, TextAnchor.MiddleCenter);
        gearRows = new (Button, Image, Text, Text, Image, Text, Image)[levels];
        for (int i = 0; i < levels; ++i)
        {
            int level = i + 1;
            var face = ActionBar(equipment, $"Level{level}", 0, 0, 324, 39, KeyStyle.Row,
                () => SelectEquipment(GearSlot.Tool, level), out var button);
            var mark = Strip(face, 6, 32, 312, 3);
            var icon = Paint(Place(face, "Tool", 10, 2, 32, 32), Color.white);
            var title = Label(face, 50, 4, 98, 28, 15, Ink);
            var effect = Label(face, 150, 4, 72, 28, 14, Muted, TextAnchor.MiddleRight);
            var slot = Inset(face, 232, 5, 86, 26);
            var state = Label(slot.transform, 2, 1, 82, 24, 14, Mint, TextAnchor.MiddleCenter);
            gearRows[i] = (button, icon, title, effect, slot, state, mark);
        }
        hats = BuildRack(GearSlot.Hat, MineGame.HatCount);
        suits = BuildRack(GearSlot.Suit, MineGame.SuitCount);
        bodies = BuildRack(GearSlot.Body, MineGame.BodyCount);
        bodyHint = Label(equipment, 14, 0, 324, 24, 14, Muted, TextAnchor.MiddleCenter, game.Text(1201));
        BuildSkinEditor();
    }

    /// <summary>为每个部位创建可复用的图标按钮和穿戴标记。</summary>
    private CosmeticRack BuildRack(GearSlot slot, int styles)
    {
        var rack = new CosmeticRack
        {
            slot = slot, root = Place(equipment, slot == GearSlot.Body ? "Bodies" : $"{slot}s", 14, 0, 324, 126),
            tiles = new (Button, Image, Image)[styles + 1]
        };
        rack.title = Label(rack.root, 0, 0, 76, 24, 15, Ink, TextAnchor.MiddleLeft, game.Text(RackTitle(slot)));
        rack.worn = Label(rack.root, 80, 0, 244, 24, 14, Pine, TextAnchor.MiddleRight);
        for (int i = 0; i < rack.tiles.Length; ++i)
        {
            int style = i;
            var face = ActionBar(rack.root, $"{slot}{style}", 0, 0, 50, 47, KeyStyle.Ivory,
                () => SelectEquipment(slot, style), out var button);
            rack.tiles[i] = (button, Paint(Place(face, $"{slot}", 5, 2, 40, 40), Color.white),
                Strip(face, 5, 40, 40, 3));
        }
        return rack;
    }

    /// <summary>派送中禁止再次换装。使用 AI 身体时收起帽服并提示如何换回，保留工具和个人调色。</summary>
    private void RefreshEquipment()
    {
        bool porter = inspected.Porter;
        int index = inspected.Index;
        var talent = porter ? Talent.Glove : Talent.Pick;
        int equipped = game.EquipmentLevel(porter, index);
        equippedIcon.sprite = pixels.ToolIcon(porter, equipped);
        bool busy = game.HasReservation(porter, index);
        workerName.text = busy ? game.Text(1136) : WithValue(porter ? 1111 : 1110, index + 1);
        int count = 0;
        for (int i = 0; i < gearRows.Length; ++i)
        {
            int level = i + 1;
            var row = gearRows[i];
            bool current = equipped == level;
            bool show = current || game.Available(porter, level) > 0;
            row.button.gameObject.SetActive(show);
            if (!show) continue;
            ++count;
            row.icon.sprite = pixels.ToolIcon(porter, level);
            row.name.text = WithValue(porter ? 1113 : 1112, level);
            row.effect.text = WithValue(porter ? 1115 : 1114, game.Value(talent, level));
            row.name.color = current ? Pine : busy ? Muted : Ink;
            row.mark.enabled = current;
            row.button.interactable = !current && !busy;
            row.state.color = current ? Mint : busy ? Rule : Light;
            row.state.text = game.Text(current ? 1117 : 1118);
        }
        int y = ArrangeTools(count);
        int bottom = game.SkinUnlocked ? (int)skinEditor.sizeDelta.y : 10;
        bool ai = game.WornStyle(GearSlot.Body, porter, index) != 0;
        int racks = RefreshRack(hats, busy, !ai) + RefreshRack(suits, busy, !ai) +
            RefreshRack(bodies, busy, game.BodyUnlocked || ai);
        int room = (560 - 16 - y - bottom - (ai ? 24 : 0)) / Mathf.Max(racks, 1);
        y += ArrangeRack(hats, y, room);
        y += ArrangeRack(suits, y, room);
        y += ArrangeRack(bodies, y, room);
        bodyHint.gameObject.SetActive(ai);
        if (ai)
        {
            bodyHint.rectTransform.anchoredPosition = new Vector2(14, -y);
            y += 24;
        }
        skinEditor.anchoredPosition = new Vector2(14, -y);
        skinEditor.gameObject.SetActive(game.SkinUnlocked);
        equipment.sizeDelta = new Vector2(352, y + bottom);
        PlaceEquipment(equipmentAnchor);
        DrawPanel();
    }

    /// <summary>超过五档时改为双列，工具名与效果分行，保留全部十档的独立点击区。</summary>
    private int ArrangeTools(int count)
    {
        bool compact = count > 5;
        int columns = compact ? 2 : 1;
        int index = 0;
        foreach (var row in gearRows)
        {
            if (!row.button.gameObject.activeSelf) continue;
            var hit = (RectTransform)row.button.transform;
            hit.anchoredPosition = new Vector2(14 + index % columns * 164, -60 - index / columns * 42);
            hit.sizeDelta = row.button.targetGraphic.rectTransform.sizeDelta = new Vector2(compact ? 160 : 324, 39);
            row.icon.rectTransform.anchoredPosition = new Vector2(compact ? 4 : 10, -2);
            row.name.rectTransform.anchoredPosition = compact ? new Vector2(38, 0) : new Vector2(50, -4);
            row.name.rectTransform.sizeDelta = compact ? new Vector2(116, 17) : new Vector2(98, 28);
            row.effect.rectTransform.anchoredPosition = compact ? new Vector2(38, -16) : new Vector2(150, -4);
            row.effect.rectTransform.sizeDelta = compact ? new Vector2(60, 18) : new Vector2(72, 28);
            row.effect.alignment = compact ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            row.slot.rectTransform.anchoredPosition = compact ? new Vector2(100, -15) : new Vector2(232, -5);
            row.slot.rectTransform.sizeDelta = compact ? new Vector2(56, 20) : new Vector2(86, 26);
            row.state.rectTransform.sizeDelta = row.slot.rectTransform.sizeDelta - new Vector2(4, 2);
            row.mark.rectTransform.sizeDelta = new Vector2(compact ? 90 : 312, 3);
            ++index;
        }
        return 60 + (count + columns - 1) / columns * 42;
    }

    /// <summary>展示实穿、闲置和初始款。身体研究完成后即使尚未购买也展示原始身体。</summary>
    private int RefreshRack(CosmeticRack rack, bool busy, bool available)
    {
        bool porter = inspected.Porter;
        rack.equipped = game.WornStyle(rack.slot, porter, inspected.Index);
        rack.count = 0;
        for (int style = 0; style < rack.tiles.Length; ++style)
        {
            var tile = rack.tiles[style];
            bool current = style == rack.equipped;
            bool show = available && (style == 0 || current || game.AvailableCosmetics(rack.slot, style) > 0);
            tile.button.interactable = show && !current && !busy;
            tile.button.gameObject.SetActive(show);
            if (!show) continue;
            tile.icon.sprite = pixels.EquipmentIcon(rack.slot, porter, style);
            tile.mark.enabled = current;
            ++rack.count;
        }
        bool visibleRack = rack.count > 1 || rack.slot == GearSlot.Body && available;
        rack.root.gameObject.SetActive(visibleRack);
        return visibleRack ? 1 : 0;
    }

    /// <summary>三架同显高度不足时把标题移至左侧。帽服各两排、身体一排叠放最多占 140 像素。</summary>
    private int ArrangeRack(CosmeticRack rack, int y, int room)
    {
        if (!rack.root.gameObject.activeSelf) return 0;
        bool compact = room < 70;
        int top = compact ? 0 : 26, left = compact ? 90 : 0;
        int rows = rack.count > (compact ? 9 : room >= 126 ? 6 : 12) ? 2 : 1;
        int columns = compact ? 9 : Mathf.Max(6, (rack.count + rows - 1) / rows);
        float scale = compact ? 0.5f : Mathf.Min(6f / columns, ((room - top) / rows) / 50f);
        int step = compact ? 28 : Mathf.CeilToInt(50 * scale);
        int height = top + step * rows;
        int center = height / 2;
        rack.title.rectTransform.anchoredPosition = compact ? new Vector2(0, 14 - center) : Vector2.zero;
        rack.title.rectTransform.sizeDelta = compact ? new Vector2(86, 14) : new Vector2(76, 24);
        rack.worn.rectTransform.anchoredPosition = compact ? new Vector2(0, -center) : new Vector2(80, 0);
        rack.worn.rectTransform.sizeDelta = compact ? new Vector2(86, 14) : new Vector2(244, 24);
        rack.worn.alignment = compact ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
        string name = StyleName(rack.slot, rack.equipped);
        rack.worn.text = compact ? name : $"{game.Text(WornLabel(rack.slot))}  ·  {name}";
        int index = 0;
        foreach (var tile in rack.tiles)
        {
            if (!tile.button.gameObject.activeSelf) continue;
            var rect = (RectTransform)tile.button.transform;
            float x = left + Mathf.Round((324f - left) * (index % columns) / columns);
            rect.anchoredPosition = new Vector2(x, -top - step * (index / columns));
            rect.localScale = Vector3.one * scale;
            ++index;
        }
        rack.root.anchoredPosition = new Vector2(14, -y);
        rack.root.sizeDelta = new Vector2(324, height);
        return height;
    }

    /// <summary>派送成功便收起面板，露出飞行与拾取过程。实际穿戴由矿场在拾取完成后提交。</summary>
    private void SelectEquipment(GearSlot slot, int id)
    {
        if (RequestEquipment?.Invoke(inspected, slot, id) != true) return;
        Close();
        PulseCart(true);
    }

    /// <summary>姓名编号、工具属性和研究上架数量采用当前语言的数值模板。</summary>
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
    private const int ToolRowStep = 31;
    private const int CosmeticColumns = 6, CardStep = 116, CardRowStep = 100, GridWidth = 700;
    private enum ShopShelf { Picks, Gloves, Hats, Suits, Bodies }

    private RectTransform shop;
    private ShopShelf selectedShelf;
    private readonly List<(ShopShelf shelf, RectTransform root, Button tab, Image mark)> shopTabs = new();
    private Text shopGold, shopHint;
    private readonly List<ShopRow> products = new();

    /// <summary>列表与外观卡共用余额、库存和购买状态，余额变化时沿用报价。</summary>
    private sealed class ShopRow
    {
        internal ShopShelf shelf;
        internal int id;
        internal RectTransform root;
        internal Image icon;
        internal Button buy;
        internal Text count, price, action;
        internal long cost;
        internal bool full;
    }

    /// <summary>两个工具页和三个外观页分别展示。首次打开优先展示已研究的工具，之后保留选中的页签。</summary>
    private void OpenShop()
    {
        if (!game.ShopOpen) return;
        if (shop == null)
        {
            shop = Panel("EquipmentShop", GridWidth + 28, 398, 1108);
            Inset(shop, 502, 11, 170, 30);
            Icon(shop, "coin", 510, 18, 16);
            shopGold = Label(shop, 530, 11, 132, 30, 17, Gold, TextAnchor.MiddleRight);
            Label(shop, 340, 53, 372, 18, 15, Pine, TextAnchor.MiddleRight, game.Text(1149));
            shopHint = Label(shop, 340, 71, 372, 18, 14, Muted, TextAnchor.MiddleRight);
            BuildProducts(Talent.Pick);
            BuildProducts(Talent.Glove);
            BuildCosmetics(ShopShelf.Hats, MineGame.HatCount);
            BuildCosmetics(ShopShelf.Suits, MineGame.SuitCount);
            BuildCosmetics(ShopShelf.Bodies, MineGame.BodyCount);
            ShowShelf(game.Level(Talent.Pick) >= MineGame.UnlockLevel ? ShopShelf.Picks :
                game.Level(Talent.Glove) >= MineGame.UnlockLevel ? ShopShelf.Gloves : ShopShelf.Hats);
        }
        Show(shop);
    }

    /// <summary>两种工具使用不同货架，帽子、服装与身体按独立部位共用外观卡片。</summary>
    private static GearSlot ShelfSlot(ShopShelf shelf) => shelf switch
    {
        ShopShelf.Hats => GearSlot.Hat,
        ShopShelf.Suits => GearSlot.Suit,
        ShopShelf.Bodies => GearSlot.Body,
        _ => GearSlot.Tool
    };

    /// <summary>按创建顺序排列五个页签，在右侧为换装及复购说明留位。</summary>
    private RectTransform BuildShelf(ShopShelf shelf, int title, int height)
    {
        var face = ActionBar(shop, $"{shelf}Tab", 14 + shopTabs.Count * 64, 57, 60, 31, KeyStyle.Ivory,
            () => ShowShelf(shelf), out var tab);
        var mark = Strip(face, 5, 24, 50, 3);
        Label(face, 2, 0, 56, 26, 16, Ink, TextAnchor.MiddleCenter, game.Text(title));
        bool cosmetic = ShelfSlot(shelf) != GearSlot.Tool;
        int width = cosmetic ? GridWidth : 558;
        var root = Place(shop, $"{shelf}", 14 + (GridWidth - width) / 2, cosmetic ? 92 : 90, width, height);
        shopTabs.Add((shelf, root, tab, mark));
        return root;
    }

    /// <summary>只显示所选货架，绿色底边标记当前页签并禁止重复点击。</summary>
    private void ShowShelf(ShopShelf shelf)
    {
        if (shelf == ShopShelf.Bodies && !game.BodyUnlocked) return;
        selectedShelf = shelf;
        foreach (var page in shopTabs)
        {
            bool selected = page.shelf == shelf;
            page.root.gameObject.SetActive(selected);
            page.tab.interactable = !selected;
            page.mark.enabled = selected;
        }
        if (visible == shop) RefreshShop(true);
    }

    /// <summary>工具货架为九位复购价留出宽度，价格和效果分别来自购买行和研究行。</summary>
    private void BuildProducts(Talent talent)
    {
        bool porter = talent == Talent.Glove;
        var shelf = porter ? ShopShelf.Gloves : ShopShelf.Picks;
        int levels = game.MaxLevel(talent) - MineGame.UnlockLevel + 1;
        var toolShelf = BuildShelf(shelf, porter ? 1150 : 1133, 24 + levels * ToolRowStep);
        Label(toolShelf, 12, 0, 162, 24, 14, Muted, TextAnchor.MiddleLeft, game.Text(1128));
        Label(toolShelf, 236, 0, 94, 24, 14, Muted, TextAnchor.MiddleCenter, game.Text(1123));
        Label(toolShelf, 336, 0, 122, 24, 14, Muted, TextAnchor.MiddleCenter, game.Text(1129));
        for (int i = MineGame.UnlockLevel; i <= game.MaxLevel(talent); ++i)
        {
            int level = i;
            var root = Place(toolShelf, $"{talent}_{level}", 0, 0, 558, ToolRowStep - 1);
            Sheet(root);
            var icon = Paint(Place(root, "Tool", 6, 0, 30, 30), Color.white);
            Label(root, 42, 1, 102, 28, 15, Ink, TextAnchor.MiddleLeft, WithValue(porter ? 1113 : 1112, level));
            Label(root, 148, 1, 84, 28, 14, Muted, TextAnchor.MiddleLeft,
                WithValue(porter ? 1115 : 1114, game.Value(talent, level)));
            Inset(root, 336, 2, 122, 26);
            Icon(root, "coin", 344, 7, 16);
            var buy = ActionBar(root, "Buy", 466, 1, 88, 28, KeyStyle.Orange, () => game.BuyEquipment(porter, level),
                out var button, false);
            products.Add(new ShopRow
            {
                shelf = shelf, id = level, root = root, buy = button, icon = icon,
                count = Label(root, 236, 1, 94, 28, 15, Ink, TextAnchor.MiddleCenter),
                price = Label(root, 362, 1, 88, 28, 15, Gold, TextAnchor.MiddleRight),
                action = Label(buy, 3, 1, 82, 25, 15, Light, TextAnchor.MiddleCenter)
            });
        }
    }

    /// <summary>预建帽服和身体卡片，深色槽为带千分位的九位数复购价和库存各留一行。</summary>
    private void BuildCosmetics(ShopShelf shelf, int styles)
    {
        var slot = ShelfSlot(shelf);
        var grid = BuildShelf(shelf, RackTitle(slot), CardRowStep * 3 - 4);
        for (int i = 0; i < styles; ++i)
        {
            int style = i + 1;
            var root = Place(grid, $"{slot}{style}", 0, 0, CardStep - 4, CardRowStep - 4);
            Sheet(root);
            Label(root, 3, 1, 106, 20, 15, Ink, TextAnchor.MiddleCenter, StyleName(slot, style));
            var icon = Paint(Place(root, $"{slot}", 2, 24, 38, 38), Color.white);
            Inset(root, 40, 22, 68, 41);
            var tag = Place(root, "Price", 42, 24, 64, 19);
            var buy = ActionBar(root, "Buy", 4, 66, 104, 27, KeyStyle.Orange, () => game.BuyCosmetic(slot, style),
                out var button, false);
            products.Add(new ShopRow
            {
                shelf = shelf, id = style, root = root, icon = icon, buy = button,
                count = Label(root, 42, 43, 64, 17, 12, Light, TextAnchor.MiddleCenter),
                price = Label(tag, 0, 0, 64, 19, 14, Gold, TextAnchor.MiddleCenter),
                action = Label(buy, 3, 0, 98, 24, 15, Light, TextAnchor.MiddleCenter)
            });
        }
    }

    /// <summary>身体每排四款，帽服每排六款，各排独立居中。返回含页签和底边的面板高度。</summary>
    private int ArrangeCosmetics(int count)
    {
        int columns = selectedShelf == ShopShelf.Bodies ? 4 : CosmeticColumns;
        int index = 0;
        foreach (var item in products)
        {
            if (item.shelf != selectedShelf || item.cost <= 0) continue;
            int row = index / columns;
            int length = Mathf.Min(columns, count - row * columns);
            int x = (GridWidth - length * CardStep) / 2 + 2 + index % columns * CardStep;
            item.root.anchoredPosition = new Vector2(x, -row * CardRowStep);
            ++index;
        }
        return 98 + CardRowStep * ((count + columns - 1) / columns);
    }

    /// <summary>根据研究进度开放身体页，并按在售数量调整货架高度。普通入账只更新余额和购买状态。</summary>
    private void RefreshShop(bool restock)
    {
        if (restock) shopTabs[(int)ShopShelf.Bodies].tab.gameObject.SetActive(game.BodyUnlocked);
        shopGold.text = coins.text;
        var slot = ShelfSlot(selectedShelf);
        bool cosmetic = slot != GearSlot.Tool;
        bool porter = selectedShelf == ShopShelf.Gloves;
        int count = 0;
        foreach (var item in products)
        {
            if (item.shelf != selectedShelf) continue;
            if (restock)
            {
                int id = item.id;
                item.cost = cosmetic ? game.CosmeticCost(slot, id) : game.EquipmentCost(porter, id);
                item.root.gameObject.SetActive(item.cost > 0);
                if (item.cost <= 0) continue;
                if (!item.icon.sprite) item.icon.sprite = pixels.EquipmentIcon(slot, porter, id);
                if (!cosmetic) item.root.anchoredPosition = new Vector2(0, -24 - ToolRowStep * count);
                ++count;
                int owned = cosmetic ? game.OwnedCosmetics(slot, id) : game.Owned(porter, id);
                int free = cosmetic ? game.AvailableCosmetics(slot, id) : game.Available(porter, id);
                item.full = owned >= (cosmetic ? game.CosmeticLimit : game.EquipmentLimit);
                item.count.text = cosmetic && owned == 0 ? "" : $"{free} / {owned}";
                item.price.text = Amount(item.cost);
                if (cosmetic)
                {
                    var tag = (RectTransform)item.price.transform.parent;
                    tag.anchoredPosition = new Vector2(tag.anchoredPosition.x, owned == 0 ? -33 : -24);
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
        shopHint.text = game.Text(selectedShelf switch
        {
            ShopShelf.Hats => 1135,
            ShopShelf.Suits => 1153,
            ShopShelf.Bodies => 1200,
            ShopShelf.Picks when count == 0 => 1125,
            ShopShelf.Gloves when count == 0 => 1151,
            _ => 1126
        });
        int height = cosmetic ? ArrangeCosmetics(count) : 124 + ToolRowStep * count;
        if (shop.sizeDelta.y == height) return;
        shop.sizeDelta = new Vector2(shop.sizeDelta.x, height);
        shop.anchoredPosition = new Vector2(shop.anchoredPosition.x, 150 + height * 0.5f);
        DrawPanel();
    }
    #endregion
}
