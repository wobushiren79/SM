---
name: mine-save
description: 维护矿场三槽 JSON 存档、空槽新建、确认删除、摘要缓存、后台读写、损坏回退及旧档兼容。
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

在主线程创建服务，后台调用实例 `Inspect()` 或 `Open()`。每槽只缓存主备路径、时间、长度匹配的摘要。写入主动失效，实际读档总是重读文件，预览不改变本局备份保护。

每局的 `MineSaveQueue` 在主线程复制已结算金币、员工、研究、设置和当前车位，后台只读取独立快照。新增存档字段时同步检查快照复制。连续提交仅替换等待中的快照，当前写入始终完成。确认自动重试、手动反馈及离场前 `Drain` 的结果都以最新写入为准。

矿车相对位置随档位保存，设备选择和固定帧率留在本机。修改帧率不触发存档提交。切档时沿用 [桌面窗口](mine-desktop.md) 的当前屏幕，读档不得移动窗口。

员工人数随招募保存，读档时全部重新出洞。地面、手持、下落和回抛矿块只在本局存在。保存不改变当前矿场，重开时从空库存开始，旧档未售矿块也不恢复、不折现。

[选档页](mine-hud.md) 点击可读档继续游戏，空档调用 `Create`，只剩损坏备份也拒绝覆盖。删除独立确认，离场写入已完成后调用 `TryDelete` 清除该槽主档和备份，再刷新摘要。失败时仍留在选档页。

验证仅使用隔离目录。用 `MineSaveTests.CheckDeleteSlot` 验证坏档、删除失败、重建和其余槽位隔离。核对同一进度空场和积压 10 万块矿时的主档内容一致，使用合成旧档复查大数组后的进度和轮换备份，禁止用玩家主档模拟损坏。库存结构变化时同步检查 [mine-loot](mine-loot.md)。

`oreTiers` 按矿点序号独立存储。旧档在构造 `MineGame` 时继承原统一等级。语言与显示器共用本机偏好，均不写入槽位。

`sizeMultiplier` 在各档独立保存，缺省 1。新矿成就直接读取该档的最高矿级，旧档读取时不发出解锁事件。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

旧八项研究载入后补齐至十一项，新增三项默认为 1 级。休息与眩晕进度不入档。
