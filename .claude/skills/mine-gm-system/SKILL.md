---
name: mine-gm-system
description: 修改或核验屏幕矿工的开发版 GM 菜单、快速加钱、批量研究、全成就、全员满编、性能测试准备或正式版编译隔离时使用。
watched_files:
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/MineEquipment.cs
  - Assets/Scripts/Mining/MineGm.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudGm.cs
  - Assets/Editor/MineGmTests.cs
  - Assets/Editor/MineBuildWindow.cs
---

# 矿车 GM 测试工具

## 范围和入口

1. [MineBuildWindow](../../../Assets/Editor/MineBuildWindow.cs) 使用 `BuildOptions.Development`。入口、刷新、[面板](../../../Assets/Scripts/Mining/UI/MineHudGm.cs) 和 [指令](../../../Assets/Scripts/Mining/MineGm.cs) 统一用 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`，不提供运行时解锁方式。正式包可以共享语言表，但游戏程序集不含 GM 操作。
2. [MineHud.BuildMenu](../../../Assets/Scripts/Mining/UI/MineHud.cs) 在进入存档后创建按钮。开发版管理页高 398，成就下方的 GM 入口高 38，与下方的存档按钮相隔 6 像素。正式版高 354，存档按钮紧随成就。首次打开时构造 396×390 的 GM 面板。沿用 `Show`、`SlotIndicator`、`SetCart` 和 `HitTest`。中英文使用 [1094～1103](../mine-text-system/SKILL.md)，保留当前存档的修改提醒。
3. 面板可见时，深色槽用金色数字显示矿车计数器的余额，三个浅色按钮用赭色标出可增加的金额。开窗或 `ProgressRevision` 变化时 `RefreshGm` 检查三个预设，零费用的 `Pay(0)` 也会触发。达到目标后禁用对应按钮，避免重复招募、播放成就或写盘。加金币按钮可连点。

## 进度与保存

| 操作 | 实现 |
| --- | --- |
| 快速加金币 | `GmAddGold` 复用 `Deposit` 的饱和加法和入账声，单次可加 1,000、100,000 或 10,000,000。忽略非正值和余额已达上限时的请求。 |
| 解锁全部成就 | `GmPreset.Achievements` 将现有矿点升至十级，保留矿点数，补发至第九项成就。成就按现有的最高矿级规则恢复。 |
| 全员满编 | `GmPreset.Crew` 升满人数上限，补足矿工和搬运工。新员工自带一级工具，保留原员工穿戴、库存和其他研究。 |
| 一键最强 | `GmPreset.MaxAll` 复制成长表各分支上限，包括商店、肤色调节、外观套装、身体替换和普通研究中互斥的两项免休息研究。扩容并填满逐点矿级，补齐员工。`EquipBest` 为两职补足十级工具并全员穿戴，撤回在途工具，保留低档库存、个人 RGB、帽子、服装和金币。套装研究须满级。检查第 12～15 款熊猫、小熊猫、企鹅、海豹及第 16、17 款英雄均已上架。八款身体只开放购买，保持现有库存及穿戴。外观库存和穿戴不计入完成条件，尚在派送的外观可以继续领取。 |

`GmApply` 一次应用所有目标，通过 [MineGame.Pay](../../../Assets/Scripts/Mining/MineGame.cs) 的零费用交易派发刷新、声音和 `Purchased`。[ScreenMine.Purchase](../../../Assets/Scripts/Mining/ScreenMine.cs) 收到 `Purchased` 后先执行 `world.Sync`，再立即提交独立快照供后台写入。补发从旧最高矿级后一档开始的所有新成就，横幅按矿级播放。每次有效加金币也提交一次。连点时队列只保留最新的待写快照，核对返回选档后余额包含全部增量。保留已在途的矿与当前画面设置。真实测试请使用可修改的存档。

## 核验

- 在[研究树编辑器](../mine-talent-system/SKILL.md)中给人数节点配置尚未满足的前置后，单独执行全员满编。检查人数达到上限，前置等级不变，研究面板不向隐藏节点绘制连线。
- 在[个人装备](../../../Assets/Scripts/Mining/MineEquipment.cs)中换回一级工具后，`WearingBest` 应返回假，一键最强恢复可用。再次执行时库存不应翻倍，重开后应保留穿戴和个人肤色。核对单独满编不改变复购价。一键最强直接补齐最高档库存，商店保留末件报价并禁用购买，低档工具与已解锁帽服的报价不变，新解锁的套装按已有库存报价。检查单独满编不解锁调色，最强后编辑 RGB 不会取消完成标记。
- 连点加金币时数字每次刷新，同向翻币动画合并。预设完成后禁用根按钮，`Face` 复位并保留完成文字，零费用操作不应触发支出动画。

- [MineGmTests.Verify](../../../Assets/Editor/MineGmTests.cs) 由 [MineRulesTests.Run](../../../Assets/Editor/MineRulesTests.cs) 载入成长表后调用。检查零余额、饱和、预设隔离、一次提交、重复执行、局内库存和全员出洞。通过 `PlaceGroundForTest` 预置矿块，检查应用预设和提交进度都不会移走未售矿。涉及存档时运行 [MineSaveTests](../../../Assets/Editor/MineSaveTests.cs)。
- 分别检查编辑器、开发包与正式包编译条件，正式程序集应无 `GmPreset`、`GmApply`、`OpenGm` 等成员。开发包状态提示与 [用户打包入口](../mine-build-system/SKILL.md) 保持一致。不要自动打包。
- 制作人名单底部的「庆祝」开关随局内界面提供，正式版也能使用。开发版可在测试档执行全员满编后开启庆祝，核对两职员工排成一行，返回管理页后人数不变。
- 手动 Play 时检查开发版入口、两个语言下的槽号及提醒。确认矿场可见，执行一键最强后等员工出洞和成就提示结束，在设置中分别选定低帧率与默认 60 FPS，收起菜单观察性能浮层，再返回选档检查其他档位。
