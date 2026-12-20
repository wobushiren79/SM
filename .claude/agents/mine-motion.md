---
name: mine-motion
description: 桌面矿场的工人骨骼动画。处理工人出洞团身、落地翻滚与起身、矿工侧攀和顶攀、挥镐、搬运工抱矿与投掷、拖拽挣扎、自由下落、休息和眩晕的表情动作，以及动作衔接和握点问题。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-motion-system
watched_files:
  - Assets/Scripts/Mining/Art/WorkerRig.cs
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
  - Assets/Resources/MineWorkerBody.asset
  - Assets/Resources/MineWorkerHair.asset
  - Assets/Editor/MineWorkerMeshes.cs
  - Assets/LoadResources/Characters/Worker/Worker.prefab
  - Assets/LoadResources/Characters/Worker/Worker.fbx
  - Assets/LoadResources/Characters/Worker/Worker.controller
---

# 矿场工人动作

先读 [mine-motion-system](../skills/mine-motion-system/SKILL.md)。从 [WorkerRig.cs](../../Assets/Scripts/Mining/Art/WorkerRig.cs) 的 `Bind`、`Present`、`ApplyPose` 和 `ApplyJoints` 核对骨骼、朝向、动作相位与显示位置。

- 每个矿场按全员工人下标的奇偶共享两张手动 `PlayableGraph`，每人保留独立的控制器、步速和采样时钟。所有工人调用 `Present` 后按组 `Flush`，无请求的组不求值。根位移与移动中的侧墙关节逐帧跟随，稳定侧攀不重复求值动画图。常规关节和休息标记按 30 Hz 交错更新。首帧、变向、换装、货物或停工状态变化、落镐和倍率变化立即刷新。编辑态的 `Pose` 保留逐次完整预览。
- 同位遮挡通过 `Present` 核对。根节点深度由全局工人序号确定，只有被鼠标拖起时临时置于最前，松手即恢复原深度。
- `Drag` 调用 `Struggle` 交替抓挠踢蹬，`Fall` 调用 `FreeFall` 上扬双臂，两段 `Phase` 分别按秒累计。触地后 `FallStunned` 改用 `StaggerAfterFall` 缓冲、回弹和摇晃。短距离松手直接复工。核对长按超过一秒后动作持续、侧墙偏移清零、帽子跟随与工具恢复。
- [轻量网格工具](../../Assets/Editor/MineWorkerMeshes.cs)仅烘焙身体和发型，保留表情、描边及四权重蒙皮。替换源模型后在编辑态运行「游戏 → 屏幕矿工 → 重建工人轻量网格」，再运行 [MineWorkerTests](../../Assets/Editor/MineWorkerTests.cs)。
- `WallClimb` 分别计算侧墙上爬与下爬，两侧均无绳。换手按实际升降距离推进，检查支撑手与对侧脚尖的高度。顶部攀移双手抓索，仰挖与打盹时双绳斜挂腰部两侧。`SetRope` 在进出顶边时控制显隐，`ApplyRopes` 在关节采样后对齐挂点。
- [WorkerRigPause.cs](../../Assets/Scripts/Mining/Art/WorkerRigPause.cs) 按 `PauseTime` 叠加闭眼呼吸、转圈眼与身体摇晃。侧挖打盹前通过 `WallReturn` 反向播放 `ShiftWall`，回墙后背镐撑墙。顶边双绳承重，远手放低扶绳，地面屈膝抱矿。落矿砸晕时始终托住已有货物，摔晕时空手。恢复相同动作时也要还原表情和脚步。点醒时 `UpdateWakeMark` 在关节采样后定位感叹号，顶边保持在双绳中间。
- 侧攀切换为开采时，`UpdateTransfer` 保存当前关节姿势，`ShiftWall` 用首镐蓄力阶段完成屈膝、蹬离、取镐与落脚。`PickFrame` 使侧挖骨架朝矿体移动身高的 0.24 倍，收镐沿用该位置起步。离开矿点按攀爬步幅收镐，检查中途被玩家挖完时能否接续。
- 地面 `Walk` 和 `Carry` 共用 0.8 秒的 Move 曲线。每个完整周期的投影路程约为身高的三分之一，核对时要考虑 62° 转向。
- 到达换装地点后，`Present` 从 `Delivery.Pickup` 读取进度，`PickUpGear` 在原地屈膝俯身、探手和抬头。矿工握住旧镐，空手搬运工伸近侧手，带矿时双手继续托矿。用 `MineWorkerTests.CheckPickupPose` 核对左右取物、脚底和复位。
- 出洞的 `Eject → Roll → Rise` 由 `Arrival` 处理团身和旋转，`PlaceOnGround` 只修正骨架高度。三段共用脚底基准，各自从相位 0 推进到 1。翻滚行程和模型大小一起按所在矿场的 `Scale` 缩放，身高变化时关节角和动作相位保持不变。
- 位移和伤害时机归 [MineWorldWorkers.cs](../../Assets/Scripts/Mining/MineWorldWorkers.cs)。只在骨架上调整视觉偏移，保持矿点命中位置和投掷起点一致。
- 装备网格、个人换装与 RGB 肤色见 [mine-gear](mine-gear.md)。`SetHat` 在 `Present` 前取拾取后生效的帽款。职业帽和十款外观始终随头骨，工具收起不换帽。`HatEdge` 根据实际帽面调整翻滚接地与高帽上方的标记。改骨骼名后用 `CheckHats` 核对两职的挂点、翻滚和分层，用 `CheckAppearance` 核对休息与眩晕时调色后复工的表现。

验证双向出洞、翻滚前后相位连续、起身穿戴、左右镜像、上下换向、拐角过渡、侧墙取镐与收镐、挥镐接触和离手帧。由用户手动 Play，按 [项目规范](../../CLAUDE.md) 反馈截图或异常。
