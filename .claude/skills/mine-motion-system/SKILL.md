---
name: mine-motion-system
description: 修改或排查 ScreenMiner 工人动画时使用。触发场景包括 WorkerPose、WorkerRig 骨骼与握点、制作人庆祝舞蹈、团身出洞、落地翻滚与起身、左右墙上爬和下爬、横移取镐、顶边悬挂、挥镐落点、抱矿、投掷、拖拽挣扎、自由下落、休息与眩晕表情动作、切换动作时的瞬移。
watched_files:
  - Assets/Scripts/Mining/Art/WorkerRig.cs
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
  - Assets/Resources/MineWorkerBody.asset
  - Assets/Resources/MineWorkerHair.asset
  - Assets/Editor/MineWorkerMeshes.cs
  - Assets/LoadResources/Characters/Worker/Worker.prefab
  - Assets/LoadResources/Characters/Worker/Worker.fbx
  - Assets/LoadResources/Characters/Worker/Worker.controller
  - Assets/Scripts/Mining/Art/WorkerRigDeepSeek.cs
  - Assets/Scripts/Mining/Art/WorkerSilhouette.cs
  - Assets/LoadResources/Characters/GPT/
  - Assets/LoadResources/Characters/Claude/
  - Assets/LoadResources/Characters/Gemini/
  - Assets/LoadResources/Characters/Grok/
  - Assets/LoadResources/Characters/Kimi/
  - Assets/LoadResources/Characters/Qwen/
  - Assets/LoadResources/Characters/GLM/
  - Assets/LoadResources/Characters/DeepSeek/DeepSeek.prefab
  - Assets/LoadResources/Characters/DeepSeek/DeepSeekGame.fbx
  - Assets/LoadResources/Characters/DeepSeek/DeepSeek.overrideController
---

# 工人骨骼动作

## AI 整模

DeepSeek、GPT、Claude、Gemini、Grok、Kimi、Qwen 和 GLM 通过各自的覆盖控制器复用 Worker 的状态与切换条件。Idle 和 Move 取自同名 Game.fbx，原工人的位置曲线会改变肩位和臂长。保留两侧 Grip。改比例后复核侧攀支撑手、反手取镐、顶边提身和放松、镐尖落点及投掷离手坐标。

DeepSeekBody 沿用 [WorkerRigDeepSeek.cs](../../../Assets/Scripts/Mining/Art/WorkerRigDeepSeek.cs) 的头发、尾鳍和鞋底支撑点。其余七个预制体的根保留 [WorkerSilhouette](../../../Assets/Scripts/Mining/Art/WorkerSilhouette.cs)。网格轮廓改变后，向 Bake 传入同模型预览副本的 WorkerRig，在干净预制根保存双向出洞末段、翻滚和起身的采样高度。运行时只插值，不读回网格。

见[AI 角色源文件与署名](../../../README.md#ai-角色源文件与署名)。在 Blender 4.5 中编辑 `ArtSource/角色名-Game/角色名Game.blend`。重新生成会覆盖同名源文件，先保留手工修改。核对导出的 FBX 和两张图集后，更新 Unity 角色目录并保留原有的 .meta。归档时检查颜色图已打包，表情图已放入 Unity，AI 角色源目录仅保留 .blend，清掉预览、导出副本和检查报告。

用 PreviewRenderUtility 连续录制时，每个预览副本在动画和 Pose 采样之后调用 BakeMesh，使用同一局部坐标下的临时 MeshRenderer 显示当帧网格并同步表情属性块。该处理仅用于离屏预览。更新图鉴后执行 `& .claude/scripts/run-python.ps1 .claude/scripts/check_ai_motion.py`，核对成片中双脚交替和转身步幅。

## 先定位动作来源

1. [MineWorldWorkers.cs](../../../Assets/Scripts/Mining/MineWorldWorkers.cs) 的 `PositionEntrance`、`Follow`、`MoveMiner`、`MovePorter`、`Throw` 决定状态、方向与相位。工人调度见 [mine-workers-system](../mine-workers-system/SKILL.md)。
2. [MineView.Draw](../../../Assets/Scripts/Mining/UI/MineView.cs) 设置统一缩放，首次出场或进度改变时 `SyncEquipment` 按职业内序号读取本人身体与工具。原工人通过 `SetHat` 和 `SetSuit` 更新帽服。每帧调用 `Present(worker, index, equipmentLevel, dt, resized)`，随后用 `SetSkin(Color32)` 同步两套表情属性块中的个人 RGB，跳过骨骼采样时仍能立即换色。近黑色通过 `DisplaySkin` 提亮，避免阴影透出桌面。脚底位置变化时立即更新模型根。坐标映射见 [mine-view-system](../mine-view-system/SKILL.md)。
3. [WorkerRig.cs](../../../Assets/Scripts/Mining/Art/WorkerRig.cs) 在加入动画组或首次独立预览时绑定 `Rig/Hips/Spine/Head`、左右臂的 `Grip.L/R` 和腿骨。模型正脸朝负 Z，`Rig` 已绕 X 旋转 90°。朝向 -1 为左、+1 为右，侧攀时表示墙所在侧。

## 轻量网格

替换原始 FBX 后，在编辑态运行「游戏 → 屏幕矿工 → 重建工人轻量网格」。[MineWorkerMeshes.Bake](../../../Assets/Editor/MineWorkerMeshes.cs) 使用预制体中的原网格，合并 UV0 接缝，锁定表情和脚底，沿短边折叠到原有端点，再用相同的权重和相反的法线重建反壳。身体含描边共 4,100 面，头发 520 面，分别由所有工人共享。表情使用 UV1（Mesh.uv2），不能丢掉。原模型、预制体和控制器不被覆盖。

服装用 `Bone2` 按高度混合髋骨和脊柱，袖管和附属造型跟随同侧 `UpperArm`。第 12～15 套竹叶背心、栗尾短衫、企鹅礼服、浪花水手服和第 16、17 套蛛网战衣、夜巡披风通过 `SuitLimbs` 额外绑定两侧 `Forearm`、`Thigh`、`Shin`、`Foot`。手掌随前臂，鞋面与蹼趾随脚，鳍翼随上臂。用 `CheckSuits` 内的 `SuitBones` 和 `CheckSuitBinding` 对比待机与拖拽的烘焙网格，核对各侧衣袖和手脚在对应骨骼的局部位置。

身体保持 `Bone4`，避免侧攀和翻滚时关节缩进。更换骨骼或发型时，检查 `BindMeshes` 对原网格名、骨骼数量和发型路径的判断，重新生成后运行 [MineWorkerTests.Run](../../../Assets/Editor/MineWorkerTests.cs)。在 50%、100%、150% 下分别核对双墙、握点、帽檐与脚底。

## 采样与过渡

- 身体款号在拾取提交后变化。新实例按原下标 `Join`，同步唤醒序号，绑定自己的控制器和共享装备。旧实例 `Retire` 立即停用并调用 `Unbind`，在组求值前移除旧输出。帧末 `OnDestroy` 不重复释放。其他工人保留原控制器。换回原版时恢复帽服。用 `MineChunkGraphicTests.VerifyBodies` 核对同组数量、穿戴与隐藏期间换装。
- `BindMeshes` 给匹配的实例换用 [身体](../../../Assets/Resources/MineWorkerBody.asset)和[头发](../../../Assets/Resources/MineWorkerHair.asset)网格，保留原骨架。运行时 `BindController` 将实例上的控制器交给 `AnimatorControllerPlayable`，通过手动 `PlayableGraph` 输出到同一个 Animator。模型首次绑定前由 `Join` 按全局下标奇偶选择本矿场的 `AnimationGroup`。避免自动播放和手动采样重复求值。`OnDestroy` 移除个人输出和控制器，最后一位离场时释放组图。独立预览可单独绑定。
- `Present` 用 `Workers` 下标乘 `DepthStep` 确定根节点 Z，先加入者在前。只有 `Drag` 使用 `-DepthStep`，松手恢复原深度。矿工与搬运工各自的 `Worker.Index` 会重复，不能用来分层。根节点间距按最大身高预留，改变倍率无需重排。
- `Present` 累计真实帧间隔，常规动作按 30 Hz 采样，相邻工人的时钟错开半个周期。慢帧直接显示最新状态。`ApplyPose` 将本次步幅换算成播放速率，保留真实采样间隔。全员 `Present` 后，每个有请求的组只在 `Flush` 内推进一次 Idle / Move，再用 `ApplyJoints` 同步骨骼、装备、绳索和头顶标记。两次采样之间它们随模型根平移。持续侧攀和 `DrawingCeilingPick` 期间，`ApplyJoints` 分别按行程和首镐进度逐帧写入关节与装备，无需反复调度控制器。
- 同组其他人触发关键帧时，未采样者保留输出连接，控制器速度置零并暂时关闭 Animator 的骨骼写入。单设速度零仍会覆盖手脚。恢复采样时按个人速度推进，使用 `MineWorkerTests.CheckAnimationGroups` 对照独立图的相位、骨骼和卸载。
- 首帧和倍率调整强制更新。`NeedsPose` 在动作、朝向、工具、帽款、服装、手中矿块或停工状态变化时立即刷新，也处理再次受击的计时重置、落镐相位 1 和跨周期跳过 1 的情况。检查慢帧跨过首镐末尾后不会重复取镐。
- 独立预览用 `Pose(pose, facing, phase, equipmentLevel, cargoTier, resting, stunned, pauseTime, fallStunned, pickup)`，后五项可省略。摔晕同时传入 `stunned: true` 与 `fallStunned: true`。每次调用立即应用完整姿势。

## 制作人庆祝

整模扬手时向镜头一侧转肩并把前臂前伸，避免短臂藏进发饰。用正交相机对照原工人和八款整模在扬手踢腿与最高跳时的手掌轮廓。

- 庆祝期间，显示层每帧调用 `Celebrate(position, index, equipmentLevel, beat, arrival, direction)` 代替 `Present`，传入脚底像素坐标、全局下标、带符号的工具等级、整队后的拍数、个人入场进度和移动方向。入场期间拍数为负，`arrival` 从 0 到 1，最后 28% 由小跑平滑转向镜头。
- `Dance` 每十六拍循环。前四拍左右扬手踢腿，后四拍开合跳，再镜像奇数下标的动作，最后一拍全员高跳。`Limb.DanceStep` 让跑步时对侧摆臂、舞蹈时同侧扬手。两类模型均用表情帧 1。比较 0.5、1.5 拍的手脚与 4.5、15.5 拍的离地高度。
- 保留工作 `pose`、`phase`、`lastPosition`、`transfer` 与控制器时间。庆祝直接写关节，不调度动画图。`ApplyEquipment` 依据 `Unarmed` 暂藏工具和货物，保留帽子和服装。恢复时 `Present` 重写根位置，`ApplyPose` 强制更新控制器、双绳、外观和状态标记。检查顶边取镐、抱矿打盹和刚点醒时进出庆祝，确保动作、握点和状态均恢复。

## 按状态修改

| 动作 | 入口与约束 |
| --- | --- |
| Eject、Roll、Rise | `Arrival` 围绕团身中心前翻，`Limb.Fold` 屈膝抱腿并在起身时探手平衡。保留本人的帽子和服装。 |
| Drag | `Struggle` 用髋部反向摆动稳定头部，双臂轮流向上抓，双腿以另一节奏踢蹬。清除贴墙偏移与挂绳，按抓取后的脚底坐标逐帧移动。 |
| Fall | `FreeFall` 令工人仰身低头闭眼，双臂上扬，腿部外展。高度与触地由世界层计算。两种空中动作的 `Phase` 各自从零起按秒累计，保留超过一秒的值。 |
| Idle、Walk | [Worker.controller](../../../Assets/LoadResources/Characters/Worker/Worker.controller) 以 `IsMoving` 切换 Idle / Move。Move 一周期 0.8 秒。每只脚接地时后移 0.354 模型单位，按 62° 朝向投影后两步约为 0.333 倍身高。`AdvanceStride` 与 `Carry` 共用步幅，按相邻采样的相位差播放，保留 3.3 倍播放上限。 |
| WallClimb | `WallClimb` 前倾抬头，每上升 `WallStride`（身高的 0.48 倍）完成一轮。三角波驱动左右 `Limb.ClimbSide`，支撑手和对侧 `ClimbLeg` 在半周内抵消身体升高量，换手时收肘屈膝。 |
| WallDescend | 下爬相位随高度递减。`WallClimb` 下爬分支让躯干后仰、偏头看下方，`Limb.DescendSide` 在承重手一侧伸脚试探，脚尖抵墙后再换手。左右肢体相差半个周期。 |
| CeilingClimb | `CeilingClimb` 控制后仰和摆腿，双手抓索。`TetherHeight` 与侧墙的 `ClimbOffset` 都取距离和身高的固定比例，根节点已应用本局倍率。 |
| WallMine、CeilingMine | `SwingFrame` 统一计算横挥和仰挥节奏，由 `PickFrame` 和 `CeilingMine` 分别给出姿势。`PickFrame` 用 `MineOffset` 将侧挖骨架向矿体平移 0.24 倍身高，保持脚底寻路坐标。相位接近 1 时镐喙接触矿点，近侧手挥镐。仰挖时远手放低扶绳，`ApplyRopes` 以髋骨上方为腰心，沿屏幕横轴分开两个挂点，分别连到同侧顶锚。 |
| Carry、Throw | `Carry` 通过 `HoldOre` 以两手握点中点托矿，走路沿用 Move 的腿部动作。离手位置对齐 `MineWorld.Throw`，货物归零时隐藏手持矿块。 |
| 到达派送落点后的 Idle 或 Carry | `Present` 按 `worker.Delivery.Pickup` 的 0～1 进度采样，起止帧立即刷新。暂时停步，由 `PickUpGear` 屈膝俯身，36% 时最低，随后抬手与抬头复位。矿工近手继续握原镐，空手搬运工以近手接取，有货时双手始终 `HoldOre`。拖放或停工优先。装备与进度只由世界层提交。 |

所有骨骼覆盖在 Animator 采样后进行。视觉变化不修改工人的目标、路径、伤害和入账。调整模型比例、服装、帽子或工具挂点时核对 [mine-gear-system](../mine-gear-system/SKILL.md)。

## 休息和眩晕

- 从脚底离地严格超过两倍身高的位置松手才进入 `Fall`。触地时 `Pose` 切回 `Idle`，`FallStunned` 和 `Stunned` 同时为真。两职由 `StaggerAfterFall` 屈膝缓冲、回弹并张臂摇晃，沿用落矿眩晕的转圈眼、星星和时长。若搬运工又被砸中，按新的眩晕来源换回 `PauseGround`。低处松手直接恢复工具和工作动作。
- [WorkerRigPause.cs](../../../Assets/Scripts/Mining/Art/WorkerRigPause.cs) 在已有 `WorkerPose` 上叠加状态。用世界层的 `PauseTime` 秒数同步身体、脸部和头顶符号，重复受击会重新计时。停工时暂停 Move，`SetPause` 在状态变化时通知 `ApplyPose`，即使仍是 Carry 也要恢复脚步及原表情。
- 矿工敲碎矿脉时从击中姿势过渡。侧墙 `WallReturn` 由 `PickFrame(1, 0)` 起步，0.36 秒内沿 `ShiftWall` 反向回到 `WallClimb` 的起始帧。`RestWall` 保持 `ClimbOffset`，镐留在背上，远手和高脚撑墙。`MineWorld.WallReach` 同步身体位置与点击范围，醒来直接攀爬。顶部 `RestCeiling` 沿用仰挖双绳，腰部挂点随呼吸起伏，双腿悬荡。搬运工 `PauseGround` 屈膝打盹，受击后下沉再摇晃。空手张臂，有货时复用 `HoldOre`。
- `MakeFace` 生成两套四帧红通道贴图。`UpdatePauseMarks` 只在换帧时改表情属性块，睡眼与嘴型跟随呼吸，屈膝最低点需在长帽檐下露出双眼，转圈眼与头顶星星共同表示眩晕。标记始终面向相机，并随头部移动。`Present` 按 `WakeRevision` 识别点醒，`SetWakeMark` 用采样间隔独立计时，再次停工或拖起时中止。`UpdateWakeMark` 在关节更新后控制感叹号弹起和缩小，顶边用双绳中心与 `TetherHeight` 限制位置。
- 底边靠近屏幕两端时由 `MineWorld.PauseInset` 计算手套、星星与睡眠标记需要的边距，`FitGroundPause` 按当前身高换算为模型单位。`poseOffset` 只平移骨架，恢复时收回。标记离开屏幕时检查传入的靠边补偿和 `world.WorkerHeight`。
- 编辑态用同一实例比较暂停 0、0.12、0.4、0.8 秒的姿势。分别测试侧墙和顶部的休息、抱矿休息转眩晕、空手受击、原地恢复。退出暂停后，编辑态用起身末帧复位，运行时由 Animator 采样。检查展示的货物等级和头顶符号。非 Play 的临时预览场景不会自动执行普通组件的销毁回调，关闭场景前对每个已绑定的临时工人各执行一次 `OnDestroy`，确认表情与装备的共享计数恢复到预览前的值。运行时由 Unity 自动回收。

## 侧墙横移与取镐

- 同一侧墙上，`UpdateTransfer` 在攀爬与开采互换时保存已经显示的 `WallFrame`。`ShiftWall` 依次插值到屈膝支撑、反手接镐、借矿沿落脚和挥镐蓄力。横移与关节姿势共用进度，`ApplyWall` 先应用骨骼再更新握点。0.14 秒的普通贴边偏移用于进出转角。
- 进入矿点占首镐相位 0～0.66，随后按正常节奏挥下。取镐只在动作切换时发生一次。收镐从离开矿点的首帧开始，实际升降路程达到 0.6 个周期即完成贴墙。慢帧跨过整轮也按路程计算，缩放重排不计入路程。玩家抢先挖完且尚未蹬离墙面时，直接从当前姿势转回攀爬。
- 编辑态预览时在同一个工人实例上先设置 `WallClimb` 或 `WallDescend`，再按顺序设置 `WallMine` 相位 0、0.1452、0.33、0.5148、0.66、0.975 和 1。保持朝向，切回上爬从 0 递增到 0.6，切回下爬从 1 递减到 0.4。单独预览开采姿势不会触发攀爬转接。

## 顶边横移转仰挖

- 同向从 `CeilingClimb` 进入 `CeilingMine` 时，`UpdateTransfer` 保留已显示的 `WallFrame`，`ceilingReach` 保留顶锚间距。`ShiftCeiling` 在首镐相位 0～`WindupEnd`（0.66）内完成下沉、接镐和摆到身前。相位回绕或停工时退出交接，单独预览仰挖直接使用循环姿势。
- 用 `MineWorkerTests.CheckCeilingTransfer` 核对两个方向和换手两端。相位 0 应保持原姿势，0.33 时近手贴到背挂点，随后镐头从腰下摆到身前。`ApplyRopes` 先将近手、再将远手的绳端移到腰间，顶锚展开后保持固定。

## 出洞与着地

- 等待队列由世界层控制，`MineView` 跳过 `Waiting`。飞行、地滚和起身分别传入 0～1 相位，根的 Y 坐标已经包含抛物线高度，无需另加团身半径。
- `Eject` 从 -18° 转到 472°，`Roll` 从 472° 延续到 710°，`Rise` 展开到 720°。朝向决定镜像。滚动行程为 `105 × world.Scale`，默认 84 像素，对应约 20 像素的团身半径。调整模型比例时保持滚动行程与半径同比变化。
- `PlaceOnGround` 在飞行末段过渡到接地计算，取帽面、躯干及四肢中最低的支撑点。只平移 Rig，不改模型根坐标。`WorkerGear.HatEdge` 按当前头骨矩阵取帽面极值，包含长耳、帽尖及帽檐。`MarkAnchor` 使用同一数据抬高商店帽上方的休息、眩晕和点醒标记。用 `MineWorkerTests.CheckHats` 核对翻滚、拖拽、复用和恢复默认帽。

## 验证

- 连续预览 `Drag` 的 0、1、1.2 秒及 `Fall` 的 0、0.15 秒，检查颈肩、双臂和踢腿动作。摔晕对比落地后 0、0.06、0.2、0.4 秒，检查下蹲、回弹和眩晕标记。用左右墙和顶边预览实例复核拖起时无残留偏移、绳索或握镐动作。
- 用 `MineWorkerTests.CheckPickupPose` 采样 `pickup` 为 0、0.36、0.72 和复位后的 0，分别检查两侧朝向、双脚接地、工具与手掌同步、抱矿握点和抬头复位。
- 编译后用独立的编辑态临时实例比较 `Pose` 在相位 0、0.25、0.5、0.75 和 1 的姿势，左右各测一次，结束后释放临时实例。按 [项目规范](../../../CLAUDE.md) 使用 Unity MCP。
- 对照飞行末与翻滚首帧、翻滚末与起身首帧，检查旋转方向、贴地与帽子跟随。复核起身后恢复个人工具、姿势归正。用 `MineWorkerTests.CheckAppearance` 核对休息中换肤与拖拽中换装后的表现。
- 用 `DescendWalls` 核对双墙升降行程和往返相位，`MineWorkerTests.CheckWallStride` 检查同组其他人走路时支撑手脚纵向漂移小于一像素。预览下爬时核对头灯与屏幕侧边、手肘和膝盖是否穿插，比较上下爬的视线和脚尖落点。
- 请用户手动 Play 检查连续动作。留意侧面到顶部转角、侧攀停下开挖、挖完切回移动、抱矿投出后恢复行走，有无漂移、穿插或残留绳索。编辑态静态姿势无法确认实时过渡。
