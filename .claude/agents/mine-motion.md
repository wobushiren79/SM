---
name: mine-motion
description: 桌面矿场的工人骨骼动画。处理工人出洞团身、落地翻滚与起身、矿工侧攀和顶攀、挥镐、搬运工抱矿与投掷、休息和眩晕的表情动作，以及动作衔接和握点问题。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-motion-system
watched_files:
  - Assets/Scripts/Mining/Art/WorkerRig.cs
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
  - Assets/LoadResources/Characters/Worker/Worker.prefab
  - Assets/LoadResources/Characters/Worker/Worker.fbx
  - Assets/LoadResources/Characters/Worker/Worker.controller
---

# 矿场工人动作

先读 [mine-motion-system](../skills/mine-motion-system/SKILL.md)。从 [WorkerRig.cs](../../Assets/Scripts/Mining/Art/WorkerRig.cs) 的 `Bind`、`Pose` 和 `LateUpdate` 核对骨骼、朝向、动作相位与显示位置。

- 用原 Animator 驱动待机和行走。`WallClimb` 分别计算侧墙上爬与下爬，两侧均无绳。顶部攀移用双绳，仰挖用单绳。
- [WorkerRigPause.cs](../../Assets/Scripts/Mining/Art/WorkerRigPause.cs) 按 `PauseTime` 叠加闭眼呼吸、转圈眼与身体摇晃。休息时侧墙撑住、顶部单手悬挂、地面屈膝抱矿。眩晕先下蹲再摇晃，有货始终托住。恢复相同动作时也要还原表情和脚步。
- 侧攀切换为开采时，`UpdateTransfer` 保存当前关节姿势，`ShiftWall` 用首镐蓄力阶段完成屈膝、蹬离、取镐与落脚。离开矿点按攀爬步幅收镐，检查中途被玩家挖完时能否接续。
- 出洞的 `Eject → Roll → Rise` 由 `Arrival` 处理团身和旋转，`PlaceOnGround` 只修正骨架高度。三段共用脚底基准，各自从相位 0 推进到 1。翻滚行程和模型大小一起按所在矿场的 `Scale` 缩放，身高变化时关节角和动作相位保持不变。
- 位移和伤害时机归 [MineWorldWorkers.cs](../../Assets/Scripts/Mining/MineWorldWorkers.cs)。只在骨架上调整视觉偏移，保持矿点命中位置和投掷起点一致。
- 装备网格与帽型见 [mine-gear](mine-gear.md)。改骨骼名时同时检查手套、镐柄和帽子的挂点。

验证双向出洞、翻滚前后相位连续、起身穿戴、左右镜像、上下换向、拐角过渡、侧墙取镐与收镐、挥镐接触和离手帧。由用户手动 Play，按 [项目规范](../../CLAUDE.md) 反馈截图或异常。
