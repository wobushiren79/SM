---
name: mine-session-system
description: 负责 ScreenMiner 启动菜单、场景入口、选择进度、切换矿场及退出生命周期。 涉及 ScreenMine.cs 的相关变更时使用。
watched_files:
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
  - Assets/Scenes/SampleScene.unity
---

# 矿场启动与会话维护

## 源码与数据

[ScreenMine.cs](../../../Assets/Scripts/Mining/ScreenMine.cs) · [SampleScene.unity](../../../Assets/Scenes/SampleScene.unity)

## 修改步骤

1. 检查场景中激活的 `ScreenMiner` 对象及 `ScreenMine.workerPrefab`、`worldCamera`、`bodyPrefabs`、`bodyIcons`。原工人为 0 号。八个整模预制体用款号减一索引，依次为 DeepSeek、GPT、Claude、Gemini、Grok、Kimi、Qwen、GLM。九张头像以款号直接索引，0 号为 Worker。修改序列化资源通过 Unity MCP。
2. `Awake` 调用 `desktop.InitializeFrameRate()` 应用本机帧率，随后建立公共资源、输入和 `BuildHud(0)`。此时 `world` 和 `view` 均为空，`Update` 仍维护桌面命中区。切勿提前生成矿点或把空进度写回。
3. `BuildHud(0)` 绑定 `SlotChosen` 和 `DeleteRequested`。「开始游戏」统一选档。点击空档由 `Enter` 调 `Create` 复核空档并落盘，旧档在主线程创建服务，后台调用 `Open()` 重新校验，在 `SlotReads` 有效且仍是原 HUD 时进场。将该槽服务的 `SaveAtomic` 绑定到本局 `MineSaveQueue`。`MineWorld` 从空地面开始，矿石进车后才由 `Changed` 标记存档变更。保存读取实时车位，无需访问矿石集合。矿车层排在矿物层上方。
4. 基地主页的 `Home` 和 `Quit` 分别触发 `ReturnHome` 和局内 `Quit`，经 `SaveCurrent` 提交最终进度并等待写完，失败时保留当前局。返回成功才注销事件并移除模型、矿物层和队列，重建启动 HUD 后直接调用 `OpenSlots`。挂起、程序退出与销毁时由 `FinishSaves` 等待在途写入。场景级输入和 `GTask` 定时器只建立一次，销毁时释放。
5. `Awake` 在设置正交相机后调用 `desktop.InitializeAntiAliasing(worldCamera)` 并订阅 `desktop.DisplayChanged`。每次重建局内 HUD，`BuildHud` 绑定 `SwitchDisplayRequested` 和 `AntiAliasingRequested`，`RefreshDisplay` 回填当前屏幕、实际采样数和设备上限。切屏与采样档位切换保留工作进度及相对车位，Windows 透明窗口始终使用纯黑色键。`OnDestroy` 解除订阅并调用 `desktop.Dispose()` 恢复相机、管线与窗口。
6. `Enter` 绑定 `WorkerLaunched`、`Collected`，`ReturnHome` 对称解绑。首个 `Advance` 才弹出首名工人。新档与读档全员依次出洞，局内 `Purchase` 仅安排新员工。`Update` 在推进矿场前同步工人长按位置，再用相同的未缩放时间依次调用 `world.Advance`、`view.Draw`、`hud.AdvanceCart`，最后判断命中。矿场可见时，`ReceiveOre` 将 `world.CartTiers` 交给 `pixels.SetCartLoad`。`BuildHud` 根据本局显隐状态回填车斗，返回选档时清空，避免同一图集带入上一局的矿石。切屏不重复出洞。
7. 每次进场都调用 `ApplyAudio`。局内 `RefreshStatus` 仍对每次 `Changed` 标记待保存并通知 HUD，只有音量或静音变化才再次调用 `ApplyAudio`。切换不同静音状态的档位时核对[矿场音效](../mine-audio-system/SKILL.md)。
8. 进场后 `VisibilityRequested` 交给 `ScreenMine.SetMineHidden`。隐藏时取消工人按压、收起两层并清空车斗图案，仍执行 `world.Advance`、计数刷新及存档。换语言时复用 `view.Hidden`，换档时新建的 `MineView` 默认可见。

新建和继续游戏都在 `Enter` 主线程通过 `new MineGame(data, MineResearchLayout.Load())` 应用研究树。通过「游戏 → 屏幕矿工 → 研究树编辑器」保存的配置位于 `Assets/Resources/MineResearchLayout.asset`，仅传存档构造的编辑态测试使用默认树。

`BindInput` 与 `OnDestroy` 成对管理 `RightClick.performed`，`OnRightClick` 只处理基地显隐。在场工人的 `WorkerInspected` 和 `WorkerDragged` 随矿场订阅和解绑，转发给当前 HUD。`BuildHud` 在非零档位绑定 `hud.RequestEquipment = world.RequestEquipment`。身体、工具、帽子和服装的购买入库与拾取换装分别经 `Purchase` 提交本档快照。发货只在本局预留，途中保存保留旧穿戴与已购总量，重开不续送。RGB 滑杆只发 `Changed`，由 `RefreshStatus` 标记待保存，下一次自动、手动或离场保存写入。`MineView.Draw` 直接读取当前颜色，现有员工继续当前任务。

`Awake` 将 `bodyIcons` 借给共用的 `MinePixels`。进场时才把预制体引用交给 `MineView`。工人实际出场或身体拾取完成时按个人记录选择实例。快速隐藏期间完成领取，恢复可见时再换模。切换语言只重建 HUD，切档时旧模型层随会话销毁，头像可以继续复用。

## 删除存档

只有启动 HUD 的确认页发出 `DeleteRequested`。`DeleteSlot` 仅在 `world == null` 时调用目标档的 `TryDelete()`，完成后用 `OpenSlots` 刷新列表，失败保留 1043 提示。删除不调用 `Enter`，读档失败也不能回退为新建。

## 语言与测试包

- `ChangeLanguage` 记录当前槽位、计数器展开状态和保存反馈，重建 HUD 后调用 `RestoreSettings`。保留原来的 `MineGame`、`MineWorld` 和队列，换装继续沿原轨迹推进。手动保存经 `ReportSave` 等到队列空闲，只回填同一局的当前 HUD。结果显示在基地主页的存档按钮下方。
- `BindInput` 将 `ScrollWheel` 指定给输入模块，销毁时释放 `scrollRef`。研究拖动时保持窗口交互。工人左键单击和长按来自 `Click.performed` 和 `Click.canceled`，场景销毁时同时解绑。失焦、挂起、入口停用及成功返回选档时调用当前世界的 `CancelPress`，迟到的松手事件不得触发新矿场的点击。
- 编辑器和 Development Build 由 `AlignPerformance` 在画布上复用 [MinePerformanceOverlay](../../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)。组件随画布启停 `PerformanceUtil`，场景入口无需创建 `FPSHandler`。性能行顶部至少留 50 个逻辑像素，放大矿石时同比加大。检查重建 HUD 后只有一块深紫色底板，实测 FPS 只显示一次。每次重建局内 HUD 时绑定 `FrameRateRequested` 并回填 `desktop.FrameRate`。`ChangeFrameRate` 先应用再高亮，窗口失焦、静置和最小化均保持玩家选择。退出时 `desktop.Dispose()` 恢复进入场景前的目标帧率和垂直同步。按[打包偏好](../../memory/feedback_screenminer_development_build.md)检查输出和浮层。

## 大小与庆祝

仅在 `hud.Celebrating` 为真时暂停 `world.Advance` 和矿场命中，继续更新 HUD 和保存队列。`SetCelebrating` 取消已有手势，调用 `view.SetCelebrating` 并通过 `AudioHandler` 起停循环曲。`CelebrationBeat` 按音频采样位置和整曲循环数计拍，静音时使用未缩放时间。每拍 0.5 秒，前四拍集合。关窗的按下事件不能传给刚复工的工人。切换眼睛时先结束表演再切换原显隐状态。表演与下方的成就提示独立。

`ResizeArt` 只调用当前世界的 `SetSize` 并更新性能行避让。`Celebrate` 将新矿级转给当前 HUD，换语言经 `ResumeAchievement` 延续时间。切档时解绑两个事件并回到默认性能行位置。

## 验证

- 启动后久置应无开采、金币和存档变化。切换两次档位后检查工人数量与按键回调。
- 用户手动验证返回入口、退出、重新进入，核对读写失败时原界面仍可操作。

配套流程见 [mine-save-system](../mine-save-system/SKILL.md)、[mine-hud-system](../mine-hud-system/SKILL.md)、[mine-desktop-system](../mine-desktop-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
