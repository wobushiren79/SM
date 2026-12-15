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

1. 检查场景中激活的 `ScreenMiner` 对象及 `ScreenMine.workerPrefab`、`worldCamera` 引用。修改序列化资源通过 Unity MCP。
2. `Awake` 调用 `desktop.InitializeFrameRate()` 应用本机帧率，随后建立公共资源、输入和 `BuildHud(0)`。此时 `world` 和 `view` 均为空，`Update` 仍维护桌面命中区。切勿提前生成矿点或把空进度写回。
3. `BuildHud(0)` 绑定 `SlotChosen` 和 `DeleteRequested`。「开始游戏」统一选档。点击空档由 `Enter` 调 `Create` 复核空档并落盘，旧档在主线程创建服务，后台调用 `Open()` 重新校验，在 `SlotReads` 有效且仍是原 HUD 时进场。将该槽服务的 `SaveAtomic` 绑定到本局 `MineSaveQueue`。`MineWorld` 从空地面开始，矿石进车后才由 `Changed` 标记存档变更。保存读取实时车位，无需访问矿石集合。矿车层排在矿物层上方。
4. `ReturnHome` 和局内 `Quit` 经 `SaveCurrent` 提交最终进度并等待写完，失败时保留当前局。返回成功才注销事件并移除模型、矿物层和队列，重建启动 HUD 后直接调用 `OpenSlots`。挂起、程序退出与销毁时由 `FinishSaves` 等待在途写入。场景级输入和 `GTask` 定时器只建立一次，销毁时释放。
5. `Awake` 订阅 `desktop.DisplayChanged`，`OnDestroy` 解除。每次进入存档，`BuildHud` 绑定新 HUD 的 `SwitchDisplayRequested` 并通过 `RefreshDisplay` 回填当前屏幕。切屏时仅调整当前窗口和画布，保留原有工作进度及相对车位。
6. `Enter` 绑定 `WorkerLaunched`、`Collected`，`ReturnHome` 对称解绑。首个 `Advance` 才弹出首名工人。新档与读档全员依次出洞，局内 `Purchase` 仅安排新员工。`Update` 逐帧用相同的未缩放时间依次调用 `world.Advance`、`view.Draw`、`hud.AdvanceCart`，最后判断命中。切屏不重复出洞。
7. 每次进场都调用 `ApplyAudio`。局内 `RefreshStatus` 仍对每次 `Changed` 标记待保存并通知 HUD，只有音量或静音变化才再次调用 `ApplyAudio`。切换不同静音状态的档位时核对[矿场音效](../mine-audio-system/SKILL.md)。

## 删除存档

只有启动 HUD 的确认页发出 `DeleteRequested`。`DeleteSlot` 仅在 `world == null` 时调用目标档的 `TryDelete()`，完成后用 `OpenSlots` 刷新列表，失败保留 1043 提示。删除不调用 `Enter`，读档失败也不能回退为新建。

## 语言与测试包

- `ChangeLanguage` 记录当前槽位、计数器展开状态和保存反馈，重建 HUD 后调用 `RestoreSettings`。保留原来的 `MineGame`、`MineWorld` 和队列。手动保存经 `ReportSave` 等到队列空闲，只回填同一局的当前 HUD。
- `BindInput` 将 `ScrollWheel` 指定给输入模块，销毁时释放 `scrollRef`。研究拖动时保持窗口交互。
- 编辑器和 Development Build 由 `AlignPerformance` 在画布上复用 [MinePerformanceOverlay](../../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)。组件随画布启停 `PerformanceUtil`，场景入口无需创建 `FPSHandler`。性能行顶部至少留 50 个逻辑像素，放大矿石时同比加大。性能行显示单个实测 FPS。每次重建局内 HUD 时绑定 `FrameRateRequested` 并回填 `desktop.FrameRate`。`ChangeFrameRate` 先应用再高亮，窗口失焦、静置和最小化均保持玩家选择。退出时 `desktop.Dispose()` 恢复进入场景前的目标帧率和垂直同步。按[打包偏好](../../memory/feedback_screenminer_development_build.md)检查输出和浮层。

## 大小与庆祝

`ResizeArt` 只调用当前世界的 `SetSize` 并更新性能行避让。`Celebrate` 将新矿级转给当前 HUD，换语言经 `ResumeAchievement` 延续时间。切档时解绑两个事件并回到默认性能行位置。

## 验证

- 启动后久置应无开采、金币和存档变化。切换两次档位后检查工人数量与按键回调。
- 用户手动验证返回入口、退出、重新进入，核对读写失败时原界面仍可操作。

配套流程见 [mine-save-system](../mine-save-system/SKILL.md)、[mine-hud-system](../mine-hud-system/SKILL.md)、[mine-desktop-system](../mine-desktop-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
