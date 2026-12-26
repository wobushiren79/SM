---
name: mine-pause
description: 维护矿工与搬运工的休息、短按唤醒、落矿和高处摔落眩晕、工作恢复及员工研究的即时效果。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-pause-system
watched_files:
  - Assets/Scripts/Mining/MineWorldWorkers.cs
  - Assets/Scripts/Mining/MineWorld.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
  - Assets/LoadResources/Characters/DeepSeek/DeepSeekFaces.png
---

# 员工休息与眩晕

八个 AI 整模按相同的停工时钟切换自己的彩色闭眼、眩晕帧，不加载原工人的表情遮罩。分别核对单独出场与普通工人和 AI 角色先后停工。

先读 [mine-pause-system](../skills/mine-pause-system/SKILL.md)。从 [MineWorldWorkers](../../Assets/Scripts/Mining/MineWorldWorkers.cs) 的 `TryRest`、`CheckImpact`、`WorkTime` 与 `WorkerAt` 检查触发、命中和复工。同位散矿按各自轨迹判定砸中。重叠矿脉按各自的开采结果判断休息，侧挖触发时 `WallReturn` 从落镐位置回墙，0.36 秒后才显示打盹并允许按身体位置唤醒。顶边矿工保留仰挖时的腰间双绳，搬运工站在地面，两者均可直接休息。调整大小时保留停工时钟，命中使用当前身高和身体偏移。

左键单击打盹的工人只唤醒，再次单击才打开装备页。单击眩晕的工人可查看装备，眩晕照常计时。申请装备或拖动 RGB 滑杆时核对停工时钟、睡眼和转圈眼继续保留，眩晕时仍禁止拖起。装备独立落地，`WorkTime` 恢复后才前往领取。受击清空抬起进度但保留 `Delivery`，参见 `MineRulesTests.CheckCosmeticPickup`。

短按点醒仍在休息的工人时，`Tap` 递增该工人的 `WakeRevision`，复工同时头顶弹出感叹号。自然醒、研究解除停工和长按抓起均不触发。被矿砸中保留整趟货物及各自等级，拖起搬运工时手持矿按各自等级掉落。两者均不触发车斗收货。两职高处坠落触地后进入 `FallStun`，与落矿受击共用 `Stun` 和 `MineGame.StunSeconds`，都不可点醒或拖走。

被盖住的预订矿仍持有 `Owner`。落矿砸中搬运工时，检查解除预订后该矿仍在原分区，手持矿仍计入本局 `StockCount`。保存不唤醒员工，重新读档时停工状态和手持矿一同清空。`ReleaseReservation` 释放目标后，未到期且可见的矿允许其他搬运工在同一步重新预订。若已到期，立即开始 1 秒淡出，禁止任何拾取。解除遮挡下的预订时，`ReleaseReservation` 立即回收已隐藏的活跃对象，保留地面记录。表情与头顶标记随骨骼以 30 Hz 更新，进入停工、再次受击和复工立即刷新。

在[研究树](mine-talent.md)调整专注训练和快速恢复的连线时，分别检查先升满任一项后，其他研究仍有可购买的路径。

搬运工复工时即使当步剩余时间很短，也应按目标距离恢复行进方向。换上十级手套后仍按每块装货判定休息。调整数值时核对 [mine-talent](mine-talent.md) 的分支、成长表和时间单位。检查 [mine-motion](mine-motion.md) 的表情、姿势与手中矿块。按 [mine-tests](mine-tests.md) 验证正常与极限数值。涉及实际游戏画面时由用户按[项目规范](../../CLAUDE.md)手动验证。
