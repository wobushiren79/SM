---
name: mine-settings-system
description: 修改矿车设置页、音量与角色矿物大小滑条、静音、特效开关、手动帧率、中英文切换、显示器信息与切换按钮、保存返回操作时使用。
watched_files:
  - Assets/Scripts/Mining/MineServices.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudStart.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
---

# 矿场设置与偏好维护

## 源码与数据

[MineHud.cs](../../../Assets/Scripts/Mining/UI/MineHud.cs) · [MineHudStart.cs](../../../Assets/Scripts/Mining/UI/MineHudStart.cs) · [MineGame.cs](../../../Assets/Scripts/Mining/MineGame.cs) · [ScreenMine.cs](../../../Assets/Scripts/Mining/ScreenMine.cs) · [MineSaveBean.cs](../../../Assets/Scripts/Bean/Game/MineSaveBean.cs)

## 修改步骤

1. 从 `MineSaveBean` 字段默认值和 `MineGame` 属性开始，写入设置后经 `Changed` 通知入口，值域在业务层校验。
2. `BuildSettings` 创建控件，`RefreshSettings` 在开窗时回填，之后逐项对比音量、大小、静音与特效。滑条使用 `SetValueWithoutNotify`，静音保留上次音量。`ScreenMine.ApplyAudio` 在每次入场或音量、静音变化时应用通道状态，静音和零音量均跳过音效调度。`MineView` 根据 Effects 关闭粒子及飘字。
3. `SaveRequested` 保存当前设置和进度，写入成功后才由 `SaveResult` 显示「已保存」。`HomeRequested` 和 `game.Quit` 离开前等待本局最新进度写完。若写入失败，保留设置页与本局进度，允许重试。保存并返回成功后直接打开三槽列表。确认删除会连同该档的音量、静音、特效及大小一起清除，本机语言、显示器、帧率不变。

## 手动帧率

- `BuildFrameRates` 使用标题 1104，在开关下方横排 15、20、30、45、60、120 六档。选中项用亮色底边和数字标识，重复点击不触发写盘。
- `ScreenMine.ChangeFrameRate` 接收 `FrameRateRequested`，由 `DesktopOverlay.SetFrameRate` 应用并保存到本机 `ScreenMiner.FrameRate`。缺省和无效值回到 60。换语言和选档由 `BuildHud` 回填，无需调用矿场保存队列。
- 调低后检查拾取、拖动、开关菜单和自动入账。静置、最小化和还原不自动换档。核对 760×560 画布两端及中央的中英文按钮无重叠。

## 显示器切换

- `BuildSettings` 保持 360×398，两个开关并排。`BuildDisplay` 在帧率和语言选择之间创建屏幕信息及切换按钮。按钮每次点击发出一次 `SwitchDisplayRequested`，由 `ScreenMine.BuildHud` 绑定到 [DesktopOverlay.SwitchDisplay](../../../Assets/Scripts/Mining/DesktopOverlay.cs)。
- `ScreenMine.RefreshDisplay` 在进入矿场和收到 `DisplayChanged` 时调用 `SetDisplay(number, width, height, primary, count, failed)`。编号取设备编号，分辨率取完整屏幕的 `Bounds`，面板布局使用窗口可用区域。平台选择保存在本机，详见 [桌面窗口](../mine-desktop-system/SKILL.md)。
- [界面文案](../mine-text-system/SKILL.md) 1063～1068 中，1064 的 `{Value}` 填入屏幕编号。`count == 0` 提示平台限制，单屏显示设备和单屏提示。只有多屏启用切换。失败保留当前设备，在按钮内提示重试，下一次成功时清除。存档反馈和 `RefreshSettings` 都不覆盖切屏提示。

## 中文与英文

- 两个 `LanguageButton` 使用 1069～1071。当前项高亮且不可重复选中。选择另一项后发出 `LanguageRequested`，由 `TextHandler.SetMineEnglish` 保存本机偏好，三个槽位共享。
- `ScreenMine.ChangeLanguage` 重建当前 HUD 并调用 `RestoreSettings`。检查中文和英文的保存提示、屏幕信息及计数器状态，返回入口时确认选档文案已切换。切换不触发存档、员工出洞或重新订阅桌面事件。
- 手动保存和反馈同排，底部并列放置返回选档及退出。验证两种语言在最小逻辑画布下都能完整阅读。

`Effects` 关闭后仍显示员工表情和头顶状态。切换语言、切换屏幕和调整音量不应重置停工时间或货物。

## 角色与矿物大小

- 1083、1084 是大小标题和重置按钮。`SettingSlider` 的音量仍为 0～1，大小为 50～150 的整数百分比，中线和重置对应 100%。`RefreshSettings` 无通知回填两条滑杆。
- `MineGame.SizeMultiplier` 先发出 `SizeChanged`，再通过 `Changed` 触发界面回填并标记待保存。每 15 秒检查一次，有变化才提交自动保存快照。检查放大缩小时的挖矿、未售矿、拾取和停工，不改变菜单或矿车。关闭特效会停用成就烟花，保留成就提示。

## 编辑器与开发包

- 调节大小时 `ScreenMine.ResizeArt` 先调用 `world.SetSize`，再通过 `AlignPerformance` 对齐性能行。[MinePerformanceOverlay.Align](../../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs) 在 50%～100% 时给顶部矿石和耐久条预留 50 个画布单位，150% 时留 75。检查重置、换屏和读入不同倍率存档后的间距。性能行显示实际 FPS，设置页高亮所选目标。
- [GM 面板](../mine-gm-system/SKILL.md) 单独从基地管理页进入。测试批量修改后打开设置页，比较大小、音量、特效和当前槽位。仅切换语言时重建界面，保留该档测试数据。

## 验证

- 在购买后立即调整设置并返回选档，再切换两个槽位，验证新设置未被较早的购买快照覆盖，两个档位的静音、音量和粒子设置分别生效。
- 带未交付矿块时保存，确认局内货物仍可正常交付，旧档再次写入后不含矿块记录。重开恢复设置、车位和已结算余额。
- 确认靠左、靠右和小分辨率下底部退出入口可点，保存和返回不重复触发。
- 保持设置页打开，收起计数器并切换显示器。检查箭头随矿车移动，设置页与保存提示保持原状。`Effects` 控制粒子和飘字，车身弹动和计数器显隐独立运行。
- 编辑器检查切屏按钮禁用。Windows 独立版核对单屏、循环切换、主屏标记、显示器拔插和失败重试。切屏后设置页保持打开，存档号、静音和特效保持原值。

配套流程见 [mine-audio-system](../mine-audio-system/SKILL.md)、[mine-hud-system](../mine-hud-system/SKILL.md)、[mine-save-system](../mine-save-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
