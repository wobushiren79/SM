---
name: mine-session
description: 负责 ScreenMiner 启动菜单、场景入口、选择进度、切换矿场及退出生命周期。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-session-system
watched_files:
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
  - Assets/Scenes/SampleScene.unity
---

# 矿场启动与会话

局内 `BuildHud` 订阅制作人名单的 `CelebrationChanged`。开启时取消按压，暂停模拟，按音乐拍数刷新舞队和烟花。关闭、切页、切换显隐、重建 HUD 或停用入口时同步停止，保留原工作现场和显隐状态。

先读 [mine-session-system](../skills/mine-session-system/SKILL.md)，从 [ScreenMine.cs](../../Assets/Scripts/Mining/ScreenMine.cs) 开始定位。

维护 `ScreenMine` 绑定的 Worker、八款身体、九张头像和正交相机，以及共用画布、输入与定时任务。`Awake` 将 `bodyIcons` 传给 `MinePixels`，`Enter` 将 `workerPrefab` 和 `bodyPrefabs` 传给本局 `MineView`。将启动阶段和选档后的生产阶段分开，检查反复返回时是否残留对象或回调。工人的左键单击和长按只对当前矿场有效，核对失焦、挂起、停用及返回选档时的 `CancelPress`。

「开始游戏」打开统一的三槽列表。点击空档由 `Enter` 调用 `Create` 复核并保存，点击可读档直接继续。删除经 [mine-hud](mine-hud.md) 确认后只在零号启动界面调用 `DeleteSlot`。取消、删除和进场失败都不应覆盖现有存档。局内保存和退出操作都从基地主页发起。保存并返回时卸载旧局后直接打开三槽列表。

`Enter` 在新建或读档成功后调用 `MineResearchLayout.Load()`，把当前[研究树](mine-talent.md)传给本局 `MineGame`。换语言时沿用这份布局。

`Enter` 和 `ReturnHome` 对称订阅及解绑 `WorkerInspected`、`WorkerDragged`，转发给当下的 HUD。调色经 `Changed` 标记待保存，沿用自动保存和离场提交。`BuildHud` 进场和换语言时将 `RequestEquipment` 绑定到当前世界。换语言继续派送，切档只恢复该档库存、已穿戴的身体、工具、帽子与服装、调色权限和个人 RGB。

新建与读档都要安排全员出洞。核对 `WorkerLaunched` 和 `Collected` 的订阅与注销，确保基地弹动与最近入车的七块矿石只影响当前局。

`MineView.Hidden` 只随本局存在。局内 `BuildHud` 绑定 `VisibilityRequested` 并回填显隐。隐藏期间继续推进世界和存档，重建界面保留状态，返回选档后下次进入默认显示。

桌面窗口及显示器状态在场景内共享。`Awake` 初始化本机固定帧率和抗锯齿，`Update` 每帧用同一份时间推进矿场、显示和车身，随后检测桌面命中。检查 `BuildHud` 重建时重新绑定切屏、帧率及抗锯齿按钮，回填屏幕、帧率、实际采样数和可用上限。窗口变化事件只订阅一次。临时管线随场景释放，切档时保留。

存档文件读写由 [mine-save](mine-save.md) 负责，启动页按钮和面板布局归 [mine-hud](mine-hud.md)。每局只绑定一个 `MineSaveQueue`。换语言继续沿用，切档前确认最终快照已写入，旧局的手动保存结果不能显示到新局。`Enter` 后台读取主档和备份，离开选档页取消回调。新开矿场始终没有未交付矿石。

检查 `ChangeLanguage` 与 `BuildHud` 的订阅关系。`Resize` 及大小变化均调用 `AlignPerformance`，在画布上复用[游戏层性能条](../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)。切档或换语言后检查右上角的性能条和橙色标记是否重复绘制。正式包不编译该组件。日常只检查配置，打包由用户发起。

进场时绑定 `SizeChanged` 和 `AchievementUnlocked`，离场时成对解绑。每次进场用 `ApplyAudio` 应用当前档的音量与静音，避免沿用上一档。换语言由新 HUD 接续庆祝，退出该档即结束。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。
