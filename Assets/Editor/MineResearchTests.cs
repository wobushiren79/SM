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
    /// <summary>加载生产成长表，用临时 HUD 检查基地显隐、交互动效与研究流程，结束时释放预览对象并恢复原表。</summary>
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
            CheckVisibility(hud, data);
            CheckMotion(hud, game, data);
            root.transform.Find("Management/Research").GetComponent<Button>().OnPointerClick(data);
            var map = root.GetComponentInChildren<MineResearchMap>();
            Verify(game, map, data);
            save.gold = 0;
            hud.Refresh();
            var crew = Card(map, "Crew_2");
            var popup = map.transform.Find("ResearchPopup");
            map.Center();
            var overlay = map.GetComponentInChildren<MineResearchEffects>();
            var crewIcon = crew.transform.Find("Face/crew").GetComponent<Image>();
            var coin = crew.transform.Find("Face/coin").GetComponent<Image>();
            CheckGray(crewIcon);
            CheckGray(coin);
            crew.OnPointerEnter(data);
            Check(!HasArrow(crew) && crew.transform.parent.GetComponent<Image>().color != MineResearchEffects.Amber,
                "缺钱时悬停误亮可研究箭头或金边");
            Tap(crew, data);
            Check(game.Level(Talent.Crew) == 1 && game.Gold == 0, "余额不足仍执行了研究");
            game.Deposit(game.Cost(Talent.Crew) - 1);
            Check(!crew.canBuy && HasText(popup, game.Text(1015)), "差一枚金币时弹窗没有提示余额不足");
            crew.OnPointerDown(data);
            game.Deposit(1);
            Check(crew.canBuy && HasText(popup, game.Text(1106)) && map.Pressed == crew,
                "刚好够钱时未同步弹窗和卡片，或重置了按压");
            overlay.Advance(0.3f);
            Check(crewIcon.overrideSprite == crewIcon.sprite && coin.overrideSprite == coin.sprite &&
                HasArrow(crew) && HasFlash(crew), "达标时未恢复彩色图标、金箭头和一次性提示");
            Release(crew, data);
            Check(game.Level(Talent.Crew) == 1, "按住期间入账导致误购");
            overlay.Advance(1f);
            game.Deposit(1);
            overlay.Advance(0.3f);
            Check(HasArrow(crew) && !HasFlash(crew), "已够钱后继续收款重复播放了达标提示");
            crew.OnPointerDown(data);
            game.Deposit(100000 - game.Gold);
            Check(map.Pressed == crew && map.Hovered == crew && popup.gameObject.activeSelf, "入账打断了节点按压或预览");
            map.ResetInput();
            Release(crew, data);
            Check(game.Level(Talent.Crew) == 1 && map.Hovered == null && !popup.gameObject.activeSelf, "失焦时按压或弹窗未清除");
            crew.OnPointerMove(data);
            Check(map.Hovered == crew && popup.gameObject.activeSelf, "重新聚焦后在原卡片上移动未恢复详情");
            crew.OnPointerDown(data);
            hud.Close();
            // 编辑态不自动派发普通 MonoBehaviour 的 OnDisable，显式执行相同的输入清理。
            map.ResetInput();
            root.transform.Find("Cart").GetComponent<Button>().onClick.Invoke();
            root.transform.Find("Management/Research").GetComponent<Button>().onClick.Invoke();
            Release(crew, data);
            Check(game.Level(Talent.Crew) == 1 && !popup.gameObject.activeSelf, "重开面板继承了上次按压或弹窗");
            overlay.Advance(0.3f);
            Check(HasArrow(crew) && !HasFlash(crew), "重开面板重复播放了达标提示");
            game.Effects = false;
            overlay.Advance(0.3f);
            Check(HasArrow(crew) && !HasFlash(crew), "关闭特效后丢失购买标记或仍有闪光");
            Tap(crew, data);
            Check(game.Level(Talent.Crew) == 2, "重开后无法单击购买");
            map.SampleReveal(0.15f);
            Check(HasBadge(crew) && !HasArrow(crew) && crew.transform.parent.localScale == Vector3.one &&
                Card(map, "Veins_2").transform.parent.GetComponent<CanvasGroup>().blocksRaycasts,
                "关闭特效后成交未直接显示绿勾或新分支仍在等待动画");
            game.Effects = true;
            map.FinishReveal();
            CheckPanels(hud, game, save);
            CheckShop(hud, game, save, data);
            return "界面动效和研究手势通过。已核对基地显隐、面板、按钮、计数器、悬停详情、研究三态、达标提示、折线流光、完成徽章、特效开关、单击与取消、逐点扣费、视口、入账门槛、招募、基地存档操作、设置、GM、商店、换装、模型图标、RGB 调色研究和窗口限位。";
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
    /// <summary>检查两端车位的角标尺寸与命中，按钮和右键共用一次请求，拖动、箭头和轮间空白不切换。</summary>
    private static void CheckVisibility(MineHud hud, PointerEventData data)
    {
        var root = hud.transform;
        var cart = (RectTransform)root.Find("Cart");
        var menu = (RectTransform)root.Find("Menu");
        var eye = (RectTransform)root.Find("ToggleMine");
        var arrow = (RectTransform)root.Find("Counters/ToggleCounters");
        int requests = 0;
        Action toggle = () =>
        {
            requests++;
            hud.SetMineHidden(requests % 2 == 1);
        };
        hud.VisibilityRequested += toggle;
        foreach (float position in new[] { 0f, 1f })
        {
            hud.SetCart(position);
            Check(eye.rect.size == menu.rect.size && eye.anchoredPosition.x == menu.anchoredPosition.x &&
                eye.anchoredPosition.y == 0 && eye.anchoredPosition.x + eye.rect.width == cart.anchoredPosition.x + cart.rect.xMax,
                "显隐按钮与菜单角标尺寸不同或未贴住矿车右下角");
            Check(hud.HitTest(eye.TransformPoint(eye.rect.center)) && eye.GetComponent<Image>().raycastTarget,
                "显隐按钮未拦截桌面点击");
        }
        eye.GetComponent<Button>().OnPointerClick(data);
        Check(requests == 1 && eye.Find("ClosedEye").gameObject.activeSelf && !root.Find("Management").gameObject.activeSelf,
            "点击眼睛未切换一次或误开菜单");
        Check(!hud.HandleRightClick(cart.TransformPoint(new Vector2(0, 4))) &&
            hud.HandleRightClick(arrow.TransformPoint(arrow.rect.center)) && requests == 1, "轮间空白或计数箭头误触显隐");
        Check(hud.HandleRightClick(cart.TransformPoint(cart.rect.center)) && requests == 2 &&
            eye.Find("OpenEye").gameObject.activeSelf, "右键车身未恢复矿场");
        Check(hud.HandleRightClick(eye.TransformPoint(eye.rect.center)) && requests == 3 &&
            hud.HandleRightClick(menu.TransformPoint(menu.rect.center)) && requests == 4, "右键两个角标未分别切换一次");
        data.pointerPressRaycast = new RaycastResult { gameObject = eye.gameObject };
        hud.OnBeginDrag(data);
        Check(!data.eligibleForClick && !hud.HitTest(Vector2.zero) && requests == 4, "拖动眼睛触发了移车或点击");
        data.pointerPressRaycast = default;
        data.eligibleForClick = true;
        hud.VisibilityRequested -= toggle;
    }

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

    #region 研究状态与特效
    /// <summary>核对灰度只用于覆盖切片，图形仍有不透明像素。</summary>
    private static void CheckGray(Image icon)
    {
        var sprite = icon.overrideSprite;
        Check(sprite != icon.sprite && sprite.texture != icon.sprite.texture, "缺钱时未改用独立灰度图集");
        var r = sprite.rect;
        var colors = sprite.texture.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height);
        Check(Array.Exists(colors, c => c.a > 0f) && Array.TrueForAll(colors, c => c.r == c.g && c.g == c.b),
            "灰度切片为空或仍含彩色像素");
    }

    /// <summary>读取实际提交的画布网格，在卡片局部区域查找有色像素块，避免只检查购买标志位。</summary>
    private static bool Painted(MineResearchPress card, Rect area, Color32 tint)
    {
        var effects = card.map.GetComponentInChildren<MineResearchEffects>();
        Check(!effects.raycastTarget, "研究特效拦截了鼠标");
        effects.Rebuild(CanvasUpdate.PreRender);
        var mesh = effects.canvasRenderer.GetMesh();
        if (!mesh) return false;
        var positions = mesh.vertices;
        var colors = mesh.colors32;
        var center = ((RectTransform)card.transform.parent).anchoredPosition;
        for (int i = 0; i < colors.Length; i += 4)
        {
            Color32 c = colors[i];
            if (c.a == 0 || c.r != tint.r || c.g != tint.g || c.b != tint.b) continue;
            Vector2 point = (positions[i] + positions[i + 2]) * 0.5f;
            if (area.Contains(point - center)) return true;
        }
        return false;
    }

    /// <summary>只检查标题右侧的箭头填色。</summary>
    private static bool HasArrow(MineResearchPress card) =>
        Painted(card, new Rect(53, 2, 22, 24), new Color32(255, 202, 57, 255));

    /// <summary>只检查卡片上沿短暂出现的亮金边。</summary>
    private static bool HasFlash(MineResearchPress card) =>
        Painted(card, new Rect(-3, 25, 6, 5), new Color32(255, 250, 195, 255));

    /// <summary>检查右上角的完成徽章。</summary>
    private static bool HasBadge(MineResearchPress card) =>
        Painted(card, new Rect(55, 3, 20, 20), new Color32(18, 113, 75, 255));
    #endregion

    #region 悬停与单击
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

    /// <summary>核对可见弹窗中指定的本地化文字。</summary>
    private static bool HasText(Transform popup, string text) => popup.gameObject.activeInHierarchy &&
        Array.Exists(popup.GetComponentsInChildren<Text>(), label => label.text == text);

    /// <summary>在视口四角以最大倍率检查详情不被裁掉、不遮住当前节点，也不拦截下方卡片。</summary>
    private static void CheckPopup(MineResearchMap map, MineResearchPress speed, PointerEventData data)
    {
        var viewport = (RectTransform)map.transform;
        var graph = (RectTransform)viewport.Find("Graph");
        var popup = (RectTransform)viewport.Find("ResearchPopup");
        Check(!popup.gameObject.activeSelf && !viewport.parent.Find("Research"), "初始显示了弹窗或仍保留底栏");
        Check(!Array.Exists(popup.GetComponentsInChildren<Graphic>(true), g => g.raycastTarget), "详情弹窗拦截了鼠标");
        foreach (int x in new[] { -1, 1 })
        foreach (int y in new[] { -1, 1 })
        {
            map.Center();
            graph.anchoredPosition = new Vector2(x * 220, y * 100);
            speed.OnPointerEnter(data);
            map.Zoom(5, Vector2.zero);
            var half = popup.sizeDelta * 0.5f;
            var point = popup.anchoredPosition;
            Check(popup.gameObject.activeSelf && popup.localScale == Vector3.one &&
                viewport.rect.Contains(viewport.rect.center + point - half) &&
                viewport.rect.Contains(viewport.rect.center + point + half) &&
                Mathf.Abs(point.y - graph.anchoredPosition.y) > half.y + MineResearchPath.Height * 0.75f,
                "缩放后详情超出视口或遮住了悬停卡片");
            speed.OnPointerExit(data);
            Check(!popup.gameObject.activeSelf, "移出卡片后仍显示悬停详情");
        }
        map.Center();
    }

    /// <summary>检查悬停只预览，单击只扣一次，拖动或移出取消，逐点矿级和后续等级都能单击购买。</summary>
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
        CheckPopup(map, speed, data);
        var popup = map.transform.Find("ResearchPopup");
        var graph = (RectTransform)map.transform.Find("Graph");
        graph.anchoredPosition = new Vector2(12, 6);
        long gold = game.Gold, cost = game.Cost(Talent.Speed);
        speed.OnPointerEnter(data);
        button.OnPointerEnter(data);
        button.Advance(0.08f);
        Check(HasArrow(speed) && !HasFlash(speed) && !HasBadge(speed), "首次开窗的可买节点提示不正确");
        var tip = new Rect(62, 22, 4, 3);
        Color32 outline = new(74, 53, 73, 255);
        Check(!Painted(speed, tip, outline), "箭头未从静止位置起跳");
        map.GetComponentInChildren<MineResearchEffects>().Advance(2.02f);
        Check(Painted(speed, tip, outline), "可买箭头没有轻跳");
        Check(icon.localScale.y > 1f && button.targetGraphic.transform.localScale == Vector3.one &&
            speed.transform.parent.localScale == Vector3.one, "卡片悬停未单独弹动图标或干扰了边框");
        Check(HasText(popup, game.Text(1017)) && HasText(popup, game.Text(1106)) &&
            HasText(popup, $"{cost:#,0}") && game.Gold == gold && purchases == 0, "悬停未显示移速详情或提前扣费");
        Tap(speed, data);
        Check(HasText(popup, game.Text(1073)) && !HasText(popup, game.Text(1106)), "单击研究后详情未更新为已完成");
        speed.OnPointerExit(data);
        button.OnPointerExit(data);
        button.Advance(0.2f);
        map.SampleReveal(0.15f);
        Check(speed.transform.parent.localScale.x > 1f && !HasBadge(speed), "入口购买缺少回弹或提前盖章");
        var border = Card(map, "Glove_2").transform.parent.GetComponent<Image>();
        Color revealing = border.color;
        game.Deposit(1);
        ++gold;
        Check(border.color == revealing, "入账刷新覆盖了解锁中的卡片边框");
        map.SampleReveal(0.35f);
        Check(Painted(speed, new Rect(-78, -20, 125, 40), Color.white), "回弹时没有扫光经过卡面");
        map.SampleReveal(1f);
        Check(HasBadge(speed) && !HasArrow(speed) && speed.transform.parent.localScale == Vector3.one,
            "入口完成后没有恢复原尺寸与完成标记");
        Check(game.Gold == gold - cost && purchases == 1, "首次点击未准确扣费一次");
        Check(graph.anchoredPosition == new Vector2(12, 6), "新分支已经可见仍移动了视口");
        speed.OnPointerEnter(data);
        Tap(speed, data);
        Check(purchases == 1 && HasText(popup, game.Text(1073)), "已完成节点被重复购买或无法查看");
        speed.OnPointerExit(data);

        var ore = Card(map, "Ore_2");
        gold = game.Gold;
        cost = game.Cost(Talent.Ore);
        ore.OnPointerEnter(data);
        ore.OnPointerDown(data);
        ore.OnPointerExit(data);
        ore.OnPointerEnter(data);
        Release(ore, data);
        ore.OnPointerDown(data);
        map.Zoom(1, Vector2.zero);
        Release(ore, data);
        ore.OnPointerDown(data);
        map.OnBeginDrag(data);
        Check(map.Dragging && !popup.gameObject.activeSelf, "拖动时未隐藏详情");
        map.OnEndDrag(data);
        data.eligibleForClick = true;
        Release(ore, data);
        Check(purchases == 1 && HasText(popup, game.Text(1019)) && map.Pressed == null, "移出、缩放或拖动后手势未取消或详情未恢复");
        map.Center();
        ore.OnPointerDown(data);
        Check(game.Gold == gold, "未松手就扣款");
        Release(ore, data);
        Release(ore, data);
        map.SampleReveal(0.15f);
        var elbow = new Rect(5, 36, 115, 12);
        Color32 trail = new(104, 251, 195, 255);
        Check(Painted(ore, elbow, trail) && popup.GetComponent<CanvasGroup>().alpha == 0f &&
            HasText(ore.transform, "0 / 3") && game.OreCountAtLeast(2) == 1,
            "折线流光或详情遮挡错误，或未能即时结算并等流光抵达再切换卡面");
        map.SampleReveal(1f);
        Check(!Painted(ore, elbow, trail) && !HasBadge(ore) && HasArrow(ore) && HasText(ore.transform, "1 / 3") &&
            popup.GetComponent<CanvasGroup>().alpha == 1f, "矿级部分改造残留流光、误盖完成章或详情没有恢复");
        Check(game.Gold == gold - cost && game.OreCountAtLeast(2) == 1 && purchases == 2 &&
            Array.Exists(popup.GetComponentsInChildren<Text>(), t => t.text.Contains("2/3")), "单击未只改造一处或下一矿点未更新");
        Check(graph.anchoredPosition.x > 0, "越界的掉落研究未进入视口");
        Vector2 offset = graph.anchoredPosition;
        Tap(ore, data);
        map.SampleReveal(0.1f);
        Check(graph.anchoredPosition == offset && game.OreCountAtLeast(2) == 2, "同级矿点连买时移动了视口或进度不符");
        Tap(ore, data);
        Check(HasText(ore.transform, "2 / 3") && !HasBadge(ore), "流光途中连买未收尾上一笔或提前盖章");
        map.SampleReveal(1f);
        Check(game.Gold == gold - cost * 3 && purchases == 4 && HasText(popup, game.Text(1073)), "同级矿点完成后扣费或详情错误");
        Check(HasBadge(ore) && !HasArrow(ore), "补齐全部矿点后未切换为已研究标记");
        ore.OnPointerExit(data);
        Tap(Card(map, "Ore_3"), data);
        Check(game.OreCountAtLeast(3) == 1 && purchases == 5, "首次单击新矿级未按目标购买");
        map.FinishReveal();
    }
    #endregion

    #region 面板刷新
    /// <summary>从悬停研究到商店购买，检查上架、复购报价与按钮门槛、闲置库存、两类派送和换回自带装备。</summary>
    private static void CheckShop(MineHud hud, MineGame game, MineSaveBean save, PointerEventData pointer)
    {
        var root = hud.transform;
        hud.Close();
        var cart = root.Find("Cart").GetComponent<Button>();
        cart.onClick.Invoke();
        var entry = root.Find("Management/Shop").GetComponent<Button>();
        Check(!entry.gameObject.activeSelf && !root.Find("EquipmentShop"), "未研究时仍显示商店");
        root.Find("Management/Research").GetComponent<Button>().onClick.Invoke();
        var map = root.GetComponentInChildren<MineResearchMap>();
        var card = Card(map, "Shop_2");
        Check(!Card(map, "Skin_2") && !game.Upgrade(Talent.Skin), "开店前已能研究调色");
        card.OnPointerEnter(pointer);
        Check(!game.ShopOpen && HasText(map.transform, game.Text(1109)), "悬停未显示商店详情或提前购买");
        Tap(card, pointer);
        map.FinishReveal();
        var gloveCard = Card(map, "Glove_2").transform.Find("Face/glove").GetComponent<Image>();
        Check(Card(map, "Skin_2") && !game.SkinUnlocked && game.Cost(Talent.Skin) == 30, "调色研究前置或价格错误");
        map.transform.parent.Find("Back").GetComponent<Button>().onClick.Invoke();
        Check(game.ShopOpen && entry.gameObject.activeInHierarchy, "单击研究后商店入口仍隐藏");
        entry.OnPointerClick(pointer);
        var shop = root.Find("EquipmentShop");
        var hats = shop.Find("Hats");
        var tools = shop.Find("Tools");
        Check(hats.gameObject.activeInHierarchy && hats.childCount == MineGame.HatCount &&
            HasText(shop, game.Text(1135)), "开店时未展示全套外观及用途");
        for (int i = 1; i <= MineGame.HatCount; ++i)
        {
            var tile = hats.Find($"Hat{i}");
            Check(tile.Find("Hat").GetComponent<Image>().sprite && HasText(tile, game.Text(1138 + i)) &&
                game.HatCost(i) > 0 && game.OwnedHats(i) == 0, $"帽子 {i} 缺少图文、单价或提前入库");
        }
        shop.Find("ToolsTab").GetComponent<Button>().OnPointerClick(pointer);
        Check(!tools.Find("Glove_2").gameObject.activeSelf && HasText(shop, game.Text(1125)), "空货架提示或上架条件错误");
        Check(game.Upgrade(Talent.Glove), "手套研究未成功");
        long price = game.EquipmentCost(true, 2);
        var buy = tools.Find("Glove_2/Buy").GetComponent<Button>();
        Check(buy.gameObject.activeInHierarchy && !tools.Find("Pick_2").gameObject.activeSelf &&
            !tools.Find("Glove_3").gameObject.activeSelf && game.Owned(true, 2) == 0, "手套研究送货或其他商品误上架");
        save.gold = price - 1;
        hud.Refresh();
        Check(!buy.interactable && !buy.GetComponent<Image>().raycastTarget, "金币不足时按下仍捕获购买操作");
        game.Deposit(1);
        Check(buy.interactable && buy.GetComponent<Image>().raycastTarget && game.Gold == price,
            "入账后购买状态未恢复或自动扣费");
        shop.Find("Back").GetComponent<Button>().OnPointerClick(pointer);
        Check(entry.gameObject.activeInHierarchy, "商店无法返回管理页");
        var world = new MineWorld(game, save, 760, 560, 602);
        hud.RequestEquipment = world.RequestEquipment;
        world.WorkerInspected += hud.OpenEquipment;
        world.WorkerDragged += hud.FollowWorker;
        var porter = world.Workers.Find(w => w.Porter && w.Index == 1);
        porter.Waiting = false;
        porter.Position = new Vector2(70, 4);
        Vector2 start = porter.Position + Vector2.up * (world.WorkerHeight * 0.5f);
        world.Inspect(start);
        var panel = (RectTransform)root.Find("Equipment");
        Check(panel && panel.gameObject.activeSelf && panel.anchoredPosition.x > start.x, "未在工人身边打开装备页");
        var gloves = panel.Find("Level2").GetComponent<Button>();
        var rack = panel.Find("Hats");
        Check(!gloves.gameObject.activeSelf && !rack.gameObject.activeSelf && !panel.Find("RGB").gameObject.activeSelf,
            "研究但未购买的工具、帽架或肤色区域提前显示");
        hud.Close();
        cart.onClick.Invoke();
        entry.OnPointerClick(pointer);
        buy.OnPointerClick(pointer);
        buy.OnPointerClick(pointer);
        long nextPrice = game.EquipmentCost(true, 2);
        Check(!buy.interactable && game.Gold == 0 && game.Owned(true, 2) == 1 && nextPrice > price &&
            HasText(buy.transform.parent, $"{nextPrice:#,0}") && HasText(buy.transform.parent, "1 / 1") &&
            HasText(shop, game.Text(1126)), "购买后工具报价、余额、持有数量或空闲数量未刷新");
        shop.Find("HatsTab").GetComponent<Button>().OnPointerClick(pointer);
        var hatBuy = hats.Find("Hat1/Buy").GetComponent<Button>();
        long firstHat = game.HatCost(1);
        game.Deposit(2 * firstHat);
        hatBuy.OnPointerClick(pointer);
        hatBuy.OnPointerClick(pointer);
        long nextHat = game.HatCost(1);
        Check(game.Gold == firstHat && game.AvailableHats(1) == 1 && game.HatStyle(true, 1) == 0 &&
            !hatBuy.interactable && !hatBuy.GetComponent<Image>().raycastTarget && nextHat > firstHat &&
            HasText(hats.Find("Hat1/Price"), $"{nextHat:#,0}"), "连点沿用了首价、报价未刷新或自动穿戴了帽子");
        game.Deposit(nextHat - firstHat);
        Check(hatBuy.interactable && hatBuy.GetComponent<Image>().raycastTarget, "余额达到复购价后购买按钮未恢复");
        hud.OpenEquipment(porter, start);
        var glove = panel.Find("Level2/Face/Tool").GetComponent<Image>().sprite;
        var equippedIcon = panel.Find("crew").GetComponent<Image>();
        var basic = panel.Find("Level1/Face/Tool").GetComponent<Image>().sprite;
        Check(glove && glove == tools.Find("Glove_2/Tool").GetComponent<Image>().sprite && glove == gloveCard.sprite &&
            glove != basic && equippedIcon.sprite == basic && gloves.interactable, "装备、商店和研究图标不对应档位");
        Check(rack.Find("Hat1").gameObject.activeInHierarchy && !rack.Find("Hat2").gameObject.activeSelf &&
            rack.Find("Hat1/Face/Hat").GetComponent<Image>().sprite == hats.Find("Hat1/Hat").GetComponent<Image>().sprite,
            "个人页未按背包帽子显示或图标不一致");
        gloves.OnPointerClick(pointer);
        Check(!panel.gameObject.activeSelf && porter.Delivery != null && game.Available(true, 2) == 0 &&
            game.EquipmentLevel(true, 1) == 1, "换装没有收起界面或在拾取前生效");
        hud.OpenEquipment(world.Workers.Find(w => w.Porter && w.Index == 0), start);
        Check(!gloves.gameObject.activeSelf, "已派出的唯一一副手套仍可供其他人领取");
        FinishDelivery(world, porter);
        hud.OpenEquipment(porter, start);
        Check(!gloves.interactable && game.EquipmentLevel(true, 1) == 2 && equippedIcon.sprite == glove &&
            game.EquipmentLevel(true, 0) == 1, "换装影响了其他工人");
        panel.Find("Level1").GetComponent<Button>().OnPointerClick(pointer);
        FinishDelivery(world, porter);
        hud.OpenEquipment(porter, start);
        Check(game.Available(true, 2) == 1 && equippedIcon.sprite == basic, "换回基础手套后库存或图标未恢复");
        rack.Find("Hat1").GetComponent<Button>().OnPointerClick(pointer);
        Check(porter.Delivery?.Hat == true && game.HatStyle(true, 1) == 0, "帽子跳过派送直接穿戴");
        FinishDelivery(world, porter);
        hud.OpenEquipment(porter, start);
        Check(game.HatStyle(true, 1) == 1 && !rack.Find("Hat1").GetComponent<Button>().interactable &&
            game.EquipmentValue(true, 1) == 1, "帽子的外观或属性错误");
        rack.Find("Hat0").GetComponent<Button>().OnPointerClick(pointer);
        FinishDelivery(world, porter);
        hud.OpenEquipment(porter, start);
        Check(game.AvailableHats(1) == 1 && game.HatStyle(true, 1) == 0 && game.HatCost(1) == nextHat &&
            game.EquipmentCost(true, 2) == nextPrice, "换回自带装备未归还库存或重置了价格");
        save.gold = 0;
        CheckSkin(hud, game, panel, world, porter, pointer);
        hud.Close();
        porter.Position = new Vector2(70, 4);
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

    /// <summary>逐帧推进到工人实际完成换装，避免用手动穿戴掩盖界面漏接。</summary>
    private static void FinishDelivery(MineWorld world, MineWorld.Worker worker)
    {
        Check(worker.Delivery != null, "点击没有发出装备");
        for (int i = 0; i < 1200 && worker.Delivery != null; ++i) world.Advance(1f / 30f);
        Check(worker.Delivery == null, "换装任务没有在限定时间内完成");
    }

    /// <summary>检查独立研究的解锁、逐通道修改、跨员工回填和默认色恢复。</summary>
    private static void CheckSkin(MineHud hud, MineGame game, RectTransform panel, MineWorld world,
        MineWorld.Worker porter, PointerEventData pointer)
    {
        var rgb = panel.Find("RGB");
        Check(!rgb.gameObject.activeSelf && !HasText(panel, game.Text(1132)), "未研究就出现滑杆或调色提示");
        float height = panel.sizeDelta.y;
        game.Deposit(game.Cost(Talent.Skin));
        hud.Close();
        hud.transform.Find("Cart").GetComponent<Button>().onClick.Invoke();
        hud.transform.Find("Management/Research").GetComponent<Button>().onClick.Invoke();
        var map = hud.GetComponentInChildren<MineResearchMap>();
        var skin = Card(map, "Skin_2");
        skin.OnPointerEnter(pointer);
        Check(!game.SkinUnlocked && HasText(map.transform, game.Text(1131)), "悬停未预览调色说明");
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
        var tool = panel.Find("Level1/Face/Tool").GetComponent<Image>();
        var gloves = tool.sprite;
        hud.OpenEquipment(world.Workers.Find(w => !w.Porter), Vector2.zero);
        Check(tool.sprite && tool.sprite != gloves && !panel.Find("Level2").gameObject.activeSelf &&
            red.value == 255 && green.value == 255 && blue.value == 255 &&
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
