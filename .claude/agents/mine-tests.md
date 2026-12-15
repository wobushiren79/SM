---
name: mine-tests
description: 新增或运行矿场编辑态回归测试，排查研究、侧墙上下攀爬、散矿随机重叠、落地弹跳、员工出场、拾取回抛、重复投递、收益、丢档和挂机模拟异常。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-tests-system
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

# 矿场规则与存档回归测试

先读 [mine-tests-system](../skills/mine-tests-system/SKILL.md)，从 [MineRulesTests.cs](../../Assets/Editor/MineRulesTests.cs) 开始定位。

维护八个独立的编辑态入口。[MineAchievementTests.Run](../../Assets/Editor/MineAchievementTests.cs) 核对未解锁时只显示统一的纯黑奖杯，以及解锁、重开和读档后的图文。规则使用内存模型和生产成长表，用全量倒序扫描对照按列拾取结果，存档使用临时目录验证真实序列化路径。另在隔离预览中用 [MineChunkGraphicTests](../../Assets/Editor/MineChunkGraphicTests.cs) 核对百处矿点和耐久条合批、离屏图集、落点与矿级缓存、移车重排、散矿淡出与复用、层级及各帧率下的拾取交付，用 [MineSparkGraphicTests](../../Assets/Editor/MineSparkGraphicTests.cs) 核对 GPU 碎屑、精简网格及资源释放，用 [MineWorkerTests](../../Assets/Editor/MineWorkerTests.cs) 核对满编网格、角色分组与独立图的逐帧姿势、图的释放和装备实例化像素。[MineRenderTests](../../Assets/Editor/MineRenderTests.cs) 检查手动帧率档位、默认值和非法值回退，不访问本机偏好，也不修改真实帧率。记录断言信息与失败条件。

[MineResearchTests](../../Assets/Editor/MineResearchTests.cs) 在独立预览场景创建研究面板。用内存金币检查首击预览、再次点击、长按与取消、逐点连买、底栏和视口跟随。入账时核对跨价位、按住不误购、解锁动画、折叠计数器、招募、设置和 GM。真实滚轮、拖动、失焦与长按手感仍需用户手动 Play。

`MineWorkerTests.CheckDepth` 让满编工人站在同一点，检查三种尺寸下各自的身体、装备与标记前后分离。`MineChunkGraphicTests` 同时核对矿车透明区域及只有人数变化时的矿面位置。

`FillGloves` 中的 `CheckPorterSearch` 用原前景倒序全扫作为基准，对照分区寻矿的对象、等距先后、严格 42 像素边界及释放后的再预订。

`CompactStock` 覆盖大量局内独立矿块、同列双侧前景与隐藏预订。`GroundExpiry`、`ReservedExpiry` 和 `HiddenExpiry` 检查落稳后 60 秒到期、1 秒淡出、预订保护与遮挡重排。`IdleHour` 对照 `StockCount`、独立清点、过期量和入账。`MineSaveTests` 用阻塞首笔写入的方式核对快照隔离和连续提交，并验证后台预览失效、旧档忽略未售矿、失败重试、备份恢复与离场等待。比较空场和 10 万未售矿的实际存档，再验证合成旧档中位于大数组后的字段和原档备份。

`GroundStride` 按模型接地距离验证矿工、搬运工空手和抱矿的地面相位，`CheckPorterHeading` 用波动帧时长检查左右两向行走时的任务、动作和朝向。`DescendWalls` 检查三种尺寸和两档移速下的双墙往返。`CheckWallStride` 测同组工人步行时支撑手脚是否滑动，`CheckWallRest` 检查落镐和回墙的真实骨架位置。`CheckDeleteSlot` 验证删除与重建仅影响选中槽。

员工出场用 `LaunchCrew` 核对排队、抛出、翻滚、起身和接单顺序。测量工作移速或搬运预订前用 `WaitForCrew` 等待出场结束。

用 `DeliverByClick` 跟踪最前方的地面或空中矿块，检查点击后立即释放预订，飞向车斗期间仍算库存，抵达后只入账一次。`ClearCounters` 负责地面回抛时的计数器避让。

散矿落点用 `ScatterSides` 检查同批及跨批随机重叠。`FreeDropLayout` 核对已占位置、缩放、移车、遮挡和可见层级。`RestartEmpty` 检查局内库存不会跨局继承。`CarryAndThrow` 用同位异级矿验证人工抢收和自动搬运各结算一块。精确预设多个落点用 `PlaceGroundForTest`，随后刷新 `Surface()`。

多屏规则测试位于 `MineRulesTests.SwitchDisplays`，使用虚拟屏幕验证选屏和跨屏库存，不操作真实桌面窗口。

不接触玩家真实进度，不通过 Play 或启动独立程序代跑。涉及桌面和动作反馈时列出用户的操作步骤。

32 组规则覆盖工人和矿物的显示比例、翻滚距离、矿面与散矿命中、三边冒出、双墙攀爬、落地弹跳和逐点研究。`RandomVeins`、`OverlapVeins` 检查独立随机生成和同位命中，[MineGmTests.Verify](../../Assets/Editor/MineGmTests.cs) 检查四种开发指令。`SizeAndHits`、`ScaleDuringWork` 验证动态尺寸与在途库存，[MineAchievementTests.Verify](../../Assets/Editor/MineAchievementTests.cs) 核对成就和倍率事件。`PauseResearch`、`RestAfterWork`、`FallingImpact` 覆盖研究互斥、点击唤醒和落矿碰撞。[存档用例](../../Assets/Editor/MineSaveTests.cs) 另查员工研究、混合矿级、尺寸、旧档缺字段及各槽独立的车位。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。
