---
name: mine-loot
description: 维护碎矿轨迹、随机落点、触地弹跳、独立散矿、地面寿命和淡出、局内密集库存、空中点击和重开时的库存清空。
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

矿脉破碎与拖起搬运工时掉矿共用 `DropChunk`。手持矿从原手部位置下落，重新落稳时才登记完整的 60 秒寿命。预订解除不重置寿命，核对 `DragPorter`。左键单击工人查看装备、调整个人 RGB 和更换手套都不会让手中矿掉落。购买的装备库存随档保存，与本局散矿分开。基地抛出的工具、帽子、服装和身体由 [mine-workers](mine-workers.md) 的 `Worker.Delivery` 记录，不能手捡出售，也不计入 `StockCount`。

从可见矿面掉下的每块矿都有独立的连续落点，同批、跨批均可重叠。默认边长 19.2 也作为可见性与寻矿分区的宽度。`FrontAt` 按需刷新单列前景并回收本列被遮住的无主对象。`GroundHit` 只查鼠标所在列与相邻列，保持整场倒序和图元优先。`Surface` 将变动列写回绘制列表，搬运和点击提前刷新过的列也要合并。用 `CheckGroundSearch` 对照全扫。保存不影响局内库存，重开时忽略旧档矿块，未入车部分不补钱。

跟踪单块矿从 `Launch` 到 `Land`、`Collect` 或 `RemoveChunk`。触地后按 `Chunk.BounceHeight` 衰减弹跳两次，落稳后才开放搬运。地面按原层级逐块保留 `GroundItem`。前景和预订矿保留 `Active`，其余背层保留落点、矿级和到期时间。落稳 60 秒后用 1 秒淡出，首帧起不可拾取或预订，完全消失时清除库存，不给金币，也不显示入账飘字。已预订矿保留至取走或解除预订，超时解除时从头淡出。用 `StockCount` 核对局内总量，`Chunks.Count` 只统计活跃对象。

点击下落、弹跳或落稳的矿块时，沿用原对象从当前位置抛向实时车斗。立即归还落点或释放搬运预订，抵达后只结算一次。快速隐藏时停用手动拾取，已起飞的矿块继续入车。`CartTiers` 按车斗位置记录矿级，手动与自动投递共用一套先入先出规则。用 `CompactStock` 和 `DenseStock` 核对密集库存的移车、缩放和前景补位，用 `RestartEmpty` 核对重开时余额不变、库存清空。

制作人名单的庆祝会隐藏地面与空中散矿，暂停飞行、淡出和入车结算，关掉开关或离开名单后从原进度继续。

[MineChunkGraphic](../../Assets/Scripts/Mining/UI/MineChunkGraphic.cs) 分别绘制地面和空中两张网格。地面按 `GroundRevision` 更新，移车、切屏和调节倍率还会推进 `GroundLayoutRevision`，使原坐标失效。纯淡出帧只改顶点颜色，空中逐帧采样。十级矿块均按 `WorkerGear.OreTiers` 缓存切片，每块矿保留自己的坐标、矿级和绘制顺序，点击和搬运预订仍由矿场逐块处理。

搬运与投掷归 [mine-haul](mine-haul.md)，网格绘制归 [mine-view](mine-view.md)，进度保存归 [mine-save](mine-save.md)。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

下落穿过搬运工帽顶时检查眩晕。矿块继续原轨迹，弹跳及飞向车斗的矿块不触发。休息员工的身体优先响应唤醒，显示感叹号的这次短按不会同时拾取重叠的散矿。散矿遮住后方矿脉时，先拾取可点的矿块。
