---
name: mine-tests-system
description: 新增或运行矿场编辑态回归测试，排查研究、侧墙上下攀爬、散矿随机重叠、落地弹跳、员工出场、拾取回抛、重复投递、收益、丢档和挂机模拟异常。涉及 MineRulesTests.cs 的相关变更时使用。
watched_files:
  - Assets/Editor/MineRulesTests.cs
  - Assets/Editor/MineAchievementTests.cs
  - Assets/Editor/MineGmTests.cs
  - Assets/Editor/MineSaveTests.cs
  - Assets/Editor/MineChunkGraphicTests.cs
  - Assets/Editor/MineSparkGraphicTests.cs
  - Assets/Editor/MineWorkerTests.cs
  - Assets/Editor/MineRenderTests.cs
  - Assets/Editor/MineResearchTests.cs
---

# 矿场规则与存档回归测试维护

## 源码与数据

[MineRulesTests.cs](../../../Assets/Editor/MineRulesTests.cs) · [MineSaveTests.cs](../../../Assets/Editor/MineSaveTests.cs)

## 修改步骤

1. 先检查 Unity MCP 实例与编辑器状态，确保在 ScreenMiner 且未处于 Play。刷新代码后核对 Console 和 `Assembly-CSharp-Editor` 已包含入口。
2. 执行 `MineRulesTests.Run()`，当前 32 组。测试使用固定种子，临时设置 `MineStepInfoCfg` 缓存并在 finally 还原。新增场景应验证可重复的行为，例如预订释放与余额变化，不能只检查无异常。
3. 执行 `MineSaveTests.Run()`。每次使用工程 Temp 下唯一目录并注入 `StoragePath`，所有 `Inspect` 调用传同一目录。异常和正常返回都要清理此次文件。
4. 长时模拟按分钟统计 `Hit`、`Collected` 和 `CountStock`。核对挖出量减去库存和过期量 `ExpiredCount` 后乘单价等于实际入账。修改移速或掉落分布时不要用固定产量替代守恒断言。
5. `SwitchDisplays` 使用模拟的左侧竖屏、主屏和上方同尺寸副屏，覆盖多位编号排序、循环、断开回退、屏幕为空、回抛途中切屏及入账。出场中两次调用 `Resize`，分别核对相位和发射次数不变，最后检查全员落地未越界。真实屏幕只读枚举和用户独立版验证见 [桌面窗口指南](../mine-desktop-system/SKILL.md)。

## 出场与拾取

- `LaunchCrew` 在首次 `Advance` 前订阅 `WorkerLaunched`。检查每人通知一次，从右侧抛出首人后把矿车移到左侧。已离车的员工沿原轨迹翻滚，仍在 `Waiting` 的员工从最新车位抛出。检查 `Eject → Roll → Rise` 的相位和脚底高度，出场期间不能预订。
- `WaitForCrew` 按 `Entering` 状态限步推进，再留一帧给分配逻辑。验搬运预订时，把测试矿块放在远离出场落点的位置。验升级和招募时，用 `UpgradeAndHire` 核对原员工与目标的引用，只允许新员工加入队列。
- `ClickAndCollect`、`BounceBeforePickup` 和 `ScatterSides` 共用 `DeliverByClick`。点击最前一块后，该对象从当前位置转为 `Flying`，立即释放落点或地面分区。原位置可能仍有其他矿，只在单块场景检查原处不能重复拾取。按该块 `Duration` 采样弧线，途中移动矿车，核对 `Collected` 的次数、金额及实时车斗坐标。
- `ClearCounters` 在车位靠左和靠右时分别测试四个距离。地面回抛要有明显弧顶，在计数器覆盖区域内矿块顶部低于面板下沿，抵达后金额正确。调整矿块尺寸或面板位置时一起核对。
- `CarryAndThrow` 对分散、完全同位的两块异级矿分别调用 `VerifyCargo`。抢先拾取应同时解除 `Owner` 与 `Reserved`，保留另一名搬运工的预订。`VerifyRestart` 核对另一局从空场和空手排队开始，原局在途货物仍可交付，余额不提前增加。

## 散矿落点、层级与旧档

- `CompactStock` 在当前矿场布置 9020 块未售矿，核对跨车位两侧各显示 12 块。移车后被盖住的预订矿仍有活跃对象，取走前景后按层级补位。检查切屏、缩放后全部落点与矿级。用 `StockCount` 核对库存，`Chunks.Count` 只计活跃对象。
- `FreeDropLayout` 用 `CheckGroundSearch` 对照全量倒序拾取，核对三档倍率、移车切屏、悬停、点击目标和布局版本。`CheckDropVisibility` 检查子步提前刷新、被遮住的预订解除以及前景等长替换。`EmergeVeins` 覆盖冒出峰值的边缘命中。
- `GroundExpiry` 检查落稳计时、60 秒首帧禁止点击和预订、1 秒淡出、消失无入账及临界拾取。`ReservedExpiry` 检查超时预订的搬运、解锁和点击穿过同位淡出矿时的人工抢收。`HiddenExpiry` 检查移车、重排和重新露出的剩余时间。
- `DenseStock` 在 12000 块密集散矿下测试缩放往返、单次交付与批量过期。`RestartEmpty` 覆盖遮挡、预订和回抛期间重开，原局状态保持。

- `ScatterSides` 在三边各抽样 32 个固定种子，每次从同一位置连挖两批，每批五块。检查顶部向下、侧面向内上抛、空中预订、落稳和索引。按实际横坐标排除固定等距排列，检查不同掉落序号的分布区间相交，同批和跨批都能出现小于矿块宽度 35% 的非零间距。
- `FreeDropLayout` 在同种子下分别向空地和已落矿区域投放，确认每个落点都可重复使用。`CheckPositions` 核对全局与分区索引，再对排序后的横坐标逐项比较。缩放和切屏往返不吸附网格。矿车跨过时暂移 168 像素，移回后复位。
- `CheckDropVisibility` 用 760 宽画布和居中车位，验证左侧 290 与右侧 468 的十二块同时显示。另将两块放在 100 和 112，点击 100 要取到正中的一块。`CheckDropOrder` 先收走远处矿，再往返缩放，同位的紫晶仍应盖在煤矿上，点击一次只取紫晶。
- 需要精确布置矿块时调用编辑器专用 `PlaceGroundForTest(tier, x)`，位置为画布横坐标，批量布置后用 `Surface()` 刷新前景。旧 JSON 兼容性由 `MineSaveTests` 检查。

## 矿脉独立随机与重叠

- `RandomVeins` 抽样 96 个固定种子，分别记录开局各序号、扩容与重生能否取到左、顶、右三边，检查开局同边及各阶段出现自然重叠。保留安全边界，不要求同一局三边齐全。
- `OverlapVeins` 在每条边分别安排两处同位矿脉。核对各派一人、点击只伤前矿、未露出部分能点到后矿、前景散矿优先、独立掉落及重生。
- 依赖指定墙面、相对路径或可见命中区域的用例先调用 `ArrangeEdges`。保持生产代码的随机生成规则，避免假定某个种子必然在指定位置生成。

## 矿点冒出和比例

- `SizeAndHits` 通过 `SizeChanged` 驱动 `SetSize`，核对三边触边命中、50%～150% 倍率、矿场隔离、下落中位置、两跳与在途重开。`ScaleDuringWork` 核对最窄画布上的翻滚、侧挖、双向预订与按身高点击唤醒。
- `EmergeVeins` 核对默认 4/5 比例下工人高度 49.6、矿脉 41.6×35.2、矿块边长 19.2 和落地中心高度 11.6。三边均测试横向边界内外 0.1 像素的命中，并验证冒出、火花原点、回落、扩容、切屏和破碎后的再生。开采完整矿面的用例先推进 `MineWorld.EmergeTime`。
- `LaunchCrew` 用首个翻滚帧的相位还原着地点，检查实际滚动行程 84 像素。`ClearCounters` 在 50%、100%、150% 下核对拾取半径和回抛避让，`FillGloves` 用五块非等距且部分同位的散矿验证装满手套。默认首跳相对地面约 8.9 像素。`DenseStock` 反复缩放密集库存，检查落点和双向索引。
- 图层顺序另外通过编辑态独立预览检查，覆盖新建、复用、慢帧火花以及左右墙取镐。用户手动 Play 观察运动连续性。

## 攀爬、落地与研究

- `GroundStride` 内的 `CheckPorterHeading` 在 15、30、60 FPS 的标准帧时长上交替增减 0.15 毫秒。左右两端分别检查走向待命点、预订矿和抱矿返程，逐帧核对真实位移、预订、负载、姿态与朝向。只用固定帧时长会漏掉极短子步导致的转身。
- `DescendWalls` 在三档尺寸和初始、满级移速下改变左右墙目标高度，检查朝向、位移、下爬相位、原路返回的抓点及任务保持。`BounceBeforePickup` 核对两次弹跳、切屏、抢先拾取和落稳后的搬运。按屏宽与实际速度预留往返时长。
- [MineAchievementTests.Verify](../../../Assets/Editor/MineAchievementTests.cs) 由规则入口在 `ResearchProgress` 后调用，验证首次研究解锁、扩容不重复颁发、旧档成就与尺寸事件顺序。
- 另运行 `MineAchievementTests.Run()`，检查未解锁项只有纯黑奖杯且无文字，解锁后显示完整图文，覆盖再次打开、读档与横幅播放期间批量解锁。
- [MineGmTests.Verify](../../../Assets/Editor/MineGmTests.cs) 在成就用例之后检查金币上限、单独满编、全成就、一键最强、重复指令与库存保留，并核对两职员工完整出场。
- `ResearchProgress` 覆盖中心揭示、越级拒绝、单点扣费、重生、混合等级、扩容补升及旧版进度。`UpgradeAndHire` 升矿按在场矿点数循环，核对每次的耐久与花费。
- [MineResearchTests.Run()](../../../Assets/Editor/MineResearchTests.cs) 单独创建预览场景，使用真实 HUD 按钮和内存档。按固定时刻采样 0.3 秒中途松开和 0.5 秒长按，检查松手前不扣款、移出与拖动取消、缩放、失焦与关窗的输入清理、余额不足及按住期间入账。核对余额跨过报价时按钮恢复可用且不误购，解锁动画、折叠计数、招募、设置提示与 GM 零费预设保持正确。核对自动选中后首击仅预览、同级矿点逐次购买、底栏操作及可见时视口不动。编辑态显式调用输入清理，不覆盖系统派发和真实帧率下的鼠标操作。
- `MineSaveTests` 验证缺少 `oreTiers` 的旧档兼容、三槽逐点矿级和车位、主备恢复。`CheckWorldSave` 比较空场与 10 万块未售矿的实际主档，地面、手持和空中矿块不写入，保存时不清场，重开时不发钱。`CheckLargeLegacy` 另用 10 万条旧记录检查数组后面的字段、读取前后的余额与备份轮换。系统滚轮、语言切换和真实帧率仍需用户运行验证。

## 员工停工回归

- `PauseResearch` 从旧八项数组迁移，检查第 9～10 组招募、三种新研究前置和六档效果。分别升满专注和恢复，确认另一条不扣费、当前员工立即恢复。
- `RestAfterWork` 对两职各取 64 个固定种子，核对最后一镐和每次装货的触发条件。侧挖须先回墙，贴墙后才开始计时，旧矿面不再命中身体。检查悬停、点击唤醒与矿脉重叠、超时和复工。`GroundStride` 用实际接地行程核对初始移速和三种身高下两职的步幅。`FillGloves` 和 `MoveBase` 用免休息档单测原定运输时序。
- `FallingImpact` 按三种尺寸在帽顶附近分步推进真实轨迹，验证预订释放、持货、眩晕优先于休息、不可点醒和 5 秒或 0.5 秒后自动复工。`MineSaveTests` 另验三项等级按槽位保存。

## 验证

- `MineChunkGraphicTests.VerifyCart` 按原生 56×36 切片核对车斗、车轮、轮间空隙、车身外侧和右上角 9×9 透明区。`VerifyVeins` 在矿点版本不变时添加 20 名排队员工，检查矿面与末位工人之间留有足够空间。
- `MineWorkerTests.CheckDepth` 使用同一脚底坐标，在 100%、150%、50% 下检查 20 人的根位置和渲染器包围盒。转向和缩放不能换层，后排的身体、装备、挂绳、货物和休息标记不能穿入前排。
- `MineSaveTests.CheckDeleteSlot` 用隔离目录核对删除主备、仅有备份、坏档、重建、缓存失效与其他槽隔离。Windows 编辑器中占用主档会触发一次预期的删除失败警告，需核对备份回滚。
- `MineSaveTests.CheckSaveQueue` 通过同步信号暂停首笔写入，验证连续三次提交只写首笔和末笔，后续修改数组、车位或设置不能污染快照。`CheckPreviewCache` 验证主备变更刷新、主动失效以及 `Open` 重新读取。`CheckSaveRetry` 检查写入失败、重复等待与重新提交成功。实际临时文件替换和备份修复也须等待队列完成后核对。

- [MineChunkGraphicTests.Run()](../../../Assets/Editor/MineChunkGraphicTests.cs) 用内存档从三处矿点扩至 100 处，验证单网格、原图集、三边几何、离屏颜色、血条、复位与释放。`VerifyGroundCache` 在数量不变时分别替换矿级、落点和车位，核对延迟提交及静止时不重复刷新。`VerifyFade` 每隔四分之一秒核对不透明度、静态几何复用及新矿恢复不透明。散矿另使用 512 块混级库存。正式显示层只建立地面和空中两张矿块网格，静止帧跳过重复提交，单击后有一块进入空中。遍历 `DesktopOverlay.FrameRates`，每档拾取一块同位前景，以 `dt = 1f / fps` 逐帧调用 `Advance(dt)` 和 `Draw(dt)` 共一秒。按飞行时长核对网格位置和角度、抵达时的余额、库存及连续空帧的网格清理。另检查原始 UV、重叠次序、三种尺寸、旋转缓出、采样后源数据改变、转空及复用。
- [MineSparkGraphicTests.Run()](../../../Assets/Editor/MineSparkGraphicTests.cs) 在预览场景检查着色器诊断、慢帧首发、连击上限、开关、换屏和停用。GPU 路径将画布顶点另行上传到离屏网格，检查两个不同高度的敲击位置，再模拟不支持计算的精简路径。像素回读只用于编辑态测试。
- `FillGloves` 调用 `CheckPorterSearch`，对照 `FindAvailable` 与 `Surface()` 的倒序全扫。检查三种倍率、五次移车、跨列等距、同位预订与释放、手捡、携货补取的严格 42 像素边界。对照时按对象引用判断。
- [MineWorkerTests.Run()](../../../Assets/Editor/MineWorkerTests.cs) 在隔离预览中检查两职各十人的身体、头发、装备网格与单槽共享。`CheckWallRest` 对照双墙落镐时镐尖和脚尖位置、回墙中点、贴墙休息与起身后的骨架。`CheckWallStride` 在同组另一人步行时检查左右墙升降，支撑手和对侧脚尖每半周的纵向漂移应小于一像素。另在最小尺寸下验证 20 FPS 跨周期下爬时首帧即收镐贴墙。对奇偶下标分别用手动图推进原控制器，核对 60 帧窗口的脚步、30 次关节采样、逐帧根位移与落镐、离手。`CheckAnimationGroups` 对照两组工人和独立图的控制器进度、根位置与整套蒙皮骨骼，覆盖中途加入、独立变速、六档帧率切换、零时间重排、侧攀、停工与末位释放。设备支持实例化时对十顶不同朝向的安全帽做离屏逐像素对照。实际自动合批及帧耗时由用户手动 Play 核对。
- [MineRenderTests.Run()](../../../Assets/Editor/MineRenderTests.cs) 核对 15、20、30、45、60、120 FPS 顺序、初始 60 FPS 和 `NormalizeFrameRate` 的合法值保留与非法值回退。只用内存数据，不读写 `PlayerPrefs` 或改变 `Application.targetFrameRate`。实际帧率和桌面穿透由用户在 Windows 独立版验证。
- 八处入口均应返回成功文本，测试目录没有残留，预览场景关闭，控制台没有新增错误。
- 对照具体变更列出需要用户手动验证的现象，例如窗口穿透、鼠标拖动、动画和切槽。

配套流程见 [mine-workers-system](../mine-workers-system/SKILL.md)、[mine-save-system](../mine-save-system/SKILL.md)、[mine-loot-system](../mine-loot-system/SKILL.md)、[mine-haul-system](../mine-haul-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
