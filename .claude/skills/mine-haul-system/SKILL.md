---
name: mine-haul-system
description: 处理搬运工底边寻矿、预订释放、手套容量、返程追车和抛投入账。 涉及 MineWorldWorkers.cs 的相关变更时使用。
watched_files:
  - Assets/Scripts/Mining/MineWorldWorkers.cs
  - Assets/Scripts/Mining/MineWorld.cs
---

# 搬运工取矿与投递维护

## 源码与数据

[MineWorldWorkers.cs](../../../Assets/Scripts/Mining/MineWorldWorkers.cs) · [MineWorld.cs](../../../Assets/Scripts/Mining/MineWorld.cs)

## 修改步骤

1. 等待、出洞、翻滚、起身时不派单。起身后空手逆序扫描 `Surface()` 中的空闲散矿。`Falling` 和 `Bouncing` 阶段仅预留分区的 `Incoming`，落稳进入 `Land` 后才供 `Reserve` 选取。`Reserved` 与 `Owner` 一一对应。同位置的矿脉可以同时破碎，按各自掉落的矿块对象预订和装货，不按来源位置合并。有货时仅补取附近同级矿，手套容量来自 `Talent.Glove`。
2. `MovePorter` 仅改变横坐标。`Reserve` 按 `TargetX` 比较实际距离，等距时前景优先，有货时只补 42 像素内同级矿。进入 `ChunkWidth / 2` 即默认 9.6 像素的拾取距离后取走一块，若玩家先拾取则清除预订。达到容量或附近无货就返回动态车位。
3. 检查以 `CartX` 为准的距离和朝向。前摇时车被拖远应中断前摇且保留负载。`Throw` 按当前 `WorkerHeight` 算出手中矿块离手时的位置，对每块货物各调用一次 `Launch`，离手后才清空手中货物。
4. `Surface` 只为前景和已预订的地面矿保留完整对象。移车或新矿落地后，即使 `Reserved` 不在可见列表中，也必须满足 `Reserved.Landing.Items[Reserved.Slot].Active == Reserved`。`Lift` 在装货和手动抢先拾取时都释放预订，并更新后续活跃矿的索引。
5. 手动拾取的矿块直接进入 `Flying`，与搬运投掷一起追踪实时车斗，不可再次拾取。`MoveChunks` 只对当步抵达的货物合计收入并派发一次提示和车身下压反馈。用 `StockCount` 比对快照总量，手持和在途均未售出。

`RemoveChunk` 后先切换为 `Carry` 并调用 `TryRest`，休息期间不预订下一块。落矿命中会清除双向预订和 `Throw` 进度，原地眩晕，保留 `Load` 与 `Cargo`。按最新车位复工，见[停工时钟](../mine-pause-system/SKILL.md)。

## 验证

- 回归 `BounceBeforePickup`、`CarryAndThrow`、`FillGloves`、`MoveBase` 和 `CompactStock`，覆盖两跳之间不接单、落稳后接单、左右投递、手套补货、车位改变和已预订矿被遮挡后重新露出。
- 分别在预订、携带、飞行三个阶段调整倍率，核对分区索引、`Owner`、`Reserved` 与负载。再保存并恢复，检查没有重复售出或丢失。

配套流程见 [mine-loot-system](../mine-loot-system/SKILL.md)、[mine-cart-system](../mine-cart-system/SKILL.md)、[mine-motion-system](../mine-motion-system/SKILL.md)、[mine-save-system](../mine-save-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
