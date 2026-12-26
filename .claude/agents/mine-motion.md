---
name: mine-motion
description: 桌面矿场的工人骨骼动画。处理制作人庆祝舞蹈、工人出洞团身、落地翻滚与起身、矿工侧攀和顶攀、挥镐、搬运工抱矿与投掷、拖拽挣扎、自由下落、休息和眩晕的表情动作，以及动作衔接和握点问题。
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

# 矿场工人动作

八个 AI 整模沿用工人状态机和代码动作。重新导出时核对覆盖控制器的两段动画、短臂取镐、支撑手漂移和 [整模接地点](../../Assets/Scripts/Mining/Art/WorkerRigDeepSeek.cs)，DeepSeek 检查尾鳍。其余七个角色改网格后用 WorkerSilhouette.Bake 重新采样左右两向接地高度。

身体拾取完成后，`MineView.SyncEquipment` 让新 `WorkerRig` 先 `Join` 本人的原动画组并继承唤醒序号，再让旧实例 `Retire`。同组其余人保留控制器与时间。用 `MineChunkGraphicTests.VerifyBodies` 检查实际派送、混用、切回原版与末位卸载。

图鉴离屏录制时逐帧烘焙预览副本的蒙皮。用[成片检查脚本](../scripts/check_ai_motion.py)核对步行、抱矿和两侧转身的实际步幅，避免把根节点或道具位移误判为肢体动作。

先读 [mine-motion-system](../skills/mine-motion-system/SKILL.md)。从 [WorkerRig.cs](../../Assets/Scripts/Mining/Art/WorkerRig.cs) 的 `Bind`、`Present`、`ApplyPose` 和 `ApplyJoints` 核对骨骼、朝向、动作相位与显示位置。

- 游戏内制作人页开启庆祝时，由 `Celebrate` 接替 `Present`。保留工作动作和取镐进度，临时收起工具、手持矿块、绳索与标记。原工人和八款整模共用笑脸帧、`Dance` 和 `Limb.DanceStep`。核对跑步入场、扬手踢腿、开合跳和退场后首帧的装备、表情与握点。
- 每个矿场按全员工人下标的奇偶共享两张手动 `PlayableGraph`，每人保留独立的控制器、步速和采样时钟。所有工人调用 `Present` 后按组 `Flush`，无请求的组不求值。根位移、侧攀和顶边首镐取镐逐帧跟随。持续侧攀和顶边取镐由关节直接驱动，避免重复求值动画图。常规关节和休息标记按 30 Hz 交错更新。首帧、变向、换装、货物或停工状态变化、落镐和倍率变化立即刷新。编辑态的 `Pose` 保留逐次完整预览。
- 同位遮挡通过 `Present` 核对。根节点深度由全局工人序号确定，只有被鼠标拖起时临时置于最前，松手即恢复原深度。
- `Drag` 调用 `Struggle` 交替抓挠踢蹬，`Fall` 调用 `FreeFall` 上扬双臂，两段 `Phase` 分别按秒累计。触地后 `FallStunned` 改用 `StaggerAfterFall` 缓冲、回弹和摇晃。短距离松手直接复工。核对长按超过一秒后动作持续、侧墙偏移清零、帽服跟随与工具恢复。
- [轻量网格工具](../../Assets/Editor/MineWorkerMeshes.cs)仅烘焙身体和发型，保留表情、描边及四权重蒙皮。替换源模型后在编辑态运行「游戏 → 屏幕矿工 → 重建工人轻量网格」，再运行 [MineWorkerTests](../../Assets/Editor/MineWorkerTests.cs)。
- `WallClimb` 分别计算侧墙上爬与下爬，两侧均无绳。换手按实际升降距离推进，检查支撑手与对侧脚尖的高度。
- 顶攀转仰挖时，`ShiftCeiling` 从最后一帧抓索姿势接入首镐，先屈膝下沉，再反手取镐。双绳依次转至腰间，检查两向接镐和下一镐不重复取镐。`SetRope` 在进出顶边时控制显隐，`ApplyRopes` 在关节采样后对齐挂点。
- [WorkerRigPause.cs](../../Assets/Scripts/Mining/Art/WorkerRigPause.cs) 按 `PauseTime` 叠加闭眼呼吸、转圈眼与身体摇晃。侧挖打盹前通过 `WallReturn` 反向播放 `ShiftWall`，回墙后背镐撑墙。顶边双绳承重，远手放低扶绳，地面屈膝抱矿。落矿砸晕时始终托住已有货物，摔晕时空手。恢复相同动作时也要还原表情和脚步。点醒时 `UpdateWakeMark` 在关节采样后定位感叹号，顶边保持在双绳中间。
- 侧攀切换为开采时，`UpdateTransfer` 保存当前关节姿势，`ShiftWall` 用首镐蓄力阶段完成屈膝、蹬离、取镐与落脚。`PickFrame` 使侧挖骨架朝矿体移动身高的 0.24 倍，收镐沿用该位置起步。离开矿点按攀爬步幅收镐，检查中途被玩家挖完时能否接续。
- 地面 `Walk` 和 `Carry` 共用 0.8 秒的 Move 曲线。每个完整周期的投影路程约为身高的三分之一，核对时要考虑 62° 转向。
- 到达换装地点后，`Present` 从 `Delivery.Pickup` 读取进度，`PickUpGear` 在原地屈膝俯身、探手和抬头。矿工握住旧镐，空手搬运工伸近侧手，带矿时双手继续托矿。用 `MineWorkerTests.CheckPickupPose` 核对左右取物、脚底和复位。
- 出洞的 `Eject → Roll → Rise` 由 `Arrival` 处理团身和旋转，`PlaceOnGround` 只修正骨架高度。三段共用脚底基准，各自从相位 0 推进到 1。翻滚行程和模型大小一起按所在矿场的 `Scale` 缩放，身高变化时关节角和动作相位保持不变。
- 位移和伤害时机归 [MineWorldWorkers.cs](../../Assets/Scripts/Mining/MineWorldWorkers.cs)。只在骨架上调整视觉偏移，保持矿点命中位置和投掷起点一致。
- 装备网格、个人换装与 RGB 肤色见 [mine-gear](mine-gear.md)。`SetHat`、`SetSuit` 在 `Present` 前取拾取后生效的帽款和服装。职业帽和十七款商店帽跟随头骨，衣身和两袖跟随本人髋骨、脊柱和上臂。第 12～15 套动物装和第 16、17 套战衣还随两侧前臂、大腿、小腿和脚转动。收起工具时保留帽服。检查抬臂与迈步时袖口、鳍翼和蹼脚的跟随，以及环纹尾巴和披风与背镐的遮挡。
- `HatEdge` 根据实际帽面调整翻滚接地与高帽上方的标记。改骨骼名后用 `CheckHats` 核对两职的挂点、翻滚和分层，用 `CheckSuits` 核对衣袖与四肢绑定，用 `CheckAppearance` 核对休息与眩晕时调色后复工的表现。

验证双向出洞、翻滚前后相位连续、起身穿戴、左右镜像、上下换向、拐角过渡、侧墙取镐与收镐、挥镐接触和离手帧。由用户手动 Play，按 [项目规范](../../CLAUDE.md) 反馈截图或异常。
