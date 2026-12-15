---
name: mine-pixels-system
description: 创建、修改或排查 ScreenMiner 像素图集和图标时使用。覆盖 MinePixels 的字符矩阵、调色板、矿车透明命中、五级矿物、研究与菜单图标、切片尺寸、缓存和释放。
watched_files:
  - Assets/Scripts/Mining/Art/MinePixels.cs
---

# 像素图集与图标维护

## 图集布局

[MinePixels.cs](../../../Assets/Scripts/Mining/Art/MinePixels.cs) 以字符矩阵绘制 32 个精灵，共享一张 128×128 的 RGBA32 纹理。表中坐标从左上角计算。`Draw` 将矩阵上下翻转，使用 `Size - y - height` 换算 Unity 的左下原点。每个精灵使用中心锚点、100 PPU 和 `SpriteMeshType.FullRect`。

| 入口 | 原生尺寸 | 位置与步长 | 默认显示尺寸 |
| --- | --- | --- | --- |
| `DrawCart` | 56×36 | 左上角 (0, 0) | 112×72 |
| `AddOre` 的矿脉 | 26×22 | 从 (58, 0) 开始，每行两列，步长 28×24 | 41.6×35.2 |
| `AddOre` 的矿块 | 12×12 | 从 (0, 38) 开始，每行四列，步长 14×14 | 19.2×19.2 |
| `AddIcon` | 16×16 | 从 (0, 72) 开始，每行七列，步长 18×18 | 16×16 或 32×32 |

## 修改步骤

1. 先在 `Colors` 查调色板。点号表示透明，井号为深色外轮廓。矩阵区分大小写，所有行与第一行等宽。调整共用颜色时检查其他使用同一字符的图标。
2. `DrawCart` 只绘制满载矿车，车斗居中对齐入车落点，双轮贴底。车身外和轮间透明，右上角 9×9 像素留给 [MineHud](../../../Assets/Scripts/Mining/UI/MineHud.cs) 单独布置 18×18 菜单角标。矿车图使用 0.5 的透明度命中阈值。保持纹理可读，详见 [mine-cart-system](../mine-cart-system/SKILL.md)。
3. 修改矿物时在 `DrawOres` 同步维护矿脉和对应矿块。煤、铜、金、翡翠、紫晶依次为 1～5 级，以 `tier - 1` 访问数组。默认岩层在上、晶簇朝下，左右旋转交给 [mine-view-system](../mine-view-system/SKILL.md)。工人手持的立体矿块另见 [mine-gear-system](../mine-gear-system/SKILL.md)。
4. 新增图标时在 `DrawIcons` 中使用唯一的键。当前 21 个图标格已满。增加第 22 个之前调整布局或图集尺寸。`Icon(key)` 直接索引字典，改名后核对 [mine-hud-system](../mine-hud-system/SKILL.md) 的调用处及 `TalentIcons` 顺序。

| 用途 | 图标键 |
| --- | --- |
| 经营与入口 | `coin`、`miner`、`porter`、`tree`、`settings` |
| 按研究枚举顺序 | `speed`、`dig`、`ore`、`crew`、`veins`、`pick`、`glove`、`drop`、`shield`、`focus`、`recovery` |
| 首次发现矿种的成就 | `trophy` |
| 设置与导航 | `sound`、`back`、`close`、`quit` |

## 矿脉材质

`VeinMaterial` 使用项目始终包含的 `Sprites/Default`，交给工人后方的 `MeshRenderer.sharedMaterial`。`MineVeinGraphic.Initialize` 通过材质属性块一次绑定图集的 `_MainTex`，每个矿面由网格 UV 选取切片。保持原切片、居中轴心与 100 PPU。[MineView](../../../Assets/Scripts/Mining/UI/MineView.cs) 按本局 `OreWidth`、`OreInset`、`ChunkWidth` 控制贴边冒出与矿物尺寸。表中默认显示尺寸对应 100%，矿物在 50%～150% 范围等比变化，调整倍率不重建图集。矿车和图标沿用原尺寸。

## 生命周期与验证

- [ScreenMine.Awake](../../../Assets/Scripts/Mining/ScreenMine.cs) 创建一次图集，返回选档和重建 HUD 复用它。`OnDestroy` 调用 `Dispose`，先释放精灵和共享矿脉材质再释放纹理。保持 Point 采样、Clamp 边界、关闭 mipmap，并用 `Apply(false, false)` 保留 CPU 像素。
- 编辑态检查字符均已登记、矩阵宽高正确、各切片没有重叠或越界。可单独创建 `MinePixels`，检查所有 `Sprite.rect` 和共享的 `texture`，在 `finally` 中释放。用原生尺寸和两倍尺寸核对深浅背景下的描边、切面和小图标辨识度。
- 按 [项目规范](../../../CLAUDE.md) 请用户手动 Play 检查矿车透明区域穿透、角标点击、三边矿石方向与研究图标。涉及付费服务时先核对用户授权。
