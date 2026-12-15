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
---

# 矿场规则与存档回归测试维护

## 源码与数据

[MineRulesTests.cs](../../../Assets/Editor/MineRulesTests.cs) · [MineSaveTests.cs](../../../Assets/Editor/MineSaveTests.cs)

## 修改步骤

1. 先检查 Unity MCP 实例与编辑器状态，确保在 ScreenMiner 且未处于 Play。刷新代码后核对 Console 和 `Assembly-CSharp-Editor` 已包含入口。
2. 执行 `MineRulesTests.Run()`，当前 28 组。测试使用固定种子，临时设置 `MineStepInfoCfg` 缓存并在 finally 还原。新增场景应验证可重复的行为，例如预订释放与余额变化，不能只检查无异常。
3. 执行 `MineSaveTests.Run()`。每次使用工程 Temp 下唯一目录并注入 `StoragePath`，所有 `Inspect` 调用传同一目录。异常和正常返回都要清理此次文件。
4. 长时模拟按分钟统计 `Hit`、`Collected` 和 `Snapshot`。核对挖出量减去库存后乘单价等于实际入账。修改移速或掉落分布时不要用固定产量替代守恒断言。
5. `SwitchDisplays` 使用模拟的左侧竖屏、主屏和上方同尺寸副屏，覆盖多位编号排序、循环、断开回退、屏幕为空、回抛途中切屏及入账。出场中两次调用 `Resize`，分别核对相位和发射次数不变，最后检查全员落地未越界。真实屏幕只读枚举和用户独立版验证见 [桌面窗口指南](../mine-desktop-system/SKILL.md)。

## 出场与拾取

- `LaunchCrew` 在首次 `Advance` 前订阅 `WorkerLaunched`。检查每人通知一次，从右侧抛出首人后把矿车移到左侧。已离车的员工沿原轨迹翻滚，仍在 `Waiting` 的员工从最新车位抛出。检查 `Eject → Roll → Rise` 的相位和脚底高度，出场期间不能预订。
- `WaitForCrew` 按 `Entering` 状态限步推进，再留一帧给分配逻辑。验搬运预订时，把测试矿块放在远离出场落点的位置。验升级和招募时，用 `UpgradeAndHire` 核对原员工与目标的引用，只允许新员工加入队列。
- `ClickAndCollect`、`BounceBeforePickup` 和 `ScatterSides` 共用 `DeliverByClick`。点击最前一块后，该对象从当前位置转为 `Flying`，立即释放落点或地面分区。原位置可能仍有其他矿，只在单块场景检查原处不能重复拾取。按该块 `Duration` 采样弧线，途中移动矿车，核对 `Collected` 的次数、金额及实时车斗坐标。
- `ClearCounters` 在车位靠左和靠右时分别测试四个距离。地面回抛要有明显弧顶，在计数器覆盖区域内矿块顶部低于面板下沿，抵达后金额正确。调整矿块尺寸或面板位置时一起核对。
- `CarryAndThrow` 对分散、完全同位的两块异级矿分别调用 `VerifyCargo`。抢先拾取应同时解除 `Owner` 与 `Reserved`，保留另一名搬运工的预订。`VerifySnapshot` 在途存档后核对货物回到地面、全员重新排队。`RestoreLegacy` 计入待恢复的大额库存，抵达车斗后总量才减一。

## 散矿落点、层级与旧档

- `CompactStock` 恢复 9020 条独立库存，核对跨车位两侧各显示 12 块。移车后被盖住的预订矿仍有活跃对象，取走前景后按层级补位。检查切屏、缩放、快照及重开时全部落点与矿级。用 `StockCount` 核对库存，`Chunks.Count` 只计活跃对象。
- `RestoreLegacy` 额外重开一次含 `int.MaxValue` 旧堆的快照，确认条目数没有随读档重复膨胀。

- `ScatterSides` 在三边各抽样 32 个固定种子，每次从同一位置连挖两批，每批五块。检查顶部向下、侧面向内上抛、空中预订、落稳和索引。按实际横坐标排除固定等距排列，检查不同掉落序号的分布区间相交，同批和跨批都能出现小于矿块宽度 35% 的非零间距。
- `FreeDropLayout` 在同种子下分别向空地和已落矿区域投放，确认每个落点都可重复使用。`CheckPositions` 核对全局与分区索引，再对排序后的横坐标逐项比较。缩放、切屏往返、读档不吸附网格。矿车跨过时暂移 168 像素，移回后复位。
- `CheckDropVisibility` 用 760 宽画布和居中车位，验证左侧 290 与右侧 468 的十二块同时显示。另将两块放在 100 和 112，点击 100 要取到正中的一块。`CheckDropOrder` 先收走远处矿，再缩放及读档，同位的紫晶仍应盖在煤矿上，点击一次只取紫晶。
- 需要精确布置多块库存时设置 `freeDropPositions = true`，每条 `count = 1`。`MigrateDrops` 验证旧档单块保持原位、等距散矿和合堆分别打散、首次快照写入标记，切换种子重开时保留每块落点。

## 矿脉独立随机与重叠

- `RandomVeins` 抽样 96 个固定种子，分别记录开局各序号、扩容与重生能否取到左、顶、右三边，检查开局同边及各阶段出现自然重叠。保留安全边界，不要求同一局三边齐全。
- `OverlapVeins` 在每条边分别安排两处同位矿脉。核对各派一人、点击只伤前矿、未露出部分能点到后矿、前景散矿优先、独立掉落及重生。
- 依赖指定墙面、相对路径或可见命中区域的用例先调用 `ArrangeEdges`。保持生产代码的随机生成规则，避免假定某个种子必然在指定位置生成。

## 矿点冒出和比例

- `SizeAndHits` 通过 `SizeChanged` 驱动 `SetSize`，核对三边触边命中、50%～150% 倍率、矿场隔离、下落中位置、两跳与在途快照。`ScaleDuringWork` 核对最窄画布上的翻滚、侧挖、双向预订与按身高点击唤醒。
- `EmergeVeins` 核对默认 4/5 比例下工人高度 49.6、矿脉 41.6×35.2、矿块边长 19.2 和落地中心高度 11.6。三边均测试横向边界内外 0.1 像素的命中，并验证冒出、火花原点、回落、扩容、切屏和破碎后的再生。开采完整矿面的用例先推进 `MineWorld.EmergeTime`。
- `LaunchCrew` 用首个翻滚帧的相位还原着地点，检查实际滚动行程 84 像素。`ClearCounters` 在 50%、100%、150% 下核对拾取半径和回抛避让，`FillGloves` 用五块非等距且部分同位的散矿验证装满手套。默认首跳相对地面约 8.9 像素。`RestoreLegacy` 反复缩放密集库存，检查落点和双向索引。
- 图层顺序另外通过编辑态独立预览检查，覆盖新建、复用、慢帧火花以及左右墙取镐。用户手动 Play 观察运动连续性。

## 攀爬、落地与研究

- `DescendWalls` 改变左右墙目标高度，检查上下动作、朝向、相位及任务保持。`BounceBeforePickup` 核对两次弹跳、切屏、抢先拾取和落稳后的搬运。按屏宽与实际速度预留往返时长。
- [MineAchievementTests.Verify](../../../Assets/Editor/MineAchievementTests.cs) 由规则入口在 `ResearchProgress` 后调用，验证首次研究解锁、扩容不重复颁发、旧档成就与尺寸事件顺序。
- [MineGmTests.Verify](../../../Assets/Editor/MineGmTests.cs) 在成就用例之后检查金币上限、单独满编、全成就、一键最强、重复指令与库存保留，并核对两职员工完整出场。
- `ResearchProgress` 覆盖中心揭示、越级拒绝、单点扣费、重生、混合等级、扩容补升及旧版进度。`UpgradeAndHire` 升矿按在场矿点数循环，核对每次的耐久与花费。
- `MineSaveTests` 验证旧档缺少 `oreTiers` 和 `freeDropPositions` 时的默认值、新档逐点矿级、各槽独立标记及相邻归一化横坐标的精确读写。系统滚轮、语言切换和真实帧率仍需用户运行验证。

## 员工停工回归

- `PauseResearch` 从旧八项数组迁移，检查第 9～10 组招募、三种新研究前置和六档效果。分别升满专注和恢复，确认另一条不扣费、当前员工立即恢复。
- `RestAfterWork` 对两职各取 64 个固定种子，核对最后一镐和每次装货的触发条件、坐标不变、悬停、点击唤醒、超时与复工。`FillGloves` 和 `MoveBase` 用免休息档单测原定运输时序。
- `FallingImpact` 按三种尺寸在帽顶附近分步推进真实轨迹，验证预订释放、持货、眩晕优先于休息、不可点醒和 5 秒或 0.5 秒后自动复工。`MineSaveTests` 另验三项等级按槽位保存。

## 验证

- `MineSaveTests.CheckSaveQueue` 通过同步信号暂停首笔写入，验证连续三次提交只写首笔和末笔，后续修改数组或库存不能污染快照。`CheckSaveRetry` 检查写入失败、重复等待与重新提交成功。实际临时文件替换和备份修复也须等待队列完成后核对。

- [MineChunkGraphicTests.Run()](../../../Assets/Editor/MineChunkGraphicTests.cs) 使用 512 块混级库存。正式显示层只建立地面和空中两张矿块网格，静止帧跳过重复提交，单击后有一块进入空中。另检查原始 UV、重叠次序、三种尺寸、旋转缓出、采样后源数据改变、转空及复用。
- [MineSparkGraphicTests.Run()](../../../Assets/Editor/MineSparkGraphicTests.cs) 在预览场景检查着色器诊断、慢帧首发、连击上限、开关、换屏和停用。GPU 路径将画布顶点另行上传到离屏网格，检查两个不同高度的敲击位置，再模拟不支持计算的精简路径。像素回读只用于编辑态测试。
- 四处入口均应返回成功文本，测试目录没有残留，预览场景关闭，控制台没有新增错误。
- 对照具体变更列出需要用户手动验证的现象，例如窗口穿透、鼠标拖动、动画和切槽。

配套流程见 [mine-workers-system](../mine-workers-system/SKILL.md)、[mine-save-system](../mine-save-system/SKILL.md)、[mine-loot-system](../mine-loot-system/SKILL.md)、[mine-haul-system](../mine-haul-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
