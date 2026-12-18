---
name: mine-hud-system
description: 创建、修改或排查 ScreenMiner 矿场 HUD 时使用。触发场景包括启动小菜单、三槽选档、坏档保护、删除确认、计数器显隐、成就册与庆祝、大小设置、个人装备、模型图标、RGB 调色、商店、招募价格、研究树平移缩放和解锁动画、语言切换、手动帧率、抗锯齿、基地主页的保存与退出、保存结果提示。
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

# 桌面矿场 HUD

## 界面生命周期

[ScreenMine.BuildHud](../../../Assets/Scripts/Mining/ScreenMine.cs) 在启动、进入矿场及返回时重建界面。先设置 `ActiveSlot`，再调用 `Initialize(game, pixels, font)` 和 `SetCart`，最后订阅操作事件。延迟销毁旧界面前先停用它，避免两个界面同时收到点击。

编辑器和开发包中，`ScreenMine.AlignPerformance` 通过 `AddComponentEX` 在矿场画布上复用 [MinePerformanceOverlay](../../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)。组件随画布启停框架的 `PerformanceUtil` 采样，通过 `OnGUI` 显示单个实际 FPS。窗口穿透仍由局部 `HitTest` 等条件决定。切换语言、返回选档再进场时检查画布上只有一份性能数据。正式包剔除此组件。

| 修改位置 | 行为与约束 |
| --- | --- |
| `Initialize`、`ToggleMenu` | 112×72 的矿车与 18×18 的菜单角标共用开关。`ScreenMine` 在重建与收货时更新同一张矿车图，车身和最近七块矿石按当前精灵透明度命中。 |
| [MineHud.BuildStart](../../../Assets/Scripts/Mining/UI/MineHudStart.cs) | 首次启动 `game == null`，HUD 只显示矿车和启动菜单。菜单保留开始游戏与退出，点击开始游戏打开统一列表。 |
| `OpenSlots`、`ApplyPreviews`、`Choose` | 档号从 1 开始。打开列表先禁用旧行并隐藏删除按钮，后台 [MineSaveService.Inspect](../../../Assets/Scripts/Mining/MineServices.cs) 取得时间、金币及人数。同批预览未完成时复用任务。点击可读行直接继续，空行新建，损坏行禁用进场。选择后锁定三行和全部删除按钮，交给 `Enter` 复核。 |
| `AskDelete`、`ConfirmDelete` | 仅非空行显示独立删除按钮，损坏档也可删除。确认页必须显示档号和不可恢复警告，确认按钮低于所有档位行，防止连点误删。确认只消费一次档号。取消或操作结束后回到选档列表。 |
| `BuildCounters`、`ToggleCounters` | 进入矿场默认展开。在两种工人的数字中间点向下箭头收起，原地点击向上箭头恢复。显隐只影响本次 HUD。 |
| [MineHud.BuildMenu](../../../Assets/Scripts/Mining/UI/MineHud.cs)、[BuildTree](../../../Assets/Scripts/Mining/UI/MineHudResearch.cs) | 由 [MineGame](../../../Assets/Scripts/Mining/MineGame.cs) 提供人数上限、价格、前置和效果。首次点选预览，再点同一节点、长按松开或点击固定底栏按钮均可购买。 |
| `BuildMenu`、`SaveButton` | 基地主页（`Management`）底部从左到右横排三个纯文字按钮，依次为 `Save` 手动保存（1053）、`Home` 保存并返回选档（1054）、`Quit` 保存并退出（1012）。中间按钮加宽，按钮下方显示采矿说明或保存结果。 |
| `BuildSettings` | 显示当前档号，提供音量、角色和矿物大小、静音、粒子与飘字、帧率、抗锯齿、显示器和语言。用 `SetValueWithoutNotify` 回填滑条，防止递归刷新。 |
| `BuildDisplay`、`SetDisplay` | 仅局内创建。显示器编号、主屏标记和分辨率由 `ScreenMine.RefreshDisplay` 回填，切换按钮发出 `SwitchDisplayRequested`。切换失败与存档结果分开显示。 |

## 个人装备与商店

- [MineHudEquipment](../../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 复用同一套面板、按钮、余额和本地化模板。管理页并排放研究、商店与设置。只在第一次查看时创建各页。商店以车位为基准，个人页在工人身旁显示。
- `OpenEquipment` 按职业和序号选择工人，`FollowWorker` 跟随拖动直至最后一次松手采样。工人复工后窗口保持静止。切屏和移动矿车时 `SetCart` 为个人页调用 `PlaceEquipment`，在逻辑画布四边保留 8 像素。352 宽的面板未解锁时高 322，展开 RGB 后高 404。更改尺寸后重新限位并更新回弹。
- `RefreshSkin` 在打开、进度变化和滑杆调色时回填色样。未解锁显示 1132。`BuildChannel` 复用 `BuildSlider`，每条轨道长 255，三个整数通道只写当前工人。滑杆用 `SetValueWithoutNotify` 回填。十六进制和数值取 `game.SkinColor` 原值，色样与模型都用 `WorkerRig.DisplaySkin` 避开纯黑色键。1084 重置为白色。
- `MinePixels.ToolIcon(porter, level)` 为装备页、已上架商品和工具研究共用的 32 像素缩略图。标题跟随实际穿戴，职业切换后更新所有档位，研究和购买不改变穿戴。
- `RefreshEquipment` 按穿戴、可用、未研究、未开店与已售状态显示操作。没有空闲件时点可售行打开商店，购买只增加库存，返回后再切换。商店的返回按钮按来源恢复管理页或同一位工人的装备页。
- `RefreshShop` 仅列出已研究且有正单价的高级工具，显示空闲数、总持有数、单价和余额。表格按行数伸缩。余额变化时复用价格，禁用购买按钮的根图形同时关闭射线，确保按住期间来钱不会在松手时自动成交。详见[装备交易](../mine-trade-system/SKILL.md)。

## 交互动效

- 按下时由 `ScreenMine.OnPick` 优先检查 `MineHud.HitTest`。研究、滑杆、车身和角标的按压不得启动工人长按。相反，从矿场拖动工人途经箭头或矿车时，`OnRelease` 直接结束工人手势，不能误开菜单或移车。
- [MineHudButton](../../../Assets/Scripts/Mining/UI/MineHudButton.cs) 继承 UGUI Button。`ActionBar` 返回居中且不拦截射线的 `Face`，图文与边线放在面层。需改 `interactable`、挂手势或另放独立按钮时，使用 `out var button` 取得原路径上的根按钮。选档行的 `Delete` 与 `Face` 同级，坏档也能独立删除。
- `DoStateTransition` 保留原颜色过渡，用 `GTask.WaitFrame` 和未缩放时间在运动期间推进 `Advance`。按下当帧压缩，悬停回弹后恢复原尺寸并抬起一至两个像素。禁用、关页或按住失焦时清除形变。研究卡用 `UseIcon` 单独指定图标，避免改变长按进度和购买边框。
- `Show` 立即停用旧页、新页居中弹出。沿用 `AdvanceCart` 在桌面命中检查前更新面板和角标。面板 0.12 秒达到峰值，0.23 秒复原，宽高增量按画布像素限制。检查 760×560 下研究页关闭按钮初始中心仍在回弹后的按钮内。
- 计数器状态取 `CountersExpanded`，不能从过渡期间的 `activeSelf` 推断。收起或横幅期间继续更新数字，入账与支出的金币翻动遵循特效开关。固定时间采样见 [MineResearchTests.CheckMotion](../../../Assets/Editor/MineResearchTests.cs)。

## 新矿进度与设置

- 正式版管理页 320×354，成就按钮下方是存档操作。`BuildAchievementButton` 显示已达成数量，`OpenAchievements` 延迟创建成就册。播放 [基地横幅和烟花](../mine-achievement-system/SKILL.md) 时暂时隐藏计数器及其箭头，二者结束后恢复，提示本身允许穿透。
- 成就册每次打开时核对进度。未解锁的行只有统一的纯黑奖杯，解锁后才创建矿物图标、名称、条件和状态文字。切换语言重建 HUD 后重新按当前档位显示，反复打开同一成就册不重复创建图文。
- 设置页 360×334，最后一行为语言选择。音量和大小共用 `SettingSlider`，大小中心为 100%，重置独立生效。`BuildSettingRow` 在静音、特效下方创建帧率和抗锯齿两行，标题分别为 1104 和 1107。帧率按 `DesktopOverlay.FrameRates` 排列，抗锯齿按 `DesktopOverlay.AntiAliasingLevels` 排列，1 表示关闭，显示 1011。
- `FrameRateRequested` 与 `AntiAliasingRequested` 交给入口，`SetFrameRate` 和 `SetAntiAliasing` 回填实际档位。`SelectSetting` 给选中项加亮线，禁用选中项及不支持的档位。测试 760×560 下两种语言、显示器提示及各档保存提示，确保面板仍在计数器上方。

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

- `BuildTree` 固定 724×398，`RectMask2D` 只裁剪 696×248 的图层，保留顶部缩放、居中和底栏预览。用 [MineResearchMap](../../../Assets/Scripts/Mining/UI/MineResearchMap.cs) 接收节点和空白区域的拖动。`OnBeginDrag` 取消节点点击，`ResearchDragging` 用于桌面捕获，释放、失焦和关闭时复位。
- 滚轮锚点为视口局部鼠标坐标减去矩形中心，加减按钮以中心为锚点。倍率限制为 65%～150%，居中恢复本局 `ResearchStart` 和 100%。`Pan` 按可见图的外接矩形限位，可拖过宽于一屏的空白。调整控件时确认图层外不可点击、拖动不移车、固定区域不缩放。
- [MineResearchPath](../../../Assets/Scripts/Mining/MineResearchPath.cs) 在研究编辑器和游戏里共用 164×56 的卡片边界和正交线路。每级可同时绘制同项上一级与跨项前置。旧档或 GM 进度若绕过隐藏的前置，暂时隐藏该连线。新增分支即使超过五条也应在同一轮完成显现，最小倍率仍无法容纳全组时优先显示一张新卡。
- `RefreshTree` 按 `Visible` 创建或复用卡片及连线，缓存每条分支当前有报价的节点。购买后选好下一目标再刷新一次，`Reveal` 将新节点纳入视口。`RefreshSelection` 单独处理选中与长按预览。入账时 `RefreshResearchPrices` 只在余额跨过报价时更新资格、颜色与当前底栏，保留手势和解锁动画。矿点进度与目标编号分别显示。文本 1035 用于操作提示，1072～1074 用于矿点编号、完成及居中。等级与购买规则见 [研究系统](../mine-talent-system/SKILL.md)。

- [MineResearchPress](../../../Assets/Scripts/Mining/UI/MineResearchPress.cs) 不接管拖动和滚轮。按下记录资格，`TakeClick` 只消费有效的同卡按钮点击。再次短按无两次点击的间隔限制。以未缩放时间计，按住 0.18 秒后显示底边进度和临时预览，0.4 秒满后在标题栏将 1105 换为 1106。看到进度后提前松开只预览，满后松开只购买一次。
- 移出、拖动、缩放或居中调用 `CancelPress`，丢弃迟到的点击。关窗和失焦通过 `ResetInput` 同时清除手动点选记录 `Armed`，重新打开只保留底栏预览。自动选择使用浅色边框，玩家点选和长按使用金色边框。
- `Reveal` 只在有新分支且范围越界时移动视口，按边界修正最小偏移，空间不足时缩小。使用 `GTask.WaitFrame` 和未缩放时间推进 0.58 秒，前半程完成视角跟随。按下卡片、拖动、滚轮、加减按钮或居中都会停止跟随，保留卡片动画。
- `DrawUnlock` 使购买卡片回弹并点亮连线，新卡片由中心淡入，完全显现后才接收点击。四枚像素星光复用图元，遵循特效开关。关闭面板或再次购买时调用 `FinishReveal`，取消上一轮并恢复线段、卡片大小、颜色、透明度和点击状态。检查动画期间入账、缩放和重开面板。

`TalentIcons` 末尾对应盾牌、靶心、沙漏、商店金币和肤色调节的矿工头像。`ResearchIcon` 给矿镐、手套卡片和底栏提供同档模型图标。商店和肤色调节是单次研究，隐藏等级。1075～1080 提供新分支名称和效果。任一休息研究满级后，另一分支的下一张卡片显示 1081，底栏显示 1082，隐藏价格且不可购买。

## 开发版管理页

- 编辑器和开发包的管理页为 320×398，在成就与存档操作之间增加 [GM 入口](../mine-gm-system/SKILL.md)，存档按钮和提示行随面板底边移动。
- `OpenGm` 在已选档时延迟创建。可见时复用计数器的余额文本，`RefreshGm` 在开窗或进度变化后检查预设完成状态。保持其他页的返回和关闭逻辑。

## 验证

先编译并检查语言表键值。可用 [MineSaveTests.Run](../../../Assets/Editor/MineSaveTests.cs) 在编辑态隔离目录检查存档读取、回退和删除。按 [项目规则](../../../CLAUDE.md) 由用户手动 Play，检查空档新建、已有档继续、坏档只可删除、取消删除、三槽隔离、余额不足及满级状态、保存反馈与返回后的界面清理。删除测试只使用可舍弃的测试档。
