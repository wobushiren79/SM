---
name: mine-gear
description: 桌面矿场的个人装备、身体换装、RGB 肤色、工具模型图标、职业帽、十七款商店帽和十七套蒙皮服装。处理矿镐、手套、帽子、服装、手持矿块、悬挂绳的网格、材质、绑定与缓存，核对拖拽、休息与眩晕时的遮挡。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-gear-system
watched_files:
  - Assets/Scripts/Mining/Art/MinePixels.cs
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/Art/WorkerGear.cs
  - Assets/Scripts/Mining/Art/WorkerSuits.cs
  - Assets/Scripts/Mining/Art/WorkerRig.cs
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
  - Assets/Resources/MineGear.shader
  - Assets/Resources/MineGearInstanced.mat
  - Assets/LoadResources/Characters/Worker/Worker.shader
  - Assets/LoadResources/Characters/Worker/Skin.mat
  - Assets/LoadResources/Characters/DeepSeek/DeepSeek.mat
  - Assets/LoadResources/Characters/DeepSeek/DeepSeekWorker.shader
---

# 矿场装备、帽子与服装

`GearSlot.Body` 为 0 时使用原工人，1～8 分别为 DeepSeek、GPT、Claude、Gemini、Grok、Kimi、Qwen、GLM。AI 整模跳过职业帽、商店帽和服装，保留个人肤色、工具、矿石与绳索。原帽服继续由本人占用，换回后恢复。用 `MineChunkGraphicTests.VerifyBodies` 检查混用、换回和清理。

先读 [mine-gear-system](../skills/mine-gear-system/SKILL.md)。造型、色板和缓存从 [WorkerGear.cs](../../Assets/Scripts/Mining/Art/WorkerGear.cs) 修改，服装造型和蒙皮从 [WorkerSuits.cs](../../Assets/Scripts/Mining/Art/WorkerSuits.cs) 修改，穿戴和左右手镜像从 [WorkerRig.cs](../../Assets/Scripts/Mining/Art/WorkerRig.cs) 修改。

- `MineView.SyncEquipment` 在首次显示或进度变化时按职业和职业内序号取 `EquipmentLevel` 与 `WornStyle`，员工拾取派送件后才更新穿戴。快速隐藏时派送继续，恢复显示时按最新穿戴重画。零号帽为矿工黄安全帽或搬运工青蓝长檐帽，零号服装隐藏衣物。第 1～17 款帽子绑定 `Head`，服装由 `EquipSuit` 绑定本人髋骨、脊柱和上臂。第 12～17 款还绑定两侧前臂、大腿、小腿和脚。两类外观跨职业共用，可混搭，不改变工具或能力。调节大小后仅随根节点的 `WorkerHeight` 等比缩放。
- 动物头部与五官只放在帽子上。按游戏默认尺寸核对前七套的领结、肉垫、荷花、草莓、挎包、海星或铃铛，第 11 套检查焦糖犬飞行镜和围巾。第 12～15 套依次检查熊猫的竹叶围巾和圆尾、小熊猫的环纹大尾、企鹅的橙领结和蹼脚、海豹的蓝水手领和分叉尾鳍。
- 第 16、17 套使用全头罩和短身战衣。检查蛛蛛侠的红色网纹、黑框白眼与胸口蜘蛛，以及百特曼的尖耳、露颌、蝙蝠胸标、黄腰带和黑披风。全头罩使用固定眼形，核对停工标记与帽顶的间距。
- `WorkerRig.SetSkin(Color32)` 接收每位工人的 RGB，同步普通与停工表情属性块。模型和色样用 `DisplaySkin` 略微提亮近黑色，避免桌面色键穿透。存档和数值保留原值。用 `MineWorkerTests.CheckAppearance` 核对休息、眩晕、拖拽与复工，不改共享皮肤材质。
- `WorkerGear.ToolPixels`、`HatPixels`、`SuitPixels` 用真实网格和色板生成透明底图标。个人装备页、商店和派送复用 [MinePixels](../../Assets/Scripts/Mining/Art/MinePixels.cs) 的 `ToolIcon`、`HatIcon` 和 `SuitIcon`。研究编辑器、圆标和悬浮详情通过 `MineHud.ResearchIcon` 取对应档位的工具或套装帽子。检查货架的 46×46 帽服图标在浅色卡片和深色页眉上都清晰可见。
- `WorkerRig.Unarmed` 覆盖出洞、翻滚、起身、拖拽、自由下落及摔晕。期间保留当前帽子和服装，复工按个人等级穿戴工具。检查从顶攀、侧挖或抱矿切到拖拽时，挂绳、镐和货物立即隐藏。`WorkerGear.HatEdge` 根据真实帽面校正翻滚接地及标记高度，换款后用 `MineWorkerTests.CheckHats` 核对两职共享、接地、分层及恢复默认帽。`CheckSuits` 检查服装的跨职业复用、衣袖跟随和还原初始装束。
- 制作人庆祝时 `WorkerRig.Celebrate` 保留当前身体、肤色及可见帽服，收起工具、手持矿、挂绳和停工标记，结束后按原任务恢复。
- 手持矿块、矿镐、手套及工具图标共用 `WorkerGear.Colors`，一至十级依次对应煤矿、铜矿、银矿、金矿、钻石矿、琥珀、翡翠、宝石、紫金、星辉。核对银矿的银白与钻石矿的冰蓝，宝石用红色，紫金用紫色配金色饰件。矿镐与手套各有十档轮廓，五至十档保持同一个镐尖落点，星辉镐两面均有金星扣。调整截面时保留轴向最远点、握点与描边壳，特别核对左右手套镜像。
- 员工俯身拾取时旧镐仍贴近侧握点，搬运工有货时双手继续托矿。`MineWorkerTests.CheckPickupPose` 核对起身前后的握点和接地，拾取结束才按新记录切换网格。
- 每件装备正常只用一个子网格和一份共享材质。[MineGear.shader](../../Assets/Resources/MineGear.shader) 按顶点色分区，角色仍用原着色器。[MineGearInstanced.mat](../../Assets/Resources/MineGearInstanced.mat) 的实例化勾选用于对照，切换后等上一批工人全部释放再重进。检查 Frame Debugger 中的实际提交和渲染线程开销。
- [WorkerRigPause.cs](../../Assets/Scripts/Mining/Art/WorkerRigPause.cs) 在打盹和落矿受击时保留工具与货物。点醒后核对感叹号与帽顶、双绳的间距。检查帽檐与睡眼、转圈眼及头顶标记的间距，侧挖休息前收镐，贴墙时背镐，仰挖与打盹共用腰间双绳，检查两侧绳扣与矿镐的遮挡。受击摇晃时用双手握点托矿。
- 顶攀转仰挖时，`ShiftCeiling` 让近手绕过帽檐够到背镐，镐头从腰下摆到身前。用 `CheckCeilingTransfer` 核对两向握点与顶锚展开。
- 侧墙上爬和下爬都将镐背在身后，双手空出，无挂绳。侧攀切到开采时检查 `ApplyWall` 的背挂点与近侧握点交接，侧挖靠近矿体后，核对左右两面落镐时的镐尖、支撑脚和头灯。
- 多人同位时，确认帽子、服装、镐、手套、手持矿块和挂绳都随所属工人的根节点分层。用 `MineWorkerTests.CheckDepth` 复查最大尺寸下的前后间距，分组显示时在 `AnimationGroup.Flush` 后核对握点和货物离手。
- 动作相位和挥镐轨迹与 [mine-motion](mine-motion.md) 联动。数值调整另查矿场成长配置。

检查帽檐避开眼睛、手指覆盖原手掌、镐柄贴住握点、换档无旧模型残留。由用户手动 Play，按 [项目规范](../../CLAUDE.md) 反馈截图或异常。
