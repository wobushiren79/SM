---
name: mine-view
description: ScreenMiner 矿场显示层。维护工人模型定位、休息与眩晕标记、矿点耐久、地面散矿和空中矿块、打击碎屑与收款飘字，排查错位、残影及挂机时图元数量增长。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-view-system
watched_files:
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/UI/MineChunkGraphic.cs
  - Assets/Scripts/Mining/UI/MineSparkGraphic.cs
  - Assets/Resources/MineSparkMotion.compute
  - Assets/Resources/MineSparkDraw.shader
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
---

# 矿场显示与反馈

先读 [mine-view-system](../skills/mine-view-system/SKILL.md)，从 [MineView.Draw](../../Assets/Scripts/Mining/UI/MineView.cs) 核对逻辑数据与画面。

- 工人、装备、矿点、矿块与耐久条按本局 `Scale` 同步变化，设置 100% 对应原始美术的 4/5。`ApplySize` 更新已有工人和耐久条，散矿随世界重排采样新尺寸。矿脉的 `SpriteRenderer` 位于工人模型后方，同位置按矿点序号从小到大绘制，序号大者在前。耐久、地面和空中矿块、前景反馈依次显示。动作交给 [mine-motion](mine-motion.md)，装备交给 [mine-gear](mine-gear.md)，图标和矿石图案交给 [mine-pixels](mine-pixels.md)。
- 按世界发射顺序创建模型，跳过 `Waiting`。检查空中团身、贴地翻滚与起身的衔接。手动和自动回收的矿块共用空中图元，入账文字统一跟随车斗。
- 透传 `Resting`、`Stunned` 和 `PauseTime` 给骨架。[WorkerRigPause.cs](../../Assets/Scripts/Mining/Art/WorkerRigPause.cs) 管理脸部和头顶符号，关闭粒子效果后仍显示。休息点击由世界层判定，标记不接收输入。
- 地面与空中各用一张 [MineChunkGraphic](../../Assets/Scripts/Mining/UI/MineChunkGraphic.cs) 网格。地面跟随版本号刷新，空中逐帧采样，弹跳转正后才切换到地面。按每块的连续坐标和原顺序绘制，核对车身两侧与重叠点击。预订、掉落、点击及售出结果以 [MineWorld](../../Assets/Scripts/Mining/MineWorld.cs) 为准。
- [MineSparkGraphic](../../Assets/Scripts/Mining/UI/MineSparkGraphic.cs) 只显示矿面附近的短时碎屑。计算着色器与绘制材质共享缓冲，缺少支持时改用精简网格。保留桌面视野，不增加矿石堆高和相互碰撞。矿物、耐久条、碎屑和飘字均不拦截 UI 射线。
- 移车时检查交付位置和飘字，切换档位时检查模型和粒子是否清理。对应入口见 [mine-cart](mine-cart.md) 与 [mine-session](mine-session.md)。

交付时说明逻辑验证和画面验证各自的结果。按 [项目规范](../../CLAUDE.md) 由用户手动 Play 检查实际画面。
