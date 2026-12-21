---
name: mine-save
description: 维护矿场三槽 JSON 存档、空槽新建、确认删除、摘要缓存、后台读写、损坏回退及旧档兼容。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-save-system
watched_files:
  - Assets/Scripts/Mining/MineServices.cs
  - Assets/Scripts/Mining/MineEquipment.cs
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Editor/MineSaveTests.cs
---

# 三槽存档与恢复

先读 [mine-save-system](../skills/mine-save-system/SKILL.md)，从 [MineServices.cs](../../Assets/Scripts/Mining/MineServices.cs) 开始定位。

从 `MineSaveService` 追踪每个槽的文件名、备份和原子写入。核对 `MineSaveBean` 的默认值与旧版字段，保持不同槽位隔离。

在主线程创建服务，后台调用实例 `Inspect()` 或 `Open()`。每槽只缓存主备路径、时间、长度匹配的摘要。写入主动失效，实际读档总是重读文件，预览不改变本局备份保护。

每局的 `MineSaveQueue` 在主线程复制已结算金币、员工、装备库存、个人穿戴与肤色、研究、设置和当前车位，后台只读取独立快照。新增存档字段时同步检查快照复制。连续提交仅替换等待中的快照，当前写入始终完成。确认自动重试、手动反馈及离场前 `Drain` 的结果都以最新写入为准。

矿车相对位置随档位保存，最近入车的矿石和矿场显隐状态只保留在本局。设备选择、固定帧率和抗锯齿留在本机。修改帧率或抗锯齿不触发存档提交。切档时沿用 [桌面窗口](mine-desktop.md) 的当前屏幕，读档不得移动窗口。

员工人数随招募保存，读档时全部重新出洞。地面、手持、下落和回抛矿块只在本局存在。保存不改变当前矿场，重开时从空矿场开始，旧档未售矿块也不恢复、不折现。

[选档页](mine-hud.md) 点击可读档继续游戏，空档调用 `Create`，只剩损坏备份也拒绝覆盖。删除独立确认，离场写入已完成后调用 `TryDelete` 清除该槽主档和备份，再刷新摘要。失败时仍留在选档页。

验证仅使用隔离目录。用 `MineSaveTests.CheckDeleteSlot` 验证坏档、删除失败、重建和其余槽位隔离。核对同一进度空场和积压 10 万块矿时的主档内容一致，使用合成旧档复查大数组后的进度和轮换备份，禁止用玩家主档模拟损坏。库存结构变化时同步检查 [mine-loot](mine-loot.md)。

[研究树](mine-talent.md)的坐标与跨项前置由项目资源提供，档位只记录研究进度。变更连线后读旧档，保留已购的等级。

`oreTiers` 按矿点序号独立存储。旧档在构造 `MineGame` 时继承原统一等级。语言与显示器共用本机偏好，均不写入槽位。

`sizeMultiplier` 在各档独立保存，缺省 1。新矿成就直接读取该档的最高矿级，旧档读取时不发出解锁事件。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

旧档研究载入后补齐至十三项。缺失的商店、肤色调节研究从一级未开放开始，原有矿镐和手套研究保留上架资格。[RestoreEquipment](../../Assets/Scripts/Mining/MineEquipment.cs) 按职业和序号校正穿戴，迁移旧八色编号为不透明 RGB。没有记录时使用一级工具、职业帽和白色。检查 `MineSaveTests.CheckSkinMigration` 、`CheckEquipment` 与 `CheckHats` 的按件持有、换装与调色回读。休息、拖动、下落与眩晕进度不入档。

商店从 `picks`、`gloves`、`hats` 的同款总数还原下一件价格，旧档沿用已有持有量，无须新增计数。`hats` 保存两职业共用的帽子库存，个人 `Outfit.hat` 只记录已穿戴款式。预留和落点不入档，领取完成后提交换装。检查中途保存重开仍有原装备和待取物品，帽子不会跨职业重复使用。
