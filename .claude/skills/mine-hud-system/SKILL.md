---
name: mine-hud-system
description: 创建、修改或排查 ScreenMiner 矿场 HUD 时使用。触发场景包括晶脉机房皮肤、启动小菜单、三槽选档、坏档保护、删除确认、矿场快速显隐、计数器折叠、成就册与庆祝、大小设置、工具与帽子换装、模型图标、RGB 调色、商店、招募价格、研究悬停详情与单击购买、研究树平移缩放和解锁动画、语言切换、手动帧率、抗锯齿、基地主页的保存与退出、保存结果提示。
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

# 桌面矿场 HUD

## 晶脉机房皮肤

[MineHudSkin.cs](../../../Assets/Scripts/Mining/UI/MineHudSkin.cs) 集中管理配色和[第 20 套多精灵图集](../../../Assets/Resources/MineHudSkin.png)。`HudSkin` 用 `Resources.LoadAll<Sprite>("MineHudSkin")` 按名称绑定无文字切片。重新切图时通过 Unity 保留切片名和九宫格边距，`Surface` 只对带边距的精灵启用 `Image.Type.Sliced`。

- `Header` 拉伸 `Vault`，保持右侧 `Cavern` 插画比例。左侧放标题，管理、设置和 GM 页用 `SlotIndicator` 显示短档号。
- `ActionBar` 按 `KeyStyle` 选择键面，保留 `MinePixels` 图标和运行时中英文标签。`Label` 在字号上限为 15 及以上时使用粗体，长文本可缩至 11。`Sheet` 绘制浅色清单与详情卡，`Inset` 提供深色金额槽与滑轨。

## 界面生命周期

[ScreenMine.BuildHud](../../../Assets/Scripts/Mining/ScreenMine.cs) 在启动、进入矿场及返回时重建界面。先设置 `ActiveSlot`，再调用 `Initialize(game, pixels, font)` 和 `SetCart`，最后订阅操作事件。延迟销毁旧界面前先停用它，避免两个界面同时收到点击。

编辑器和开发包中，`ScreenMine.AlignPerformance` 通过 `AddComponentEX` 在矿场画布上复用 [MinePerformanceOverlay](../../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)。组件随画布启停框架的 `PerformanceUtil` 采样，通过 `OnGUI` 显示单个实际 FPS。窗口穿透仍由局部 `HitTest` 等条件决定。切换语言、返回选档再进场时检查画布上只有一份性能数据。正式包剔除此组件。

| 修改位置 | 行为与约束 |
| --- | --- |
| `Initialize`、`ToggleMenu` | 112×72 的矿车与 18×18 的菜单角标共用左键菜单开关。`ScreenMine` 在重建与收货时更新同一张矿车图，车身和最近七块矿石按当前精灵透明度命中。 |
| `BuildVisibilityButton`、`HandleRightClick` | 仅局内创建 18×18 的右下角 `ToggleMine`，用 `Skin.Inset` 和金色像素画睁眼、闭眼。右键基地复用同一按钮，`ScreenMine.SetMineHidden` 回填图案和车斗，切换语言后保留。 |
| [MineHud.BuildStart](../../../Assets/Scripts/Mining/UI/MineHudStart.cs) | 首次启动 `game == null`，HUD 只显示矿车和启动菜单。菜单保留开始游戏与退出，点击开始游戏打开统一列表。 |
| `OpenSlots`、`ApplyPreviews`、`Choose` | 档号从 1 开始。打开列表先禁用旧行并隐藏删除按钮，后台 [MineSaveService.Inspect](../../../Assets/Scripts/Mining/MineServices.cs) 取得时间、金币及人数。同批预览未完成时复用任务。点击可读行直接继续，空行新建，损坏行禁用进场。选择后锁定三行和全部删除按钮，交给 `Enter` 复核。 |
| `AskDelete`、`ConfirmDelete` | 仅非空行显示独立删除按钮，损坏档也可删除。确认页必须显示档号和不可恢复警告，确认按钮低于所有档位行，防止连点误删。确认只消费一次档号。取消或操作结束后回到选档列表。 |
| `BuildCounters`、`ToggleCounters` | 进入矿场默认展开。在两种工人的数字中间点向下箭头收起，原地点击向上箭头恢复。显隐只影响本次 HUD。 |
| [MineHud.BuildMenu](../../../Assets/Scripts/Mining/UI/MineHud.cs)、[BuildTree](../../../Assets/Scripts/Mining/UI/MineHudResearch.cs) | 由 [MineGame](../../../Assets/Scripts/Mining/MineGame.cs) 提供人数上限、价格、前置和效果。悬停研究节点显示详情弹窗，单击可买节点立即购买一次。 |
| `BuildMenu`、`SaveButton` | 基地主页（`Management`）底部从左到右横排三个纯文字按钮，依次为 `Save` 手动保存（1053）、`Home` 保存并返回选档（1054）、`Quit` 保存并退出（1012）。手动保存用橙色键面，另外两个用象牙白键面。中间按钮加宽，按钮下方显示采矿说明或保存结果。 |
| `BuildSettings` | 显示当前档号，提供音量、角色和矿物大小、静音、粒子与飘字、帧率、抗锯齿、显示器和语言。用 `SetValueWithoutNotify` 回填滑条，防止递归刷新。 |
| `BuildDisplay`、`SetDisplay` | 仅局内创建。显示器编号、主屏标记和分辨率由 `ScreenMine.RefreshDisplay` 回填，切换按钮发出 `SwitchDisplayRequested`。切换失败与存档结果分开显示。 |

## 个人装备与商店

- [MineHudEquipment](../../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 在第一次查看时创建商店和个人页。管理页的 `RefreshNavigation` 在开店前隐藏商店，将研究和设置居中。`ShopOpen` 后，商店入口出现在两者之间。`OpenShop` 再次检查营业资格，返回键回管理页。
- `ShowShelf` 在「工具」和「帽子」间切换，绿色底边标记当前货架。首次开店若没有已研究的高级工具，优先展示帽子。工具按已研究且有正单价的档位上架，按实际行数调整高度，空架提示用 1125。帽子随开店全部上架，五列两行共十款，使用 1139～1148 的名称和 1135 的纯外观说明。
- `RefreshShop(true)` 在开窗、切换货架和成交后刷新余额、同款下一件的报价和空闲数 / 持有数。购满保留末件价。未购买的帽子省略数量，购买后价格和库存各占 40、38 像素。1126、1135 提示同款涨价。入账时复用报价，余额不足或已购满时同时禁用按钮和根图形射线，避免按住期间入账造成松手误购。购买只增加库存，个人页不设购买按钮。详见[装备交易](../mine-trade-system/SKILL.md)。
- 右键或拖起工人时 `OpenEquipment` 记录本人，`FollowWorker` 跟随至最后一次松手采样。工人复工后窗口保持静止。个人页宽 352，工具逐行排列，帽子每行六顶，按实际内容和调色区显隐计算高度。更改尺寸后重新限位并更新回弹。切屏和移动矿车时 `SetCart` 调用 `PlaceEquipment`，在逻辑画布四边保留 8 像素。
- `RefreshEquipment` 显示实穿工具及同职业仍有空闲量的工具。`RefreshHatRack` 展示已戴帽和两种职业共享的可用帽子，保留职业帽供免费换回，仅有职业帽时整区隐藏。当前穿戴的工具行左侧和帽子下方有绿色标记，按钮禁用。工具图标取 `MinePixels.ToolIcon(porter, level)`，帽子图标取 `MinePixels.HatIcon(porter, style)`，职业帽为 0。
- `ScreenMine.BuildHud` 将 `RequestEquipment` 绑定到矿场。`SelectEquipment` 派送成功后关闭个人页并调用 `PulseCart(true)`。在途装备先预留，工人抵达并完成拾取后才换装、退回旧件。期间重新打开本人页面，标题显示 1136「取装中」，所有换装按钮不可用。
- 研究 1702 前，整个 `RGB` 区域隐藏，包含色样、色值、重置与滑杆。解锁后 `RefreshSkin` 在打开、进度变化和滑杆调色时回填。三条轨道分别按红、绿、蓝着色，有效行程各 255，三个整数通道只写当前工人。滑杆用 `SetValueWithoutNotify` 回填。十六进制和数值取 `game.SkinColor` 原值，色样与模型都用 `WorkerRig.DisplaySkin` 避开纯黑色键。1084 重置为白色。

## 交互动效

- 按下时由 `ScreenMine.OnPick` 优先检查 `MineHud.HitTest`。研究、滑杆、车身和角标的按压不得启动工人长按。相反，从矿场拖动工人途经箭头或矿车时，`OnRelease` 直接结束工人手势，不能误开菜单或移车。
- [MineHudButton](../../../Assets/Scripts/Mining/UI/MineHudButton.cs) 继承 UGUI Button。`ActionBar` 返回居中且不拦截射线的 `Face`，图文与边线放在面层。需改 `interactable`、挂手势或另放独立按钮时，使用 `out var button` 取得原路径上的根按钮。选档行的 `Delete` 与 `Face` 同级，坏档也能独立删除。
- `DoStateTransition` 保留原颜色过渡，用 `GTask.WaitFrame` 和未缩放时间在运动期间推进 `Advance`。按下当帧压缩，悬停回弹后恢复原尺寸并抬起一至两个像素。禁用、关页或按住失焦时清除形变。研究卡用 `UseIcon` 单独指定图标，保留固定热区与边框的解锁反馈。
- `Show` 立即停用旧页、新页居中弹出。沿用 `AdvanceCart` 在桌面命中检查前更新面板和角标。面板 0.12 秒达到峰值，0.23 秒复原，宽高增量按画布像素限制。检查 760×560 下研究页关闭按钮初始中心仍在回弹后的按钮内。
- 计数器状态取 `CountersExpanded`，不能从过渡期间的 `activeSelf` 推断。收起或横幅期间继续更新数字，入账与支出的金币翻动遵循特效开关。固定时间采样见 [MineResearchTests.CheckMotion](../../../Assets/Editor/MineResearchTests.cs)。

## 新矿进度与设置

- 正式版管理页 320×354，成就按钮下方是存档操作。`BuildAchievementButton` 显示已达成数量和宝石槽，`OpenAchievements` 延迟创建成就册。播放 [基地横幅和烟花](../mine-achievement-system/SKILL.md) 时暂时隐藏计数器及其箭头，二者结束后恢复，提示本身允许穿透。
- 成就册每次打开时核对进度。未解锁的行只有统一的纯黑奖杯，解锁后才创建矿物图标、名称、条件和状态文字。切换语言重建 HUD 后重新按当前档位显示，反复打开同一成就册不重复创建图文。
- 设置页 360×334，最后一行为语言选择。音量和大小共用 `SettingSlider`，大小中心为 100%，重置独立生效。`BuildSettingRow` 在静音、特效下方创建帧率和抗锯齿两行，标题分别为 1104 和 1107。帧率按 `DesktopOverlay.FrameRates` 排列，抗锯齿按 `DesktopOverlay.AntiAliasingLevels` 排列，1 表示关闭，显示 1011。
- `FrameRateRequested` 与 `AntiAliasingRequested` 交给入口，`SetFrameRate` 和 `SetAntiAliasing` 回填实际档位。`SelectSetting` 用 `Skin.Selected` 和 `Skin.Radio` 区分选中与未选中的圆点，禁用选中项及不支持的档位。语言选择用绿色底边标出当前项。测试 760×560 下两种语言、显示器提示及各档保存提示，确保面板仍在计数器上方。

## 状态与事件

- 只允许读取 `Exists && Readable` 的档位。`SlotChosen(slot, true)` 请求在空档新建，`SlotChosen(slot, false)` 请求继续。`ScreenMine.Enter` 通过 `Create` 复核空档并保存，或通过 `Open` 重新读取旧进度，成功后才切换场景对象。`Show` 离开选档页时取消 `SlotReads`，下次打开重新建立令牌。关闭、返回、重开和失败重试时检查旧任务不会更新新面板或进场。
- `DeleteRequested` 只交给启动入口的 `DeleteSlot`。删除后刷新列表，失败时 `OpenSlots(1043)` 提示重试。新建和继续失败分别使用 1056、1057。确认页用 1049～1052，行内新建、删除、继续依次用 1059～1061。
- `Save` 发出 `SaveRequested`，连续点击只等待一次最终结果。`Home` 发出 `HomeRequested`，`Quit` 调用 `game.Quit()`。两者都要等本局最新快照写入成功后才离开，返回时直接打开选档列表。写入失败时留在本局供重试。启动菜单的 `Exit` 单独使用 `QuitRequested`。
- 主页提示行默认显示采矿说明 1034。手动保存时 `BeginSave` 清空旧提示，`SaveResult` 在写入成功后显示 1055，失败时显示 1056。打开设置或切换语言后，回到主页仍能看到最近的结果。关窗清除已显示的结果并恢复 1034。
- `game.Changed` 经 `ScreenMine.RefreshStatus` 标记待保存并调用 `MineHud.Refresh`。收起的计数器继续接收金币、人数和上限，仅改写发生变化的数字。开窗时回填当前页，招募、研究和零费用预设通过 `ProgressRevision` 通知进度变化。入账时复用两行招募报价，满员和未过门槛时保留按钮状态。设置页只回填有变化的控件。
- `Counters` 的 `Readout` 和 `ToggleCounters` 为同级节点。`CanvasGroup` 只控制前者透明度。箭头在弹动、临时淡化和收起期间都保留原点击区域，拖动取消单击，详见[矿车布局与命中](../mine-cart-system/SKILL.md)。
- 启动和存档文案使用 `UIText` 的 1041～1062。无游戏实例时调用 `TextHandler.Instance.MineText`，档号用 `SlotText` 和 `{Value}` 模板。改文案同步语言与登记两份 Excel 源表及导出文本，见 [多语言指南](../localization-system/SKILL.md)。
- [切换屏幕](../mine-settings-system/SKILL.md) 使用 1063～1068。切换前后沿用同一 HUD。调整布局后核对最小画布下设置页的两个开关互不遮盖，屏幕信息和失败提示完整可见。返回主页后检查三个存档按钮仍在同一行。
- 中英文选择使用 1069～1071，本机偏好 `ScreenMiner.MineEnglish` 跨档共用。`LanguageRequested` 只重建 HUD，继续使用当前矿场、车位、显示器状态及本局存档队列。`RestoreSettings` 回到设置并恢复 `CountersExpanded` 与 `LastSaveResult`，包括尚未保存的空状态。

## 研究树视口

- `BuildTree` 固定 724×398。标题下为 696×326 的 `RectMask2D` 视口，顶部保留缩放和居中。用 [MineResearchMap](../../../Assets/Scripts/Mining/UI/MineResearchMap.cs) 接收节点和空白区域的拖动。`OnBeginDrag` 取消节点点击，`ResearchDragging` 用于桌面捕获，释放、失焦和关闭时复位。
- 滚轮锚点为视口局部鼠标坐标减去矩形中心，加减按钮以中心为锚点。倍率限制为 65%～150%，居中恢复本局 `ResearchStart` 和 100%。`Pan` 按可见图的外接矩形限位，可拖过宽于一屏的空白。调整控件时确认图层外不可点击、拖动不移车、固定区域不缩放。
- [MineResearchPath](../../../Assets/Scripts/Mining/MineResearchPath.cs) 在研究编辑器和游戏里共用 164×56 的卡片边界和正交线路。每级可同时绘制同项上一级与跨项前置。旧档或 GM 进度若绕过隐藏的前置，暂时隐藏该连线。新增分支即使超过五条也应在同一轮完成显现，最小倍率仍无法容纳全组时优先显示一张新卡。
- `RefreshTree` 按 `Visible` 创建或复用卡片及连线，缓存每条分支当前有报价的节点。成交后统一刷新一次树与当前悬停详情，`Reveal` 将新节点纳入视口。入账时 `RefreshResearchPrices` 只在余额跨过报价时更新资格、颜色与弹窗提示，保留手势和解锁动画。矿点进度与目标编号分别显示。文本 1035 用于平移缩放提示，1072～1074 用于矿点编号、完成及居中。等级与购买规则见 [研究系统](../mine-talent-system/SKILL.md)。
- [MineResearchEffects](../../../Assets/Scripts/Mining/UI/MineResearchEffects.cs) 位于 `Graph` 顶层，和卡片共用视口裁剪。`SetView` 按平移与缩放筛选，标记跟随卡片的缩放和透明度。`Gray` 按需从普通和装备图集复制灰度切片，用 `overrideSprite` 显示，销毁 HUD 时仅释放副本。
- `StyleNode` 用灰底配灰图标、金边配上箭头、薄荷绿底配勾章区分暂不可买、可买与已完成。悬停只加四个金角。金箭头错峰轻跳，刚够钱时 `Hint` 触发一次扩环与闪星。完成后的可见勾章每 4.4 秒轮流闪光。关窗取消等待，重开不补播达标提示。
- [MineResearchPress](../../../Assets/Scripts/Mining/UI/MineResearchPress.cs) 监听悬停和同卡按压，拖动和滚轮交给视口。标题栏 1105 提示悬停与单击。`ShowResearchPopup` 高亮当前卡片，展示效果、价格、下一矿点和状态。已完成或余额不足时也能查看。全树复用 336×104 的 `ResearchPopup`，与 `Graph` 同级，图文不拦截射线。`PlacePopup` 根据卡片位置在上下两侧择一展示，缩放和视口跟随时重新限位。
- `TakeClick` 只消费一次有效的同卡点击，按下与松手都满足资格才购买。可购买时弹窗显示 1106。移出、拖动、缩放或居中调用 `CancelPress`。拖动时收起弹窗，松手后按指针下的卡片恢复。关窗和失焦通过 `ResetInput` 解除捕获并清除按压、悬停和弹窗。
- `Reveal` 只在有新分支且范围越界时移动视口，按边界修正最小偏移，空间不足时缩小。使用 `GTask.WaitFrame` 和未缩放时间推进，视角跟随用时 0.29 秒。按下卡片、拖动、滚轮、加减按钮或居中都会停止跟随，保留卡片动画。
- `DrawUnlock` 先沿同项上一级和跨项前置的可见线路播放流光，暂时隐藏成交卡的详情。流光抵达后用 0.64 秒播放回弹、扫光、扩环、星屑与完成盖章，向外展开连线并错峰淡入新卡。无前置直接回弹，未补齐的矿级不盖章。关闭特效直接定位并显示最终状态。连续购买或关窗时 `FinishReveal` 恢复尺寸、颜色、透明度与点击。

`TalentIcons` 末尾对应盾牌、靶心、沙漏、商店金币和肤色调节的矿工头像。`ResearchIcon` 给矿镐、手套卡片和弹窗提供同档模型图标。商店和肤色调节是单次研究，隐藏等级。1075～1080 提供新分支名称和效果。任一休息研究满级后，另一分支的下一张卡片显示 1081，弹窗显示 1082，隐藏价格且不可购买。

## 开发版管理页

- 编辑器和开发包的管理页为 320×398，在成就与存档操作之间增加 [GM 入口](../mine-gm-system/SKILL.md)，存档按钮和提示行随面板底边移动。
- `OpenGm` 在已选档时延迟创建。可见时复用计数器的余额文本，`RefreshGm` 在开窗或进度变化后检查预设完成状态。保持其他页的返回和关闭逻辑。

## 验证

先编译并检查语言表键值。可用 [MineSaveTests.Run](../../../Assets/Editor/MineSaveTests.cs) 在编辑态隔离目录检查存档读取、回退和删除。按 [项目规则](../../../CLAUDE.md) 由用户手动 Play，检查空档新建、已有档继续、坏档只可删除、取消删除、三槽隔离、余额不足及满级状态、保存反馈与返回后的界面清理。删除测试只使用可舍弃的测试档。
