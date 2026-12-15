---
name: mine-gear-system
description: 创建、调整或排查 ScreenMiner 工人 3D 装备时使用。触发场景包括 WorkerGear 程序化网格、五级矿镐和手套、矿工头灯帽、搬运工长檐帽、矿簇和攀索模型、休息与眩晕时的遮挡、穿模、换装缓存与描边。
watched_files:
  - Assets/Scripts/Mining/Art/WorkerGear.cs
  - Assets/Scripts/Mining/Art/WorkerRig.cs
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
  - Assets/LoadResources/Characters/Worker/Worker.shader
  - Assets/LoadResources/Characters/Worker/Skin.mat
---

# 工人装备与帽子建模

## 穿戴入口

[MineView.Draw](../../../Assets/Scripts/Mining/UI/MineView.cs) 传入工具等级。矿镐取 `game.Level(Talent.Pick)`，手套取 `-game.Level(Talent.Glove)`。使用等级 1～5 选择模型，伤害值和运量只用于玩法。

[WorkerRig.ChangeTools](../../../Assets/Scripts/Mining/Art/WorkerRig.cs) 在首次穿戴或工种变化时，将帽子挂到 `Rig/Hips/Spine/Head`。`Eject`、`Roll`、`Rise` 期间只显示职业帽，隐藏矿镐、手套、货物与挂绳。离开入场状态时即使等级未变，也要按当前等级穿戴工具。动作、握点和朝向见 [mine-motion-system](../mine-motion-system/SKILL.md)。

工人根节点按 `world.WorkerHeight` 统一换算。设置为 100% 时身高基准为 49.6 像素，50%～150% 对应 24.8～74.4 像素，职业帽、镐、手套、矿块和挂绳均继承模型比例。保持装备网格原始尺寸，避免重复缩放。

| 模型 | [WorkerGear.Builder](../../../Assets/Scripts/Mining/Art/WorkerGear.cs) 修改入口 |
| --- | --- |
| 矿工安全帽 | `Helmet` 的黄帽壳、帽脊、深色灯带和朝负 Z 的圆灯。 |
| 搬运工布帽 | `Cap` 的青蓝帽身、长檐、顶扣和菱形帽章。 |
| 矿镐 | `Pick` 以握点为原点、镐喙朝局部正 X。钢、铜、金、翡翠、紫晶五档分别修改。 |
| 手套 | `Glove` 沿前臂局部正 Y 包住手掌，由 `Limb.Glove` 镜像拇指。检查护指和腕部。 |
| 手持矿块与挂绳 | `Ore` 按货物等级选色，`Rope` 由顶部悬挂动作控制长度和显隐。 |

帽壳坐标相对头骨，保留原发型。[Worker.prefab](../../../Assets/LoadResources/Characters/Worker/Worker.prefab) 中 Hair 的局部位置约为 (0, 0.279, -0.025)，绕 X 旋转 90°。当前帽檐从头骨上方约 0.39 开始。更换发型后重新核对头顶与前额的包覆范围。

帽壳、头灯和长檐也参与翻滚接地。调整形状时将 `WorkerRig.PlaceOnGround` 的半椭球宽高和前缘取样点一并核对，检查两种职业倒立、侧身、蹲姿时都不穿地。

侧墙上爬与下爬由 `WallClimb` 分别设置背镐角度，`ApplyWall` 共用背部挂点。下爬时背镐随换手摆动，低头时头灯更靠近墙。调整帽子或镐头后，左右各取一个完整周期，检查帽沿、手臂、背镐和屏幕边界。两侧均隐藏顶边挂绳。

侧攀到开采的交接由 `ShiftWall` 控制。`WallFrame.Tool.x` 为背挂点到近侧 `Grip` 的权重，`Tool.y` 为镐柄旋转角。反手够到背带时，权重在转接进度 0.46～0.54 从 0 变到 1，离开时相反。改握点时同时核对 `reach` 姿势与 `spine.TransformPoint` 的背挂点，避免交接时工具跳动。

休息或眩晕时在 [WorkerRigPause.cs](../../../Assets/Scripts/Mining/Art/WorkerRigPause.cs) 检查 `RestWall`、`RestCeiling` 和 `PauseGround`。侧墙垂镐和顶边单绳各保留真实握点，搬运工用 `HoldOre` 托住同一矿块。帽型改变后要核对低头、摇晃时的眼睛和头顶标记，避免帽檐遮脸。表情只写角色的属性块，装备继续共用原材质。

## 网格与生命周期

- `Loft` 的每个截面依次给出横向偏移、轴向距离和半径。工具默认八边，帽壳使用十六边。改变截面或绕序时检查反向描边壳。
- `Finish` 按三个材质槽合并并上传网格。顶点色供 [Worker.shader](../../../Assets/LoadResources/Characters/Worker/Worker.shader) 读取，表层与反向壳的透明通道分别为 1、0。
- `Retain` 创建共享材质，`Equip` 按种类和工具等级缓存网格。两个工种共用深色与浅色饰件材质。新增材质时在 `Release` 的最后一次归还中释放一次，避免销毁共用资源或修改源材质。

## 验证

1. 编译后对比两种职业在左右朝向、抬头、低头时的轮廓，确保头发未穿帽、帽檐不挡眼、帽子随头转动。
2. 逐级切换五套工具，分别在最小和最大尺寸检查握点、左右手、挥镐和抱矿。多人同档应共享网格，卸下装备后无残留。
3. 遵循 [项目规范](../../../CLAUDE.md)，将实时 Play 验证留给用户。请用户反馈实际桌面尺寸下的佩戴与投掷截图。
