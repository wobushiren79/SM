---
name: mine-gear
description: 桌面矿场的个人装备显示、RGB 肤色、工具模型图标和职业帽建模。处理矿镐、手套、矿工头灯安全帽、搬运工长檐帽、手持矿块、悬挂绳的网格、材质、绑定与缓存，核对拖拽、休息与眩晕时的遮挡。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-gear-system
watched_files:
  - Assets/Scripts/Mining/Art/MinePixels.cs
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/Art/WorkerGear.cs
  - Assets/Scripts/Mining/Art/WorkerRig.cs
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
  - Assets/Resources/MineGear.shader
  - Assets/Resources/MineGearInstanced.mat
  - Assets/LoadResources/Characters/Worker/Worker.shader
  - Assets/LoadResources/Characters/Worker/Skin.mat
---

# 矿场装备与职业帽

先读 [mine-gear-system](../skills/mine-gear-system/SKILL.md)。造型、色板和缓存从 [WorkerGear.cs](../../Assets/Scripts/Mining/Art/WorkerGear.cs) 修改，穿戴和左右手镜像从 [WorkerRig.cs](../../Assets/Scripts/Mining/Art/WorkerRig.cs) 修改。

- 矿工戴黄安全帽，搬运工戴青蓝长檐帽。两者绑定 `Head`，换工具不改变职业外观。`MineView.Draw` 按职业和职业内序号取 `EquipmentLevel`，研究或购买不会直接给全员换装。调节大小后帽子与工具只随工人根节点的 `WorkerHeight` 等比缩放，保持原始握点和局部尺寸。
- `WorkerRig.SetSkin(Color32)` 接收每位工人的 RGB，同步普通与停工表情属性块。模型和色样用 `DisplaySkin` 略微提亮近黑色，避免桌面色键穿透。存档和数值保留原值。用 `MineWorkerTests.CheckAppearance` 核对休息、眩晕、拖拽与复工，不改共享皮肤材质。
- `WorkerGear.ToolPixels` 用真实工具网格和色板生成透明底图标。个人装备页、商店、研究卡与底部预览按档位复用 [MinePixels.ToolIcon](../../Assets/Scripts/Mining/Art/MinePixels.cs)。改造型后复查五档轮廓和明暗。
- `WorkerRig.Unarmed` 覆盖出洞、翻滚、起身、拖拽、自由下落及摔晕。期间只保留职业帽，复工按当前等级穿戴工具。检查从顶攀、侧挖或抱矿切到拖拽时，挂绳、镐和货物立即隐藏。改变帽壳、檐口或头灯尺寸时核对 `WorkerRig.PlaceOnGround` 的接地估算。
- 保持矿镐与手套各五档的轮廓区别。调整截面时保留轴向最远点、握点与描边壳，特别核对左右手套镜像。
- 每件装备正常只用一个子网格和一份共享材质。[MineGear.shader](../../Assets/Resources/MineGear.shader) 按顶点色分区，角色仍用原着色器。[MineGearInstanced.mat](../../Assets/Resources/MineGearInstanced.mat) 的实例化勾选用于对照，切换后等上一批工人全部释放再重进。检查 Frame Debugger 中的实际提交和渲染线程开销。
- [WorkerRigPause.cs](../../Assets/Scripts/Mining/Art/WorkerRigPause.cs) 在打盹和落矿受击时保留工具与货物。点醒后核对感叹号与帽顶、双绳的间距。检查帽檐与睡眼、转圈眼及头顶标记的间距，侧挖休息前收镐，贴墙时背镐，仰挖与打盹共用腰间双绳，检查两侧绳扣与矿镐的遮挡。受击摇晃时用双手握点托矿。
- 侧墙上爬和下爬都将镐背在身后，双手空出，无挂绳。侧攀切到开采时检查 `ApplyWall` 的背挂点与近侧握点交接，侧挖靠近矿体后，核对左右两面落镐时的镐尖、支撑脚和头灯。
- 多人同位时，确认帽子、镐、手套、手持矿块和挂绳都随所属工人的根节点分层。用 `MineWorkerTests.CheckDepth` 复查最大尺寸下的前后间距，分组显示时在 `AnimationGroup.Flush` 后核对握点和货物离手。
- 动作相位和挥镐轨迹与 [mine-motion](mine-motion.md) 联动。数值调整另查矿场成长配置。

检查帽檐避开眼睛、手指覆盖原手掌、镐柄贴住握点、换档无旧模型残留。由用户手动 Play，按 [项目规范](../../CLAUDE.md) 反馈截图或异常。
