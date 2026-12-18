---
name: mine-hud
description: ScreenMiner 矿车界面。处理启动菜单、三槽预览、继续游戏、删除确认、基地主页的保存与退出、计数器显隐、成就册与庆祝、大小设置、个人装备、模型图标、RGB 调色、商店、招募、研究树平移缩放和解锁动画、语言切换、显示器、帧率、抗锯齿与音量。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-hud-system
watched_files:
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudEquipment.cs
  - Assets/Scripts/Mining/UI/MineHudButton.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
  - Assets/Scripts/Mining/UI/MineHudGm.cs
  - Assets/Scripts/Mining/UI/MineHudAchievements.cs
  - Assets/Scripts/Mining/UI/MineFireworks.cs
  - Assets/Scripts/Mining/UI/MineHudResearch.cs
  - Assets/Scripts/Mining/UI/MineResearchMap.cs
  - Assets/Scripts/Mining/MineResearchPath.cs
  - Assets/Scripts/Mining/UI/MineResearchPress.cs
  - Assets/Scripts/Mining/UI/MineHudStart.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Mining/MineServices.cs
---

# 矿车菜单与选档

研究树以本局的 `ResearchStart` 为中心，和[研究树编辑器](../../Assets/Editor/MineResearchEditorWindow.cs)共用 [MineResearchPath](../../Assets/Scripts/Mining/MineResearchPath.cs)。换入口或移动分支后检查两种前置连线、跨空白区拖动和居中。旧档已购卡片继续显示，通往隐藏前置的线暂不绘制。

先读 [mine-hud-system](../skills/mine-hud-system/SKILL.md)。[MineHud.cs](../../Assets/Scripts/Mining/UI/MineHud.cs) 负责运行时 UGUI、招募、升级和设置。[MineHudStart.cs](../../Assets/Scripts/Mining/UI/MineHudStart.cs) 是同一组件的分部类，负责启动菜单、档位预览、删除确认和保存结果。

- 启动和局内共用同一张矿车图，选档时为空车，局内由 `ScreenMine.ReceiveOre` 更新车斗。点击车身或右上角的菜单角标都能触发 `ToggleMenu`，车轮之间的空白处不触发。开窗时三道横杠变为关闭符号，切页保持，关窗立即释放射线。
- [装备和商店](../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 共用 `Show`。右键工人或拖起时打开个人页，松手后固定。管理页中间的商店入口在 `ShopOpen` 后启用，个人页也能进入商店并返回原工人。标题展示实穿工具，列表和商店按目标等级读取 `MinePixels.ToolIcon`。完成「肤色调节」研究才显示 0～255 的 RGB 滑杆，拖动与重置只影响当前工人。
- `ScreenMine.OnPick` 先检查 `MineHud.HitTest`，从菜单或车身按下不得拖起背后的工人。已拖起的工人移到矿车上松手，仍由矿场处理落地。
- [MineHudButton](../../Assets/Scripts/Mining/UI/MineHudButton.cs) 通过 UGUI 状态驱动悬停、按压与回弹。`ActionBar` 返回 `Face` 给图文排版，需要控制可用性或接收指针时取 `out` 根按钮。档位的删除按钮直接挂在行根下，研究卡只弹动图标。
- 未选档时 `game` 为空。`MineHud` 仅创建启动界面及矿车，`OpenSlots` 禁用旧行后后台调用 `MineSaveService.Inspect`，`Show` 离开选档页时用 `SlotReads` 取消等待，旧摘要和读档结果均不得回填。
- 局内 `BuildCounters` 创建数字面板和独立的像素箭头。`ToggleCounters` 只收起金币、人数与底板，箭头仍能在原处展开。员工出洞暂时淡化面板时也要保留箭头。
- `Refresh` 从余额和 `MineGame.ProgressRevision` 区分入账与成交。仅入账时复用招募与各研究分支的当前报价，跨过价格门槛才改按钮和颜色。开窗或重建 HUD 时从当前档重新回填。
- [MineHudResearch](../../Assets/Scripts/Mining/UI/MineHudResearch.cs) 在首击时预览，再点同一卡片或长按 0.4 秒后松开可原地研究，底栏按钮继续有效。[MineResearchPress](../../Assets/Scripts/Mining/UI/MineResearchPress.cs) 监听按压和移出，只有有效的同卡点击才提交。默认选择和自动跳级不算主动点选。
- [MineResearchMap](../../Assets/Scripts/Mining/UI/MineResearchMap.cs) 处理长按进度、拖动、缩放、居中与解锁跟随。新节点已在视口内时保持画面。手动拖动或缩放取消当次按压，失焦和关窗同时清除点击确认。连买及关窗时通过 `FinishReveal` 恢复卡片的显示和点击。研究规则见 [mine-talent](mine-talent.md)。
- 「开始游戏」是唯一选档入口。`ApplyPreviews` 按摘要决定行操作，可读档直接继续，空档新建，损坏档只允许删除。非空行的独立删除按钮经 `AskDelete` 显示档号与不可恢复提示，只有 `ConfirmDelete` 才通知 [ScreenMine](../../Assets/Scripts/Mining/ScreenMine.cs) 删除。取消和删除后都回到列表，删除失败仍可重试。
- 基地主页（`Management`）底部一排从左到右为「手动保存」「保存并返回选档」「保存并退出」。写入失败时留在本局，按钮下方提示重试。保存并返回成功后直接打开选档列表。
- 局内设置的 `SetDisplay` 接收当前设备信息。切屏时保持设置页打开，设备可用性及按钮状态见 [mine-settings](mine-settings.md)。
- 语言偏好 `ScreenMiner.MineEnglish` 为本机各档共用。切换语言后重建 HUD 并回到设置页，核对车位、计数器显隐和显示器状态。返回主页时保留最近的保存结果，关窗后提示行恢复采矿说明。
- 文案走 [本地化指南](../skills/localization-system/SKILL.md)。涉及矿车定位、穿透或拖动时联查 [mine-cart](mine-cart.md)。

正式版管理页 320×354，[成就](mine-achievement.md) 进度按钮下方是存档操作。横幅期间临时隐藏计数器与箭头，结束恢复原状态。设置页 360×334，保留全宽音量和大小滑杆，最后一行为语言选择。`BuildSettingRow` 将帧率、抗锯齿排在开关和显示器之间。`SetFrameRate` 和 `SetAntiAliasing` 按实际档位点亮底边，禁止重复选择，设备不支持的采样数置灰。

切换语言或读档重建 HUD 后，成就册未解锁的行仍只显示统一的纯黑奖杯。已解锁的行显示对应矿种和彩色图标，用当前语言显示标题、条件和状态。

验证新建、继续、取消删除、读写或删除失败时的界面状态。由用户手动 Play 核对三个档位切换、价格变化和音量控制，删除仅使用测试档，遵守 [项目规范](../../CLAUDE.md)。

研究新增防砸、专注与恢复三个节点系列。检查免休息后多余的购买按钮和金币标识已禁用。

编辑器和开发包的两处界面差异需要分别检查。

- 管理页 320×398，在成就与存档操作之间增加 [GM](mine-gm.md)。正式版不创建测试入口。
- [性能浮层](../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)挂在矿场画布。切换语言或档位重建 `MineHud` 时，保留画布上的同一个组件。性能行显示实际 FPS，用户选定的上限由设置页单独展示。
