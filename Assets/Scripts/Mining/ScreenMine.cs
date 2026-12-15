using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>桌面矿场的场景入口，协调运行时画布、角色、输入与本地存档。</summary>
[DisallowMultipleComponent]
public sealed class ScreenMine : MonoBehaviour
{
    #region 会话
    [SerializeField] private GameObject workerPrefab;
    [SerializeField] private Camera worldCamera;

    private readonly DesktopOverlay desktop = new();
    private MineSaveQueue saves;
    private MineSaveBean data;
    private MineGame game;
    private MineWorld world;
    private MineView view;
    private Transform models;
    private RectTransform minerals;
    private float cartPosition = 1f;
    private MineHud hud;
    private MinePixels pixels;
    private Font font;
    private Canvas canvas;
    private int width, height;
    private InputAction click, cancel;
    private InputActionReference pointRef, clickRef, scrollRef;
    private GTaskCancel lifetime;
    private bool dirty;
    private bool reportingSave;

    /// <summary>初始化桌面和矿车，选定进度前不创建矿场或写入存档。</summary>
    private void Awake()
    {
        if (!workerPrefab || !worldCamera)
        {
            Debug.LogError("请在 ScreenMine 入口绑定矿工预制体和正交相机。", this);
            enabled = false;
            return;
        }

        Application.runInBackground = true;
        lifetime = GTask.NewCancel(gameObject);
        pixels = new MinePixels();
        font = Font.CreateDynamicFontFromOSFont(new[]
        {
            "Microsoft YaHei UI", "Microsoft YaHei", "Microsoft JhengHei", "SimHei",
            "PingFang SC", "Noto Sans CJK SC", "Arial"
        }, 18);
        canvas = new GameObject("矿场画布", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster))
            .GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        worldCamera.orthographic = true;
        worldCamera.clearFlags = CameraClearFlags.SolidColor;
        worldCamera.allowHDR = false;
        worldCamera.allowMSAA = false;
        worldCamera.backgroundColor = new Color32(38, 46, 63, 255);
        Resize();
        AudioHandler.Instance.manager.PrepareMine(worldCamera.GetComponent<AudioListener>());
        desktop.DisplayChanged += RefreshDisplay;
        BuildHud(0);
        BindInput();
        _ = desktop.Open(worldCamera, lifetime);
        _ = AutoSave();
    }

    /// <summary>根据当前进度创建矿车入口。零号代表仅显示启动菜单。</summary>
    private void BuildHud(int slot)
    {
        if (hud)
        {
            hud.gameObject.SetActive(false);
            Destroy(hud.gameObject);
        }
        hud = Layer("矿车").gameObject.AddComponent<MineHud>();
        hud.ActiveSlot = slot;
        hud.Initialize(game, pixels, font);
        hud.SetCart(cartPosition);
        hud.CartMoved += MoveCart;
        hud.SlotChosen += Enter;
        hud.QuitRequested += Quit;
        hud.SaveRequested += SaveNow;
        hud.HomeRequested += ReturnHome;
        if (slot != 0)
        {
            hud.LanguageRequested += ChangeLanguage;
            hud.SwitchDisplayRequested += desktop.SwitchDisplay;
            RefreshDisplay();
        }
    }

    /// <summary>只重建界面文字，保留矿场、已选档位、计数器显隐和正在查看的保存反馈。</summary>
    private void ChangeLanguage(bool english)
    {
        var text = TextHandler.Instance;
        if (text.MineEnglish == english || game == null) return;
        bool expanded = hud.CountersExpanded;
        bool? saved = hud.LastSaveResult;
        text.SetMineEnglish(english);
        var previous = hud;
        BuildHud(previous.ActiveSlot);
        hud.RestoreSettings(expanded, saved);
        hud.ResumeAchievement(previous);
    }

    /// <summary>切屏只刷新设置状态。实际分辨率变化由 Update 统一调整画布、角色和矿物。</summary>
    private void RefreshDisplay()
    {
        if (!hud || game == null) return;
        var screen = desktop.Current;
        hud.SetDisplay(screen.Number, screen.Bounds.width, screen.Bounds.height, screen.Primary,
            desktop.DisplayCount, desktop.SwitchFailed);
    }

    /// <summary>新建或读取成功后重建矿场并绑定本局的出洞和收矿反馈，失败时停在选档页。</summary>
    private void Enter(int slot, bool create)
    {
        if (world != null) return;
        var selected = new MineSaveService(slot);
        var progress = create ? new MineSaveBean { cartPosition = cartPosition } : selected.Open();
        if (progress == null || (create && !selected.SaveAtomic(progress)))
        {
            hud.SaveResult(false);
            return;
        }
        saves = new MineSaveQueue(selected.SaveAtomic);
        data = progress;
        game = new MineGame(data);
        world = new MineWorld(game, data, width / canvas.scaleFactor, height / canvas.scaleFactor);
        // 库存已由矿场接管，释放旧档的原始列表。之后只向独立快照写库存。
        data.stock = null;
        cartPosition = world.CartPosition;
        minerals = Layer("矿物");
        models = new GameObject("工人").transform;
        models.SetParent(transform, false);
        view = new MineView(world, game, pixels, minerals, font, models, workerPrefab);
        BuildHud(slot);
        game.Sound += AudioHandler.Instance.PlaySound;
        game.Changed += RefreshStatus;
        game.SizeChanged += ResizeArt;
        game.AchievementUnlocked += Celebrate;
        game.Purchased += Purchase;
        game.ExitRequested += Quit;
        world.Hit += Strike;
        world.WorkerLaunched += LaunchWorker;
        world.Collected += ReceiveOre;
        AudioHandler.Instance.SetMineVolume(game.Volume, game.Muted);
        AlignPerformance();
        dirty = false;
        view.Draw(0);
    }

    /// <summary>同步拖动位置。启动页的拖动仅影响下一次新建，读档时尊重该槽的位置。</summary>
    private void MoveCart(float normalized)
    {
        cartPosition = normalized;
        if (world == null) return;
        world.MoveCart(normalized);
        dirty = true;
    }

    /// <summary>先保存再卸载整座矿场，防止返回选档时残留角色、粒子或回调。</summary>
    private void ReturnHome()
    {
        if (world == null || !SaveCurrent()) return;
        game.Sound -= AudioHandler.Instance.PlaySound;
        game.Changed -= RefreshStatus;
        game.SizeChanged -= ResizeArt;
        game.AchievementUnlocked -= Celebrate;
        game.Purchased -= Purchase;
        game.ExitRequested -= Quit;
        world.Hit -= Strike;
        world.WorkerLaunched -= LaunchWorker;
        world.Collected -= ReceiveOre;
        models.gameObject.SetActive(false);
        minerals.gameObject.SetActive(false);
        Destroy(models.gameObject);
        Destroy(minerals.gameObject);
        world = null;
        game = null;
        view = null;
        saves = null;
        reportingSave = false;
        data = null;
        AlignPerformance();
        BuildHud(0);
    }

    /// <summary>统一换算画布和模型，开发版的性能行避开顶部矿点。</summary>
    private void Resize()
    {
        width = Mathf.Max(1, Screen.width);
        height = Mathf.Max(1, Screen.height);
        float scale = Mathf.Max(1f, Mathf.Round(height / 1080f));
        scale = Mathf.Min(scale, Mathf.Min(width / 760f, height / 560f));
        canvas.scaleFactor = scale;
        AlignPerformance();
        worldCamera.orthographicSize = height / (200f * scale);
        worldCamera.transform.position = new Vector3(width / (200f * scale), worldCamera.orthographicSize, -10);
        world?.Resize(width / scale, height / scale);
        if (hud) hud.SetCart(cartPosition);
    }

    /// <summary>用户调节矿场比例时保持画布、矿车和菜单尺寸不变。</summary>
    private void ResizeArt(float size)
    {
        world.SetSize(size);
        AlignPerformance();
    }

    /// <summary>编辑器和开发包共用本场景的一条性能浮层，随画布和矿石大小调整位置。</summary>
    private void AlignPerformance()
    {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        var overlay = canvas.gameObject.AddComponentEX<MinePerformanceOverlay>();
        overlay.Align(canvas.scaleFactor, game?.SizeMultiplier ?? 1f);
#endif
    }

    /// <summary>将矿物显示和菜单交互分层，菜单始终位于最上方。</summary>
    private RectTransform Layer(string layerName)
    {
        var rect = (RectTransform)new GameObject(layerName, typeof(RectTransform)).transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;
        return rect;
    }

    /// <summary>同步工人和矿物轨迹，在桌面命中检测前更新基地的弹动。</summary>
    private void Update()
    {
        if (Screen.width != width || Screen.height != height) Resize();
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.5f);
        world?.Advance(dt);
        view?.Draw(dt);
        hud.AdvanceCart(dt);
        if (desktop.Pointer(out var point))
        {
            bool interactive = click.IsPressed() || hud.ResearchDragging || hud.HitTest(point) ||
                (world != null && world.Pointer(point / canvas.scaleFactor, false));
            desktop.Interactive(interactive);
        }
    }

    /// <summary>每名工人真正离开基地时触发一次弹出反馈。</summary>
    private void LaunchWorker() => hud.PulseCart(true);

    /// <summary>同一步入车的矿块合并为一次收货反馈，和入账时机一致。</summary>
    private void ReceiveOre(Vector2 position, long value) => hud.PulseCart(false);

    /// <summary>把本次发现发送给当前语言对应的界面，切换语言不重复订阅。</summary>
    private void Celebrate(int tier) => hud.ShowAchievement(tier);

    /// <summary>购买后只让新增员工排队出洞，同步矿点并立即提交一份新快照。</summary>
    private void Purchase()
    {
        world.Sync();
        Flush();
    }

    /// <summary>更新金币、人物计数、菜单与正在播放的音量。</summary>
    private void RefreshStatus()
    {
        dirty = true;
        AudioHandler.Instance.SetMineVolume(game.Volume, game.Muted);
        hud.Refresh();
    }

    /// <summary>根据是否破碎播放敲击或碎裂音。</summary>
    private void Strike(Vector2 position, bool broken)
    {
        if (broken) dirty = true;
        AudioHandler.Instance.PlaySound(broken ? AudioEnum.MineBreak : AudioEnum.MineHit);
    }
    #endregion

    #region 框架输入
    /// <summary>复用框架指针、点击、滚轮和 ESC，滚轮由 UGUI 派给指针下的研究地图。</summary>
    private void BindInput()
    {
        var manager = InputHandler.Instance.manager;
        click = manager.GetInputUIData(InputActionUIEnum.Click);
        cancel = manager.GetInputUIData(InputActionUIEnum.ESC);
        click.performed += OnPick;
        cancel.started += OnCancel;
        if (EventSystem.current != null) return;
        var events = new GameObject("矿场输入");
        events.SetActive(false);
        events.transform.SetParent(transform, false);
        events.AddComponent<EventSystem>().sendNavigationEvents = false;
        var module = events.AddComponent<InputSystemUIInputModule>();
        module.actionsAsset = manager.inputActions.asset;
        pointRef = InputActionReference.Create(manager.GetInputUIData(InputActionUIEnum.Point));
        clickRef = InputActionReference.Create(click);
        scrollRef = InputActionReference.Create(manager.GetInputUIData(InputActionUIEnum.ScrollWheel));
        module.point = pointRef;
        module.leftClick = clickRef;
        module.scrollWheel = scrollRef;
        events.SetActive(true);
    }

    /// <summary>一次按下最多命中一个目标，优先交给矿车菜单。</summary>
    private void OnPick(InputAction.CallbackContext callback)
    {
        if (!isActiveAndEnabled || callback.control.device is not Pointer pointer) return;
        Vector2 point = pointer.position.ReadValue();
        if (hud.HitTest(point)) return;
        hud.Close();
        world?.Pointer(point / canvas.scaleFactor, true);
    }

    /// <summary>按 Esc 收起悬浮窗口。</summary>
    private void OnCancel(InputAction.CallbackContext callback) => hud.Close();
    #endregion

    #region 持久化与释放
    /// <summary>每十五秒提交新进度或重试上次失败的保存，游戏对象销毁时自动取消定时器。</summary>
    private async UniTaskVoid AutoSave()
    {
        while (!lifetime.IsCancel)
        {
            await GTask.WaitReal(15f, lifetime);
            Flush();
        }
    }

    /// <summary>手动保存包括实时车位和运输中库存，等待写盘时矿场继续运转。</summary>
    private void SaveNow()
    {
        if (world == null) return;
        hud.BeginSave();
        Flush(true);
        if (reportingSave) return;
        reportingSave = true;
        _ = ReportSave(saves);
    }

    /// <summary>按本局队列回填当前语言的提示，忽略切档后才到达的旧反馈。</summary>
    private async UniTaskVoid ReportSave(MineSaveQueue submitted)
    {
        await GTask.WaitUntil(() => submitted.Idle, lifetime);
        if (submitted != saves) return;
        reportingSave = false;
        hud.SaveResult(!submitted.Failed);
    }

    /// <summary>切档和主动退出前确认最终进度已经写入，失败时留在本局供玩家重试。</summary>
    private bool SaveCurrent()
    {
        Flush(true);
        if (saves.Drain()) return true;
        hud.SaveResult(false);
        return false;
    }

    /// <summary>主线程只提交快照，之后的变更独立标脏。后台写入结果不会清除新变更。</summary>
    private void Flush(bool force = false)
    {
        if (world == null || (!force && !dirty && !saves.Failed)) return;
        saves.Queue(data, world);
        dirty = false;
    }

    /// <summary>挂起或销毁时，即使没有新增变更也要等已提交的保存结束。</summary>
    private void FinishSaves()
    {
        if (world == null) return;
        Flush();
        if (!saves.Drain()) Debug.LogWarning("矿场进度未能保存，已保留上一次成功的存档。");
    }

    /// <summary>先存档再退出独立程序，编辑器中只关闭设置页。</summary>
    private void Quit()
    {
        if (world != null && !SaveCurrent()) return;
        hud.Close();
        Application.Quit();
    }

    /// <summary>系统挂起前保存。</summary>
    private void OnApplicationPause(bool paused)
    {
        if (paused) FinishSaves();
    }

    /// <summary>系统关闭程序前保存。</summary>
    private void OnApplicationQuit() => FinishSaves();

    /// <summary>场景释放时解除框架回调，回收本局创建的资源。</summary>
    private void OnDestroy()
    {
        lifetime?.Cancel();
        if (click != null) click.performed -= OnPick;
        if (cancel != null) cancel.started -= OnCancel;
        FinishSaves();
        desktop.DisplayChanged -= RefreshDisplay;
        desktop.Dispose();
        if (pointRef) Destroy(pointRef);
        if (clickRef) Destroy(clickRef);
        if (scrollRef) Destroy(scrollRef);
        pixels?.Dispose();
        if (font) Destroy(font);
    }
    #endregion
}
