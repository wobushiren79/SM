---
name: mine-hud-system
description: 创建、修改或排查 ScreenMiner 矿场 HUD 时使用。触发场景包括启动小菜单、三槽选档、坏档保护、删除确认、计数器显隐、成就册与庆祝、大小设置、招募价格、研究树平移缩放和解锁动画、语言切换、手动帧率、设置和保存结果提示。
watched_files:
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
  - Assets/Scripts/Mining/UI/MineHudGm.cs
  - Assets/Scripts/Mining/UI/MineHudAchievements.cs
  - Assets/Scripts/Mining/UI/MineFireworks.cs
  - Assets/Scripts/Mining/UI/MineHudResearch.cs
  - Assets/Scripts/Mining/UI/MineResearchMap.cs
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
| `Initialize`、`ToggleMenu` | 112×72 的满载矿车与 18×18 的菜单角标分别绑定同一个开关。车身按精灵透明度命中，留空处允许穿透。 |
| [MineHud.BuildStart](../../../Assets/Scripts/Mining/UI/MineHudStart.cs) | 首次启动 `game == null`，HUD 只显示矿车和启动菜单。菜单保留开始游戏与退出，点击开始游戏打开统一列表。 |
| `OpenSlots`、`ApplyPreviews`、`Choose` | 档号从 1 开始。打开列表先禁用旧行并隐藏删除按钮，后台 [MineSaveService.Inspect](../../../Assets/Scripts/Mining/MineServices.cs) 取得时间、金币及人数。同批预览未完成时复用任务。点击可读行直接继续，空行新建，损坏行禁用进场。选择后锁定三行和全部删除按钮，交给 `Enter` 复核。 |
| `AskDelete`、`ConfirmDelete` | 仅非空行显示独立删除按钮，损坏档也可删除。确认页必须显示档号和不可恢复警告，确认按钮低于所有档位行，防止连点误删。确认只消费一次档号。取消或操作结束后回到选档列表。 |
| `BuildCounters`、`ToggleCounters` | 进入矿场默认展开。在两种工人的数字中间点向下箭头收起，原地点击向上箭头恢复。显隐只影响本次 HUD。 |
| [MineHud.BuildMenu](../../../Assets/Scripts/Mining/UI/MineHud.cs)、[BuildTree](../../../Assets/Scripts/Mining/UI/MineHudResearch.cs) | 由 [MineGame](../../../Assets/Scripts/Mining/MineGame.cs) 提供人数上限、价格、前置和效果。首次点选预览，再点同一节点、长按松开或点击固定底栏按钮均可购买。 |
| `BuildSettings` | 显示当前档号，提供音量、角色和矿物大小、静音、粒子与飘字、帧率、显示器、语言、手动保存、保存并返回选档及保存并退出。用 `SetValueWithoutNotify` 回填滑条，防止递归刷新。 |
| `BuildDisplay`、`SetDisplay` | 仅局内创建。显示器编号、主屏标记和分辨率由 `ScreenMine.RefreshDisplay` 回填，切换按钮发出 `SwitchDisplayRequested`。切换失败与存档结果分开显示。 |

## 新矿进度与设置

- 正式版管理页 320×334。`BuildAchievementButton` 显示已达成数量，`OpenAchievements` 延迟创建成就册。播放 [基地横幅和烟花](../mine-achievement-system/SKILL.md) 时暂时隐藏计数器及其箭头，二者结束后恢复，提示本身允许穿透。
- 成就册每次打开时核对进度。未解锁的行只有统一的纯黑奖杯，解锁后才创建矿物图标、名称、条件和状态文字。切换语言重建 HUD 后重新按当前档位显示，反复打开同一成就册不重复创建图文。
- 设置页 360×398。`BuildFrameRates` 在静音、特效下方用 1104 显示标题，按照 `DesktopOverlay.FrameRates` 排列六个数字按钮。`FrameRateRequested` 交给入口，`SetFrameRate` 回填选中底色、亮线和禁用状态。音量和大小共用 `SettingSlider`，大小中心为 100%，重置独立生效。测试 760×560 下两种语言及各档保存提示。

## 状态与事件

- 只允许读取 `Exists && Readable` 的档位。`SlotChosen(slot, true)` 请求在空档新建，`SlotChosen(slot, false)` 请求继续。`ScreenMine.Enter` 通过 `Create` 复核空档并保存，或通过 `Open` 重新读取旧进度，成功后才切换场景对象。`Show` 离开选档页时取消 `SlotReads`，下次打开重新建立令牌。关闭、返回、重开和失败重试时检查旧任务不会更新新面板或进场。
- `DeleteRequested` 只交给启动入口的 `DeleteSlot`。删除后刷新列表，失败时 `OpenSlots(1043)` 提示重试。新建和继续失败分别使用 1056、1057。确认页用 1049～1052，行内新建、删除、继续依次用 1059～1061。
- `SaveRequested` 请求手动保存，`BeginSave` 清除旧提示，连续点击只等待一次最终结果，确认写入成功后才调用 `SaveResult(true)`。`HomeRequested` 和局内 `game.Quit()` 都要等本局最新快照写入成功后才离开，失败时调用 `SaveResult(false)` 并留在当前局供重试。启动菜单退出使用 `QuitRequested`。
- `game.Changed` 经 `ScreenMine.RefreshStatus` 标记待保存并调用 `MineHud.Refresh`。收起的计数器继续接收金币、人数和上限，仅改写发生变化的数字。开窗时回填当前页，招募、研究和零费用预设通过 `ProgressRevision` 通知进度变化。入账时复用两行招募报价，满员和未过门槛时保留按钮状态。设置页只回填有变化的控件。
- `Counters` 的 `Readout` 和 `ToggleCounters` 为同级节点。`CanvasGroup` 只控制前者透明度。箭头在弹动、临时淡化和收起期间都保留原点击区域，拖动取消单击，详见[矿车布局与命中](../mine-cart-system/SKILL.md)。
- 启动和存档文案使用 `UIText` 的 1041～1062。无游戏实例时调用 `TextHandler.Instance.MineText`，档号用 `SlotText` 和 `{Value}` 模板。改文案同步语言与登记两份 Excel 源表及导出文本，见 [多语言指南](../localization-system/SKILL.md)。
- [切换屏幕](../mine-settings-system/SKILL.md) 使用 1063～1068。切换前后沿用同一 HUD。调整布局后核对最小画布下两个开关互不遮盖，屏幕信息、失败提示、保存和退出按钮都完整可见。
- 中英文选择使用 1069～1071，本机偏好 `ScreenMiner.MineEnglish` 跨档共用。`LanguageRequested` 只重建 HUD，继续使用当前矿场、车位、显示器状态及本局存档队列。`RestoreSettings` 回到设置并恢复 `CountersExpanded` 与 `LastSaveResult`，包括尚未保存的空状态。

## 研究树视口

- `BuildTree` 固定 724×398，`RectMask2D` 只裁剪 696×248 的图层，保留顶部缩放、居中和底栏预览。用 [MineResearchMap](../../../Assets/Scripts/Mining/UI/MineResearchMap.cs) 接收节点和空白区域的拖动。`OnBeginDrag` 取消节点点击，`ResearchDragging` 用于桌面捕获，释放、失焦和关闭时复位。
- 滚轮锚点为视口局部鼠标坐标减去矩形中心，加减按钮以中心为锚点。倍率限制为 65%～150%，居中恢复根节点和 100%。`Pan` 保留至少一个可点节点。调整控件时确认图层外不可点击、拖动不移车、固定区域不缩放。
- `RefreshTree` 按 `Visible` 创建或复用卡片及连线，缓存每条分支当前有报价的节点。购买后选好下一目标再刷新一次，`Reveal` 将新节点纳入视口。`RefreshSelection` 单独处理选中与长按预览。入账时 `RefreshResearchPrices` 只在余额跨过报价时更新资格、颜色与当前底栏，保留手势和解锁动画。矿点进度与目标编号分别显示。文本 1035 用于操作提示，1072～1074 用于矿点编号、完成及居中。等级与购买规则见 [研究系统](../mine-talent-system/SKILL.md)。

- [MineResearchPress](../../../Assets/Scripts/Mining/UI/MineResearchPress.cs) 不接管拖动和滚轮。按下记录资格，`TakeClick` 只消费有效的同卡按钮点击。再次短按无两次点击的间隔限制。以未缩放时间计，按住 0.18 秒后显示底边进度和临时预览，0.4 秒满后在标题栏将 1105 换为 1106。看到进度后提前松开只预览，满后松开只购买一次。
- 移出、拖动、缩放或居中调用 `CancelPress`，丢弃迟到的点击。关窗和失焦通过 `ResetInput` 同时清除手动点选记录 `Armed`，重新打开只保留底栏预览。自动选择使用浅色边框，玩家点选和长按使用金色边框。
- `Reveal` 只在有新分支且范围越界时移动视口，按边界修正最小偏移，空间不足时缩小。使用 `GTask.WaitFrame` 和未缩放时间推进 0.58 秒，前半程完成视角跟随。按下卡片、拖动、滚轮、加减按钮或居中都会停止跟随，保留卡片动画。
- `DrawUnlock` 使购买卡片回弹并点亮连线，新卡片由中心淡入，完全显现后才接收点击。四枚像素星光复用图元，遵循特效开关。关闭面板或再次购买时调用 `FinishReveal`，取消上一轮并恢复线段、卡片大小、颜色、透明度和点击状态。检查动画期间入账、缩放和重开面板。

`TalentIcons` 末尾对应盾牌、靶心、沙漏。1075～1080 提供新分支名称和效果。任一休息研究满级后，另一分支的下一张卡片显示 1081，底栏显示 1082，隐藏价格且不可购买。

## 开发版管理页

- 编辑器和开发包的管理页高度为 384，成就下方增加 [GM 入口](../mine-gm-system/SKILL.md)，底部操作提示随面板底边移动。正式版高度仍为 334。
- `OpenGm` 在已选档时延迟创建。可见时复用计数器的余额文本，`RefreshGm` 在开窗或进度变化后检查预设完成状态。保持其他页的返回和关闭逻辑。

## 验证

先编译并检查语言表键值。可用 [MineSaveTests.Run](../../../Assets/Editor/MineSaveTests.cs) 在编辑态隔离目录检查存档读取、回退和删除。按 [项目规则](../../../CLAUDE.md) 由用户手动 Play，检查空档新建、已有档继续、坏档只可删除、取消删除、三槽隔离、余额不足及满级状态、保存反馈与返回后的界面清理。删除测试只使用可舍弃的测试档。
