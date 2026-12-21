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

1. `MineGame` 从存档取得金币与人数。新进度已有两职各一人，招募查询 `900 + 矿工目标人数` 或 `1000 + 搬运工目标人数` 对应的 cost。两职第二人分别为 25、20 金币。第 n 人按 `round(第二人价格 × 3.8^(n−2))` 填表，运行时直接查表。只调价格时使用 [excel-io](../excel-io/SKILL.md) 更新源表并导出。
2. `RefreshHire` 在管理页打开及经营进度变化时取价，普通收款只对照报价更新按钮。`Hire` 独立校验余额、价格、职业上限并增加对应人数。`Pay` 扣款后由 `CommitProgress` 递增 `ProgressRevision`，再派发 `Changed`、成交音效与 `Purchased`。`ScreenMine.Purchase` 同步世界后立即保存。招募只给新员工排队出洞，升级不重播出洞动画。
3. 点击与自动抛出的矿块都只在抵达车斗后调用 `Deposit`。按货物实际等级计算售价，长整型余额接近上限时饱和处理。`Collected` 触发飘字与[车身弹动](../mine-cart-system/SKILL.md)。收起计数器再交付，展开后余额应与实际到账金额一致。

## 商店与个人装备

- [MineEquipment](../../../Assets/Scripts/Mining/MineEquipment.cs) 以 `ShopOpen` 判断商店开放，取成长表第 14 组的 `amount`。进入研究视野后仍需购买 1402。矿镐和手套各从二级起按研究进度上架，第 6、7 组继续提供研究价格与伤害、载量。研究本身不发装备。
- `EquipmentCost` 按 1500 加矿镐档位或 1600 加手套档位取行，`HatCost` 按 1800 加帽款取行。未开店或未上架时返回 0。`BuyEquipment`、`BuyHat` 复核当次价格、余额和上限，通过后先增加一件，再按原报价 `Pay`，不替员工穿戴。
- `ShopCost` 用 `cost` 作首价，`amount` 作每次加价占首价的百分数。下一件价格为 `ceil(cost × (1 + 持有总数 × amount / 100))`。当前涨幅为 25%，二级手套依次为 23、29、35、41、46。只在最终报价向上取整，超出长整型时封顶。购满后保留末件价格，按钮禁用。
- 矿镐和手套按职业及档位独立取 `Owned`，各档上限 `EquipmentLimit` 为该职业最终人数。帽子按款取 `OwnedHats`。已穿戴和在途物品都计入，换装、预留和普通入账不改变报价。
- [MineHudEquipment](../../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 的 `RefreshShop` 仅排列正报价商品。工具按研究上架，第 18 组帽子 1801～1810 在开店时一起上架。`BuyHat` 按顶收费，单款持有上限为两个职业满编人数之和。`HatStyle` 只决定外观。
- `Available` 按职业计算，`AvailableHats` 跨职业计算，都扣除已穿戴与已预留的物件。个人页仅显示当前穿戴与有闲置量的物品，保留换回自带工具和职业帽的选择。
- `MineWorld.RequestEquipment` 先调用 `ReserveEquipment`，成功才让基地抛出装备。一个人同时只能领取一件。拾取结束后 `CollectEquipment` 写入个人档位或帽款，旧物恢复可用，`CommitProgress(false)` 更新界面并保存，不扣款。`EquipmentValue` 始终按已穿戴工具计算，编辑态 `Equip` 只用于建立测试初始条件。
- 肤色调节使用第 17 组，完成 1702 后 `SkinUnlocked` 开放编辑。`SkinColor` 始终返回现有 RGB，`SetSkin` 仅在颜色变化时派发 `Changed`，不递增 `ProgressRevision`、不触发 `Purchased`。滑条变动由自动保存或下一次提交写盘。
- 运行 [MineSaveTests.Run](../../../Assets/Editor/MineSaveTests.cs) 中的 `CheckShopPrices`、`CheckEquipment` 与 `CheckHats`，检查商店和装备研究分别生效、余额刚好、库存用尽、转交、肤色隔离、超买拒绝与旧档恢复。

## 研究扣费

`Upgrade(t, level)` 要求目标可见且等于 `NextLevel(t)`。矿石按目标等级总价除以初始矿点数向上取整，扩容不改变单价。每次成功只升级一处，`OreSlot` 从 1 开始。检查补升低级矿点时按实际目标收费，余额不足、越级和重复购买已完成节点均不得扣款。

在[研究树编辑器](../mine-talent-system/SKILL.md)给某一级增加跨项前置后，先只满足同项上一级，验证 `Upgrade` 拒绝交易。补齐前置后按原成长表报价扣款一次。

`Step` 对新增研究跳过招募组。检查旧档两种职业第二人的价格仍为 25、20。任一休息参数降到零后，另一条未完成分支的 `Cost` 返回 0，`Upgrade` 拒绝无效消费。

## 结算反馈

计数器可见且特效开启时，余额增加让金币向上翻动，减少则向下翻动。0.26 秒内同方向的变化共用一次动画。折叠期间仍同步余额，首次回填与零费用预设不播放收支反馈。

`Deposit` 保留入车后播放 `MineCoin` 的时机。快速隐藏时仍入账并播放收款音效，省略车身弹动和收款飘字。首个矿点达到新矿级后，`Upgrade` 在 `Pay` 返回时触发 [新矿成就](../mine-achievement-system/SKILL.md)，复用交易保存，不单独增减金币。

## 开发版操作

[MineGm](../../../Assets/Scripts/Mining/MineGm.cs) 仅在编辑器与开发版内生效。加金币走 `Deposit` 和一次 `Purchased`。批量升级通过 `Pay(0)` 提交，不逐次扣费、不重新生成在岗员工、不提前售出在途矿块。

## 验证

- 检查余额刚好足够、少一枚、招募到顶、人数研究扩容，以及多次快速购买。工具和帽子的深色价格槽用金色表示可买，浅红表示余额不足，已购满时改为浅色。后两种状态都要禁用橙色购买键。
- 在[设置页](../mine-settings-system/SKILL.md)切换显示器时，确认切换操作仅发出 `SwitchDisplayRequested`，无误购或拾取。重新打开矿车后核对两种招募按钮的价格和人数，余额可随运输交付正常增长。
- 编辑态验证 `UpgradeAndHire` 和 `IdleHour`，确认未交付库存未提前计入。开局每秒 34 逻辑像素，按当前速度预留运输时间，价格和每块售价单独检查。`MineChunkGraphicTests` 另按每档目标帧率检查点击回抛途中和抵达时的余额。
- 带未售矿块时立即招募，核对[存档快照](../mine-save-system/SKILL.md)只扣招募费，未售矿继续在本局运输。重开前未到车斗的货物不恢复、不补款。

配套流程见 [mine-talent-system](../mine-talent-system/SKILL.md)、[mine-hud-system](../mine-hud-system/SKILL.md)、[mine-haul-system](../mine-haul-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
