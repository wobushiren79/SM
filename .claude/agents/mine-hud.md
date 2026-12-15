---
name: mine-hud
description: ScreenMiner 矿车界面。处理启动菜单、三槽预览、覆盖确认、计数器显隐、成就册与庆祝、大小设置、招募、研究树平移缩放和解锁动画、语言切换、显示器、音量与存档设置。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-hud-system
watched_files:
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
  - Assets/Scripts/Mining/UI/MineHudGm.cs
  - Assets/Scripts/Mining/UI/MineHudAchievements.cs
  - Assets/Scripts/Mining/UI/MineFireworks.cs
  - Assets/Scripts/Mining/UI/MineHudResearch.cs
  - Assets/Scripts/Mining/UI/MineResearchMap.cs
  - Assets/Scripts/Mining/UI/MineHudStart.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Mining/MineServices.cs
---

# 矿车菜单与选档

先读 [mine-hud-system](../skills/mine-hud-system/SKILL.md)。[MineHud.cs](../../Assets/Scripts/Mining/UI/MineHud.cs) 负责运行时 UGUI、招募、升级和设置。[MineHudStart.cs](../../Assets/Scripts/Mining/UI/MineHudStart.cs) 是同一组件的分部类，负责启动菜单、档位预览、覆盖确认和保存结果。

- 未选档时 `game` 为空。`MineHud` 仅创建启动界面及矿车，预览档位调用 `MineSaveService.Inspect`。
- 局内 `BuildCounters` 创建数字面板和独立的像素箭头。`ToggleCounters` 只收起金币、人数与底板，箭头仍能在原处展开。员工出洞暂时淡化面板时也要保留箭头。
- [MineHudResearch](../../Assets/Scripts/Mining/UI/MineHudResearch.cs) 负责逐级显示节点、预览、购买和自动选中下一级。[MineResearchMap](../../Assets/Scripts/Mining/UI/MineResearchMap.cs) 控制裁剪区内的拖动、缩放、居中和解锁跟随。研究成功后由 `DrawUnlock` 更新节点及连线，手动操作立即接管视口。连买及关窗时通过 `FinishReveal` 恢复卡片的显示和点击。研究规则见 [mine-talent](mine-talent.md)。
- 开始游戏选择已有档位时，先明确显示档号和替换警告。读档时禁用空档与无法恢复的损坏档。[ScreenMine](../../Assets/Scripts/Mining/ScreenMine.cs) 协调本局存档。手动保存只在写入成功后显示成功提示，保存并返回时先确认最新进度已落盘，再刷新选档列表。
- 局内设置的 `SetDisplay` 接收当前设备信息。切屏时保留设置页和存档提示，设备可用性及按钮状态见 [mine-settings](mine-settings.md)。
- 语言偏好 `ScreenMiner.MineEnglish` 为本机各档共用。切换语言后重建 HUD 并回到设置页，核对车位、计数器显隐、最近的保存结果及显示器状态。
- 文案走 [本地化指南](../skills/localization-system/SKILL.md)。涉及矿车定位、穿透或拖动时联查 [mine-cart](mine-cart.md)。

正式版管理页 320×334，新增 [成就](mine-achievement.md) 进度按钮。横幅期间临时隐藏计数器与箭头，结束恢复原状态。设置页 360×398，音量与大小独立回填。

验证新建、取消覆盖、读档失败和保存失败时的界面状态。由用户手动 Play 核对三个档位切换、价格变化和音量控制，遵守 [项目规范](../../CLAUDE.md)。

研究新增防砸、专注与恢复三个节点系列。检查免休息后多余的购买按钮和金币标识已禁用。

编辑器和开发包的两处界面差异需要分别检查。

- 管理页高 384，成就按钮下方增加 [GM](mine-gm.md)。正式版保持 334，不创建测试入口。
- [性能浮层](../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)挂在矿场画布。切换语言或档位重建 `MineHud` 时，保留画布上的同一个组件。
