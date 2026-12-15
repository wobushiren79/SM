using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>在隔离预览场景验证研究树的真实按钮、按压计时和扣款，不使用玩家档位。</summary>
public sealed class MineResearchTests : MineStepInfoCfg
{
    #region 编辑态入口
    /// <summary>加载生产成长表，创建临时 HUD，结束时释放预览对象并恢复原表。</summary>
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
            ((RectTransform)root.transform).sizeDelta = new Vector2(1280, 720);
            var save = new MineSaveBean { gold = 100000 };
            var game = new MineGame(save);
            var hud = root.AddComponent<MineHud>();
            hud.Initialize(game, pixels, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            game.Changed += hud.Refresh;
            root.transform.Find("Cart").GetComponent<Button>().onClick.Invoke();
            root.transform.Find("Management/Research").GetComponent<Button>().onClick.Invoke();
            var map = root.GetComponentInChildren<MineResearchMap>();
            var events = EditorUtility.CreateGameObjectWithHideFlags("Pointer", HideFlags.HideAndDontSave);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(events, preview);
            events.SetActive(false);
            events.transform.SetParent(root.transform, false);
            var data = new PointerEventData(events.AddComponent<EventSystem>()) { pointerId = 0, eligibleForClick = true };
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
            return "研究手势通过。已核对预览、长按与取消、逐点扣费、视口、入账门槛、招募、设置和 GM 刷新。";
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
    /// <summary>沿真实入口核对折叠计数、招募门槛、设置页保留以及不扣钱的 GM 进度变更。</summary>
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

        root.Find("Management/Options").GetComponent<Button>().onClick.Invoke();
        var volume = root.Find("Settings/Volume").GetComponent<Slider>();
        volume.value = 0.25f;
        root.Find("Settings/Mute").GetComponent<Button>().onClick.Invoke();
        hud.SaveResult(true);
        game.Deposit(1);
        Check(game.Muted && game.Volume == 0.25f && volume.value == game.Volume && hud.LastSaveResult == true,
            "设置页入账改变了静音、音量或保存提示");
        root.Find("Settings/Back").GetComponent<Button>().onClick.Invoke();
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
