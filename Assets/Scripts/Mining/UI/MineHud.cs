using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>桌面矿场的可拖动入口和局部菜单，共用游戏场景的 Overlay 画布。</summary>
public sealed partial class MineHud : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    #region 配色和界面引用
    private static readonly Color Ink = new Color32(0x0d, 0x12, 0x20, 255);
    private static readonly Color Night = new Color32(0x19, 0x20, 0x30, 255);
    private static readonly Color Stone = new Color32(0x30, 0x39, 0x4c, 255);
    private static readonly Color Steel = new Color32(0x56, 0x66, 0x81, 255);
    private static readonly Color Light = new Color32(0xf5, 0xf5, 0xec, 255);
    private static readonly Color Muted = new Color32(0xb2, 0xc2, 0xdb, 255);
    private static readonly Color Gold = new Color32(0xff, 0xcf, 0x64, 255);
    private static readonly Color Mint = new Color32(0x76, 0xe6, 0xc2, 255);
    private static readonly Color Pine = new Color32(0x23, 0x53, 0x52, 255);
    private static readonly Color Coral = new Color32(0xff, 0xa6, 0x91, 255);

    private MineGame game;
    private MinePixels pixels;
    private Font font;
    private Image cart, badge;
    private RectTransform menu, tree, settings, visible, stats;
    private RectTransform counterToggle, arrow;
    private CanvasGroup counters;
    private Text coins, miners, porters;
    private long displayedGold = -1;
    private int displayedRevision = -1;
    private (int miners, int porters, int capacity) displayedCrew;
    private HireRow minerRow, porterRow;
    private Slider volume, sizeSlider;
    private Text volumeValue, sizeValue, muteState, effectsState;
    private (float volume, float size, bool muted, bool effects) displayedSettings;

    /// <summary>两种招募按钮共用的价格区。</summary>
    private sealed class HireRow
    {
        public Button button;
        public Image coin;
        public Text price;
        public long cost;
    }
    #endregion

    #region 矿场入口
    /// <summary>按当前阶段创建界面，选档进入矿场后才显示可折叠的计数器。</summary>
    public void Initialize(MineGame game, MinePixels pixels, Font font)
    {
        this.game = game;
        this.pixels = pixels;
        this.font = font;

        cart = Paint(Dock("Cart", 112, 72, 0), Color.white);
        cart.rectTransform.pivot = new Vector2(0.5f, 0);
        cart.sprite = pixels.Cart;
        cart.alphaHitTestMinimumThreshold = 0.5f;
        Bind(cart, ToggleMenu);
        badge = Paint(Dock("Menu", 18, 18, 54), Ink);
        Bind(badge, ToggleMenu);
        for (int i = 0; i < 3; i++)
            Block(badge.rectTransform, 4, 4 + i * 4, 10, 2, Gold);

        if (game == null)
        {
            BuildStart();
            Show(menu);
            return;
        }

        BuildCounters();
        BuildMenu();
        BuildTree();
        BuildSettings();
        SetCart(cartPosition);
        Refresh();
    }

    /// <summary>拖动时保持捕获。折叠按钮与角标独立命中，车身按弹动后的轮廓判断。</summary>
    public bool HitTest(Vector2 screenPoint)
    {
        if (!isActiveAndEnabled || cart == null) return false;
        if (dragPointer.HasValue) return true;
        if (visible != null && RectTransformUtility.RectangleContainsScreenPoint(visible, screenPoint)) return true;
        if (counterToggle != null && counterToggle.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(counterToggle, screenPoint)) return true;
        if (RectTransformUtility.RectangleContainsScreenPoint(badge.rectTransform, screenPoint)) return true;
        return RectTransformUtility.RectangleContainsScreenPoint(cart.rectTransform, screenPoint) &&
               cart.IsRaycastLocationValid(screenPoint, null);
    }

    /// <summary>点击矿车或菜单角标都能打开管理面板或收起任意子页面。</summary>
    private void ToggleMenu() => Show(visible == null ? menu : null);

    /// <summary>关闭当前面板，保留计数器的展开状态与矿车。</summary>
    public void Close() => Show(null);

    /// <summary>切换矿车的局部视图，不创建全屏射线遮罩。</summary>
    private void Show(RectTransform panel)
    {
        if (slots != null && visible == slots) SlotReads.Cancel();
        if (visible != null) visible.gameObject.SetActive(false);
        visible = panel;
        if (visible == null) return;
        if (visible == settings)
        {
            LastSaveResult = null;
            saveMessage.text = "";
        }
        SetCart(cartPosition);
        visible.gameObject.SetActive(true);
        Refresh(true);
    }

    /// <summary>经营状态变化时更新当前界面，包括暂时收起的计数器。</summary>
    public void Refresh() => Refresh(false);

    /// <summary>开窗或成交后同步面板内容。只入账时复用价格，跨过购买门槛才更新按钮。</summary>
    private void Refresh(bool opening)
    {
        if (game == null) return;
        bool balance = displayedGold != game.Gold;
        if (balance)
        {
            displayedGold = game.Gold;
            coins.text = Amount(displayedGold);
        }
        bool progress = displayedRevision != game.ProgressRevision;
        if (progress)
        {
            displayedRevision = game.ProgressRevision;
            int capacity = game.Capacity;
            if (displayedCrew != (game.Miners, game.Porters, capacity))
            {
                displayedCrew = (game.Miners, game.Porters, capacity);
                miners.text = $"{game.Miners}/{capacity}";
                porters.text = $"{game.Porters}/{capacity}";
            }
        }
        if (visible == null) return;
        bool refreshPanel = opening || progress;
        if (visible == menu)
        {
            if (refreshPanel) RefreshProgress();
            if (!refreshPanel && !balance) return;
            RefreshHire(minerRow, false, game.Miners, refreshPanel);
            RefreshHire(porterRow, true, game.Porters, refreshPanel);
        }
        else if (visible == tree)
        {
            if (researching) return;
            if (refreshPanel) RefreshTree();
            else if (balance) RefreshResearchPrices();
        }
        else if (visible == settings) RefreshSettings(opening);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        else if (visible == gmPanel)
        {
            if (opening || balance) gmGold.text = coins.text;
            if (refreshPanel) RefreshGm();
        }
#endif
    }
    #endregion

    #region 计数器与矿车反馈
    private float pulseTime, pulseStart, pulsePeak, fadeRemaining;

    /// <summary>计数器与箭头共用停靠点，淡化和收起只影响底板、图标与数字。</summary>
    private void BuildCounters()
    {
        stats = Dock("Counters", 172, 64, 78);
        var body = Frame("Readout", 172, 64, 0, false);
        body.SetParent(stats, false);
        body.anchoredPosition = Vector2.zero;
        counters = body.gameObject.AddComponent<CanvasGroup>();
        counters.blocksRaycasts = false;
        Icon(body, "coin", 13, 9, 16);
        coins = Label(body, 36, 4, 124, 26, 18, Gold, TextAnchor.MiddleRight);
        Block(body, 10, 31, 152, 2, Stone);
        Icon(body, "miner", 8, 38, 16);
        miners = Label(body, 24, 34, 45, 24, 15, Light, TextAnchor.MiddleCenter);
        Icon(body, "porter", 104, 38, 16);
        porters = Label(body, 120, 34, 45, 24, 15, Light, TextAnchor.MiddleCenter);

        counterToggle = ActionBar(stats, "ToggleCounters", 70, 33, 32, 26, Stone, ToggleCounters);
        arrow = Place(counterToggle, "Chevron", 16, 12, 0, 0);
        Block(arrow, -2, 1, 4, 4, Gold);
        for (int i = 1; i <= 3; i++)
        {
            Block(arrow, -2 - 2 * i, 1 - 2 * i, 4, 4, Gold);
            Block(arrow, -2 + 2 * i, 1 - 2 * i, 4, 4, Gold);
        }
    }

    /// <summary>折叠时只留向上的像素箭头，按钮原地可用，不改变当前经营面板。</summary>
    private void ToggleCounters()
    {
        bool expand = !counters.gameObject.activeSelf;
        counters.gameObject.SetActive(expand);
        arrow.localScale = new Vector3(1, expand ? 1 : -1, 1);
    }

    /// <summary>出洞时拉伸车身并短暂淡化计数器，矿块入车时下压。连发从当前形变继续。</summary>
    internal void PulseCart(bool departing)
    {
        if (game == null) return;
        pulseTime = 0f;
        pulseStart = cart.rectTransform.localScale.y - 1f;
        pulsePeak = departing ? 0.075f : -0.12f;
        if (departing) fadeRemaining = 0.52f;
    }

    /// <summary>由矿场帧循环驱动车底固定的弹动及计数器淡入淡出，静止时不写界面。</summary>
    internal void AdvanceCart(float dt)
    {
        if (pulsePeak != 0f)
        {
            pulseTime += dt;
            float recoil = -pulsePeak * 0.4f;
            float stretch = pulseTime < 0.08f ? Mathf.SmoothStep(pulseStart, pulsePeak, pulseTime / 0.08f) :
                pulseTime < 0.18f ? Mathf.SmoothStep(pulsePeak, recoil, (pulseTime - 0.08f) / 0.1f) :
                Mathf.SmoothStep(recoil, 0f, (pulseTime - 0.18f) / 0.1f);
            cart.rectTransform.localScale = new Vector3(1f - 0.75f * stretch, 1f + stretch, 1f);
            if (pulseTime >= 0.28f) pulsePeak = 0f;
        }

        if (currentAchievement != 0) AdvanceAchievement(dt);
        if (fadeRemaining <= 0f) return;
        fadeRemaining = Mathf.Max(0f, fadeRemaining - dt);
        float alpha = Mathf.SmoothStep(1f, 0.18f, fadeRemaining / 0.19f);
        counters.alpha = Mathf.MoveTowards(counters.alpha, alpha, 20f * dt);
    }
    #endregion

    #region 招募和导航
    /// <summary>创建主菜单及独立招募按钮，研究和设置位于同一行。</summary>
    private void BuildMenu()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        const int height = 384;
#else
        const int height = 334;
#endif
        menu = Panel("Management", 320, height, 1001, true);
        SlotIndicator(menu);
        minerRow = HireButton(false, 62);
        porterRow = HireButton(true, 122);
        var upgrades = ActionBar(menu, "Research", 16, 184, 166, 52, Pine, () => Show(tree));
        Icon(upgrades, "tree", 15, 10, 32);
        Label(upgrades, 54, 10, 102, 30, 18, Mint, TextAnchor.MiddleCenter, game.Text(1004));
        var options = ActionBar(menu, "Options", 192, 184, 112, 52, Stone, () => Show(settings));
        Icon(options, "settings", 12, 10, 32);
        Label(options, 47, 10, 56, 30, 17, Light, TextAnchor.MiddleCenter, game.Text(1005));
        BuildAchievementButton();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        BuildGmButton();
#endif
        Label(menu, 16, height - 38, 288, 26, 14, Muted, TextAnchor.MiddleCenter, game.Text(1034));
    }

    /// <summary>把价格嵌在招募按钮内，交易校验和成交音效统一交由游戏处理。</summary>
    private HireRow HireButton(bool porter, int y)
    {
        string key = porter ? "porter" : "miner";
        var row = ActionBar(menu, key, 16, y, 288, 52, Stone, () => game.Hire(porter), false);
        Icon(row, key, 12, 10, 32);
        Label(row, 54, 10, 100, 30, 17, Light, TextAnchor.MiddleLeft, game.Text(porter ? 1003 : 1002));
        Block(row, 158, 9, 120, 32, Night);
        return new HireRow
        {
            button = row.GetComponent<Button>(),
            coin = Icon(row, "coin", 166, 17, 16),
            price = Label(row, 184, 10, 86, 30, 16, Gold, TextAnchor.MiddleRight)
        };
    }

    /// <summary>招募价和满员状态只随进度更新。入账时仅检查缓存的下一人价格。</summary>
    private void RefreshHire(HireRow row, bool porter, int count, bool refreshPrice)
    {
        if (refreshPrice)
        {
            bool full = count >= game.Capacity;
            row.cost = full ? 0 : game.HireCost(porter);
            row.coin.enabled = !full;
            row.price.text = full ? game.Text(1006) : Amount(row.cost);
        }
        bool canHire = row.cost > 0 && displayedGold >= row.cost;
        if (!refreshPrice && canHire == row.button.interactable) return;
        row.button.interactable = canHire;
        row.price.color = !row.coin.enabled ? Mint : canHire ? Gold : Coral;
    }
    #endregion

    #region 研究树
    private readonly Dictionary<TextReplaceEnum, string> tokens = new();

    /// <summary>研究视口拖动时保持桌面输入捕获，防止鼠标移出窗口后松手丢失。</summary>
    internal bool ResearchDragging => researchMap != null && researchMap.Dragging;
    #endregion

    #region 设置
    /// <summary>请求切换本机界面语言，true 为英语。</summary>
    internal event System.Action<bool> LanguageRequested;
    /// <summary>请求应用本机帧率上限，各存档共用。</summary>
    internal event System.Action<int> FrameRateRequested;
    private (Button button, Text label, Image marker)[] frameRateButtons;
    /// <summary>用于语言切换前后保持计数器的展开状态。</summary>
    internal bool CountersExpanded => counters.gameObject.activeSelf;
    /// <summary>设置页最近一次保存结果。尚未保存时为空。</summary>
    internal bool? LastSaveResult { get; private set; }

    /// <summary>换语言后重新打开设置，使用新文案恢复原提示。</summary>
    internal void RestoreSettings(bool expanded, bool? saved)
    {
        if (expanded != CountersExpanded) ToggleCounters();
        Show(settings);
        if (saved.HasValue) SaveResult(saved.Value);
    }

    /// <summary>请求窗口层把当前矿场切换到下一台显示器。</summary>
    public event System.Action SwitchDisplayRequested;
    private Button switchDisplay;
    private Text displayName, displayPrimary, displaySize, displayUnavailable, displayAction, displayHint;

    /// <summary>保留两条全宽滑杆，帧率、显示器和语言各占一行，最小画布无需滚动。</summary>
    private void BuildSettings()
    {
        settings = Panel("Settings", 360, 398, 1005);
        SlotIndicator(settings);
        Icon(settings, "sound", 20, 57, 16);
        Label(settings, 44, 54, 154, 22, 16, Light, TextAnchor.MiddleLeft, game.Text(1007));
        volumeValue = Label(settings, 248, 54, 90, 22, 16, Gold, TextAnchor.MiddleRight);
        volume = SettingSlider("Volume", 76, 0, 1, false, value => game.Volume = value);

        Icon(settings, "miner", 20, 104, 16);
        Label(settings, 44, 101, 176, 22, 16, Light, TextAnchor.MiddleLeft, game.Text(1083));
        sizeValue = Label(settings, 220, 101, 56, 22, 16, Gold, TextAnchor.MiddleRight);
        var reset = ActionBar(settings, "ResetSize", 284, 100, 60, 24, Stone, () => game.SizeMultiplier = 1f);
        Label(reset, 2, 0, 56, 22, 14, Light, TextAnchor.MiddleCenter, game.Text(1084));
        sizeSlider = SettingSlider("Size", 125, MineGame.MinSize * 100, MineGame.MaxSize * 100, true,
            value => game.SizeMultiplier = value / 100f);

        muteState = Switch("Mute", 16, 1008, () => game.Muted = !game.Muted);
        effectsState = Switch("Effects", 184, 1009, () => game.Effects = !game.Effects);
        BuildFrameRates();
        BuildDisplay();
        Label(settings, 20, 280, 112, 32, 16, Light, TextAnchor.MiddleLeft, game.Text(1069));
        LanguageButton(144, false);
        LanguageButton(248, true);
        var save = ActionBar(settings, "Save", 16, 318, 130, 32, Pine, () => SaveRequested?.Invoke());
        Label(save, 6, 0, 118, 30, 16, Mint, TextAnchor.MiddleCenter, game.Text(1053));
        saveMessage = Label(settings, 152, 318, 192, 30, 15, Mint, TextAnchor.MiddleCenter);
        var home = ActionBar(settings, "Home", 16, 356, 178, 32, Stone, () => HomeRequested?.Invoke());
        Icon(home, "back", 12, 7, 16);
        Label(home, 34, 0, 134, 30, 16, Light, TextAnchor.MiddleCenter, game.Text(1054));
        var exit = ActionBar(settings, "Quit", 200, 356, 144, 32, Stone, () => game.Quit());
        Icon(exit, "quit", 12, 7, 16);
        Label(exit, 34, 0, 100, 30, 16, Coral, TextAnchor.MiddleCenter, game.Text(1012));
    }

    /// <summary>按窗口层支持的帧率排列按钮。点击只发出选择，当前档位由入口回填。</summary>
    private void BuildFrameRates()
    {
        Label(settings, 20, 192, 42, 32, 16, Light, TextAnchor.MiddleLeft, game.Text(1104));
        var rates = DesktopOverlay.FrameRates;
        frameRateButtons = new (Button, Text, Image)[rates.Count];
        const int left = 66, gap = 4;
        int width = (344 - left + gap) / rates.Count - gap;
        for (int i = 0; i < rates.Count; ++i)
        {
            int fps = rates[i];
            var rect = ActionBar(settings, $"Fps{fps}", left + i * (width + gap), 192, width, 32,
                Stone, () => FrameRateRequested?.Invoke(fps));
            var button = rect.GetComponent<Button>();
            var colors = button.colors;
            colors.disabledColor = Pine;
            button.colors = colors;
            var label = Label(rect, 0, 0, width, 30, 16, Light, TextAnchor.MiddleCenter, fps.ToString());
            frameRateButtons[i] = (button, label, Block(rect, 0, 29, width, 3, Mint));
        }
    }

    /// <summary>点亮当前帧率并防止重复选择，切换语言或存档时不触发写入。</summary>
    internal void SetFrameRate(int fps)
    {
        for (int i = 0; i < frameRateButtons.Length; ++i)
        {
            var (button, label, marker) = frameRateButtons[i];
            bool selected = DesktopOverlay.FrameRates[i] == fps;
            button.interactable = !selected;
            label.color = selected ? Mint : Light;
            marker.enabled = selected;
        }
    }

    /// <summary>共用整条可点的滑杆。大小以整数百分比调整，中线标出原始的 100%。</summary>
    private Slider SettingSlider(string key, int y, float min, float max, bool percent, UnityAction<float> apply)
    {
        var control = Paint(Place(settings, key, 16, y, 328, 22), Night);
        control.raycastTarget = true;
        var track = Block(control.rectTransform, 10, 7, 308, 8, Steel);
        var fill = Block(track.rectTransform, 0, 0, 0, 0, percent ? Gold : Mint);
        if (percent) Block(track.rectTransform, 153, -3, 2, 14, Light);
        var handle = Block(track.rectTransform, 0, 0, 14, 10, Light);
        handle.rectTransform.pivot = Vector2.one * 0.5f;
        var slider = control.gameObject.AddComponent<Slider>();
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = percent;
        slider.targetGraphic = handle;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.onValueChanged.AddListener(apply);
        return slider;
    }

    /// <summary>两种语言均用自己的名字标记，选中语言带高亮底边。</summary>
    private void LanguageButton(int x, bool english)
    {
        bool active = TextHandler.Instance.MineEnglish == english;
        var button = ActionBar(settings, english ? "English" : "Chinese", x, 280, 96, 32,
            active ? Pine : Stone, () => LanguageRequested?.Invoke(english));
        if (active) Block(button, 0, 29, 96, 3, Mint);
        Label(button, 4, 0, 88, 30, 16, active ? Mint : Light, TextAnchor.MiddleCenter, game.Text(english ? 1071 : 1070));
    }

    /// <summary>并排显示两个独立开关，整块可点，右侧显示状态。</summary>
    private Text Switch(string key, int x, int id, UnityAction toggle)
    {
        var row = ActionBar(settings, key, x, 152, 160, 34, Stone, toggle);
        Label(row, 10, 1, 98, 30, 16, Light, TextAnchor.MiddleLeft, game.Text(id));
        Block(row, 112, 4, 40, 24, Night);
        return Label(row, 112, 4, 40, 24, 16, Mint, TextAnchor.MiddleCenter);
    }

    /// <summary>左侧显示当前设备，右侧按钮保留独立的切换结果提示。</summary>
    private void BuildDisplay()
    {
        var info = Block(settings, 16, 230, 178, 44, Ink).rectTransform;
        displayName = Label(info, 10, 0, 92, 22, 16, Light);
        displayPrimary = Label(info, 104, 0, 64, 22, 14, Gold, TextAnchor.MiddleRight, game.Text(1065));
        displaySize = Label(info, 10, 21, 158, 22, 14, Muted);
        displayUnavailable = Label(info, 5, 0, 168, 44, 14, Muted, TextAnchor.MiddleCenter, game.Text(1067));
        var button = ActionBar(settings, "SwitchDisplay", 200, 230, 144, 44, Pine, () => SwitchDisplayRequested?.Invoke());
        switchDisplay = button.GetComponent<Button>();
        displayAction = Label(button, 4, 10, 136, 22, 16, Mint, TextAnchor.MiddleCenter, game.Text(1063));
        displayHint = Label(button, 4, 22, 136, 19, 13, Muted, TextAnchor.MiddleCenter);
        SetDisplay(0, 0, 0, false, 0, false);
    }

    /// <summary>回填窗口实际所在屏幕。无设备信息时提示平台限制，单屏或不支持时禁用切换。</summary>
    public void SetDisplay(int number, int width, int height, bool primary, int count, bool failed)
    {
        if (switchDisplay == null) return;
        displayUnavailable.enabled = count == 0;
        displayPrimary.enabled = count > 0 && primary;
        if (count > 0)
        {
            tokens.Clear();
            tokens[TextReplaceEnum.Value] = number.ToString();
            displayName.text = TextHandler.Instance.GetTextReplace(game.Text(1064), tokens);
            displaySize.text = $"{width}×{height}";
        }
        else displayName.text = displaySize.text = "";

        switchDisplay.interactable = count > 1;
        displayAction.color = switchDisplay.interactable ? Mint : Muted;
        displayAction.rectTransform.anchoredPosition = new Vector2(4, failed || count == 1 ? -1 : -10);
        displayHint.color = failed ? Coral : Muted;
        displayHint.text = failed ? game.Text(1068) : count == 1 ? game.Text(1066) : "";
    }

    /// <summary>打开时回填全部设置，之后只同步有变化的控件，避免入账打断滑条操作。</summary>
    private void RefreshSettings(bool opening)
    {
        if (opening || displayedSettings.volume != game.Volume)
        {
            volume.SetValueWithoutNotify(game.Volume);
            volumeValue.text = $"{Mathf.RoundToInt(game.Volume * 100f)}%";
        }
        if (opening || displayedSettings.size != game.SizeMultiplier)
        {
            int percent = Mathf.RoundToInt(game.SizeMultiplier * 100f);
            sizeSlider.SetValueWithoutNotify(percent);
            sizeValue.text = $"{percent}%";
        }
        if (opening || displayedSettings.muted != game.Muted)
        {
            muteState.text = game.Text(game.Muted ? 1010 : 1011);
            muteState.color = game.Muted ? Mint : Muted;
        }
        if (opening || displayedSettings.effects != game.Effects)
        {
            effectsState.text = game.Text(game.Effects ? 1010 : 1011);
            effectsState.color = game.Effects ? Mint : Muted;
        }
        displayedSettings = (game.Volume, game.SizeMultiplier, game.Muted, game.Effects);
    }
    #endregion

    #region 布局和交互
    /// <summary>为超长金额保留有效位，普通金额按千位分组。</summary>
    private static string Amount(long value) => value > 999999999 ? $"{value:0.##E+0}" : $"{value:#,0}";

    /// <summary>沿画布底边停靠，横坐标统一由矿车位置决定。</summary>
    private RectTransform Dock(string name, int width, int height, int bottom)
    {
        var rect = Place(transform, name, 0, 0, width, height);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(0, bottom);
        return rect;
    }

    /// <summary>按车底中心定位矿车，角标、计数器和面板跟随车位且保持原尺寸。</summary>
    public void SetCart(float normalized)
    {
        cartPosition = float.IsFinite(normalized) ? Mathf.Clamp01(normalized) : 1f;
        if (cart == null || badge == null) return;
        float width = ((RectTransform)transform).rect.width;
        float center = Mathf.Round(Mathf.Lerp(64, width - 64, cartPosition));
        cart.rectTransform.anchoredPosition = new Vector2(center, 0);
        badge.rectTransform.anchoredPosition = new Vector2(center + 38, 54);
        FollowCart(stats, center, width);
        FollowCart(toast, center, width);
        FollowCart(visible, center, width);
    }

    /// <summary>居中跟随矿车，靠近桌面两端时保留八像素边距。</summary>
    private static void FollowCart(RectTransform panel, float center, float width)
    {
        if (panel == null) return;
        float size = panel.sizeDelta.x;
        float left = Mathf.Clamp(Mathf.Round(center - size * 0.5f), 8, width - size - 8);
        panel.anchoredPosition = new Vector2(left, panel.anchoredPosition.y);
    }

    /// <summary>画布实际尺寸在缩放后生效时重新定位。</summary>
    private void OnRectTransformDimensionsChange() => SetCart(cartPosition);

    /// <summary>按可用桌面宽度归一化的矿车位置变更事件。</summary>
    public event System.Action<float> CartMoved;
    private float cartPosition = 1f, dragOrigin;
    private int? dragPointer;

    /// <summary>箭头上拖动仅取消单击。只有矿车或菜单角标的拖动可移动车位。</summary>
    public void OnBeginDrag(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || dragPointer.HasValue) return;
        var source = data.pointerPressRaycast.gameObject;
        if (counterToggle != null && source == counterToggle.gameObject) data.eligibleForClick = false;
        if (source != cart.gameObject && source != badge.gameObject) return;
        data.eligibleForClick = false;
        dragPointer = data.pointerId;
        dragOrigin = cartPosition;
    }

    /// <summary>将指针相对按下点的水平位移转换成画布长度，保留原抓取偏移。</summary>
    public void OnDrag(PointerEventData data)
    {
        if (dragPointer != data.pointerId || data.button != PointerEventData.InputButton.Left) return;
        var area = (RectTransform)transform;
        if (area.rect.width <= 128 ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(area, data.pressPosition, data.pressEventCamera, out var start) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(area, data.position, data.pressEventCamera, out var end)) return;
        float next = Mathf.Clamp01(dragOrigin + (end.x - start.x) / (area.rect.width - 128));
        if (next == cartPosition) return;
        SetCart(next);
        CartMoved?.Invoke(next);
    }

    /// <summary>释放指针时应用最后一段位移，并恢复桌面穿透判定。</summary>
    public void OnEndDrag(PointerEventData data)
    {
        if (dragPointer != data.pointerId || data.button != PointerEventData.InputButton.Left) return;
        OnDrag(data);
        dragPointer = null;
    }

    /// <summary>失焦时避免遗漏释放事件造成持续拦截桌面点击。</summary>
    private void OnApplicationFocus(bool focused)
    {
        if (!focused) dragPointer = null;
    }

    /// <summary>以左上角为局部原点，将子物体对齐到整数像素。</summary>
    private static RectTransform Place(Transform parent, string name, int x, int y, int width, int height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    /// <summary>在现有节点上绘制默认不拦截鼠标的色块。</summary>
    private static Image Paint(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    /// <summary>生成边框、分隔线及色块。</summary>
    private static Image Block(Transform parent, int x, int y, int width, int height, Color color) =>
        Paint(Place(parent, "Pixel", x, y, width, height), color);

    /// <summary>图标使用原图或二倍整数缩放。</summary>
    private Image Icon(Transform parent, string key, int x, int y, int size)
    {
        var icon = Paint(Place(parent, key, x, y, size, size), Color.white);
        icon.sprite = pixels.Icon(key);
        return icon;
    }

    /// <summary>创建固定区域文字，允许长数值按需缩小。</summary>
    private Text Label(Transform parent, int x, int y, int width, int height, int size, Color color,
        TextAnchor align = TextAnchor.MiddleLeft, string value = "")
    {
        var text = Place(parent, "Label", x, y, width, height).gameObject.AddComponent<Text>();
        text.raycastTarget = false;
        text.font = font;
        text.color = color;
        text.fontSize = size;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 11;
        text.resizeTextMaxSize = size;
        text.alignment = align;
        text.supportRichText = false;
        text.text = value;
        return text;
    }

    /// <summary>在深色外描边内加两像素亮边，限定射线阻拦范围。</summary>
    private RectTransform Frame(string key, int width, int height, int bottom, bool interactive)
    {
        var frame = Dock(key, width, height, bottom);
        Paint(frame, Ink).raycastTarget = interactive;
        Block(frame, 2, 2, width - 4, height - 5, Steel);
        Block(frame, 4, 4, width - 8, height - 9, Night);
        return frame;
    }

    /// <summary>通用面板标题栏，子页面提供返回和直接关闭两个出口。</summary>
    private RectTransform Panel(string key, int width, int height, int title, bool main = false)
    {
        var panel = Frame(key, width, height, game == null ? 80 : 150, true);
        panel.gameObject.SetActive(false);
        if (main) Icon(panel, "crew", 16, 11, 32);
        else
        {
            var back = ActionBar(panel, "Back", 14, 11, 34, 32, Stone, () => Show(menu));
            Icon(back, "back", 9, 7, 16);
        }
        Label(panel, 60, 10, 136, 32, 20, Gold, TextAnchor.MiddleLeft, TextHandler.Instance.MineText(title));
        var close = ActionBar(panel, "Close", width - 48, 11, 34, 32, Stone, Close);
        Icon(close, "close", 9, 7, 16);
        Block(panel, 14, 49, width - 28, 2, Steel);
        Block(panel, 14, 49, 34, 2, Gold);
        return panel;
    }

    /// <summary>带上沿亮线和下沿阴影的按钮。</summary>
    private RectTransform ActionBar(Transform parent, string key, int x, int y, int width, int height,
        Color color, UnityAction action, bool click = true)
    {
        var rect = Place(parent, key, x, y, width, height);
        var image = Paint(rect, Color.white);
        var button = Bind(image, action, click);
        var colors = button.colors;
        colors.normalColor = colors.selectedColor = color;
        colors.highlightedColor = Color.Lerp(color, Light, 0.16f);
        colors.pressedColor = Color.Lerp(color, Ink, 0.25f);
        colors.disabledColor = Color.Lerp(Night, Stone, 0.42f);
        button.colors = colors;
        Block(rect, 0, 0, width, 2, new Color(1, 1, 1, 0.16f));
        Block(rect, 0, height - 3, width, 3, Ink);
        return rect;
    }

    /// <summary>只由 UGUI 事件触发操作，避免按钮自动捕获键盘导航。</summary>
    private Button Bind(Image target, UnityAction action, bool click = true)
    {
        target.raycastTarget = true;
        var button = target.gameObject.AddComponent<Button>();
        button.targetGraphic = target;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        if (click && game != null) button.onClick.AddListener(game.Click);
        button.onClick.AddListener(action);
        return button;
    }
    #endregion
}
