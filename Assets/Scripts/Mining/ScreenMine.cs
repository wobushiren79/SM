using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>桌面矿场的场景入口，协调运行时画布、角色、输入与本地存档。</summary>
[DisallowMultipleComponent]
public sealed class ScreenMine : MonoBehaviour
{
    #region 会话
    [SerializeField] private GameObject workerPrefab;
    [Tooltip("从 1 号起依次为 DeepSeek、GPT、Claude、Gemini、Grok、Kimi、千问、GLM。")]
    [SerializeField] private GameObject[] bodyPrefabs = new GameObject[MineGame.BodyCount];
    [Tooltip("0 号为原工人，1～8 号按整模预制体顺序排列。")]
    [SerializeField] private Sprite[] bodyIcons = new Sprite[MineGame.BodyCount + 1];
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
    private InputAction click, rightClick, cancel;
    private double pressTime;
    private InputActionReference pointRef, clickRef, scrollRef;
    private GTaskCancel lifetime;
    private bool dirty;
    private bool reportingSave;
    private (float volume, bool muted) appliedAudio;

    /// <summary>初始化桌面、矿车、共用头像和相机抗锯齿，选定进度前不创建矿场或写入存档。</summary>
    private void Awake()
    {
        if (!workerPrefab || !worldCamera)
        {
            Debug.LogError("请在 ScreenMine 入口绑定矿工预制体和正交相机。", this);
            enabled = false;
            return;
        }

        Application.runInBackground = true;
        desktop.InitializeFrameRate();
        lifetime = GTask.NewCancel(gameObject);
        pixels = new MinePixels(bodyIcons);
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
        desktop.InitializeAntiAliasing(worldCamera);
        Resize();
        AudioHandler.Instance.manager.PrepareMine(worldCamera.GetComponent<AudioListener>());
        desktop.DisplayChanged += RefreshDisplay;
        BuildHud(0);
        BindInput();
        _ = desktop.Open(lifetime);
        _ = AutoSave();
    }

    /// <summary>重建前结束制作人庆祝。启动和选档时清空车斗，局内重建时恢复显隐、车斗和本机显示设置。</summary>
    private void BuildHud(int slot)
    {
        if (hud)
        {
            hud.SetCelebrating(false);
            hud.gameObject.SetActive(false);
            Destroy(hud.gameObject);
        }
        hud = Layer("矿车").gameObject.AddComponent<MineHud>();
        hud.ActiveSlot = slot;
        hud.Initialize(game, pixels, font);
        hud.SetCart(cartPosition);
        hud.CartMoved += MoveCart;
        if (slot == 0)
        {
            pixels.SetCartLoad(default);
            hud.SlotChosen += (chosen, create) => _ = Enter(chosen, create);
            hud.DeleteRequested += DeleteSlot;
            hud.QuitRequested += Quit;
            return;
        }
        SetMineHidden(view.Hidden);
        hud.CelebrationChanged += SetCelebrating;
        hud.VisibilityRequested += () => SetMineHidden(!view.Hidden);
        hud.SaveRequested += SaveNow;
        hud.RequestEquipment = world.RequestEquipment;
        hud.HomeRequested += ReturnHome;
        hud.LanguageRequested += ChangeLanguage;
        hud.FrameRateRequested += ChangeFrameRate;
        hud.SetFrameRate(desktop.FrameRate);
        hud.AntiAliasingRequested += ChangeAntiAliasing;
        hud.SwitchDisplayRequested += desktop.SwitchDisplay;
        RefreshDisplay();
    }

    /// <summary>先收起表演再切换本局显隐。车斗隐藏时清空贴图，恢复时读取实际入车记录。</summary>
    private void SetMineHidden(bool hidden)
    {
        hud.SetCelebrating(false);
        if (hidden) world.CancelPress();
        view.SetHidden(hidden);
        hud.SetMineHidden(hidden);
        pixels.SetCartLoad(hidden ? default : world.CartTiers);
    }

    /// <summary>选档、隐藏和庆祝期间只允许操作基地界面，跳舞的小人不使用原位置命中。</summary>
    private bool MineVisible => view != null && !view.Hidden && !hud.Celebrating;

    /// <summary>重建界面文字，保留当前档位、矿场和计数器的显隐以及保存反馈。</summary>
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

    /// <summary>立即应用本机帧率并回填当前选择，保持本局和存档状态不变。</summary>
    private void ChangeFrameRate(int fps)
    {
        desktop.SetFrameRate(fps);
        hud.SetFrameRate(desktop.FrameRate);
    }

    /// <summary>按渲染器和设备支持的档位更新高亮，保留窗口色键，不触发矿场存档。</summary>
    private void ChangeAntiAliasing(int samples)
    {
        desktop.SetAntiAliasing(samples);
        RefreshDisplay();
    }

    /// <summary>切换屏幕、采样档位或恢复普通窗口时同步设置页，实际尺寸变化由 Update 统一处理。</summary>
    private void RefreshDisplay()
    {
        if (!hud || game == null) return;
        hud.SetAntiAliasing(desktop.AntiAliasing, desktop.SupportedAntiAliasing);
        var screen = desktop.Current;
        hud.SetDisplay(screen.Number, screen.Bounds.width, screen.Bounds.height, screen.Primary,
            desktop.DisplayCount, desktop.SwitchFailed);
    }

    /// <summary>确认后仅删除指定槽并刷新列表。游戏进行中不能删除任何档位。</summary>
    private void DeleteSlot(int slot)
    {
        if (world != null) return;
        bool deleted = new MineSaveService(slot).TryDelete();
        hud.OpenSlots(deleted ? 0 : 1043);
    }

    /// <summary>复核新旧档，读取研究图并向本局显示层提供工人和整模预制体。读档失败不覆盖原进度。</summary>
    private async UniTaskVoid Enter(int slot, bool create)
    {
        if (world != null) return;
        var selected = new MineSaveService(slot);
        MineSaveBean progress;
        if (create)
        {
            progress = new MineSaveBean { cartPosition = cartPosition };
            if (!selected.Create(progress))
            {
                hud.OpenSlots(1056);
                return;
            }
        }
        else
        {
            var source = hud;
            var read = Task.Run(selected.Open);
            await GTask.WaitUntil(() => read.IsCompleted, source.SlotReads);
            if (!this || !source || !source.isActiveAndEnabled || source != hud || world != null) return;
            if (read.IsFaulted)
                Debug.LogWarning($"读取矿场进度失败。{read.Exception.GetBaseException().Message}");
            progress = read.IsFaulted ? null : read.Result;
            if (progress == null)
            {
                hud.OpenSlots(1057);
                return;
            }
        }
        saves = new MineSaveQueue(selected.SaveAtomic);
        data = progress;
        game = new MineGame(data, MineResearchLayout.Load());
        world = new MineWorld(game, data, width / canvas.scaleFactor, height / canvas.scaleFactor);
        cartPosition = world.CartPosition;
        minerals = Layer("矿物");
        models = new GameObject("工人").transform;
        models.SetParent(transform, false);
        view = new MineView(world, game, pixels, minerals, font, models, workerPrefab, bodyPrefabs);
        BuildHud(slot);
        game.Sound += AudioHandler.Instance.PlaySound;
        game.Changed += RefreshStatus;
        game.SizeChanged += ResizeArt;
        game.AchievementUnlocked += Celebrate;
        game.Purchased += Purchase;
        game.ExitRequested += Quit;
        world.Hit += Strike;
        world.WorkerLaunched += LaunchWorker;
        world.WorkerInspected += InspectWorker;
        world.WorkerDragged += FollowWorker;
        world.Collected += ReceiveOre;
        ApplyAudio();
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

    /// <summary>保存成功后结束当前手势，卸载矿场并直接刷新三槽列表。</summary>
    private void ReturnHome()
    {
        if (world == null || !SaveCurrent()) return;
        hud.SetCelebrating(false);
        world.CancelPress();
        game.Sound -= AudioHandler.Instance.PlaySound;
        game.Changed -= RefreshStatus;
        game.SizeChanged -= ResizeArt;
        game.AchievementUnlocked -= Celebrate;
        game.Purchased -= Purchase;
        game.ExitRequested -= Quit;
        world.Hit -= Strike;
        world.WorkerLaunched -= LaunchWorker;
        world.WorkerInspected -= InspectWorker;
        world.WorkerDragged -= FollowWorker;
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
        hud.OpenSlots();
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

    /// <summary>隐藏时继续推进矿场，庆祝时暂停作业并按乐曲采样。基地界面始终参与桌面命中。</summary>
    private void Update()
    {
        if (Screen.width != width || Screen.height != height) Resize();
        if (world?.HasPress == true)
        {
            if (click.activeControl?.device is Pointer pointer && click.IsPressed())
                world.Hold(pointer.position.ReadValue() / canvas.scaleFactor, (float)(InputState.currentTime - pressTime));
            else world.CancelPress();
        }
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.5f);
        if (hud.Celebrating)
        {
            float beat = CelebrationBeat();
            view.DrawCelebration(beat);
            hud.DrawCelebration(beat);
        }
        else
        {
            world?.Advance(dt);
            view?.Draw(dt);
        }
        hud.AdvanceCart(dt);
        if (desktop.Pointer(out var point))
        {
            bool interactive = click.IsPressed() || hud.ResearchDragging || hud.HitTest(point) ||
                (MineVisible && world.HitTest(point / canvas.scaleFactor));
            desktop.Interactive(interactive);
        }
    }

    /// <summary>仅在工人可见时播放出洞反馈。</summary>
    private void LaunchWorker()
    {
        if (MineVisible) hud.PulseCart(true);
    }

    /// <summary>仅在矿场可见时刷新车斗并弹动，隐藏不影响矿块入账。</summary>
    private void ReceiveOre(Vector2 position, long value)
    {
        if (!MineVisible) return;
        pixels.SetCartLoad(world.CartTiers);
        hud.PulseCart(false);
    }

    /// <summary>把本次发现发送给当前语言对应的界面，切换语言不重复订阅。</summary>
    private void Celebrate(int tier) => hud.ShowAchievement(tier);

    /// <summary>成交或更换装备后同步矿场并立即提交快照。肤色滑杆和音量一样只标记待保存。</summary>
    private void Purchase()
    {
        world.Sync();
        Flush();
    }

    /// <summary>每次入场应用该槽的音量与静音，局内只在两者变化时写入声音通道。</summary>
    private void ApplyAudio()
    {
        appliedAudio = (game.Volume, game.Muted);
        AudioHandler.Instance.SetMineVolume(appliedAudio.volume, appliedAudio.muted);
    }

    /// <summary>每次变更均标记待保存，声音和当前界面按需更新。</summary>
    private void RefreshStatus()
    {
        dirty = true;
        if (appliedAudio != (game.Volume, game.Muted)) ApplyAudio();
        hud.Refresh();
    }

    /// <summary>碎矿只影响本局，等矿石进车入账再标记存档变更。</summary>
    private void Strike(Vector2 position, bool broken) =>
        AudioHandler.Instance.PlaySound(broken ? AudioEnum.MineBreak : AudioEnum.MineHit);
    #endregion

    #region 制作人庆祝
    internal const float SecondsPerBeat = 0.5f;
    private AudioSource celebrationMusic;
    private double celebrationStart;

    /// <summary>保留矿场作业现场，只切换显示和音乐，不改存档、不触发新矿成就。</summary>
    private void SetCelebrating(bool active)
    {
        if (active)
        {
            world.CancelPress();
            view.SetCelebrating(true);
            celebrationMusic = AudioHandler.Instance.PlayMineMusic(AudioEnum.MineCelebration);
            celebrationStart = Time.unscaledTimeAsDouble;
        }
        else
        {
            if (celebrationMusic) AudioHandler.Instance.StopMusic();
            celebrationMusic = null;
            view.SetCelebrating(false);
        }
    }

    /// <summary>以音频采样位置对齐舞步和烟花，跨循环补回完整曲长，静音时按相同速度计拍。</summary>
    private float CelebrationBeat()
    {
        double elapsed = Time.unscaledTimeAsDouble - celebrationStart;
        if (celebrationMusic && celebrationMusic.isPlaying && celebrationMusic.clip)
        {
            var clip = celebrationMusic.clip;
            double offset = celebrationMusic.timeSamples / (double)clip.frequency;
            elapsed = offset + System.Math.Round((elapsed - offset) / clip.length) * clip.length;
        }
        return (float)(elapsed / SecondsPerBeat);
    }
    #endregion

    #region 框架输入
    /// <summary>复用框架左右键、指针、滚轮和 ESC，滚轮由 UGUI 派给指针下的研究地图。</summary>
    private void BindInput()
    {
        var manager = InputHandler.Instance.manager;
        click = manager.GetInputUIData(InputActionUIEnum.Click);
        rightClick = manager.GetInputUIData(InputActionUIEnum.RightClick);
        cancel = manager.GetInputUIData(InputActionUIEnum.ESC);
        click.performed += OnPick;
        click.canceled += OnRelease;
        rightClick.performed += OnRightClick;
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

    /// <summary>右键只交给基地处理显隐，按住左键时不切换。</summary>
    private void OnRightClick(InputAction.CallbackContext callback)
    {
        if (!isActiveAndEnabled || world == null || click.IsPressed() ||
            callback.control.device is not Pointer pointer) return;
        hud.HandleRightClick(pointer.position.ReadValue());
    }

    /// <summary>按下时的工人与当前位置交给当前语言的界面，换语言后不再引用旧面板。</summary>
    private void InspectWorker(MineWorld.Worker worker, Vector2 center) => hud.OpenEquipment(worker, center);

    /// <summary>在松手回落前同步最后一次指针位置，避免低帧率下窗口停在上一帧。</summary>
    private void FollowWorker(Vector2 center) => hud.FollowWorker(center);

    /// <summary>矿车菜单优先，收起庆祝的那次点击不穿透给刚复工的工人与矿物。</summary>
    private void OnPick(InputAction.CallbackContext callback)
    {
        if (!isActiveAndEnabled || callback.control.device is not Pointer pointer) return;
        Vector2 point = pointer.position.ReadValue();
        if (hud.HitTest(point)) return;
        bool picking = MineVisible;
        hud.Close();
        if (!picking) return;
        pressTime = callback.time;
        world.Press(point / canvas.scaleFactor);
    }

    /// <summary>左键松开时确认短按或结束拖动。设备重置时取消手势，避免补发点击。</summary>
    private void OnRelease(InputAction.CallbackContext callback)
    {
        if (world?.HasPress != true) return;
        if (!Application.isFocused || click.IsPressed() || callback.control?.device is not Pointer pointer)
        {
            world.CancelPress();
            return;
        }
        world.Release(pointer.position.ReadValue() / canvas.scaleFactor, (float)(callback.time - pressTime));
    }

    /// <summary>窗口失焦时结束工人手势，防止丢失松手事件后继续跟随。</summary>
    private void OnApplicationFocus(bool focused)
    {
        if (!focused) world?.CancelPress();
    }

    /// <summary>入口停用时停止庆祝和音乐，清除尚未释放的按压。</summary>
    private void OnDisable()
    {
        if (hud) hud.SetCelebrating(false);
        world?.CancelPress();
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

    /// <summary>手动保存进度与实时车位，未入账的矿石留在当前矿场继续运输。</summary>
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

    /// <summary>局内从基地主页保存并退出，启动菜单可直接退出。编辑器中只关闭菜单。</summary>
    private void Quit()
    {
        if (world != null && !SaveCurrent()) return;
        hud.Close();
        Application.Quit();
    }

    /// <summary>系统挂起前结束工人手势并保存。</summary>
    private void OnApplicationPause(bool paused)
    {
        if (!paused) return;
        world?.CancelPress();
        FinishSaves();
    }

    /// <summary>系统关闭程序前保存。</summary>
    private void OnApplicationQuit() => FinishSaves();

    /// <summary>场景释放时成对解除按下、松开和退出菜单回调，回收本局资源。</summary>
    private void OnDestroy()
    {
        lifetime?.Cancel();
        if (click != null)
        {
            click.performed -= OnPick;
            click.canceled -= OnRelease;
        }
        if (rightClick != null) rightClick.performed -= OnRightClick;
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
