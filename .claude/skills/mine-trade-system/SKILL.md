---
name: mine-trade-system
description: 调整矿场金币、招募价格、人数上限、成交顺序与手动拾取、自动交付收益。 涉及 MineGame.cs 的相关变更时使用。
watched_files:
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/MineGm.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Data/Excel/excel_mine_step[矿场成长].xlsx
  - Assets/Resources/JsonText/MineStepInfo.txt
---

# 矿场金币与工人招募维护

## 源码与数据

[MineGame.cs](../../../Assets/Scripts/Mining/MineGame.cs) · [MineHud.cs](../../../Assets/Scripts/Mining/UI/MineHud.cs) · [excel_mine_step[矿场成长].xlsx](../../../Assets/Data/Excel/excel_mine_step%5B矿场成长%5D.xlsx) · [MineStepInfo.txt](../../../Assets/Resources/JsonText/MineStepInfo.txt)

## 修改步骤

1. `MineGame` 从存档取得金币与人数。新进度已有两职各一人，招募查询 `900 + 矿工目标人数` 或 `1000 + 搬运工目标人数` 对应的 cost。只调价格时使用 [excel-io](../excel-io/SKILL.md) 更新源表并导出。
2. `RefreshHire` 在管理页打开及经营进度变化时取价，普通收款只对照报价更新按钮。`Hire` 独立校验余额、价格、职业上限并增加对应人数。`Pay` 扣款并递增 `ProgressRevision`，再派发 `Changed`、成交音效与 `Purchased`。`ScreenMine.Purchase` 同步世界后立即保存。招募只给新员工排队出洞，升级不重播出洞动画。
3. 点击与自动抛出的矿块都只在抵达车斗后调用 `Deposit`。按货物实际等级计算售价，长整型余额接近上限时饱和处理。`Collected` 触发飘字与[车身弹动](../mine-cart-system/SKILL.md)。收起计数器再交付，展开后余额应与实际到账金额一致。

## 研究扣费

`Upgrade(t, level)` 要求目标可见且等于 `NextLevel(t)`。矿石按目标等级总价除以初始矿点数向上取整，扩容不改变单价。每次成功只升级一处，`OreSlot` 从 1 开始。检查补升低级矿点时按实际目标收费，余额不足、越级和重复购买已完成节点均不得扣款。

`Step` 对新增研究跳过招募组。检查旧档两种职业第二人的价格仍为 25、20。任一休息参数降到零后，另一条未完成分支的 `Cost` 返回 0，`Upgrade` 拒绝无效消费。

## 结算反馈

`Deposit` 保留入车后播放 `MineCoin` 的时机。首个矿点达到新矿级后，`Upgrade` 在 `Pay` 返回时触发 [新矿成就](../mine-achievement-system/SKILL.md)，复用交易保存，不单独增减金币。

## 开发版操作

[MineGm](../../../Assets/Scripts/Mining/MineGm.cs) 仅在编辑器与开发版内生效。加金币走 `Deposit` 和一次 `Purchased`。批量升级通过 `Pay(0)` 提交，不逐次扣费、不重新生成在岗员工、不提前售出在途矿块。

## 验证

- 检查余额刚好足够、少一枚、招募到顶、人数研究扩容，以及多次快速购买。
- 在[设置页](../mine-settings-system/SKILL.md)切换显示器时，确认切换操作仅发出 `SwitchDisplayRequested`，无误购或拾取。重新打开矿车后核对两种招募按钮的价格和人数，余额可随运输交付正常增长。
- 编辑态验证 `UpgradeAndHire` 和 `IdleHour`，确认未交付库存未提前计入。开局每秒 34 逻辑像素，按当前速度预留运输时间，价格和每块售价单独检查。`MineChunkGraphicTests` 另按每档目标帧率检查点击回抛途中和抵达时的余额。
- 带未售矿块时立即招募，核对[存档快照](../mine-save-system/SKILL.md)只扣招募费，未售矿继续在本局运输。重开前未到车斗的货物不恢复、不补款。

配套流程见 [mine-talent-system](../mine-talent-system/SKILL.md)、[mine-hud-system](../mine-hud-system/SKILL.md)、[mine-haul-system](../mine-haul-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
