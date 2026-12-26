---
name: mine-view
description: ScreenMiner 矿场显示层。维护个人身体换装、工人模型定位、拖拽分层、休息与眩晕标记、矿点耐久、地面散矿和空中矿块、打击碎屑与收款飘字，排查错位、残影及挂机时图元数量增长。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-view-system
watched_files:
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/UI/MineVeinGraphic.cs
  - Assets/Scripts/Mining/UI/MineChunkGraphic.cs
  - Assets/Scripts/Mining/UI/MineSparkGraphic.cs
  - Assets/Resources/MineSparkMotion.compute
  - Assets/Resources/MineSparkDraw.shader
  - Assets/Scripts/Mining/Art/WorkerRig.cs
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
---

# 矿场显示与反馈

局内制作人名单开启庆祝时，`MineView.SetCelebrating` 暂时显示全部员工，包含未出洞者。矿面和矿物画布收起，`DrawCelebration` 只改变模型姿势、比例与站位。结束后恢复原显隐、工作位置和出洞次序。

`MineView.SyncEquipment` 在工人出场或 `ProgressRevision` 改变时核对实穿身体。0 号使用原工人，1～8 号读取场景中的 `bodyPrefabs[款号 - 1]`。只有身体款号改变才重建该人的实例。新模型先加入原来的动画组，旧模型再通过 `WorkerRig.Retire` 撤下。观察切回原版时帽服恢复，同组工人继续原来的动作。预制体不预挂 WorkerRig。

先读 [mine-view-system](../skills/mine-view-system/SKILL.md)，从 [MineView.Draw](../../Assets/Scripts/Mining/UI/MineView.cs) 核对逻辑数据与画面。

`MineView.SetHidden` 一起开关工人模型层与矿物画布。隐藏期间不采样工人、矿脉和矿块，不积压碎屑或飘字。恢复时按最新状态立即重画，核对隐藏期间出洞、换装、移车或缩放的结果。

- 工人、装备、矿点、矿块与耐久条按本局 `Scale` 同步变化，设置 100% 对应原始美术的 4/5。`ApplySize` 更新工人，散矿按重排结果采样。[MineVeinGraphic](../../Assets/Scripts/Mining/UI/MineVeinGraphic.cs) 按 `VeinRevision` 更新工人后方的一张矿点网格和画布上的一张耐久条网格，序号大者在前。耐久、地面和空中矿块、前景反馈依次显示。动作交给 [mine-motion](mine-motion.md)，装备交给 [mine-gear](mine-gear.md)，图标和矿石图案交给 [mine-pixels](mine-pixels.md)。
- 按世界发射顺序创建模型，跳过 `Waiting`。首次 `Present` 前按奇偶加入本矿场的两个动画组，所有人提交后各组调用一次 `Flush`。工人按 `Workers` 下标由前向后排列，身体与装备同层。顶攀转仰挖时检查顶锚平滑分开、绳端从双手转到腰部。挂稳后及打盹时顶锚不随身体摆动。拖起的工人临时在所有工人前方，松手恢复原序号，动画分组保持不变。人数变化时矿面随队尾后移，矿点之间仍保持大序号在前。
- 身体、帽子、服装和工具按职业内序号读取，全局序号用于模型复用、分组和深度。整模自带服饰及独立彩色表情。个人 `SetSkin` 独立于进度版本，在休息和拖拽期间仍即时生效，近黑色不透出桌面。
- `DrawDelivery` 在前景层按 `GearSlot` 复用装备图标或身体头像，按 `Delivery.Position` 跟随飞行、落地与拾取。帽子从伸手一侧划弧到头顶，服装抬到胸前。未领取前仍使用旧穿戴，特效关闭不隐藏派送，不拦截输入。
- 矿点和散矿按 `WorkerGear.OreTiers` 缓存十级 UV。每帧按同一个 `dt` 先推进矿场再绘制，目标帧率由玩家手动选择。`WorkerRig.Present` 每帧同步根位移、侧攀手脚与顶边取镐，常规姿势和标记按 30 Hz 节拍采样，低于 30 FPS 时每帧采样。检查出洞、转向、落镐、抛出和复工等关键帧立即刷新。手动拾取和搬运投递的矿块共用空中图元，入账数字沿用矿车的金色和深紫描边，统一跟随车斗。
- 透传 `Resting`、`Stunned`、`FallStunned`、`PauseTime` 和 `WakeRevision` 给骨架。点醒时检查三个 Z 切换为一个跟随工人的感叹号。[WorkerRigPause.cs](../../Assets/Scripts/Mining/Art/WorkerRigPause.cs) 管理脸部和头顶符号，关闭粒子效果后仍显示。侧挖 `WallReturn` 时尚无标记，贴墙后按 `WallReach` 核对显示位置与唤醒点。拖拽和下落时清除贴墙偏移，摔晕标记从触地开始。抓取与唤醒由世界层判定，标记不接收输入。
- 地面与空中各用一张 [MineChunkGraphic](../../Assets/Scripts/Mining/UI/MineChunkGraphic.cs) 网格。地面跟随版本号刷新，按槽位复用未变的落点和图集坐标，移车或重排按 `GroundLayoutRevision` 重算位置，纯淡出帧用 `UpdateFade` 只更新顶点颜色，空中逐帧采样，弹跳转正后才切换到地面。按每块的连续坐标和原顺序绘制，核对车身两侧与重叠点击。预订、掉落、点击及售出结果以 [MineWorld](../../Assets/Scripts/Mining/MineWorld.cs) 为准。
- [MineSparkGraphic](../../Assets/Scripts/Mining/UI/MineSparkGraphic.cs) 只显示矿面附近的短时碎屑。计算着色器与绘制材质共享缓冲，缺少支持时改用精简网格。保留桌面视野，不增加矿石堆高和相互碰撞。矿物、耐久条、碎屑和飘字均不拦截 UI 射线。
- 移车时检查交付位置和飘字，切换档位时检查模型和粒子是否清理。对应入口见 [mine-cart](mine-cart.md) 与 [mine-session](mine-session.md)。

交付时说明逻辑验证和画面验证各自的结果。按 [项目规范](../../CLAUDE.md) 由用户手动 Play 检查实际画面。
