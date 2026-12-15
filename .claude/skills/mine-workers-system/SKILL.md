---
name: mine-workers-system
description: 修改工人出洞与翻滚调度、矿工选矿、独占目标、沿边行走、爬墙转角、待命或挥镐节奏。涉及 MineWorldWorkers.cs 的相关变更时使用。
watched_files:
  - Assets/Scripts/Mining/MineWorldWorkers.cs
  - Assets/Scripts/Mining/MineWorld.cs
---

# 矿工寻路与自动开采维护

## 源码与数据

[MineWorldWorkers.cs](../../../Assets/Scripts/Mining/MineWorldWorkers.cs) · [MineWorld.cs](../../../Assets/Scripts/Mining/MineWorld.cs)

## 出洞与接单

- 每次创建世界，`Sync` 交替加入两职员工。`NewWorker` 默认等待，招募只补差额，原员工保留目标。逐个升级矿点时保留该点的 `Owner` 和矿工的 `Target`。等待中的角色由 [显示层](../mine-view-system/SKILL.md) 跳过。
- `Advance` 用同一世界的 `launchCooldown` 将发射间隔设为 0.16 秒。`EnterMine` 在实际出洞时记录归一化车位，面向空间较大的一侧，每人只触发一次 `WorkerLaunched`。已离车的人沿原轨迹运动，等待者使用最新车位。
- `PositionEntrance` 使用脚底坐标，依次抛出 0.54 秒、沿地面减速滚动 0.42 秒、原地起身 0.26 秒。滚动行程为 `105 × Scale`，默认 84 像素。窄屏放大时先缩短腾空距离，滚动相位取已走距离的比例。切屏时按原车位和已用时间重算。调整距离时一并检查 [团身和旋转](../mine-motion-system/SKILL.md)。
- `Entering` 为真期间不调用 `MoveMiner` 或 `MovePorter`。完成后回到底边再接单，`Camp` 只用于待命。

## 修改步骤

调整倍率时 `SetSize` 与切屏共用 `Layout`。`WorkerHeight` 为 49.6 乘本局倍率，侧面离墙按 `WallInset`，顶部距边为 `Ceiling × SizeMultiplier`。开采时按目标锚点重算脚底，休息时保留原来的支撑高度。`Swing`、预订和入场时间沿用。将倍率从 50% 拖到 150% 时同步检查双墙落镐和顶攀。

1. `DistanceAt` 把底边、右墙、顶部和左墙投影到同一闭环，`Delta` 取双向短路，`Follow` 按路程反算姿态与朝向。
2. `Destination` 以脚底位置定位。选择距离最近的空闲矿点，并双向关联 `Worker.Target` 和 `Vein.Owner`。重叠的矿脉通过对象引用区分，两个同位目标可分别接单。击碎一块时只解除它的预订。无目标的矿工回到当前车位附近。
3. `Advance` 读取 `Talent.Speed` 和 `Talent.Dig`，每步最长 1/30 秒。按位移推进攀爬相位，按每分钟镐数推进 `Swing`。开采满周期调用 `Strike` 并使用当前镐伤。同一镐产生的[多块散矿](../mine-loot-system/SKILL.md)可完全重叠，只按击碎的矿点判定一次休息。
4. `Follow` 的正方向依次经过底、右、顶、左。右墙正向与左墙反向用 `WallClimb`，右墙反向与左墙正向用 `WallDescend`。升降都面向所在墙，继续按位移递增相位。上下爬与 `WallMine` 均无绳，顶部保持独立姿态。
5. 侧攀到达目标后，首镐前 0.66 个周期供 `WorkerRig.UpdateTransfer` 表现横移取镐，`MoveMiner` 仍按原节奏计入 `Swing`。离开时收镐使用下一段攀爬的相位增量。修改步幅或挥镐速度后，复核玩家提前挖完时的换点、收镐和再次命中时机。

`MoveMiner` 只在最后一镐破矿后判定休息。此时 `Owner`、`Target` 已清空，停留在墙面或顶部，保留挖矿姿势供显示层叠加打盹动作。`WorkTime` 返回零时跳过派单和行走。参见[休息与眩晕](../mine-pause-system/SKILL.md)。

## 验证

- 运行 `MineRulesTests.Run()`，检查同矿独占、矿多工少与工多矿少、鼠标抢先挖完以及 105 基础速度。`OverlapVeins` 检查同位不同目标。`DescendWalls` 覆盖两侧在同一墙面从下爬切回上爬的姿态、朝向和目标。
- 用 `IdleHour` 比对累计掉落量、实际到账和 `StockCount`。地面被遮住且无人预订的矿只保留独立落点记录，不能用活跃对象数 `Chunks.Count` 推算产量。
- 用户观察四个转角、双向侧攀、顶部倒挂和开采后换点。

配套流程见 [mine-ore-system](../mine-ore-system/SKILL.md)、[mine-motion-system](../mine-motion-system/SKILL.md)、[mine-talent-system](../mine-talent-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
