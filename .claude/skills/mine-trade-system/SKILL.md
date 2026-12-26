---
name: mine-trade-system
description: 调整矿场金币、商店上架和单件购买、个人装备与肤色、招募价格、人数上限、成交顺序与交付收益时使用。
watched_files:
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/MineEquipment.cs
  - Assets/Scripts/Mining/MineGm.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudEquipment.cs
  - Assets/Data/Excel/excel_mine_step[矿场成长].xlsx
  - Assets/Resources/JsonText/MineStepInfo.txt
---

# 矿场金币、装备商店与工人招募维护

## 源码与数据

[MineGame.cs](../../../Assets/Scripts/Mining/MineGame.cs) · [MineHud.cs](../../../Assets/Scripts/Mining/UI/MineHud.cs) · [excel_mine_step[矿场成长].xlsx](../../../Assets/Data/Excel/excel_mine_step%5B矿场成长%5D.xlsx) · [MineStepInfo.txt](../../../Assets/Resources/JsonText/MineStepInfo.txt)

## 修改步骤

1. `MineGame` 从存档取得金币与人数。新进度已有两职各一人，招募查询 `900 + 矿工目标人数` 或 `1000 + 搬运工目标人数` 对应的 cost。两职第二人分别为 70、60 金币。第 n 人按 `第二人价格 × 4^(n−2)` 填表，运行时直接查表。只调价格时使用 [excel-io](../excel-io/SKILL.md) 更新源表并导出。
2. `RefreshHire` 在管理页打开及经营进度变化时取价，普通收款只对照报价更新按钮。`Hire` 独立校验余额、价格、职业上限并增加对应人数。`Pay` 扣款后由 `CommitProgress` 递增 `ProgressRevision`，再派发 `Changed`、成交音效与 `Purchased`。`ScreenMine.Purchase` 同步世界后立即保存。招募只给新员工排队出洞，升级不重播出洞动画。
3. 点击与自动抛出的矿块都只在抵达车斗后调用 `Deposit`。按货物实际等级计算售价，长整型余额接近上限时饱和处理。`Collected` 触发飘字与[车身弹动](../mine-cart-system/SKILL.md)。收起计数器再交付，展开后余额应与实际到账金额一致。

## 商店与个人装备

- [MineEquipment](../../../Assets/Scripts/Mining/MineEquipment.cs) 以 `ShopOpen` 判断商店开放，取成长表第 14 组的 `amount`。进入研究视野后仍需购买 1402。矿镐和手套各从二级起按研究进度上架至十级，第 6、7 组继续提供研究价格与伤害、载量。研究本身不发装备。
- `EquipmentCost` 按档位取 1502～1510 的矿镐或 1602～1610 的手套价格，`CosmeticCost` 按 `GearSlot.Hat` 的 1800 或 `GearSlot.Suit` 的 1900 加款式编号取行。未开店或未上架时返回 0。帽服款号不得超过 `Current(Talent.Outfit)`，此限制只用于报价和购买，读档、换装仍认可已有库存。`BuyEquipment`、`BuyCosmetic` 复核当次价格、余额和上限，通过后先增加一件，再按原报价 `Pay`，不替员工穿戴。
- `ShopCost` 用 `cost` 作首价，`amount` 作每次加价占首价的百分数。下一件价格为 `ceil(cost × (1 + 持有总数 × amount / 100))`。当前涨幅为 25%，二级手套依次为 65、82、98、114、130。只在最终报价向上取整，超出长整型时封顶。购满后保留末件价格，按钮禁用。
- 矿镐和手套按职业及档位独立取 `Owned`，各档上限 `EquipmentLimit` 为该职业最终人数。帽子、服装和身体按部位、款式取 `OwnedCosmetics`。已穿戴和在途物品都计入，换装、预留和普通入账不改变报价。
- [MineHudEquipment](../../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 的 `RefreshShop` 仅排列当前页签的正报价商品，切页时重新查询该类库存与单价。矿镐与手套各自按研究上架，第 18 组帽子 1801～1817 与第 19 组服装 1901～1917 按第 20 组共同解锁。开店可买 1801 和 1901，逐级完成 2002～2017 后各上架一款，研究不增加库存。`BuyCosmetic` 按件收费，单款持有上限 `CosmeticLimit` 为两个职业满编人数之和。`WornStyle` 独立读取三个外观部位，原版帽服允许混搭。
- `BodyUnlocked` 需要商店已开、十七套帽服均已上架并完成 2102。2201～2208 对应 DeepSeek、GPT、Claude、Gemini、Grok、Kimi、Qwen、GLM。研究费 320,000,000，各款首价 160,000,000，复购每次加首价 25%，按同款总持有量计算，最高持有 `CosmeticLimit` 件。换回原身不扣费，换下的模型重新可用。AI 模型保留职业工具，原来的帽服仅隐藏，领用其他帽服须先换回原身。
- 第 12～15 款熊猫、小熊猫、企鹅和海豹的研究费与每件首价分别为 890,000、2,200,000、5,400,000、13,200,000，三组独立取价。第 16、17 款为 32,400,000 和 80,000,000。旧档由 `MigrateOutfits` 同步迁移英雄研究、持有量和穿戴。旧档已研究英雄时，新增四套一同开放购买，初始库存均为零。
- `Available` 按职业计算，`AvailableCosmetics` 跨职业计算，都扣除已穿戴与已预留的物件。左键单击打盹的工人只唤醒，再次单击可打开个人页。个人页仅显示当前穿戴与有闲置量的物品，保留换回自带工具、职业帽和初始装束的选择。
- `MineWorld.RequestEquipment` 先调用 `ReserveEquipment`，成功才让基地抛出装备。一个人同时只能领取一件。拾取结束后 `CollectEquipment` 按 `GearSlot` 写入个人工具档位或指定外观款式，旧物恢复可用，`CommitProgress(false)` 更新界面并保存，不扣款。`EquipmentValue` 始终按已穿戴工具计算，编辑态 `Equip` 只用于建立测试初始条件。
- 肤色调节使用第 17 组，完成 1702 后 `SkinUnlocked` 开放编辑。`SkinColor` 始终返回现有 RGB，`SetSkin` 仅在颜色变化时派发 `Changed`，不递增 `ProgressRevision`、不触发 `Purchased`。滑条变动由自动保存或下一次提交写盘。
- 运行 [MineSaveTests.Run](../../../Assets/Editor/MineSaveTests.cs) 中的 `CheckShopPrices`、`CheckEquipment`、`CheckOutfitResearch`、`CheckCosmetics` 与 `CheckBodies`，检查商店和装备研究分别生效、余额刚好、库存用尽、转交、肤色隔离、超买拒绝与旧档恢复。

## 研究扣费

`Upgrade(t, level)` 要求目标可见且等于 `NextLevel(t)`。矿石按目标等级总价除以初始矿点数向上取整，扩容不改变单价。每次成功只升级一处，`OreSlot` 从 1 开始。检查补升低级矿点时按实际目标收费，余额不足、越级和重复购买已完成节点均不得扣款。

在[研究树编辑器](../mine-talent-system/SKILL.md)给某一级增加跨项前置后，先只满足同项上一级，验证 `Upgrade` 拒绝交易。补齐前置后按原成长表报价扣款一次。

`Step` 对新增研究跳过招募组。检查旧档两种职业第二人的报价更新为 70、60，已招募员工保留。任一休息参数降到零后，另一条未完成分支的 `Cost` 返回 0，`Upgrade` 拒绝无效消费。

## 结算反馈

计数器可见且特效开启时，余额增加让金币向上翻动，减少则向下翻动。0.26 秒内同方向的变化共用一次动画。折叠期间仍同步余额，首次回填与零费用预设不播放收支反馈。

`Deposit` 保留入车后播放 `MineCoin` 的时机。快速隐藏时仍入账并播放收款音效，省略车身弹动和收款飘字。首个矿点达到新矿级后，`Upgrade` 在 `Pay` 返回时触发 [新矿成就](../mine-achievement-system/SKILL.md)，复用交易保存，不单独增减金币。

制作人庆祝时暂停模拟。核对关闭开关后在途矿块到车才结算一次，派送件仍在指定工人拾取后才执行 `CollectEquipment`。

## 开发版操作

[MineGm](../../../Assets/Scripts/Mining/MineGm.cs) 仅在编辑器与开发版内生效。加金币走 `Deposit` 和一次 `Purchased`。批量升级通过 `Pay(0)` 提交，不逐次扣费、不重新生成在岗员工、不提前售出在途矿块。

## 验证

- 挂机困难版核对首次购买身体的前置，含移速、开店、十六次套装研究、身体替换及一件身体共 614,712,505 金币。无需买帽子或服装。检查单款身体第 20 件为 920,000,000 金币。
- 检查余额刚好足够、少一枚、招募到顶、人数研究扩容，以及多次快速购买。工具、帽子和服装的深色价格槽用金色表示可买，浅红表示余额不足，已购满时改为浅色。后两种状态都要禁用橙色购买键。
- 在[设置页](../mine-settings-system/SKILL.md)切换显示器时，确认切换操作仅发出 `SwitchDisplayRequested`，无误购或拾取。重新打开矿车后核对两种招募按钮的价格和人数，余额可随运输交付正常增长。
- 编辑态验证 `UpgradeAndHire` 和 `IdleHour`，确认未交付库存未提前计入。开局每秒 34 逻辑像素，按当前速度预留运输时间，价格和每块售价单独检查。`MineChunkGraphicTests` 另按每档目标帧率检查点击回抛途中和抵达时的余额。
- 带未售矿块时立即招募，核对[存档快照](../mine-save-system/SKILL.md)只扣招募费，未售矿继续在本局运输。重开前未到车斗的货物不恢复、不补款。

配套流程见 [mine-talent-system](../mine-talent-system/SKILL.md)、[mine-hud-system](../mine-hud-system/SKILL.md)、[mine-haul-system](../mine-haul-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
