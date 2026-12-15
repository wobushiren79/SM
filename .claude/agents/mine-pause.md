---
name: mine-pause
description: 维护矿工与搬运工的休息、点击唤醒、落矿眩晕、工作恢复及员工研究的即时效果。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-pause-system
watched_files:
  - Assets/Scripts/Mining/MineWorldWorkers.cs
  - Assets/Scripts/Mining/MineWorld.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
---

# 员工休息与眩晕

先读 [mine-pause-system](../skills/mine-pause-system/SKILL.md)。从 [MineWorldWorkers](../../Assets/Scripts/Mining/MineWorldWorkers.cs) 的 `TryRest`、`CheckImpact`、`WorkTime` 与 `WakeAt` 检查触发、命中和复工。同位散矿仍按各自的下落轨迹独立判定砸中。重叠矿脉按各自的开采结果判断休息，侧挖触发时 `WallReturn` 从靠近矿体的落镐位置回墙，0.36 秒后才显示打盹并允许按 `PauseInset` 偏移后的身体位置唤醒。顶边有绳，搬运工站在地面，均可直接休息。眩晕优先并保留负载。调整大小时保留停工时钟，靠边的身体唤醒与受击使用 `PauseInset` 和当前身高。

被盖住的预订矿仍持有 `Owner`。落矿砸中搬运工时，检查解除预订后该矿仍在原分区，手持矿仍计入本局 `StockCount`。保存不唤醒员工，重新读档时停工状态和手持矿一同清空。`ReleaseReservation` 释放目标后，未到期且可见的矿允许其他搬运工在同一步重新预订。若已到期，立即开始 1 秒淡出，禁止任何拾取。解除遮挡下的预订时，`ReleaseReservation` 立即回收已隐藏的活跃对象，保留地面记录。表情与头顶标记随骨骼以 30 Hz 更新，进入停工、再次受击和复工立即刷新。

搬运工复工时即使当步剩余时间很短，也应按目标距离恢复行进方向。调整数值时核对 [mine-talent](mine-talent.md) 的分支、成长表和时间单位。检查 [mine-motion](mine-motion.md) 的表情、姿势与手中矿块。按 [mine-tests](mine-tests.md) 验证正常与极限数值。涉及实际游戏画面时由用户按[项目规范](../../CLAUDE.md)手动验证。
