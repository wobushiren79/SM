---
name: mine-haul-system
description: 处理搬运工底边寻矿、预订释放、拖起时掉矿、手套容量、返程追车和抛投入账。涉及 MineWorldWorkers.cs 的相关变更时使用。
watched_files:
  - Assets/Scripts/Mining/MineWorldWorkers.cs
  - Assets/Scripts/Mining/MineWorld.cs
---

# 搬运工取矿与投递维护

## 源码与数据

[MineWorldWorkers.cs](../../../Assets/Scripts/Mining/MineWorldWorkers.cs) · [MineWorld.cs](../../../Assets/Scripts/Mining/MineWorld.cs)

## 修改步骤

1. 等待、出洞、翻滚、起身时不派单。起身后 `Reserve` 通过 `FindAvailable` 查询最近空闲前景。无地面库存直接返回，`ClosestIn` 跳过 `Fading` 和其他人预订的矿，已刷新且不超过 12 块的前景直接倒序查找。`Falling` 和 `Bouncing` 阶段仅预留分区的 `Incoming`，落稳进入 `Land` 后才供 `Reserve` 选取。`Reserved` 与 `Owner` 一一对应。同位置的矿脉可以同时破碎，按各自掉落的矿块对象预订和装货，不按来源位置合并。有货时仅补取附近同级矿，`MovePorter` 读取 `EquipmentValue(true, w.Index)`，只按本人穿戴计算容量。换小手套后保留原负载，已达新上限时用 `ReleaseReservation` 释放下一块并返程。`PersonalTools` 核对该过程。
2. `MovePorter` 仅改变横坐标。空手与抱矿共用 `AdvanceStride` 的地面步幅，每周期为 0.333 倍身高，开局每秒 34 逻辑像素。地面保留每秒 4.2 周期的上限，侧墙的 `WallStride` 只影响矿工。测试根据车程和当级移速预留时间。空手可在全场寻矿，有货时只补距离严格小于 42 像素的同级矿。进入 `ChunkWidth / 2` 即默认 9.6 像素的拾取距离后取走一块，若玩家先拾取则清除预订。达到容量或附近无货就返回动态车位。
3. 对预订矿、车位、待命点和装备落点，`WalkGround` 先以 `goal - w.Position.x` 的绝对值小于 0.01 判定到达。行进中朝向取剩余距离的符号，限速后的 `dx` 只推进位置与步相。每帧最后的子步可能极短，用 `dx` 判断到达会让搬运工在途中突然转身。
4. 检查以 `CartX` 为准的投掷距离和朝向。前摇时车被拖远应中断前摇且保留负载。`Throw` 按当前 `WorkerHeight` 算出手中矿块离手时的位置，对每块货物各调用一次 `Launch`，离手后才清空手中货物。
5. `FrontAt` 刷新本列后只为前景和已预订的地面矿保留完整对象。子步寻矿清除 `Dirty` 后仍要保留 `FrontChanged`，到 `Surface` 合并才清除。移车或新矿落地后，即使 `Reserved` 不在可见列表中，也必须满足 `Reserved.Landing.Items[Reserved.Slot].Active == Reserved`。`Lift` 在装货和手动抢先拾取时都释放预订，并更新后续活跃矿的索引。
6. 手动拾取的矿块直接进入 `Flying`，与搬运投掷一起追踪实时车斗，不可再次拾取。`MoveChunks` 汇集本步抵达的货物，`RecordDeliveries` 按抵达顺序填入[车斗](../mine-cart-system/SKILL.md)。同一趟的同级矿也逐块占位，空位用完后依次覆盖最早入车的矿块。当步收入合计后只派发一次提示和车身下压反馈。用 `StockCount` 核对本局库存，手持和在途均未售出。保存不改变正在运输的货物。

`FindAvailable` 从 `CompactX` 投影后的脚下分区向两侧查找 `FrontAt`。压缩车道后的列间距离是实际距离的下界，超过现有最短距离后才停止。列内按层级倒序，`ClosestIn` 逐块读取 `Owner` 和真实 `TargetX`。等距时右列优先，同列取最前面一块。预订目标不会因落稳超过 60 秒而消失，装入手中后继续正常交付。若被砸中，`ReleaseReservation` 让超时矿从解锁时起淡出 1 秒，未到期的矿可立即重新预订。未到期的预订释放时 `GroundRevision` 可能不变，不能按该版本缓存空闲目标。

`RemoveChunk` 后先切换为 `Carry` 并调用 `TryRest`，休息期间不预订下一块。短按点醒后保留 `Load` 和 `Cargo`，感叹号显示期间照常补货或返程。落矿命中时，`ReleaseReservation` 在预订保护下先刷新失效列，再清除双方关联。已隐藏的目标释放活跃对象，保留地面记录及期限。用 `CheckDropVisibility` 验证解锁与寻矿都早于整场合并的情况。眩晕清除 `Throw` 进度，保留 `Load` 与 `Cargo`，按最新车位复工，见[停工时钟](../mine-pause-system/SKILL.md)。

## 抱矿换装

右键查看不影响工作。成功[申请装备](../mine-workers-system/SKILL.md)后，`RequestEquipment` 立即解除补货预订并取消尚未离手的投掷，携带的 `Load` 和 `Cargo` 原样保留。`Delivery` 有值期间由 `FetchEquipment` 代替 `MovePorter`，用 `Carry` 抱矿走到装备处。拾取后再按当前车位、新手套容量和周围可补矿复工。已离手的矿照常投递。用 `MineRulesTests.EquipmentPickup` 核对降档途中未掉矿、未提前返还旧手套、复工按新车位返程。

## 抓起时卸货

`Hold` 在改变工人位置前调用 `ReleaseReservation` 和 `DropCargo`。只有手里的 `Load` 块按原 `Cargo` 矿级重新掉落，`CargoOrigin` 与投掷共用手持起点。每块走 `DropChunk`，落稳后重计地面寿命。清空负载、矿级和投掷前摇，不触发入账。已预订未拿到的矿仍按原期限处理。拖起、下落和摔晕期间不补货。用 `DragPorter` 对照临期手持矿和补货预订。

## 验证

- 回归 `BounceBeforePickup`、`CarryAndThrow`、`FillGloves`、`MoveBase`、`ReservedExpiry`、`HiddenExpiry` 和 `CompactStock`，覆盖两跳之间不接单、落稳后接单、左右投递、手套补货、车位改变和已预订矿被遮挡后重新露出。
- `FillGloves` 内的 `CheckPorterSearch` 在拖车、切屏及三种尺寸下与原全前景倒序查找逐对象比对，另测距离恰为 42、同位和跨列等距、释放预订与手捡。
- 分别在预订、携带、飞行三个阶段调整倍率，核对分区索引、`Owner`、`Reserved` 与负载。`VerifyRestart` 检查重新进入后员工空手排队、地面和空中无矿，余额仅保留已入车的收益。

配套流程见 [mine-loot-system](../mine-loot-system/SKILL.md)、[mine-cart-system](../mine-cart-system/SKILL.md)、[mine-motion-system](../mine-motion-system/SKILL.md)、[mine-save-system](../mine-save-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
