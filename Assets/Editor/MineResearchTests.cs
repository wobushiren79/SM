using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>在隔离预览场景验证矿车界面动效、研究手势与扣款，不使用玩家档位。</summary>
public sealed class MineResearchTests : MineStepInfoCfg
{
    #region 编辑态入口
    /// <summary>加载生产成长表，用临时 HUD 检查交互动效与研究流程，结束时释放预览对象并恢复原表。</summary>
    public static string Run()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "仅支持在编辑态检查研究手势");
        var original = dicData;
        using var pixels = new MinePixels();
        var preview = EditorSceneManager.NewPreviewScene();
        GameObject root = null;
        try
        {
            var table = LoadResourcesUtil.SyncLoadData<TextAsset>($"JsonText/{fileName}");
            InitData(JsonUtil.FromJsonByNet<MineStepInfoBean[]>(table.text));
            root = EditorUtility.CreateGameObjectWithHideFlags("研究手势测试", HideFlags.HideAndDontSave, typeof(RectTransform));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
            ((RectTransform)root.transform).sizeDelta = new Vector2(760, 560);
            var save = new MineSaveBean { gold = 100000 };
            var game = new MineGame(save);
            var hud = root.AddComponent<MineHud>();
            hud.Initialize(game, pixels, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            game.Changed += hud.Refresh;
            var events = EditorUtility.CreateGameObjectWithHideFlags("Pointer", HideFlags.HideAndDontSave);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(events, preview);
            events.SetActive(false);
            events.transform.SetParent(root.transform, false);
            var data = new PointerEventData(events.AddComponent<EventSystem>()) { pointerId = 0, eligibleForClick = true };
            CheckMotion(hud, game, data);
            root.transform.Find("Management/Research").GetComponent<Button>().OnPointerClick(data);
            var map = root.GetComponentInChildren<MineResearchMap>();
            Verify(game, map, data);
            save.gold = 0;
            hud.Refresh();
            var crew = Card(map, "Crew_2");
            Tap(crew, data);
            Tap(crew, data);
            Check(game.Level(Talent.Crew) == 1 && game.Gold == 0, "余额不足仍执行了研究");
            var buy = map.transform.parent.Find("Research").GetComponent<Button>();
            game.Deposit(game.Cost(Talent.Crew) - 1);
            Check(!crew.canBuy && !buy.interactable && buy.GetComponentInChildren<Text>().text == game.Text(1015),
                "差一枚金币时节点和底栏应同时提示余额不足");
            crew.OnPointerDown(data);
            game.Deposit(1);
            Check(crew.canBuy && buy.interactable && buy.GetComponentInChildren<Text>().text == game.Text(1004) &&
                map.Pressed == crew && map.Armed == crew, "刚好够钱时未同步底栏和卡片，或重置了按压");
            Release(crew, data);
            Check(game.Level(Talent.Crew) == 1, "按住期间入账导致误购");
            Hold(crew, 0.5);
            game.Deposit(100000 - game.Gold);
            Check(map.Holding == crew && !buy.interactable && crew.progress.localScale.x == 1f,
                "入账打断长按预览或错误启用底栏");
            map.ResetInput();
            Release(crew, data);
            Tap(crew, data);
            Check(game.Level(Talent.Crew) == 1 && map.Armed == crew, "失焦时按压或确认未清除");
            Hold(crew, 0.5);
            hud.Close();
            // 编辑态不自动派发普通 MonoBehaviour 的 OnDisable，显式执行相同的输入清理。
            map.ResetInput();
            root.transform.Find("Cart").GetComponent<Button>().onClick.Invoke();
            root.transform.Find("Management/Research").GetComponent<Button>().onClick.Invoke();
            Release(crew, data);
            Tap(crew, data);
            Check(game.Level(Talent.Crew) == 1 && map.Armed == crew, "重开面板继承了上次的按压或确认");
            Tap(crew, data);
            Check(game.Level(Talent.Crew) == 2, "重开后主动确认无法购买");
            map.FinishReveal();
            CheckPanels(hud, game, save);
            CheckShop(hud, game, save, data);
            return "界面动效和研究手势通过。已核对面板、按钮、计数器、预览、长按与取消、逐点扣费、视口、入账门槛、招募、基地存档操作、设置、GM、商店、换装、模型图标、RGB 调色研究和窗口限位。";
        }
        finally
        {
            dicData = original;
            if (root) UnityEngine.Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    /// <summary>首次失败即中断，指出具体手势和期望状态。</summary>
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    #endregion

    #region 界面动效
    /// <summary>按固定时刻采样开窗、按钮回弹与计数器收放，核对被打断后仍能恢复原尺寸与点击范围。</summary>
    private static void CheckMotion(MineHud hud, MineGame game, PointerEventData data)
    {
        var root = hud.transform;
        var cart = root.Find("Cart").GetComponent<Button>();
        var menu = root.Find("Management");
        cart.OnPointerClick(data);
        Check(menu.gameObject.activeSelf && menu.localScale.y < 1f, "打开菜单时未从压缩状态弹出");
        hud.AdvanceCart(0.12f);
        Check(menu.localScale.y > 1f, "菜单缺少弹出后的回弹");
        hud.Close();
        Check(!menu.gameObject.activeSelf, "弹出中关闭菜单后仍拦截点击");
        cart.OnPointerClick(data);
        Check(menu.localScale.y < 1f, "重开菜单沿用了上次的回弹进度");
        hud.AdvanceCart(0.3f);
        Check(menu.localScale == Vector3.one, "重开菜单后尺寸未复原");

        var hit = (RectTransform)menu.Find("Research");
        var button = hit.GetComponent<MineHudButton>();
        var face = button.targetGraphic.rectTransform;
        var bounds = hit.rect;
        var matrix = hit.localToWorldMatrix;
        Check(hit.GetComponent<Image>().raycastTarget && !button.targetGraphic.raycastTarget, "按钮射线应只由固定底板接收");
        button.OnPointerEnter(data);
        button.Advance(0.08f);
        Check(face.anchoredPosition.y > 0 && hit.localToWorldMatrix == matrix && hit.rect == bounds,
            "悬停时按钮未抬起或命中区发生变化");
        button.Advance(0.15f);
        Check(face.anchoredPosition.y == 2 && face.localScale == Vector3.one, "稳定悬停时文字未恢复原始尺寸");
        button.OnPointerDown(data);
        button.Advance(0.07f);
        Check(face.localScale.y < 1f && hit.localToWorldMatrix == matrix && hit.rect == bounds,
            "按下时按钮未压缩或命中区发生变化");
        button.OnPointerUp(data);
        button.Advance(0.08f);
        Check(face.anchoredPosition.y > 0 && face.localScale.y > 1f, "松开时按钮未弹起");
        button.OnPointerExit(data);
        button.Advance(0.3f);
        Check(face.anchoredPosition == Vector2.zero && face.localScale == Vector3.one, "移出按钮后仍有形变");
        button.OnPointerEnter(data);
        button.Advance(0.08f);
        button.interactable = false;
        Check(face.anchoredPosition == Vector2.zero && face.localScale == Vector3.one, "禁用按钮后未立即复原");
        button.OnPointerExit(data);
        button.OnPointerEnter(data);
        button.Advance(0.08f);
        Check(face.anchoredPosition == Vector2.zero && face.localScale == Vector3.one, "禁用按钮仍响应悬停");
        button.OnPointerExit(data);
        button.interactable = true;

        var readout = root.Find("Counters/Readout");
        var toggle = root.Find("Counters/ToggleCounters").GetComponent<Button>();
        var arrow = toggle.transform.localToWorldMatrix;
        toggle.OnPointerClick(data);
        Check(!hud.CountersExpanded, "点击收起后未立即记录折叠状态");
        hud.AdvanceCart(0.06f);
        Check(readout.gameObject.activeSelf && readout.localScale.y < 1f && toggle.transform.localToWorldMatrix == arrow,
            "计数器未逐步收起或折叠箭头热区移动");
        hud.AdvanceCart(0.08f);
        Check(!readout.gameObject.activeSelf && toggle.isActiveAndEnabled, "收起后计数器仍显示或箭头不可用");
        toggle.OnPointerClick(data);
        Check(hud.CountersExpanded && readout.gameObject.activeSelf, "点击展开后未立即恢复计数器");
        hud.AdvanceCart(0.3f);
        Check(readout.localScale == Vector3.one && toggle.transform.localToWorldMatrix == arrow, "展开后计数器或箭头热区未复原");

        var coin = (RectTransform)readout.Find("coin");
        var rest = coin.anchoredPosition;
        game.Deposit(1);
        hud.AdvanceCart(1f / 15f);
        Check(coin.anchoredPosition.y > rest.y && coin.localScale.x < 1f, "低帧率下入账没有翻动金币");
        game.Deposit(1);
        hud.AdvanceCart(0.2f);
        Check(coin.anchoredPosition == rest && coin.localScale == Vector3.one, "连续收款反复重置动画");
        game.Effects = false;
        game.Deposit(1);
        hud.AdvanceCart(0.1f);
        Check(coin.anchoredPosition == rest && coin.localScale == Vector3.one, "关闭特效后仍有金币动画");
        game.Effects = true;
    }
    #endregion

    #region 点选与按压
    /// <summary>仅查找已揭示的卡片。</summary>
    private static MineResearchPress Card(MineResearchMap map, string name) =>
        Array.Find(map.GetComponentsInChildren<MineResearchPress>(), card => card.name == name);

    /// <summary>按输入模块顺序先释放指针，再派发同卡点击。</summary>
    private static void Release(MineResearchPress card, PointerEventData data)
    {
        card.OnPointerUp(data);
        card.GetComponent<Button>().OnPointerClick(data);
    }

    /// <summary>执行一次普通点按，独立于系统双击计数。</summary>
    private static void Tap(MineResearchPress card, PointerEventData data)
    {
        card.OnPointerDown(data);
        Release(card, data);
    }

    /// <summary>以固定时刻推进长按反馈，不等待真实时间或启动游戏循环。</summary>
    private static void Hold(MineResearchPress card, double duration)
    {
        double now = Time.unscaledTimeAsDouble;
        card.map.BeginPress(card, now - duration);
        bool ready = card.map.SampleHold(now);
        float fill = card.progress.localScale.x;
        Check(duration >= 0.4 ? ready && fill == 1f : !ready && fill > 0 && fill < 1, "长按进度或完成时机错误");
    }

    /// <summary>检查自动选择、取消和多次松手不会多扣，逐点改造完成后重新要求玩家点选下一级。</summary>
    private static void Verify(MineGame game, MineResearchMap map, PointerEventData data)
    {
        int purchases = 0;
        game.Purchased += () => ++purchases;
        var speed = Card(map, "Speed_2");
        var button = speed.GetComponent<MineHudButton>();
        var icon = button.targetGraphic.transform.Find("speed");
        var close = (RectTransform)map.transform.parent.Find("Close");
        var center = close.TransformPoint(close.rect.center);
        map.GetComponentInParent<MineHud>().AdvanceCart(0.12f);
        Check(close.rect.Contains(close.InverseTransformPoint(center)), "研究页弹出时关闭按钮滑过了初始中心");
        button.OnPointerEnter(data);
        button.Advance(0.08f);
        Check(icon.localScale.y > 1f && button.targetGraphic.transform.localScale == Vector3.one &&
            speed.transform.parent.localScale == Vector3.one && speed.progress.localScale.x == 0f,
            "卡片悬停未单独弹动图标或干扰了边框和长按进度");
        button.OnPointerExit(data);
        button.Advance(0.2f);
        var graph = (RectTransform)map.transform.Find("Graph");
        graph.anchoredPosition = new Vector2(12, 6);
        long gold = game.Gold, cost = game.Cost(Talent.Speed);
        Tap(speed, data);
        Check(map.Armed == speed && game.Gold == gold, "开窗默认选择被当作主动确认");
        Hold(speed, 0.3);
        Release(speed, data);
        Check(game.Gold == gold, "进度未满提前松开时误购");
        Tap(speed, data);
        map.SampleReveal(0.15f);
        var border = Card(map, "Glove_2").transform.parent.GetComponent<Image>();
        Color revealing = border.color;
        game.Deposit(1);
        ++gold;
        Check(border.color == revealing, "入账刷新覆盖了解锁中的卡片边框");
        map.SampleReveal(1f);
        Check(game.Gold == gold - cost && purchases == 1, "再次点击未准确扣费一次");
        Check(graph.anchoredPosition == new Vector2(12, 6), "新分支已经可见仍移动了视口");
        Tap(Card(map, "Speed_3"), data);
        Check(purchases == 1, "自动跳转到下一级后首次点击误购");

        var ore = Card(map, "Ore_2");
        gold = game.Gold;
        cost = game.Cost(Talent.Ore);
        Hold(ore, 0.5);
        ore.OnPointerExit(data);
        Release(ore, data);
        Hold(ore, 0.5);
        map.Zoom(1, Vector2.zero);
        Release(ore, data);
        Hold(ore, 0.5);
        map.OnBeginDrag(data);
        map.OnEndDrag(data);
        data.eligibleForClick = true;
        Release(ore, data);
        Check(purchases == 1 && ore.progress.localScale.x == 0f && map.Pressed == null, "移出、缩放或拖动后手势未取消");
        map.Center();
        Hold(ore, 0.5);
        Check(game.Gold == gold, "长按未松手就扣款");
        Release(ore, data);
        Release(ore, data);
        map.SampleReveal(1f);
        Check(game.Gold == gold - cost && game.OreCountAtLeast(2) == 1 && purchases == 2, "长按没有只改造一个矿点");
        Check(graph.anchoredPosition.x > 0, "越界的掉落研究未进入视口");
        Vector2 offset = graph.anchoredPosition;
        Tap(ore, data);
        map.SampleReveal(1f);
        Check(graph.anchoredPosition == offset && game.OreCountAtLeast(2) == 2, "同级矿点连买时移动了视口或进度不符");
        Tap(ore, data);
        map.SampleReveal(1f);
        Tap(Card(map, "Ore_3"), data);
        Check(game.Gold == gold - cost * 3 && purchases == 4, "矿级完成后第一次点选新等级误购");
        map.transform.parent.Find("Research").GetComponent<Button>().onClick.Invoke();
        Check(game.OreCountAtLeast(3) == 1 && purchases == 5, "底栏研究未按当前目标购买");
        map.FinishReveal();
    }
    #endregion

    #region 面板刷新
    /// <summary>从基地解锁空店，从个人页购买再返回换装，核对扣款、可见商品、工人隔离和松手位置。</summary>
    private static void CheckShop(MineHud hud, MineGame game, MineSaveBean save, PointerEventData pointer)
    {
        var root = hud.transform;
        hud.Close();
        root.Find("Cart").GetComponent<Button>().onClick.Invoke();
        var entry = root.Find("Management/Shop").GetComponent<Button>();
        Check(!entry.interactable && !root.Find("EquipmentShop"), "商店未研究就能打开");
        root.Find("Management/Research").GetComponent<Button>().onClick.Invoke();
        var map = root.GetComponentInChildren<MineResearchMap>();
        var card = Card(map, "Shop_2");
        Check(!Card(map, "Skin_2") && !game.Upgrade(Talent.Skin), "开店前已能研究调色");
        Tap(card, pointer);
        Tap(card, pointer);
        map.FinishReveal();
        var gloveCard = Card(map, "Glove_2").transform.Find("Face/glove").GetComponent<Image>();
        Check(Card(map, "Skin_2") && !game.SkinUnlocked && game.Cost(Talent.Skin) == 30, "调色研究前置或价格错误");
        map.transform.parent.Find("Back").GetComponent<Button>().onClick.Invoke();
        Check(game.ShopOpen && entry.interactable, "研究后基地入口未开放");
        entry.OnPointerClick(pointer);
        var shop = root.Find("EquipmentShop");
        Check(shop && shop.gameObject.activeSelf && !shop.Find("Glove_2").gameObject.activeSelf &&
            Array.Exists(shop.GetComponentsInChildren<Text>(), t => t.text == game.Text(1125)), "空店提示或上架条件错误");
        Check(game.Upgrade(Talent.Glove), "手套研究未成功");
        long price = game.EquipmentCost(true, 2);
        var buy = shop.Find("Glove_2/Buy").GetComponent<Button>();
        Check(buy.gameObject.activeInHierarchy && !shop.Find("Pick_2").gameObject.activeSelf &&
            !shop.Find("Glove_3").gameObject.activeSelf && game.Owned(true, 2) == 0, "手套研究送货或其他商品误上架");
        save.gold = price - 1;
        hud.Refresh();
        Check(!buy.interactable && !buy.GetComponent<Image>().raycastTarget, "金币不足时按下仍捕获购买操作");
        game.Deposit(1);
        Check(buy.interactable && buy.GetComponent<Image>().raycastTarget && game.Gold == price,
            "入账后购买状态未恢复或自动扣费");
        shop.Find("Back").GetComponent<Button>().OnPointerClick(pointer);
        Check(entry.gameObject.activeInHierarchy, "基地进入商店后无法原路返回");
        var world = new MineWorld(game, save, 760, 560, 602);
        world.WorkerInspected += hud.OpenEquipment;
        world.WorkerDragged += hud.FollowWorker;
        var porter = world.Workers.Find(w => w.Porter && w.Index == 1);
        porter.Waiting = false;
        porter.Position = new Vector2(70, 4);
        Vector2 start = porter.Position + Vector2.up * (world.WorkerHeight * 0.5f);
        world.Inspect(start);
        var panel = (RectTransform)root.Find("Equipment");
        Check(panel && panel.gameObject.activeSelf && panel.anchoredPosition.x > start.x, "未在工人身边打开装备页");
        var image = panel.Find("Level2/Face/Tool").GetComponent<Image>();
        var glove = image.sprite;
        var equippedIcon = panel.Find("crew").GetComponent<Image>();
        var basic = panel.Find("Level1/Face/Tool").GetComponent<Image>().sprite;
        Check(glove && glove == shop.Find("Glove_2/Tool").GetComponent<Image>().sprite && glove == gloveCard.sprite &&
            glove != basic && equippedIcon.sprite == basic, "装备、商店和研究图标不对应档位");
        var gloves = panel.Find("Level2").GetComponent<Button>();
        gloves.OnPointerClick(pointer);
        Check(shop.gameObject.activeSelf && game.Gold == price, "未经确认直接扣费或未打开商店");
        buy.OnPointerClick(pointer);
        buy.OnPointerClick(pointer);
        Check(!buy.interactable && game.Gold == 0 && game.Owned(true, 2) == 1 &&
            Array.Exists(buy.transform.parent.GetComponentsInChildren<Text>(), t => t.text == "1 / 1"),
            "购买后余额、持有数量或空闲数量未刷新");
        shop.Find("Back").GetComponent<Button>().OnPointerClick(pointer);
        Check(panel.gameObject.activeSelf && game.EquipmentLevel(true, 1) == 1 && gloves.interactable,
            "购买后自动装备或返回时丢失原工人");
        gloves.OnPointerClick(pointer);
        Check(!gloves.interactable && game.EquipmentLevel(true, 1) == 2 && equippedIcon.sprite == glove &&
            game.EquipmentLevel(true, 0) == 1, "换装影响了其他工人");
        panel.Find("Level1").GetComponent<Button>().OnPointerClick(pointer);
        Check(game.Available(true, 2) == 1 && equippedIcon.sprite == basic, "换回基础手套后库存或图标未恢复");
        CheckSkin(hud, game, panel, world, porter, pointer);
        hud.Close();
        world.Press(start);
        world.Hold(start, MineWorld.DragHoldTime);
        world.Release(new Vector2(740, 540), 0.32f);
        Check(panel.gameObject.activeSelf && panel.anchoredPosition.x > 380 && panel.anchoredPosition.y > 280,
            "松手后面板未跟随最后的指针坐标");
        var last = panel.anchoredPosition;
        hud.SetCart(0);
        Check(last == panel.anchoredPosition, "拖车带走了工人的装备页");
        foreach (int x in new[] { 0, 760 })
        foreach (int y in new[] { 0, 560 })
        {
            hud.OpenEquipment(porter, new Vector2(x, y));
            hud.AdvanceCart(0.12f);
            var half = Vector2.Scale(panel.sizeDelta, panel.localScale) * 0.5f;
            var p = panel.anchoredPosition;
            Check(p.x >= half.x && p.x <= 760 - half.x && p.y >= half.y && p.y <= 560 - half.y,
                "装备窗口回弹时超出画布边界");
        }
        hud.Close();
    }

    /// <summary>检查独立研究的解锁、逐通道修改、跨员工回填和默认色恢复。</summary>
    private static void CheckSkin(MineHud hud, MineGame game, RectTransform panel, MineWorld world,
        MineWorld.Worker porter, PointerEventData pointer)
    {
        var rgb = panel.Find("RGB");
        Check(!rgb.gameObject.activeSelf && Array.Exists(panel.GetComponentsInChildren<Text>(),
            label => label.text == game.Text(1132)), "未研究就出现滑杆或缺少调色提示");
        float height = panel.sizeDelta.y;
        game.Deposit(game.Cost(Talent.Skin));
        hud.Close();
        hud.transform.Find("Cart").GetComponent<Button>().onClick.Invoke();
        hud.transform.Find("Management/Research").GetComponent<Button>().onClick.Invoke();
        var map = hud.GetComponentInChildren<MineResearchMap>();
        var skin = Card(map, "Skin_2");
        Tap(skin, pointer);
        Check(!game.SkinUnlocked && Array.Exists(map.transform.parent.GetComponentsInChildren<Text>(),
            label => label.text == game.Text(1131)), "首次点击未预览调色说明");
        Tap(skin, pointer);
        map.FinishReveal();
        hud.OpenEquipment(porter, Vector2.zero);
        Check(game.SkinUnlocked && game.Gold == 0 && rgb.gameObject.activeInHierarchy && panel.sizeDelta.y > height,
            "调色研究未扣费或复用旧面板时没有展开调色区");
        var red = rgb.Find("R").GetComponent<Slider>();
        var green = rgb.Find("G").GetComponent<Slider>();
        var blue = rgb.Find("B").GetComponent<Slider>();
        var reset = rgb.Find("Reset").GetComponent<Button>();
        red.value = 17;
        green.value = 192;
        blue.value = 0;
        var chosen = new Color32(17, 192, 0, 255);
        Check(game.SkinColor(true, 1).Equals(chosen) && game.SkinColor(true, 0).Equals((Color32)Color.white) &&
            Array.Exists(rgb.GetComponentsInChildren<Text>(), label => label.text == "#11C000"), "调色串人或色值显示错误");
        var tool = panel.Find("Level2/Face/Tool").GetComponent<Image>();
        var gloves = tool.sprite;
        hud.OpenEquipment(world.Workers.Find(w => !w.Porter), Vector2.zero);
        Check(tool.sprite && tool.sprite != gloves && red.value == 255 && green.value == 255 && blue.value == 255 &&
            !reset.interactable, "切换职业没有更新模型图标或肤色");
        hud.OpenEquipment(porter, Vector2.zero);
        Check(tool.sprite == gloves && red.value == 17 && green.value == 192 && blue.value == 0 && reset.interactable,
            "再次查看时未恢复个人装备图标或色值");
        reset.OnPointerClick(pointer);
        Check(!reset.interactable && game.SkinColor(true, 1).Equals((Color32)Color.white) &&
            red.value == 255 && green.value == 255 && blue.value == 255, "重置后滑杆和工人肤色不一致");
    }

    /// <summary>在预览场景只计数存档请求，核对主页按钮同排、互不遮挡且设置页没有重复入口。</summary>
    private static void CheckSaveRow(MineHud hud, MineGame game, PointerEventData pointer)
    {
        var menu = (RectTransform)hud.transform.Find("Management");
        var settings = hud.transform.Find("Settings");
        var requests = new System.Collections.Generic.List<string>();
        hud.SaveRequested += () => requests.Add("Save");
        hud.HomeRequested += () => requests.Add("Home");
        game.ExitRequested += () => requests.Add("Quit");

        var gm = (RectTransform)menu.Find("GM");
        float top = -gm.anchoredPosition.y + gm.rect.height;
        var actions = new[] { ("Save", 1053), ("Home", 1054), ("Quit", 1012) };
        float right = 0, y = 0;
        for (int i = 0; i < actions.Length; i++)
        {
            var (key, title) = actions[i];
            var hit = (RectTransform)menu.Find(key);
            Check(hit && !settings.Find(key), $"存档按钮 {key} 应只在基地主页创建");
            if (i == 0) y = -hit.anchoredPosition.y;
            Check(-hit.anchoredPosition.y == y && y > top && y + hit.rect.height <= menu.rect.height &&
                hit.anchoredPosition.x > right && hit.anchoredPosition.x + hit.rect.width <= menu.rect.width,
                $"存档按钮 {key} 未在 GM 下方同排显示或超出面板");
            right = hit.anchoredPosition.x + hit.rect.width;
            Check(hit.GetComponentInChildren<Text>().text == game.Text(title), $"存档按钮 {key} 文案错误");
            hit.GetComponent<Button>().OnPointerClick(pointer);
            Check(requests.Count == i + 1 && requests[i] == key, $"存档按钮 {key} 请求错误或重复触发");
        }
        hud.SaveResult(false);
        Check(Array.Exists(menu.GetComponentsInChildren<Text>(), label => label.text == game.Text(1056)),
            "保存失败后基地主页没有显示重试提示");
        hud.BeginSave();
        Check(hud.LastSaveResult == null && !Array.Exists(menu.GetComponentsInChildren<Text>(),
            label => label.text == game.Text(1056)), "重试时未清除旧的保存结果");
    }

    /// <summary>核对折叠计数、招募门槛、基地存档操作、设置回填和不扣钱的 GM 进度变更。</summary>
    private static void CheckPanels(MineHud hud, MineGame game, MineSaveBean save)
    {
        hud.Close();
        var root = hud.transform;
        root.Find("Cart").GetComponent<Button>().onClick.Invoke();
        root.Find("Counters/ToggleCounters").GetComponent<Button>().onClick.Invoke();
        var labels = root.Find("Counters/Readout").GetComponentsInChildren<Text>(true);
        var hire = root.Find("Management/miner").GetComponent<Button>();
        save.gold = 0;
        hud.Refresh();
        game.Deposit(game.HireCost(false) - 1);
        Check(!hire.interactable, "差一枚金币仍允许招募");
        game.Deposit(1);
        Check(hire.interactable && !hud.CountersExpanded && Array.Exists(labels, label => label.text == $"{game.Gold:#,0}"),
            "刚好够钱时招募或折叠余额未刷新");
        hire.onClick.Invoke();
        Check(game.Miners == 2 && game.Gold == 0 && !hire.interactable &&
            Array.Exists(labels, label => label.text == $"{game.Miners}/{game.Capacity}"), "招募后人数或下次价格状态错误");

        var pointer = new PointerEventData(root.GetComponentInChildren<EventSystem>(true));
        CheckSaveRow(hud, game, pointer);
        root.Find("Management/Options").GetComponent<Button>().onClick.Invoke();
        var volume = root.Find("Settings/Volume").GetComponent<Slider>();
        volume.value = 0.25f;
        root.Find("Settings/Mute").GetComponent<Button>().onClick.Invoke();
        hud.SaveResult(true);

        // 只回填模拟设备的采样上限，点击走按钮的交互检查，不连接实际窗口和本机偏好。
        int samples = 0, requests = 0, unrelated = 0;
        hud.AntiAliasingRequested += value => { samples = value; ++requests; };
        hud.FrameRateRequested += _ => ++unrelated;
        hud.SaveRequested += () => ++unrelated;
        hud.SetFrameRate(60);
        hud.SetAntiAliasing(1, 4);
        var highest = root.Find("Settings/Msaa8").GetComponent<Button>();
        highest.OnPointerClick(pointer);
        Check(!highest.interactable && requests == 0, "设备上限为 4× 时仍可选择 8× 或回填触发了请求");
        hud.SetAntiAliasing(1, 8);
        foreach (int target in new[] { 2, 4, 8, 1 })
        {
            var option = root.Find($"Settings/Msaa{target}").GetComponent<Button>();
            option.OnPointerClick(pointer);
            Check(requests == 1 && samples == target, $"抗锯齿档位 {target} 未准确请求一次");
            requests = 0;
            hud.SetAntiAliasing(samples, 8);
            option.OnPointerClick(pointer);
            Check(!option.interactable && requests == 0, $"抗锯齿档位 {target} 回填或重复点击触发了请求");
        }
        Check(unrelated == 0 && !root.Find("Settings/Fps60").GetComponent<Button>().interactable,
            "更改抗锯齿时误触发了帧率或存档操作");
        game.Deposit(1);
        Check(game.Muted && game.Volume == 0.25f && volume.value == game.Volume && hud.LastSaveResult == true,
            "设置页入账改变了静音、音量或保存提示");
        root.Find("Settings/Back").GetComponent<Button>().onClick.Invoke();
        Check(Array.Exists(root.Find("Management").GetComponentsInChildren<Text>(), label => label.text == game.Text(1055)),
            "从设置返回主页后丢失了保存结果");
        hud.Close();
        root.Find("Cart").GetComponent<Button>().OnPointerClick(pointer);
        Check(hud.LastSaveResult == null && Array.Exists(root.Find("Management").GetComponentsInChildren<Text>(),
            label => label.text == game.Text(1034)), "重新打开基地时未恢复采矿提示");
        root.Find("Management/GM").GetComponent<Button>().onClick.Invoke();
        var gm = root.Find("GmPanel");
        var crew = gm.Find("Crew").GetComponent<Button>();
        game.Deposit(123);
        Check(crew.interactable && Array.Exists(gm.GetComponentsInChildren<Text>(), label => label.text == "124"),
            "GM 面板未同步余额或提前禁用了预设");
        crew.onClick.Invoke();
        Check(game.Gold == 124 && !crew.interactable && game.GmCompleted(GmPreset.Crew),
            "零费用预设未同步完成状态或改变了余额");
    }
    #endregion
}
