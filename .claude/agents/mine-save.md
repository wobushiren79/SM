---
name: mine-save
description: 维护矿场三槽 JSON 存档、摘要、手动保存、损坏回退、旧档兼容和未售库存。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-save-system
watched_files:
  - Assets/Scripts/Mining/MineServices.cs
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Editor/MineSaveTests.cs
---

# 三槽存档与恢复

先读 [mine-save-system](../skills/mine-save-system/SKILL.md)，从 [MineServices.cs](../../Assets/Scripts/Mining/MineServices.cs) 开始定位。

从 `MineSaveService` 追踪每个槽的文件名、备份和原子写入。核对 `MineSaveBean` 的默认值与旧版字段，保持不同槽位隔离。

每局的 `MineSaveQueue` 在主线程复制进度和完整库存，后台只读取独立快照。新增存档字段时同步检查快照复制。连续提交仅替换等待中的快照，当前写入始终完成。确认自动重试、手动反馈及离场前 `Drain` 的结果都以最新写入为准。

矿车相对位置随档位保存，设备选择留在本机。切档时沿用 [桌面窗口](mine-desktop.md) 的当前屏幕，读档不得移动窗口。

员工人数随招募保存，读档时全部重新出洞。手动回抛途中保存的矿块仍是未售库存，重开后应在底边恢复一次。核对 `StockCount`、快照及隐藏记录的层级，避免用活跃对象数代替总量。

`freeDropPositions` 随各槽库存独立保存。旧档缺省为 false，读档服务原样返回 `Stock.x`，由矿场首次恢复时打散原有整齐排列。`MineWorld.Snapshot` 设为 true 后，再次载入按归一化横坐标恢复。

新建覆盖由 [mine-hud](mine-hud.md) 二次确认。验证仅使用隔离目录，禁止用玩家主档模拟损坏。库存结构变化时同步检查 [mine-loot](mine-loot.md)。

`oreTiers` 按矿点序号独立存储。旧档在构造 `MineGame` 时继承原统一等级。语言与显示器共用本机偏好，均不写入槽位。

`sizeMultiplier` 在各档独立保存，缺省 1。新矿成就直接读取该档的最高矿级，旧档读取时不发出解锁事件。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

旧八项研究载入后补齐至十一项，新增三项默认为 1 级。休息与眩晕进度不入档，手中矿块按库存保存。
