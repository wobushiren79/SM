---
name: mine-loot
description: 维护碎矿轨迹、随机落点、触地弹跳、独立散矿、密集库存、空中点击和旧档矿堆恢复。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-loot-system
watched_files:
  - Assets/Scripts/Mining/MineWorld.cs
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/UI/MineChunkGraphic.cs
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
---

# 散矿抛物线与独立拾取

先读 [mine-loot-system](../skills/mine-loot-system/SKILL.md)，从 [MineWorld.cs](../../Assets/Scripts/Mining/MineWorld.cs) 开始定位。

从可见矿面掉下的每块矿都有独立的连续落点，同批、跨批均可重叠。默认边长 19.2 只决定图元大小和可见性分区。核对空地与已有库存下的落点、移车与缩放往返、同位点击及搬运。旧档首次恢复在原位附近打散，保存后 `freeDropPositions` 为真，再读档保留坐标。

跟踪单块矿从 `Launch` 到 `Land`、`Collect` 或 `RemoveChunk`。触地后按 `Chunk.BounceHeight` 衰减弹跳两次，落稳后才开放搬运。地面按原层级逐块保留 `GroundItem`。前景和预订矿保留 `Active`，其余背层只存落点和矿级。用 `StockCount` 或快照核对总量，`Chunks.Count` 只统计活跃对象。

点击下落、弹跳或落稳的矿块时，沿用原对象从当前位置抛向实时车斗。立即归还落点或释放搬运预订，抵达后只结算一次。用 `CompactStock` 核对超过 8192 个独立落点的读档、移车、缩放和前景补位，用 `RestoreLegacy` 确认重开不会重复展开旧堆。

[MineChunkGraphic](../../Assets/Scripts/Mining/UI/MineChunkGraphic.cs) 分别绘制地面和空中两张网格。地面按 `GroundRevision` 更新，空中逐帧采样。每块矿保留自己的坐标、矿级和绘制顺序，点击和搬运预订仍由矿场逐块处理。

搬运与投掷归 [mine-haul](mine-haul.md)，网格绘制归 [mine-view](mine-view.md)，跨档恢复归 [mine-save](mine-save.md)。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

下落穿过搬运工帽顶时检查眩晕。矿块继续原轨迹，弹跳及飞向车斗的矿块不触发。休息员工的身体优先响应唤醒。散矿遮住后方矿脉时，先拾取可点的矿块。
