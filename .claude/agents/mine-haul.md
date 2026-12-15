---
name: mine-haul
description: 处理搬运工底边寻矿、预订释放、手套容量、返程追车和抛投入账。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-haul-system
watched_files:
  - Assets/Scripts/Mining/MineWorldWorkers.cs
  - Assets/Scripts/Mining/MineWorld.cs
---

# 搬运工取矿与投递

先读 [mine-haul-system](../skills/mine-haul-system/SKILL.md)，从 [MineWorldWorkers.cs](../../Assets/Scripts/Mining/MineWorldWorkers.cs) 开始定位。

维护 `Reserve`、`MovePorter`、`Throw` 的衔接。弹跳期间保留落点，不开放搬运。装货距离取矿块半宽，随本局倍率变化，100% 时为 9.6 像素。投掷起点跟随 `WorkerHeight`，调整大小时保留手中货物和预订，矿车坐标保持原值。核对从落稳、手中到抛入矿车的库存转移，验证矿车在左右两端以及搬运途中拖动的情况。

`Reserve` 根据每块可见散矿的真实落点选取最近目标，完全同位的散矿也可分别预订，搬运工完成起身后才能接单。预订后被遮住的矿必须保留 `GroundItem.Active` 和原 `Owner`。玩家抢先点走预订矿块时检查 `Lift` 是否解除双向预订，原块应飞往车斗，不能再次装货。总量用 `StockCount` 核对。

落地布局由 [mine-loot](mine-loot.md) 负责。车位由 [mine-cart](mine-cart.md) 同步，朝向与抛掷相位交给 [mine-motion](mine-motion.md)。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

每装入一块就判定休息，醒来后再补货或返程。受击时解除预订、取消投掷前摇，保留已装矿块。详见 [mine-pause](mine-pause.md)。
