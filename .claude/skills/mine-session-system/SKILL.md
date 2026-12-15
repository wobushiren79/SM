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
2. `Awake` 只建立公共资源、输入和 `BuildHud(0)`。此时 `world` 和 `view` 均为空，`Update` 仍维护桌面命中区。切勿提前生成矿点或把空进度写回。
3. `SlotChosen` 触发 `Enter`。新档先成功落盘，旧档要读到有效进度。将该槽服务的 `SaveAtomic` 绑定到本局 `MineSaveQueue`。创建 `MineGame` 和 `MineWorld` 后释放已恢复的 `data.stock`，后续库存从世界拍快照。矿车层排在矿物层上方。
4. `ReturnHome` 和局内 `Quit` 经 `SaveCurrent` 提交最终进度并等待写完，失败时保留当前局。返回成功才注销事件并移除模型、矿物层和队列。挂起、程序退出与销毁时由 `FinishSaves` 等待在途写入。场景级输入和 `GTask` 定时器只建立一次，销毁时释放。
5. `Awake` 订阅 `desktop.DisplayChanged`，`OnDestroy` 解除。每次进入存档，`BuildHud` 绑定新 HUD 的 `SwitchDisplayRequested` 并通过 `RefreshDisplay` 回填当前屏幕。切屏时仅调整当前窗口和画布，保留原有工作进度及相对车位。
6. `Enter` 绑定 `WorkerLaunched`、`Collected`，`ReturnHome` 对称解绑。首个 `Advance` 才弹出首名工人。新档与读档全员依次出洞，局内 `Purchase` 仅安排新员工。`Update` 在命中判断前调用 `AdvanceCart`。切屏不重复出洞。

## 语言与测试包

- `ChangeLanguage` 记录当前槽位、计数器展开状态和保存反馈，重建 HUD 后调用 `RestoreSettings`。保留原来的 `MineGame`、`MineWorld` 和队列。手动保存经 `ReportSave` 等到队列空闲，只回填同一局的当前 HUD。
- `BindInput` 将 `ScrollWheel` 指定给输入模块，销毁时释放 `scrollRef`。研究拖动时保持窗口交互。
- 编辑器和 Development Build 由 `AlignPerformance` 在画布上复用 [MinePerformanceOverlay](../../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)。组件随画布启停 `PerformanceUtil`，场景入口无需创建 `FPSHandler`。性能行顶部至少留 50 个逻辑像素，放大矿石时同比加大。Windows 目标帧率保持 60。按[打包偏好](../../memory/feedback_screenminer_development_build.md)检查输出和浮层。

## 大小与庆祝

`ResizeArt` 只调用当前世界的 `SetSize` 并更新性能行避让。`Celebrate` 将新矿级转给当前 HUD，换语言经 `ResumeAchievement` 延续时间。切档时解绑两个事件并回到默认性能行位置。

## 验证

- 启动后久置应无开采、金币和存档变化。切换两次档位后检查工人数量与按键回调。
- 用户手动验证返回入口、退出、重新进入，核对读写失败时原界面仍可操作。

配套流程见 [mine-save-system](../mine-save-system/SKILL.md)、[mine-hud-system](../mine-hud-system/SKILL.md)、[mine-desktop-system](../mine-desktop-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
