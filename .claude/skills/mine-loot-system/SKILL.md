---
name: mine-loot-system
description: 维护碎矿轨迹、随机落点、触地弹跳、独立散矿、密集库存、空中点击和旧档矿堆恢复。涉及 MineWorld.cs 的相关变更时使用。
watched_files:
  - Assets/Scripts/Mining/MineWorld.cs
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/UI/MineChunkGraphic.cs
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
---

# 散矿抛物线与独立拾取维护

## 源码与数据

[MineWorld.cs](../../../Assets/Scripts/Mining/MineWorld.cs) · [MineView.cs](../../../Assets/Scripts/Mining/UI/MineView.cs) · [MineSaveBean.cs](../../../Assets/Scripts/Bean/Game/MineSaveBean.cs)

## 修改步骤

1. `Strike` 按掉落数逐块采样，起点取 `Vein.VisibleCenter`，等级取被挖碎的 `vein.Tier`。顶部用 `RandomNear` 在矿点下方附近取样，侧墙逐块独立抽取向内的距离和向上初速。同批与跨批均允许重叠，避免按序号划分远近区间。`MoveChunks` 按剩余时间截取抛物线，倍率变化后从当前位置继续向新落点飞行。
2. `Claim` 按已有的连续落点登记分区并增加 `Incoming`。分区占用情况不影响坐标。`Land` 和手动空中拾取都必须归还这次预订。`MoveCart` 在两侧各留出 84 像素。`ChunkWidth` 同时决定图元边长和分区宽度，默认 19.2 像素。地面点击优先匹配图元，再按默认半径 13.6 像素容错。地面图元在空中矿块之下，两者都在火花和飘字之下。
3. `Column.Items` 以 `GroundItem` 按层级保存每块矿的 `Lane`、`Tier` 和可空的 `Active` 引用。`Surface()` 在 `GroundRevision` 变化后刷新各分区前景 12 块，横跨车位的分区左右各保留 12 块。`ShowChunk` 只给露出的矿补齐对象，隐藏且无人预订的对象由 `RemoveActive` 移出活跃列表。渲染、点击、预订共用前景列表，已预订矿被遮住也保留原对象。不得把邻近同级物体合成数量标签。
4. `Collect` 将原矿块改成 `Flying`。下落或弹跳时直接归还 `Incoming`，已落稳则经 `Lift` 脱离地面分区并释放搬运预订，再加入 `Airborne`。两条路径都清空 `Landing`，保留原等级与库存索引。
5. 从点击时的位置重置起点和计时。根据距离将飞行时间限制在 0.36～0.85 秒，按顶边余量和两端高度反推弧高系数。默认地面近投峰顶为 64，大倍率时降低弧高，确保从计数板下方入车，见 `ClearCounters`。`MoveChunks` 逐步追踪实时 `Basket`，同一步抵达的矿合并入账一次。
6. `Chunks.Count` 只统计活跃对象，含在途的 `Airborne`。`placedCount` 统计全部地面与空中库存，`StockCount` 另含手持及 `pending` 的真实数量。`Snapshot` 按分区层级逐条写入地面矿，再写空中、待展开和手持库存，容量按实际写入条目数预留。`Stock.x` 仍是屏幕归一化横坐标。
7. 未标记 `freeDropPositions` 的旧档多条库存和旧矿堆经 `ScatterStock` 就近分散，单独一块保留原位。快照写入标记后再读档沿用落点。所有 `count = 1` 的独立记录直接入列，超过 8192 块也不截断。旧堆仅按 `RestoreBatch` 扣除已恢复记录后的余量展开，剩余的 `pending` 也须写回，重开时避免重复展开。

## 批量绘制与拾取

[MineChunkGraphic](../../../Assets/Scripts/Mining/UI/MineChunkGraphic.cs) 每层用一张网格。`MineView` 在 `GroundRevision` 变化时采样地面 `Surface()`，逐帧采样空中 `Airborne`。移车、落稳、取走地面矿块或重排分区都会触发地面更新。空中列表转空时要清掉上一帧的三角形。

`Sample` 按列表顺序将矿块中心、朝向和矿级转换为四角坐标及图集 UV，`UpdateGeometry` 按相同顺序提交复用的网格。两层都关闭 `raycastTarget`。`MineWorld.Pointer` 仍按真实坐标从前往后检查独立矿块，搬运预订仍指向原矿块。排查同位重叠时，核对点击取走的是画面最前方可拾取的那块。

## 尺寸和重排

`Lane` 保存扣除矿车通道后的相对横坐标。`Offset` 计算当前的 `GroundOffset`，`GroundX` 按实时车位还原屏幕坐标。`SetSize` 和切屏共用 `LayoutChunks`，从数组池借用缓冲区按原有堆叠顺序重排记录，仅修正活跃对象的 `Landing` 和 `Slot`，保留 `Owner` 和 `Reserved`。下落或弹跳的矿由 `Claim` 重建在途计数。拖车、切屏和缩放都不重新抽样。飞向车斗的矿块不占落点，倍率变化保留其位置和进度。

## 弹跳时序

- 首次触地从 `Falling` 转为 `Bouncing`，保留原 `Duration` 和累计 `Time`。由 `Chunk.Position` 读取本块的 `TargetX`，在 `GroundY = 2 + ChunkWidth / 2` 上叠加 `BounceHeight(Time - Duration) × SizeMultiplier`。默认地面中心 11.6，第一跳 0.2 秒约 8.9 像素，第二跳时长减半，高度变为四分之一。
- 两跳期间对象仍在 `Airborne`，点击检测优先于地面矿块。`SettleTime` 结束后才从空中列表移除并调用 `Land`。投向车斗的 `Flying` 和读档恢复的散矿不弹跳。

`MoveChunks` 只在 `Falling` 期间向 `CheckImpact` 传入前后位置。按下降穿越帽顶的比例插值命中，避免慢帧跨过。落矿保留原落点和后续弹跳，`Flying` 不参加判定。`Pointer` 优先处理睡着的工人。散矿覆盖矿脉时先点取可回收的矿块，飞向车斗后再点击可开采后方矿脉。

## 验证

- 执行 `BounceBeforePickup`、`ScatterSides`、`FreeDropLayout`、`MigrateDrops`、`RestoreLegacy`、`CompactStock` 和 `IdleHour` 所在的编辑态回归。验证两次弹跳衰减、跳中切屏和点击、重叠与非等距落点、旧档迁移、点击一块仅售一块、缩放和密集库存守恒。索引应满足 `c.Landing.Items[c.Slot].Active == c`。
- [MineChunkGraphicTests.Run()](../../../Assets/Editor/MineChunkGraphicTests.cs) 在编辑态核对五级矿块的切片、重叠顺序、缩放、旋转、清空和复用。
- 确认飞向矿车的货物不能手动出售，落地或空中拾取后原预订立即可用。

配套流程见 [mine-ore-system](../mine-ore-system/SKILL.md)、[mine-haul-system](../mine-haul-system/SKILL.md)、[mine-view-system](../mine-view-system/SKILL.md)、[mine-save-system](../mine-save-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
