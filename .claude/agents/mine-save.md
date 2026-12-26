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

制作人名单的「庆祝」开关与舞队位置不入档，切换存档后保持关闭。

员工人数随招募保存，读档时全部重新出洞。地面、手持、下落和回抛矿块只在本局存在。保存保留本局手持矿的数量、顺序及各自等级，重开时从空矿场开始，旧档未售矿块也不恢复、不折现。

[选档页](mine-hud.md) 点击可读档继续游戏，空档调用 `Create`，只剩损坏备份也拒绝覆盖。删除独立确认，离场写入已完成后调用 `TryDelete` 清除该槽主档和备份，再刷新摘要。失败时仍留在选档页。

验证仅使用隔离目录。用 `MineSaveTests.CheckDeleteSlot` 验证坏档、删除失败、重建和其余槽位隔离。核对同一进度空场和积压 10 万块矿时的主档内容一致，使用合成旧档复查大数组后的进度和轮换备份，禁止用玩家主档模拟损坏。库存结构变化时同步检查 [mine-loot](mine-loot.md)。

[研究树](mine-talent.md)的坐标与跨项前置由项目资源提供，档位只记录研究进度。变更连线后读旧档，保留已购的等级。

`oreTiers` 按矿点序号独立存储。旧档在构造 `MineGame` 时继承原统一等级。语言与显示器共用本机偏好，均不写入槽位。

`sizeMultiplier` 在各档独立保存，缺省 1。新矿成就直接读取该档的最高矿级，旧档读取时不发出解锁事件。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

旧档研究载入后补齐至十五项。`levels[14]` 保存身体替换研究，缺省为一级关闭。缺失的外观套装研究从奶糖兔开始，保留原有帽服库存和穿戴，复购时检查研究进度。`CheckOutfitExpansion` 验证套装十级旧档从第十一套续升，库存扩为十七格，满级换装后重开仍可回读。`CheckOutfitMigration` 检查十三格旧档和含奶牛猫的十四格旧档。英雄的研究、穿戴和库存移至第十六、十七款，新增四套的库存为零。`outfitVersion` 置 2 并随快照复制，重开不重复迁移。缺失的商店、肤色调节研究从一级未开放开始，原有矿镐和手套研究保留上架资格。五级旧档保留原穿戴和四档已购库存，新增的六至十级库存初始为零。[RestoreEquipment](../../Assets/Scripts/Mining/MineEquipment.cs) 按职业和序号校正穿戴，迁移旧八色编号为不透明 RGB。没有记录时使用一级工具、职业帽、初始装束和白色。检查 `MineSaveTests.CheckSkinMigration` 、`CheckEquipment` 与 `CheckCosmetics` 的按件持有、换装与调色回读。左键单击查看装备不改变已存穿戴，休息、拖动、下落与眩晕进度不入档。

调价只影响后续购买，旧档余额、已解锁等级、库存和穿戴均不需要重算。商店从 `picks`、`gloves`、`hats`、`suits`、`bodies` 的同款总数还原下一件价格，旧档沿用已有持有量，无须新增计数。`hats` 和 `suits` 各自保存两职业共用的帽子、服装库存，`Outfit.hat` 和 `Outfit.suit` 只记录各自已穿戴的款式。预留和落点不入档，领取完成后提交换装。检查中途保存重开仍有原装备和待取物品，同一件帽子或服装不会跨职业重复使用。`bodies` 八格分别保存各款持有量，`Outfit.body` 为 0 时用原始身体。换模保留个人帽服及其占用，读档时按员工顺序修复重复穿戴。
