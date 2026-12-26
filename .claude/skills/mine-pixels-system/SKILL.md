---
name: mine-pixels-system
description: 创建、修改或排查 ScreenMiner 像素图集和图标时使用。覆盖 MinePixels 的字符矩阵、调色板、矿车透明命中、十级矿物、装备模型投影、研究与菜单图标、切片尺寸、缓存和释放。
watched_files:
  - Assets/Scripts/Mining/Art/WorkerGear.cs
  - Assets/Scripts/Mining/Art/WorkerSuits.cs
  - Assets/Scripts/Mining/Art/MinePixels.cs
---

# 像素图集与图标维护

## 图集布局

[MinePixels.cs](../../../Assets/Scripts/Mining/Art/MinePixels.cs) 以字符矩阵绘制 42 个精灵，共享一张 152×152 的 RGBA32 纹理。表中坐标从左上角计算。`Draw` 将矩阵上下翻转，使用 `Size - y - height` 换算 Unity 的左下原点。每个精灵使用中心锚点、100 PPU 和 `SpriteMeshType.FullRect`。

| 入口 | 原生尺寸 | 位置与步长 | 默认显示尺寸 |
| --- | --- | --- | --- |
| `DrawCart` | 56×36 | 左上角 (0, 0) | 112×72 |
| `AddOre` 的矿脉 | 26×22 | 从 (58, 0) 开始，每行三列，步长 28×24 | 41.6×35.2 |
| `AddOre` 的矿块 | 12×12 | 从 (0, 38) 开始，每行四列，步长 14×14 | 19.2×19.2 |
| `AddIcon` | 16×16 | 从 (0, 96) 开始，每行八列，步长 18×18 | 16×16 或 32×32 |

## 修改步骤

1. 先在 `Colors` 查调色板。点号表示透明，井号为深色外轮廓。矩阵区分大小写，所有行与第一行等宽。调整共用颜色时检查其他使用同一字符的图标。
2. `DrawCart` 只绘制 56×22 的空车身，`Draw` 在切片顶部预留 `CartRim` 的 14 行。`SetCartLoad` 将 `CartTiers` 的下标直接映射到 `CartSlots`。前排依次填中央、左、右，后排从中间两块向两侧填。绘制时跳过空位，按固定坐标从后往前复制 `Chunk(tier)` 的非透明像素，截到车沿为止。满载后由矿场决定替换位置。仅各位置的矿级有变化时更新原图集并调用 `Apply(false, false)`，传空序列清除矿堆。车身外和轮间透明，右上角 9×9 像素留给 [MineHud](../../../Assets/Scripts/Mining/UI/MineHud.cs) 单独布置 18×18 菜单角标。矿车图使用 0.5 的透明度命中阈值。保持纹理可读，详见 [mine-cart-system](../mine-cart-system/SKILL.md)。
3. 修改矿物时在 `DrawOres` 同步维护矿脉和对应矿块。煤矿、铜矿、银矿、金矿、钻石矿、琥珀、翡翠、宝石、紫金、星辉依次为 1～10 级。`K` 和 `k` 为银矿的两档金属色，紫金在紫色切面上使用斜向金纹。矿脉、矿块和对应网格的 UV 缓存使用 `WorkerGear.OreTiers`，以 `tier - 1` 访问数组。默认岩层在上、晶簇朝下，左右旋转交给 [mine-view-system](../mine-view-system/SKILL.md)。工人手持的立体矿块另见 [mine-gear-system](../mine-gear-system/SKILL.md)。
4. 新增图标时在 `DrawIcons` 中使用唯一的键。当前 24 个图标格已用 21 个。增加第 25 个之前调整布局或图集尺寸。`Icon(key)` 直接索引字典，改名后核对 [mine-hud-system](../mine-hud-system/SKILL.md) 的调用处及 `TalentIcons` 顺序。

| 用途 | 图标键 |
| --- | --- |
| 经营与入口 | `coin`、`miner`、`porter`、`tree`、`settings` |
| 按研究枚举顺序 | `speed`、`dig`、`ore`、`crew`、`veins`、`pick`、`glove`、`drop`、`shield`、`focus`、`recovery`、`coin`（商店复用）、`miner`（肤色复用）、`hat`（外观套装按等级取帽子投影） |
| 首次发现矿种的成就 | `trophy` |
| 设置与导航 | `sound`、`back`、`close`、`quit` |

## 装备模型图集

身体换装由 `EquipmentIcon(GearSlot.Body, porter, id)` 分发给 `BodyIcon`。商店、个人页和抛物共用 [BodyIcons](../../../Assets/LoadResources/Characters/BodyIcons/) 下对应的 256×256 透明头像。场景入口注入 `bodyIcons`，0～8 依次为 Worker、DeepSeek、GPT、Claude、Gemini、Grok、Kimi、Qwen、GLM。缺图或未绑定时用 `miner` 或 `porter`。预制头像不占用图集格位，不创建运行时相机，不随 `Dispose` 释放。

身体研究圆标和悬浮详情使用 1 号 DeepSeek。[研究编辑器](../../../Assets/Editor/MineResearchEditorWindow.cs) 单独将此头像放到 `MinePixels` 构造参数的第 1 号位置，编辑器无需加载矿场场景。保留该图的 Read/Write 设置，`MineResearchEffects.Gray` 通过 `GetPixels` 生成未达成时的灰色图标。

个人装备页、商店和矿车抛出的派送件通过 `EquipmentIcon` 共用 `ToolIcon(bool porter, int level)`、`HatIcon(bool porter, int style)` 与 `SuitIcon(int style)`。研究编辑器、圆标和悬浮详情共用 [MineHud.ResearchIcon](../../../Assets/Scripts/Mining/UI/MineHudResearch.cs)。矿石取 `Chunk(level)`，矿镐与手套按实际档位取工具图标，外观套装取 `HatIcon(false, level)`。`TalentIcons` 中的 `hat` 只标识外观分支，不占用原生图集的格子。模型图标由 [WorkerGear.ToolPixels 和 HatPixels](../../../Assets/Scripts/Mining/Art/WorkerGear.cs) 以及 [SuitPixels](../../../Assets/Scripts/Mining/Art/WorkerSuits.cs) 取实际网格和色板生成，投影、遮挡与描边见[装备指南](../mine-gear-system/SKILL.md)。

装备使用独立的 640×384 RGBA32 图集。`GearIcon` 以左下角为原点，每行十格，每格 64×64，双线性过滤。按 `gearIcons.Length` 向上取整得到六行，57 张切片占用前 57 格。首次创建时将整张纹理清为透明，防止派送图标翻转时采到未写入的相邻格。

| 从零起算的格号 | 图标 |
| --- | --- |
| 0～9、10～19 | 十级矿镐、十级手套 |
| 20、21 | 默认矿工帽、默认搬运工帽 |
| 22～38 | 第 1～17 款商店帽 |
| 39 | `SuitStart`，初始装束衣架 |
| 40～56 | 第 1～17 款服装 |

工具常显示为 32×32，商店帽服显示为 46×46。将同款动物帽和衣服并排核对。头部与五官只出现在帽子上，衣服通过轮廓、花纹和肢体特征辨认。前七套检查领结、肉垫、荷花、草莓、煎蛋包、海星和金铃。第 12～15 套检查熊猫的竹叶围巾、小熊猫的环纹尾巴、企鹅的橙领结与蹼脚、海豹的蓝水手领与灰斑。第 16、17 套检查头罩眼形和两种黑色胸标。

切片仅在首次取图时生成，换页和派送复用精灵。`Dispose` 释放所有已生成的切片与纹理。`MineWorkerTests.CheckToolIcons` 在创建任何工人之前检查 57 张图的透明留边、明暗、轮廓差异、缓存和回收。

## 矿脉材质

`VeinMaterial` 使用项目始终包含的 `Sprites/Default`，交给工人后方的 `MeshRenderer.sharedMaterial`。`MineVeinGraphic.Initialize` 通过材质属性块一次绑定图集的 `_MainTex`，每个矿面由网格 UV 选取切片。保持原切片、居中轴心与 100 PPU。[MineView](../../../Assets/Scripts/Mining/UI/MineView.cs) 按本局 `OreWidth`、`OreInset`、`ChunkWidth` 控制贴边冒出与矿物尺寸。表中默认显示尺寸对应 100%，矿物在 50%～150% 范围等比变化，调整倍率不重建图集。矿车和图标沿用原尺寸。

## 生命周期与验证

- [ScreenMine.Awake](../../../Assets/Scripts/Mining/ScreenMine.cs) 创建一次图集，返回选档和重建 HUD 复用它。`OnDestroy` 调用 `Dispose`，先释放精灵和共享矿脉材质再释放纹理。原生像素图集保持 Point 采样，两张图集都用 Clamp 边界、关闭 mipmap，并用 `Apply(false, false)` 保留 CPU 像素。
- 编辑态检查字符均已登记、矩阵宽高正确、各切片没有重叠或越界。可单独创建 `MinePixels`，检查所有 `Sprite.rect` 和共享的 `texture`，在 `finally` 中释放。用原生尺寸和两倍尺寸核对深浅背景下的描边、切面和小图标辨识度。
- 按 [项目规范](../../../CLAUDE.md) 请用户手动 Play 检查矿车透明区域穿透、角标点击、三边矿石方向与研究图标。涉及付费服务时先核对用户授权。
