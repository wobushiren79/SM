---
name: mine-gear-system
description: 创建、调整或排查 ScreenMiner 工人个人装备和肤色时使用。触发场景包括 WorkerGear 程序化网格、十级矿镐和手套、职业帽和十七款商店帽、十七套蒙皮服装、帽服投影、矿簇和攀索模型、拖拽、休息与眩晕时的遮挡、穿模、换装缓存与描边。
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

# 工人装备、帽子与服装建模

## 穿戴入口

领取 `GearSlot.Body` 后，`MineView.SyncEquipment` 从 `ScreenMine.bodyPrefabs[款号 - 1]` 创建本人的整模，0 号恢复 `workerPrefab`。绑定 DeepSeekBody 或带有 WorkerSilhouette 的其余 AI 整模时不挂帽服，SetHat 和 SetSuit 保持零，HatIndex 固定为 -1。帽服记录和库存占用保持不变，切回原工人后按记录恢复。整模使用独立彩色表情，颜色图左上 768 × 512 与表情图的每一格对应。角色只用一个蒙皮渲染器，个人肤色、工具和货物仍按各自记录更新。

[MineView.Draw](../../../Assets/Scripts/Mining/UI/MineView.cs) 在出场或 `ProgressRevision` 改变时用 `game.EquipmentLevel(w.Porter, w.Index)` 缓存这名工人的工具等级，矿镐传正值、手套传负值给 `WorkerRig.Present`。1～10 级决定模型，伤害值和运量只用于玩法。研究决定上架，购买增加库存，个人换装后才换模型。矿场可见时，工具、外观、货物或动作状态变化会立即触发采样，其余时间装备与停工标记跟随骨骼采样，根位移逐帧更新。恢复显示时 `MineView.SetHidden(false)` 强制重新采样。分组模型在同帧的 `AnimationGroup.Flush` 完成控制器求值和关节覆盖后检查握点，持续侧攀的背镐逐帧跟随手脚。

`game.SkinColor(w.Porter, w.Index)` 返回本人的 RGB。`WorkerRig.SetSkin(Color32)` 仅在通道值变化时更新 `_BaseColor`，保留普通与停工两套表情中的纹理和帧号。首次停工由 `CreatePauseMarks` 复制身体当前属性块，之后同步写入 `face` 和 `pauseFace`。严禁通过修改共享材质给个人换肤。

桌面窗口使用纯黑色键。模型与界面色样在显示时调用 `WorkerRig.DisplaySkin`。RGB 最大通道小于 16 时，各通道同时增加相同差值，使最大通道达到 16，避免背光处透出桌面。调色滑杆数值和存档保留原始 RGB。

员工拾取派送件后，`MineGame.CollectEquipment` 才更新穿戴。`MineView.Draw` 在 `Present` 前调用 [WorkerRig.SetHat](../../../Assets/Scripts/Mining/Art/WorkerRig.cs) 和 `SetSuit`，分别传入 `game.WornStyle(slot, w.Porter, w.Index)` 的帽款和服装款式。`ApplyPose` 按款式与职业更新 `Rig/Hips/Spine/Head` 上的唯一帽子挂点。换帽独立于 `ChangeTools`，不改变工具等级、伤害和运量。`Unarmed` 在 `Eject`、`Roll`、`Rise`、`Drag`、`Fall` 和 `FallStunned` 期间保留当前帽子和服装，隐藏矿镐、手套与手持物，离开顶边时同步隐藏挂绳。离开这些状态时即使等级未变，也要按当前等级穿戴工具。动作、握点和朝向见 [mine-motion-system](../mine-motion-system/SKILL.md)。

检查从侧挖、顶攀、搬矿或投掷前摇切到拖拽时原工具与货物当帧收起，帽子和服装跟随本人移到其他工人之前。松手恢复原深度，低处立即重新显示原工具，高处保持空手到摔晕结束。落矿砸中时保留原手套与货物，和被拖起后的摔晕分别核对。

制作人庆祝时，`WorkerRig.Celebrate` 通过 `Unarmed` 收起工具，另隐藏货物、挂绳和停工标记。核对原身的帽服跟随舞步、AI 身体与个人肤色不变，结束后按原任务恢复装备显示。

工人根节点按 `world.WorkerHeight` 统一换算。设置为 100% 时身高基准为 49.6 像素，50%～150% 对应 24.8～74.4 像素，职业帽、服装、镐、手套、矿块和挂绳均继承模型比例。保持装备网格原始尺寸，避免重复缩放。

身体和装备用不透明材质写入深度。`WorkerRig.Present` 按全局工人序号将整套模型沿 Z 轴隔开。调整造型时核对握点、背挂点、绳索锚点及货物均保留所属模型的深度，最大倍率下连同描边都应落在根节点前后各半个 `DepthStep` 内。

| 模型 | [WorkerGear.Builder](../../../Assets/Scripts/Mining/Art/WorkerGear.cs) 修改入口 |
| --- | --- |
| 矿工安全帽 | `Helmet` 的黄帽壳、帽脊、深色灯带和朝负 Z 的圆灯。 |
| 搬运工布帽 | `Cap` 的青蓝帽身、长檐、顶扣和菱形帽章。 |
| 商店帽 1～5 | 奶糖兔 `Bunny`、蜜橘猫 `Cat`、荷叶蛙 `Frog`、莓果菇 `Mushroom`、煎蛋鸡 `Chick`。 |
| 商店帽 6～10 | 薄荷鲸 `Whale`、云朵羊 `Lamb`、星愿巫帽 `Witch`、绯红飞翼 `Wings`、蜂蜜王冠 `Royal`。 |
| 商店帽 11 | 焦糖犬 `ToffeePup`。文案 1182，商品 1811。 |
| 商店帽 12～15 | 熊猫 `BambooPanda`、小熊猫 `RedPanda`、企鹅 `Penguin`、海豹 `Seal`。文案 1189～1192，商品 1812～1815。 |
| 商店帽 16、17 | 蛛蛛侠 `WebMask`、百特曼 `NightCowl`。文案 1183、1184，商品 1816、1817。 |
| 矿镐 | `Pick` 以握点为原点、镐喙朝局部正 X。六至十级依次为琥珀斧镐、翡翠三叉镐、宝石锤镐、紫金翼镐、星辉镐。五至十级镐尖共用局部坐标 (0.475, 0.496, 0)。 |
| 手套 | `Glove` 沿前臂局部正 Y 包住手掌，由 `Limb.Glove` 镜像拇指。六至十级依次为琥珀双箍、翡翠鳍甲、宝石重腕、紫金棱甲、星辉护臂。检查护指和腕部。`Star` 在两面镐眼和手套腕甲绘制四瓣星芒。 |
| 手持矿块与挂绳 | `Ore` 按货物等级选色，`oreTier` 记录上次色档，同档再搬只需显示。`SetRope` 在进出顶边时同步显隐双绳。`ApplyRopes` 在横移时接双手，首镐逐渐展开顶锚，两根绳先后转挂腰部，打盹时沿用腰间挂点。 |

[WorkerSuits.cs](../../../Assets/Scripts/Mining/Art/WorkerSuits.cs) 复用 `Wearable`、`Builder` 与三色色板。`Suits[0]` 只生成初始装束的衣架图标。第 1～17 款服装按款号顺序对应成长表 1901～1917，前十款使用 UIText 1156～1165，第 11 款犬仔飞行服 `PuppyFlight` 使用 1186。调整款数时同步 `MineGame.SuitCount`、商店布局及两张文本源表。

| 款号 | 服装与 UIText | 帽服配套检查 |
| --- | --- | --- |
| 12 | 竹叶背心 `BambooVest`，1193 | 熊猫黑眼圈和圆耳旁插竹叶，翠绿围巾衬黑肩、白肚和圆尾。 |
| 13 | 栗尾短衫 `RedPandaShirt`，1194 | 小熊猫白耳缘和颊毛呼应奶白领毛，`RedPandaTail` 从腰后绕到身侧，赤棕和浅色环纹沿弧交替。 |
| 14 | 企鹅礼服 `PenguinTux`，1195 | 心形白脸配橙喙，白色衬胸配橙领结，背后燕尾分片，两侧为鳍翼和橙色蹼脚。 |
| 15 | 浪花水手服 `SailorSeal`，1196 | 海豹歪戴水手帽，蓝色翻领绕到背面，检查灰斑、短鳍和分叉尾鳍。 |
| 16 | 蛛网战衣 `WebSuit`，1187 | 红蓝战衣的黑蜘蛛贴合胸前弧面，注意八条折足之间的空隙。 |
| 17 | 夜巡披风 `NightCape`，1188 | 灰衣上的黑蝙蝠与黄腰带留出间距，黑披风两角向上卷起。 |

前七套的主色取自对应帽子，饰件用各自的点缀色。帽子负责动物头部与五官，衣身只做身体特征。用 `Bobble` 收圆绒球、花瓣和肉垫，`Ribbon` 生成双环缎带，`Sleeves` 通过 `puffed` 控制泡泡袖。对照正反面核对兔尾和大领结、猫爪和弧形虎斑尾、荷花领扣与蹼趾袖口、草莓和斑点伞裙、鸡翅和煎蛋挎包、鲸鳍和水手领海星、羊毛和缎带金铃。动作中允许少量穿插，检查持镐和抱矿时的辨识度。

`EquipSuit` 首次穿衣建立 `Suit` 子物体。同款共享网格与材质，`SkinnedMeshRenderer` 使用本人的骨骼、根骨和包围盒。`BindSuit` 将身体绑定矩阵转换到工人根坐标，髋骨与脊柱按高度混合。每款最后调用 `Sleeves`，每侧袖子和附属造型完全跟随该侧上臂。初始装束只隐藏模型，末位工人离场时释放共享资源。

第 12～17 款在 `Sleeves` 之前调用 `SuitLimbs`。它用 `limbBindings` 记录两侧前臂、大腿、小腿和脚的顶点范围，`BindSuit` 将各段权重全部交给对应骨骼。手掌随前臂，靴筒随小腿，鞋身随脚，企鹅用 `webbing` 追加同色蹼趾。改骨架后用 `CheckSuits` 和 `CheckSuitBinding` 核对。

帽壳坐标相对头骨，保留原发型。[Worker.prefab](../../../Assets/LoadResources/Characters/Worker/Worker.prefab) 中 Hair 的局部位置约为 (0, 0.279, -0.025)，绕 X 旋转 90°。当前帽檐从头骨上方约 0.39 开始。更换发型后重新核对头顶与前额的包覆范围。

`HatIndex(porter, style)` 将 0 或无效款式映射到前两顶职业帽，其余按款式加一索引 `Hats`。每款记录三色、光泽和建模方法。两职业共用商店外观。新增时同步 `MineGame.HatCount`、商店布局、成长表 18 组与中英文帽名。半帽保持眼睛无遮挡。第 16、17 款以全头罩的固定眼形覆盖本人五官，保留原有的头顶状态提示。

`Builder.SurfacePoints` 给每个穿戴过的帽款保留一组不含反壳的表面顶点。`HatEdge` 用当前头骨矩阵投影。`WorkerRig.PlaceOnGround` 取帽面最低点辅助翻滚接地，`MarkAnchor` 为高帽留出标记空间。调整形状后检查两种职业倒立、侧身、蹲姿时都不穿地。

侧墙上爬与下爬由 `WallClimb` 分别设置背镐角度，`ApplyWall` 共用背部挂点。下爬时背镐随换手摆动，低头时头灯更靠近墙。调整帽子或镐头后，左右各取一个完整周期，检查帽沿、手臂、背镐和屏幕边界。两侧均隐藏顶边挂绳。

顶攀转仰挖由 `ShiftCeiling` 控制。`ApplyWall` 共用背挂点和近侧 `Grip`，在转接进度 0.44～0.56 交接。更换镐型后用 `CheckCeilingTransfer` 核对背带和手掌重合，再检查镐头下摆时与膝盖的间距。

侧攀到开采的交接由 `ShiftWall` 控制。`WallFrame.Tool.x` 为背挂点到近侧 `Grip` 的权重，`Tool.y` 为镐柄旋转角。反手够到背带时，权重在转接进度 0.46～0.54 从 0 变到 1，离开时相反。改握点时同时核对 `reach` 姿势与 `spine.TransformPoint` 的背挂点，避免交接时工具跳动。`PickFrame` 用 `MineOffset` 将骨架和握镐手一起移近矿体 0.24 倍身高。`MineWorkerTests.CheckWallRest` 核对两侧满级镐尖和脚尖位置，修改镐型时同步检查。

休息或眩晕时在 [WorkerRigPause.cs](../../../Assets/Scripts/Mining/Art/WorkerRigPause.cs) 检查 `RestWall`、`RestCeiling` 和 `PauseGround`。侧墙 `WallReturn` 从击中帧反向收镐，`RestWall` 用背挂点让远手撑墙，顶边双绳从左右顶锚斜挂到腰部，收镐时保持顶锚不动，搬运工用 `HoldOre` 托住同一矿块。帽型改变后要核对低头、摇晃时的眼睛和头顶标记，避免帽檐遮脸。点醒时检查 `UpdateWakeMark` 的感叹号与两种职业帽之间的空隙，顶边还要检查双绳收窄时的可读性。表情只写角色的属性块，装备仍使用独立的共享调色板。

## 网格与生命周期

- `MineView` 从原工人预制体获取共用装备色板的来源，避免第一位工人使用 AI 图集时影响三槽回退和描边。切换整模时新实例先 `Join` 和 `Retain`，旧实例再 `Retire`，防止单人换装导致共享网格被提前释放。
- `Colors[tier - 1]` 为手持矿块、同级工具及工具图标提供主色。一至十级依次对应煤矿、铜矿、银矿、金矿、钻石矿、琥珀、翡翠、宝石、紫金、星辉。银矿用银白色，钻石矿偏冰蓝，宝石用红色，紫金以紫色搭配金色 `TrimColor`。调整时与 [MinePixels.DrawOres](../../../Assets/Scripts/Mining/Art/MinePixels.cs) 核对。挂绳的金属扣取一级主色，帽子和服装各用独立配色。
- `Loft` 的每个截面依次给出横向偏移、轴向距离和半径。工具默认六边，深度乘以 `1 / sin(60°)` 以保留原厚度。帽壳、帽檐用十二边，头灯用八边。改变截面或绕序时检查反向描边壳。
- `Finish` 将各色区和反向壳合并到单一子网格后释放 CPU 副本。[MineGear.shader](../../../Assets/Resources/MineGear.shader) 读取顶点色 R、G、B 分别选择主色、副色、饰件色，顶点 A 区分表层与描边壳。材质的颜色参数用 RGB 存色、A 存光泽，描边色取自角色皮肤。
- `OreTiers` 与 `ToolTiers` 共用十档色板。`Retain` 创建十档工具共享材质。`Equip` 为镐与手套按档分开缓存网格，矿块只按档换色。`EquipHat` 在首次戴上某款帽子时创建并缓存网格、接地点及材质，和工具共用 `Attach`。装备着色器缺失或不受支持时改用 [Worker.shader](../../../Assets/LoadResources/Characters/Worker/Worker.shader) 三槽，表层顶点色固定为红色，避免误用角色体宽和面部通道。最后一次 `Release` 回收临时材质、网格和接地点。
- `PickUpGear` 在原地接取派送件，只读 `Delivery.Pickup`。旧镐仍在近侧手，原手套不提前替换，抱矿时双手继续用 `HoldOre`。用 `MineWorkerTests.CheckPickupPose` 检查接地、抬手、握点与复位。

## 装备模型图标

身体由 `MinePixels.BodyIcon` 返回预先渲染的真实头像。0 号代表原工人，1～8 号按身体款号排列。头像不占用 57 张临时投影的切片，也不随 `MinePixels.Dispose` 释放。

[MinePixels.EquipmentIcon](../../../Assets/Scripts/Mining/Art/MinePixels.cs) 供个人装备页、商店和派送共用，研究编辑器、圆标和悬浮详情通过 `MineHud.ResearchIcon` 复用工具和套装帽子。`WorkerGear.ToolPixels`、`HatPixels`、`SuitPixels` 采用 `Builder(preview: true)`，复用对应模型的表面三角形和三色顶点掩码，跳过反向壳。未绑定任何工人时也可独立生成。不要为图标分配常驻模型或相机。核对[装备页和商店](../../../Assets/Scripts/Mining/UI/MineHudEquipment.cs)的图标与 `MineView.DrawDelivery` 的派送图轮廓一致，在浅色和深色背景上都能辨认。

`DrawIcon` 采用工具各自的角度、帽子的斜上方视角或服装的近正面视角。`HeroHood` 构建布罩轮廓，`HoodPatch` 将眼框、白眼和露颌区域贴合头罩。`WebThread` 沿球面生成径向与弧形网纹。检查帽子单独出售时眼形清晰，转头时网纹不穿出眼框。`DrawFace` 按三角形法线计算切面明暗并以深度决定遮挡，色板与场景共用。640×384 装备图集的每张 64×64 投影都留出两像素深色描边和透明边距。按货架实际尺寸 46×46 检查帽服。用 `MineWorkerTests.CheckToolIcons` 验证 57 种轮廓和图集释放，用 `CheckHats` 验证两职业共用、翻滚、分层、拖拽和还原默认帽。缓存见[像素图集指南](../mine-pixels-system/SKILL.md)。

## 实例化对照

首位工人绑定时读取 [MineGearInstanced.mat](../../../Assets/Resources/MineGearInstanced.mat) 的 `Enable GPU Instancing`。未勾选、模板缺失、着色器不匹配或硬件不支持时保持单槽 SRP 路径。勾选且支持时，普通装备的 MeshRenderer 只设置实例属性 `_GearOutlineScale = 1`，让装备退出 SRP Batcher 并允许同网格、同材质的实例合批。颜色仍写共享材质，避免在属性块中加入非实例属性。蒙皮服装单独使用 SkinnedMeshRenderer。

切换勾选后让全部工人离场，再以相同人数、工具档位和镜头重进。用 Frame Debugger 对比实际实例批次和绘制次数，用 Profiler 对比渲染线程耗时。左右手的镜像变换、不同矿色可能拆批。打包验证还需核对实例化变体是否保留。

## 验证

1. 编译后对比两种职业在左右朝向、抬头、低头时的轮廓，确保头发未穿帽、帽檐不挡眼、帽子随头转动。
2. 逐级切换十套工具，分别在最小和最大尺寸检查握点、左右手、挥镐和抱矿。多人同档应共享网格，卸下装备后无残留。
3. 用 [MineWorkerTests.CheckAppearance](../../../Assets/Editor/MineWorkerTests.cs) 比较同组两名搬运工，核对休息时换色、眩晕到复工、拖起时换手套、还原默认色及共享材质隔离。
4. 遵循 [项目规范](../../../CLAUDE.md)，将实时 Play 验证留给用户。请用户反馈实际桌面尺寸下的佩戴与投掷截图。
