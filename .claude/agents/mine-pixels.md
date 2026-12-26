---
name: mine-pixels
description: ScreenMiner 原生像素美术、身体头像、工具、帽子和服装模型投影。维护 MinePixels 的字符调色板、矿车入口、十级矿脉和矿块、个人装备、派送、商店与研究图标、图集切片及共享纹理释放。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-pixels-system
watched_files:
  - Assets/Scripts/Mining/Art/WorkerGear.cs
  - Assets/Scripts/Mining/Art/WorkerSuits.cs
  - Assets/Scripts/Mining/Art/MinePixels.cs
---

# 矿场像素美术

先读 [mine-pixels-system](../skills/mine-pixels-system/SKILL.md)，从 [MinePixels.cs](../../Assets/Scripts/Mining/Art/MinePixels.cs) 定位字符矩阵、布局与调色板。

身体头像来自 [BodyIcons](../../Assets/LoadResources/Characters/BodyIcons/) 的九张 256×256 透明精灵。`BodyIcon(porter, style)` 以场景绑定的款号取图。0 号为原工人，1～8 号为八个 AI。商店、个人页和派送复用同一张图，研究树和研究编辑器用 1 号 DeepSeek。核对灰度预览时保留 DeepSeek 贴图可读。图集回收时不销毁外部精灵。

- 以原生像素尺寸设计轮廓、切面和高光，保留清晰深色描边。`DrawCart` 画空车，双轮贴底。`SetCartLoad` 按固定坐标绘制前排三块、后排四块，首块居中。增矿和替换都保持其余矿块原位，保留轮间和角标处的透明区域。
- 商店研究和入口复用 `coin`。研究编辑器、圆标和悬浮详情共用 `MineHud.ResearchIcon`。矿石取 `Chunk(level)`，矿镐、手套取 `ToolIcon(porter, level)`，外观套装取 `HatIcon(false, level)`。个人页、货架和派送按 `EquipmentIcon(slot, porter, id)` 取图。零号帽按工种区分，零号服装为衣架，其余帽服各十七款跨职业共用。
- [WorkerGear](../../Assets/Scripts/Mining/Art/WorkerGear.cs) 提供模型和分色。独立的 640×384 图集按需生成 57 张 64×64 切片，首次创建时清零避免图标旋转时相邻空格渗色，随 `Dispose` 释放。货架帽服显示为 46×46。动物头部和五官只出现在帽子图标上。缩小后核对第 12～15 套的竹叶、环纹尾巴、橙领结和水手领，第 16、17 套的眼形与黑色胸标。RGB 色样由 `WorkerRig.DisplaySkin` 处理近黑色。
- 新增图标时检查键名、切片边界和图集余量。调整矿车图案时检查 [mine-cart](mine-cart.md) 的透明命中，调整矿物时检查 [mine-view](mine-view.md) 的三边朝向。
- 员工研究的盾牌、靶心和沙漏占用三个 16×16 格子。奖杯 `trophy` 用于矿种发现成就，152×152 原生图集的 24 个图标格已用 21 个。头顶标记及眼睛贴图另由 [mine-motion](mine-motion.md) 管理。
- 使用 [mine-session](mine-session.md) 创建的共用实例。面板刷新、开采、切换档位时复用缓存。十档矿脉与矿块按 `WorkerGear.OreTiers` 分配缓存。三级银矿带银灰反光，五级钻石矿为冰蓝切面，八级宝石为红色，九级紫金用斜金纹与十级星辉的四角星芒区分。矿脉沿用 26×22 原生切片，由 `MineVeinGraphic` 给单一矿面网格绑定图集和共用无光照材质。矿物显示倍率和贴边冒出由 `MineView` 控制，设置 100% 对应原始美术的 4/5，矿车与菜单图标保持原尺寸。

交付时报告原图尺寸与验证方式。按 [项目规范](../../CLAUDE.md) 核对付费服务授权和用户手动 Play 要求。
