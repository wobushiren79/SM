---
name: mine-workers
description: 修改两种工人出洞、翻滚和起身调度，以及矿工选矿、独占目标、沿边行走、爬墙转角、待命或挥镐节奏。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-workers-system
watched_files:
  - Assets/Scripts/Mining/MineWorldWorkers.cs
  - Assets/Scripts/Mining/MineWorld.cs
---

# 矿工寻路与自动开采

先读 [mine-workers-system](../skills/mine-workers-system/SKILL.md)，从 [MineWorldWorkers.cs](../../Assets/Scripts/Mining/MineWorldWorkers.cs) 开始定位。

从 `MoveMiner` 检查行走、攀爬、命中状态切换，同一矿点同一时间只允许一个矿工。完全重叠的两个矿点可各派一人，按对象检查预订。击碎后散矿落点独立抽取，搬运目标见 [mine-haul](mine-haul.md)。`Follow` 按墙面和行进方向区分上爬与下爬。调整距离或节拍时核对左右墙升降、顶部和转角。

到达侧面矿点时即开始第一轮蓄力，`WorkerRig` 复用该相位编排横移取镐。提早换点后用下一步攀爬的相位收镐。核对视觉动作时保持脚底路径和结算时机一致。

进入矿场或招募时先查 `Sync`、`EnterMine` 和 `PositionEntrance`。区分等待出洞和正在翻滚的员工。所有入场阶段结束后再分配工作，升级不应打断在岗员工。

搬运工逻辑见 [mine-haul](mine-haul.md)，动作姿态见 [mine-motion](mine-motion.md)。工人身高、翻滚距离和步幅跟随本局 `Scale`，`SetSize` 保留任务、攀附面和动作进度，每秒行进距离和挖掘频率由成长表提供。核对长时开采产量时，用 `StockCount` 计入背层矿、在途和手持库存。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

矿工敲碎矿脉后、搬运工逐块装货时由 `TryRest` 判定打盹。停工计时、唤醒和受击规则见 [mine-pause](mine-pause.md)。
