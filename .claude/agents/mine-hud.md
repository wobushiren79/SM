---
name: mine-hud
description: ScreenMiner 矿车界面与晶脉机房皮肤。处理启动菜单、三槽预览、继续游戏、删除确认、基地主页的保存与退出、矿场快速显隐、计数器折叠、成就册与庆祝、大小设置、工具与帽服换装、AI 身体替换、模型图标、RGB 调色、商店、招募、研究悬停详情与单击购买、研究树平移缩放和解锁动画、语言切换、显示器、帧率、抗锯齿与音量。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-hud-system
watched_files:
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudSkin.cs
  - Assets/Resources/MineHudSkin.png
  - Assets/Resources/MineHudSkin.png.meta
  - Assets/Scripts/Mining/UI/MineHudEquipment.cs
  - Assets/Scripts/Mining/UI/MineHudButton.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
  - Assets/Scripts/Mining/UI/MineHudGm.cs
  - Assets/Scripts/Mining/UI/MineHudAchievements.cs
  - Assets/Scripts/Mining/UI/MineFireworks.cs
  - Assets/Scripts/Mining/UI/MineHudResearch.cs
  - Assets/Scripts/Mining/UI/MineResearchMap.cs
  - Assets/Scripts/Mining/UI/MineResearchEffects.cs
  - Assets/Scripts/Mining/MineResearchPath.cs
  - Assets/Scripts/Mining/UI/MineResearchPress.cs
  - Assets/Scripts/Mining/UI/MineHudStart.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Mining/MineServices.cs
---

# 矿车菜单与选档

研究树从视口下方的 `ResearchStart` 向上延伸，默认每项研究独占一列，和[研究树编辑器](../../Assets/Editor/MineResearchEditorWindow.cs)共用 [MineResearchPath](../../Assets/Scripts/Mining/MineResearchPath.cs)。换入口或移动分支后检查两种前置连线、跨空白区拖动和居中。旧档已购圆标继续显示，通往隐藏前置的线暂不绘制。

先读 [mine-hud-system](../skills/mine-hud-system/SKILL.md)。[MineHud.cs](../../Assets/Scripts/Mining/UI/MineHud.cs) 负责运行时 UGUI、招募、升级和设置。[MineHudStart.cs](../../Assets/Scripts/Mining/UI/MineHudStart.cs) 是同一组件的分部类，负责启动菜单、档位预览、删除确认和保存结果。

第 20 套「晶脉机房」由 [MineHudSkin.cs](../../Assets/Scripts/Mining/UI/MineHudSkin.cs) 和[多精灵图集](../../Assets/Resources/MineHudSkin.png)提供页眉、搪瓷面板、按键和滑杆。标题、档号和金额由运行时文字显示，物品与工人图标继续使用 `MinePixels`。

- 仅启动菜单和矿场管理的深色页眉可打开制作人名单。点击标题、档号或晶洞插画均触发 `OpenCredits`，右侧关闭键独立。名单显示制作人 `AppleCoffee`，返回箭头回到打开它的菜单。
- 只在局内名单底部绘制 `Celebration`（1220）。点击整行拨动开关，名单保持打开。离开名单、切换矿场显隐或停用入口都会结束表演。
- 启动和局内共用同一张矿车图，选档时为空车，局内由 `ScreenMine.ReceiveOre` 更新车斗。左键点击车身或右上菜单角标时，`ToggleMenu` 让车身像收货时一样下压回弹并开关菜单，车轮之间的空白处不触发。开窗时三道横杠变为关闭符号，切页保持，关窗立即释放射线。
- `BuildVisibilityButton` 只在局内创建右下角眼睛，与右上角菜单同尺寸同底板。单击眼睛或右键基地发出 `VisibilityRequested`。`SetMineHidden` 仅切换睁眼与闭眼图案，菜单和计数器仍可操作。
- [装备和商店](../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 共用 `Show`。开店前管理页只显示居中的研究与设置入口。`ShopOpen` 后显示中间的商店，初始开放矿镐、手套、帽子和服装四个页签，两种工具各自按二至十级研究进度上架，帽服页开店时只售奶糖兔。研究「外观套装」逐套同时上架同款帽子和服装。商店宽 728，帽服页每排最多六件，十七套全上架时第三排五件居中。全部套装上架后可研究「身体替换」。单次研究开放第五个「身体」页签，八款 AI 身体分两排居中。成交后同步显示下一件价格，重新判断余额。帽服与身体的价格栏宽 64，复查九位数报价不截断。已购满时保留末件价。购买只入库，返回键回管理页。各页签右侧都常驻左键换装提示。
- 左键单击工人打开个人页，单击打盹的工人只唤醒。长按拖起时开窗，松手后固定。标题展示实穿工具，列表只显示本人穿戴和有空闲库存的装备，可见工具超过五档时改为双列，帽子和服装满架时各排成两行九列，含可免费换回的职业帽和初始装束。身体研究完成后即显示身体区，尚无闲置模型时仍显示原始身体，可免费换回。三个外观区同时显示且高度不足时把标题移至左侧，在最小画布保留全部按钮。AI 身体生效期间隐藏并禁用帽服，提示换回原始身体，工具和已解锁的调色仍可用。点击工具、帽子、服装或身体后由 `RequestEquipment` 请求派送，成功则关闭面板、弹动基地，工人拾取后才更新穿戴。检查派送途中重开时显示「取装中」且不能再次换装。完成「肤色调节」研究才显示色样、十六进制、重置和 RGB 滑杆。
- `ScreenMine.OnPick` 先检查 `MineHud.HitTest`，从菜单或车身按下不得拖起背后的工人。已拖起的工人移到矿车上松手，仍由矿场处理落地。
- [MineHudButton](../../Assets/Scripts/Mining/UI/MineHudButton.cs) 通过 UGUI 状态驱动悬停、按压与回弹。`ActionBar` 返回 `Face` 给图文排版，需要控制可用性或接收指针时取 `out` 根按钮。档位的删除按钮直接挂在行根下，研究圆标只弹动图标。
- 未选档时 `game` 为空。`MineHud` 仅创建启动界面及矿车，`OpenSlots` 禁用旧行后后台调用 `MineSaveService.Inspect`，`Show` 离开选档页时用 `SlotReads` 取消等待，旧摘要和读档结果均不得回填。
- 局内 `BuildCounters` 创建数字面板和独立的像素箭头。`ToggleCounters` 只收起金币、人数与底板，箭头仍能在原处展开。员工出洞暂时淡化面板时也要保留箭头。
- `Refresh` 从余额和 `MineGame.ProgressRevision` 区分入账与成交。仅入账时复用招募与各研究分支的当前报价，跨过价格门槛才改按钮和颜色。开窗或重建 HUD 时从当前档重新回填。
- [MineHudResearch](../../Assets/Scripts/Mining/UI/MineHudResearch.cs) 在 696×326 的视口内复用 `ResearchPopup`。54 像素的圆标只保留图标与等级签，单级研究隐藏数字。悬停高亮可见前置并展开名称、效果、报价、矿点进度与状态，弹窗不接收射线。[MineResearchPress](../../Assets/Scripts/Mining/UI/MineResearchPress.cs) 监听悬停与按压。单击可买节点直接研究，按下与同卡松开均需满足条件，矿级每次只改造一处。
- [MineResearchEffects](../../Assets/Scripts/Mining/UI/MineResearchEffects.cs) 复用一张不接收射线的网格。缺钱时显示灰度图标和锁，可买时显示金环和上箭头，完成后只保留薄荷绿圆环。悬停显示亮环，入账跨过报价时闪一次，成交后沿前置线路送入流光并回弹。关闭特效保留三态和悬停。
- [MineResearchMap](../../Assets/Scripts/Mining/UI/MineResearchMap.cs) 负责弹窗限位、拖动、缩放、居中与解锁跟随。全图只展示已揭示的节点，点圆标放大定位，返回键恢复原视角。移出、拖动、缩放或居中会取消当次按压，拖动期间收起详情，失焦和关窗同时清除悬停。新节点可见时保持画面。连买及关窗时通过 `FinishReveal` 恢复圆标的显示和点击。研究规则见 [mine-talent](mine-talent.md)。
- 「开始游戏」是唯一选档入口。`ApplyPreviews` 按摘要决定行操作，可读档直接继续，空档新建，损坏档只允许删除。非空行的独立删除按钮经 `AskDelete` 显示档号与不可恢复提示，只有 `ConfirmDelete` 才通知 [ScreenMine](../../Assets/Scripts/Mining/ScreenMine.cs) 删除。取消和删除后都回到列表，删除失败仍可重试。
- 基地主页（`Management`）底部一排从左到右为「手动保存」「保存并返回选档」「保存并退出」。写入失败时留在本局，按钮下方提示重试。保存并返回成功后直接打开选档列表。
- 局内设置的 `SetDisplay` 接收当前设备信息。切屏时保持设置页打开，设备可用性及按钮状态见 [mine-settings](mine-settings.md)。
- 语言偏好 `ScreenMiner.MineEnglish` 为本机各档共用。切换语言后重建 HUD 并回到设置页，核对车位、计数器显隐和显示器状态。返回主页时保留最近的保存结果，关窗后提示行恢复采矿说明。
- 文案走 [本地化指南](../skills/localization-system/SKILL.md)。涉及矿车定位、穿透或拖动时联查 [mine-cart](mine-cart.md)。

正式版管理页 320×354，[成就](mine-achievement.md) 进度按钮下方是存档操作。横幅期间临时隐藏计数器与箭头，结束恢复原状态。设置页 360×334，保留全宽音量和大小滑杆，最后一行为语言选择。`BuildSettingRow` 将帧率、抗锯齿排在开关和显示器之间。`SetFrameRate` 和 `SetAntiAliasing` 按实际档位点亮单选圆点，禁止重复选择，设备不支持的采样数置灰。

切换语言或读档重建 HUD 后，九宫格成就册未解锁的卡片仍只显示统一的纯黑奖杯。已解锁的卡片显示对应矿种和彩色图标，用当前语言显示标题、条件和状态。

验证新建、继续、取消删除、读写或删除失败时的界面状态。由用户手动 Play 核对三个档位切换、价格变化和音量控制，删除仅使用测试档，遵守 [项目规范](../../CLAUDE.md)。

研究含防砸、专注与恢复三个节点系列。检查免休息后另一条休息分支已隐藏价格、禁止购买，悬停仍能查看原因。

编辑器和开发包的两处界面差异需要分别检查。

- 管理页 320×398，在成就与存档操作之间增加 [GM](mine-gm.md)。正式版不创建测试入口。
- [性能浮层](../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)挂在矿场画布。切换语言或档位重建 `MineHud` 时，保留画布上的同一个组件。性能行显示实际 FPS，用户选定的上限由设置页单独展示。
