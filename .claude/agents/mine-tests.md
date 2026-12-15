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
---

# 矿场规则与存档回归测试

先读 [mine-tests-system](../skills/mine-tests-system/SKILL.md)，从 [MineRulesTests.cs](../../Assets/Editor/MineRulesTests.cs) 开始定位。

维护四个独立的编辑态入口。规则使用内存模型和生产成长表，存档使用临时目录验证真实序列化路径。另在隔离预览中用 [MineChunkGraphicTests](../../Assets/Editor/MineChunkGraphicTests.cs) 核对矿块合批、拾取和层级，用 [MineSparkGraphicTests](../../Assets/Editor/MineSparkGraphicTests.cs) 核对 GPU 碎屑、精简网格及资源释放。记录断言信息与失败条件。

`CompactStock` 覆盖超过旧档展开预算的独立库存、同列双侧前景与隐藏预订。`IdleHour` 对照 `StockCount`、快照及金币。`MineSaveTests` 用阻塞首笔写入的方式核对快照隔离和连续提交，并验证失败重试、备份恢复与离场等待。

员工出场用 `LaunchCrew` 核对排队、抛出、翻滚、起身和接单顺序。测量工作移速或搬运预订前用 `WaitForCrew` 等待出场结束。

用 `DeliverByClick` 跟踪最前方的地面或空中矿块，检查点击后立即释放预订，飞向车斗期间仍算库存，抵达后只入账一次。`ClearCounters` 负责地面回抛时的计数器避让。

散矿落点用 `ScatterSides` 检查同批及跨批随机重叠。`FreeDropLayout` 核对已占位置、缩放、移车、遮挡和重开后的层级。`MigrateDrops` 验证旧档只打散一次。`CarryAndThrow` 用同位异级矿验证人工抢收和自动搬运各结算一块。精确预设多块位置时将 `freeDropPositions` 设为真。

多屏规则测试位于 `MineRulesTests.SwitchDisplays`，使用虚拟屏幕验证选屏和跨屏库存，不操作真实桌面窗口。

不接触玩家真实进度，不通过 Play 或启动独立程序代跑。涉及桌面和动作反馈时列出用户的操作步骤。

28 组规则覆盖工人和矿物的显示比例、翻滚距离、矿面与散矿命中、三边冒出、双墙攀爬、落地弹跳和逐点研究。`RandomVeins`、`OverlapVeins` 检查独立随机生成和同位命中，[MineGmTests.Verify](../../Assets/Editor/MineGmTests.cs) 检查四种开发指令。`SizeAndHits`、`ScaleDuringWork` 验证动态尺寸与在途库存，[MineAchievementTests.Verify](../../Assets/Editor/MineAchievementTests.cs) 核对成就和倍率事件。`PauseResearch`、`RestAfterWork`、`FallingImpact` 覆盖研究互斥、点击唤醒和落矿碰撞。[存档用例](../../Assets/Editor/MineSaveTests.cs) 另查员工研究、混合矿级、尺寸、旧档缺字段及各槽独立的归一化落点。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。
