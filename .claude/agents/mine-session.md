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

先读 [mine-session-system](../skills/mine-session-system/SKILL.md)，从 [ScreenMine.cs](../../Assets/Scripts/Mining/ScreenMine.cs) 开始定位。

维护 `ScreenMine` 绑定的 Worker 和正交相机、共用画布、输入与定时任务。将启动阶段和选档后的生产阶段分开，检查反复返回时是否残留对象或回调。

新建与读档都要安排全员出洞。核对 `WorkerLaunched` 和 `Collected` 的订阅与注销，确保基地弹动只影响当前局。

桌面窗口及显示器状态在场景内共享。检查 `BuildHud` 重建时是否重新绑定切屏按钮、回填当前屏幕，窗口变化事件只订阅一次。

存档文件读写由 [mine-save](mine-save.md) 负责，启动页按钮和面板布局归 [mine-hud](mine-hud.md)。每局只绑定一个 `MineSaveQueue`。换语言继续沿用，切档前确认最终快照已写入，旧局的手动保存结果不能显示到新局。

检查 `ChangeLanguage` 与 `BuildHud` 的订阅关系。`Resize` 及大小变化均调用 `AlignPerformance`，在画布上复用[游戏层性能条](../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)，正式包不编译该组件。日常只检查配置，打包由用户发起。

进场时绑定 `SizeChanged` 和 `AchievementUnlocked`，离场时成对解绑。换语言由新 HUD 接续庆祝，退出该档即结束。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。
