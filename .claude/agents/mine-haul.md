---
name: mine-haul
description: 处理搬运工底边寻矿、预订释放、拖起时掉矿、手套容量、返程追车和抛投入账。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-haul-system
watched_files:
  - Assets/Scripts/Mining/MineWorldWorkers.cs
  - Assets/Scripts/Mining/MineWorld.cs
---

# 搬运工取矿与投递

先读 [mine-haul-system](../skills/mine-haul-system/SKILL.md)，从 [MineWorldWorkers.cs](../../Assets/Scripts/Mining/MineWorldWorkers.cs) 开始定位。

长按抓起时，先解除补货预订，再用 `DropCargo` 从原手持位置逐块掉矿并取消投掷。用 `DragPorter` 核对混装矿石各自的等级、库存和重新落稳后的寿命。已投向车斗的货物继续原来的投递。每块抵达的矿石占一个固定位置，满载后依次替换最早入车的矿石。

`MovePorter` 按 `EquipmentValue(true, w.Index)` 读取个人手套容量。左键单击查看装备时继续搬运，`RequestEquipment` 成功后即解除补货预订和投掷前摇，保留手中货物。经 `WalkGround` 抱矿取装备，拾取后按当前容量补货或返程，帽子和服装不改变运量。长按抓起仍会卸货。检查 `EquipmentPickup` 中的手套降级。

维护 `Reserve`、`MovePorter`、`Throw` 的衔接。弹跳期间保留落点，不开放搬运。装货距离取矿块半宽，随本局倍率变化，100% 时为 9.6 像素。投掷起点跟随 `WorkerHeight`，调整大小时保留手中货物和预订，矿车坐标保持原值。核对从落稳、手中到抛入矿车的库存转移，验证矿车在左右两端以及搬运途中拖动的情况。

起身后 `Reserve` 调用 `FindAvailable` 从脚下分区向两侧寻找可见散矿。只在未淡出且未预订的前景中选取，空手取全场最近的一块。带货时，最近的可用矿比矿车近才继续拾取，不限矿级。每装一块重新比较，满载或没有更近的矿就返程。移车后按当前车距复核补货预订。每次按真实横坐标和当前 `Owner` 比较，等距时与 `Surface()` 倒序一致，同位矿也可分别预订。预订后被遮住或超过 60 秒的矿保持不透明并保留 `GroundItem.Active` 和原 `Owner`。玩家抢先点走预订矿块时检查 `Lift` 是否解除双向预订，原块应飞往车斗，不能再次装货。总量用 `StockCount` 核对。保存不打断运输，重开时清空手持、预订和在途矿，不提前结算。

子步中 `FrontAt` 可先刷新搬运所需列，`Surface` 仍需合并这些列。已隐藏的预订矿保持有效，`ReleaseReservation` 在解锁前核对当前列的遮挡状态，解锁后只回收不在前景的对象。检查 `CheckDropVisibility`、`CheckPorterSearch` 和 `HiddenExpiry`。`Worker.CargoTiers` 按拾取顺序保存矿级，`Load` 为块数，`Cargo` 只供模型显示最后一块。用 `CheckMixedCargo` 和 `CheckCartDistance` 核对混装售价、等距返程和移车释放预订。

落地布局由 [mine-loot](mine-loot.md) 负责。车位由 [mine-cart](mine-cart.md) 同步，朝向与抛掷相位交给 [mine-motion](mine-motion.md)。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

空手与抱矿的地面脚步都由 `AdvanceStride` 按水平路程推进，矿工侧墙的升降相位单独计算。`MovePorter` 在限速前用目标剩余距离判断到达和朝向，极短的帧尾子步也要保持行进方向。每装入一块就判定休息，醒来后再补货或返程。点醒时头顶弹出感叹号，手中货物照常保留。受击时 `ReleaseReservation` 解除预订，超时矿立即开始 1 秒淡出。受击取消投掷前摇，保留已装矿块。详见 [mine-pause](mine-pause.md)。
