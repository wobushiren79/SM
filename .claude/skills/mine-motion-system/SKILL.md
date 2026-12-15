---
name: mine-motion-system
description: 修改或排查 ScreenMiner 工人动画时使用。触发场景包括 WorkerPose、WorkerRig 骨骼与握点、团身出洞、落地翻滚与起身、左右墙上爬和下爬、横移取镐、顶边悬挂、挥镐落点、抱矿、投掷、休息与眩晕表情动作、切换动作时的瞬移。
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

# 工人骨骼动作

## 先定位动作来源

1. [MineWorldWorkers.cs](../../../Assets/Scripts/Mining/MineWorldWorkers.cs) 的 `PositionEntrance`、`Follow`、`MoveMiner`、`MovePorter`、`Throw` 决定状态、方向与相位。工人调度见 [mine-workers-system](../mine-workers-system/SKILL.md)。
2. [MineView.Draw](../../../Assets/Scripts/Mining/UI/MineView.cs) 设置统一缩放，逐帧调用 `Present(worker, index, equipmentLevel, dt, resized)`。脚底位置变化时立即更新模型根。坐标映射见 [mine-view-system](../mine-view-system/SKILL.md)。
3. [WorkerRig.cs](../../../Assets/Scripts/Mining/Art/WorkerRig.cs) 延迟绑定 `Rig/Hips/Spine/Head`、左右臂的 `Grip.L/R` 和腿骨。模型正脸朝负 Z，`Rig` 已绕 X 旋转 90°。朝向 -1 为左、+1 为右，侧攀时表示墙所在侧。

## 轻量网格

替换原始 FBX 后，在编辑态运行「游戏 → 屏幕矿工 → 重建工人轻量网格」。[MineWorkerMeshes.Bake](../../../Assets/Editor/MineWorkerMeshes.cs) 使用预制体中的原网格，合并 UV0 接缝，锁定表情和脚底，沿短边折叠到原有端点，再用相同的权重和相反的法线重建反壳。身体含描边共 4,100 面，头发 520 面，分别由所有工人共享。表情使用 UV1（Mesh.uv2），不能丢掉。原模型、预制体和控制器不被覆盖。

身体保持 Bone4，避免侧攀和翻滚时关节缩进。更换骨骼或发型时，检查 `BindMeshes` 对原网格名、骨骼数量和发型路径的判断，重新生成后运行 [MineWorkerTests.Run](../../../Assets/Editor/MineWorkerTests.cs)。在 50%、100%、150% 下分别核对双墙、握点、帽檐与脚底。

## 采样与过渡

- `BindMeshes` 给匹配的实例换用 [身体](../../../Assets/Resources/MineWorkerBody.asset)和[头发](../../../Assets/Resources/MineWorkerHair.asset)网格，保留原骨架。运行时 `BindController` 将实例上的控制器交给 `AnimatorControllerPlayable`，通过手动 `PlayableGraph` 输出到同一个 Animator。模型首次绑定前由 `Join` 按全局下标奇偶选择本矿场的 `AnimationGroup`。避免自动播放和手动采样重复求值。`OnDestroy` 移除个人输出和控制器，最后一位离场时释放组图。独立预览可单独绑定。
- `Present` 用 `Workers` 下标乘 `DepthStep` 确定根节点 Z，先加入者在前。矿工与搬运工各自的 `Worker.Index` 会重复，不能用来分层。根节点间距按最大身高预留，改变倍率无需重排。
- `Present` 累计真实帧间隔，常规动作按 30 Hz 采样，相邻工人的时钟错开半个周期。慢帧直接显示最新状态。`ApplyPose` 将本次步幅换算成播放速率，保留真实采样间隔。全员 `Present` 后，每个有请求的组只在 `Flush` 内推进一次 Idle / Move，再用 `ApplyJoints` 同步骨骼、装备、绳索和头顶标记。两次采样之间它们随模型根平移。侧墙移动时 `ApplyJoints` 每帧按行程写入手脚和背镐，持续攀爬无需反复调度控制器。
- 同组其他人触发关键帧时，未采样者保留输出连接，控制器速度置零并暂时关闭 Animator 的骨骼写入。单设速度零仍会覆盖手脚。恢复采样时按个人速度推进，使用 `MineWorkerTests.CheckAnimationGroups` 对照独立图的相位、骨骼和卸载。
- 首帧和倍率调整强制更新。`NeedsPose` 在动作、朝向、工具、手中矿块或停工状态变化时立即刷新，也处理再次受击的计时重置、落镐相位 1 和跨周期跳过 1 的情况。检查慢帧跨过首镐末尾后不会重复取镐。
- 独立预览用 `Pose(pose, facing, phase, equipmentLevel, cargoTier, resting, stunned, pauseTime)`，后三项可省略。每次调用立即应用完整姿势。

## 按状态修改

| 动作 | 入口与约束 |
| --- | --- |
| Eject、Roll、Rise | `Arrival` 围绕团身中心前翻，`Limb.Fold` 屈膝抱腿并在起身时探手平衡。仅保留职业帽。 |
| Idle、Walk | [Worker.controller](../../../Assets/LoadResources/Characters/Worker/Worker.controller) 以 `IsMoving` 切换 Idle / Move。Move 一周期 0.8 秒。每只脚接地时后移 0.354 模型单位，按 62° 朝向投影后两步约为 0.333 倍身高。`AdvanceStride` 与 `Carry` 共用步幅，按相邻采样的相位差播放，保留 3.3 倍播放上限。 |
| WallClimb | `WallClimb` 前倾抬头，每上升 `WallStride`（身高的 0.48 倍）完成一轮。三角波驱动左右 `Limb.ClimbSide`，支撑手和对侧 `ClimbLeg` 在半周内抵消身体升高量，换手时收肘屈膝。 |
| WallDescend | 下爬相位随高度递减。`WallClimb` 下爬分支让躯干后仰、偏头看下方，`Limb.DescendSide` 在承重手一侧伸脚试探，脚尖抵墙后再换手。左右肢体相差半个周期。 |
| CeilingClimb | `CeilingClimb` 控制后仰和摆腿，双手抓索。`TetherHeight` 与侧墙的 `ClimbOffset` 都取距离和身高的固定比例，根节点已应用本局倍率。 |
| WallMine、CeilingMine | `WallMine` 和 `CeilingMine` 分别编排横挥、仰挥。`PickFrame` 用 `MineOffset` 将侧挖骨架向矿体平移 0.24 倍身高，保持脚底寻路坐标。相位接近 1 时镐喙接触矿点，近侧手挥镐。仅仰挖时远侧手保留一根绳。 |
| Carry、Throw | `Carry` 通过 `HoldOre` 以两手握点中点托矿，走路沿用 Move 的腿部动作。离手位置对齐 `MineWorld.Throw`，货物归零时隐藏手持矿块。 |

所有骨骼覆盖在 Animator 采样后进行。视觉变化不修改工人的目标、路径、伤害和入账。调整模型比例、帽子或工具挂点时核对 [mine-gear-system](../mine-gear-system/SKILL.md)。

## 休息和眩晕

- [WorkerRigPause.cs](../../../Assets/Scripts/Mining/Art/WorkerRigPause.cs) 在已有 `WorkerPose` 上叠加状态。用世界层的 `PauseTime` 秒数同步身体、脸部和头顶符号，重复受击会重新计时。停工时暂停 Move，`SetPause` 在状态变化时通知 `ApplyPose`，即使仍是 Carry 也要恢复脚步及原表情。
- 矿工敲碎矿脉时从击中姿势过渡。侧墙 `WallReturn` 由 `PickFrame(1, 0)` 起步，0.36 秒内沿 `ShiftWall` 反向回到 `WallClimb` 的起始帧。`RestWall` 保持 `ClimbOffset`，镐留在背上，远手和高脚撑墙。`MineWorld.WallReach` 同步身体位置与点击范围，醒来直接攀爬。顶部 `RestCeiling` 保持单索，双腿悬荡。搬运工 `PauseGround` 屈膝打盹，受击后下沉再摇晃。空手张臂，有货时复用 `HoldOre`。
- `MakeFace` 生成两套四帧红通道贴图。`UpdatePauseMarks` 只在换帧时改表情属性块，睡眼与嘴型跟随呼吸，屈膝最低点需在长帽檐下露出双眼，转圈眼与头顶星星共同表示眩晕。标记始终面向相机，并随头部移动。
- 底边靠近屏幕两端时由 `MineWorld.PauseInset` 计算手套、星星与睡眠标记需要的边距，`FitGroundPause` 按当前身高换算为模型单位。`poseOffset` 只平移骨架，恢复时收回。标记离开屏幕时检查传入的靠边补偿和 `world.WorkerHeight`。
- 编辑态用同一实例比较暂停 0、0.12、0.4、0.8 秒的姿势。分别测试侧墙和顶部的休息、抱矿休息转眩晕、空手受击、原地恢复。退出暂停后，编辑态用起身末帧复位，运行时由 Animator 采样。检查展示的货物等级和头顶符号。非 Play 的临时预览场景不会自动执行普通组件的销毁回调，关闭场景前对每个已绑定的临时工人各执行一次 `OnDestroy`，确认表情与装备的共享计数恢复到预览前的值。运行时由 Unity 自动回收。

## 侧墙横移与取镐

- 同一侧墙上，`UpdateTransfer` 在攀爬与开采互换时保存已经显示的 `WallFrame`。`ShiftWall` 依次插值到屈膝支撑、反手接镐、借矿沿落脚和挥镐蓄力。横移与关节姿势共用进度，`ApplyWall` 先应用骨骼再更新握点。0.14 秒的普通贴边偏移用于进出转角。
- 进入矿点占首镐相位 0～0.66，随后按正常节奏挥下。取镐只在动作切换时发生一次。收镐从离开矿点的首帧开始，实际升降路程达到 0.6 个周期即完成贴墙。慢帧跨过整轮也按路程计算，缩放重排不计入路程。玩家抢先挖完且尚未蹬离墙面时，直接从当前姿势转回攀爬。
- 编辑态预览时在同一个工人实例上先设置 `WallClimb` 或 `WallDescend`，再按顺序设置 `WallMine` 相位 0、0.1452、0.33、0.5148、0.66、0.975 和 1。保持朝向，切回上爬从 0 递增到 0.6，切回下爬从 1 递减到 0.4。单独预览开采姿势不会触发攀爬转接。

## 出洞与着地

- 等待队列由世界层控制，`MineView` 跳过 `Waiting`。飞行、地滚和起身分别传入 0～1 相位，根的 Y 坐标已经包含抛物线高度，无需另加团身半径。
- `Eject` 从 -18° 转到 472°，`Roll` 从 472° 延续到 710°，`Rise` 展开到 720°。朝向决定镜像。滚动行程为 `105 × world.Scale`，默认 84 像素，对应约 20 像素的团身半径。调整模型比例时保持滚动行程与半径同比变化。
- `PlaceOnGround` 在飞行末段过渡到接地计算，取帽壳、头灯或帽檐、躯干及四肢中最低的支撑点。只平移 Rig，不改模型根坐标。换帽型或调整蜷缩动作后检查着地高度。

## 验证

- 编译后用独立的编辑态临时实例比较 `Pose` 在相位 0、0.25、0.5、0.75 和 1 的姿势，左右各测一次，结束后释放临时实例。按 [项目规范](../../../CLAUDE.md) 使用 Unity MCP。
- 对照飞行末与翻滚首帧、翻滚末与起身首帧，检查旋转方向、贴地与帽子跟随。复核起身后工具恢复、姿势归正，入场中升级也能穿戴最新工具。
- 用 `DescendWalls` 核对双墙升降行程和往返相位，`MineWorkerTests.CheckWallStride` 检查同组其他人走路时支撑手脚纵向漂移小于一像素。预览下爬时核对头灯与屏幕侧边、手肘和膝盖是否穿插，比较上下爬的视线和脚尖落点。
- 请用户手动 Play 检查连续动作。留意侧面到顶部转角、侧攀停下开挖、挖完切回移动、抱矿投出后恢复行走，有无漂移、穿插或残留绳索。编辑态静态姿势无法确认实时过渡。
