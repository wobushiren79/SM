---
name: mine-loot-system
description: 维护碎矿轨迹、随机落点、触地弹跳、独立散矿、地面寿命和淡出、局内密集库存、空中点击和重开时的库存清空。涉及 MineWorld.cs 的相关变更时使用。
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
3. `Column.Items` 以 `GroundItem` 按层级保存每块矿的 `Lane`、`Tier`、`FadeAt` 和可空的 `Active` 引用。`Land` 和 `Lift` 标记对应列的 `Dirty`。拖车标记新旧车位分界列，切屏和缩放重排时清空旧前景及已合并数量，复用及新增的列也需刷新。每列保留前景 12 块，横跨车位的分区左右各保留 12 块。已预订矿被遮住也保留原对象，不得把邻近同级物体合成数量标签。
4. `Collect` 将原矿块改成 `Flying`。下落或弹跳时直接归还 `Incoming`，已落稳则经 `Lift` 脱离地面分区并释放搬运预订，再加入 `Airborne`。两条路径都清空 `Landing`，保留原等级与库存索引。
5. 从点击时的位置重置起点和计时。根据距离将飞行时间限制在 0.36～0.85 秒，按顶边余量和两端高度反推弧高系数。默认地面近投峰顶为 64，大倍率时降低弧高，确保从计数板下方入车，见 `ClearCounters`。`MoveChunks` 逐步追踪实时 `Basket`，仅将抵达的 `Flying` 矿块交给 `RecordDeliveries`。`CartTiers` 按[车斗固定位置](../mine-cart-system/SKILL.md)排列，满载后只替换最早入车的矿块。车斗里最近七块均已售出，不计入 `StockCount`，同一步仍合并入账一次。矿场可见且开启特效时，核对 `MineView.ShowCoin` 显示合计金额，飘字跟随实时车位。快速隐藏期间入账照常，恢复时应显示最新车斗且不补播飘字。
6. `Chunks.Count` 只统计活跃对象，含在途的 `Airborne`。`placedCount` 统计全部地面与空中库存，`StockCount` 另加员工手持矿块。`CountStock` 在测试中独立清点所有非空分区的完整记录、空中列表和手持货物。
7. 存档队列读取 `CartPosition` 和经营进度，不遍历或清空本局库存。每次构造 `MineWorld` 都从零矿石库存开始。装备库存单独随档保存。左键单击工人打开个人页、调节 RGB 与手套降档均保留手中矿，长按实际抓起才执行 `DropCargo`。地面、预订、手持和所有飞行中的矿块都不跨局恢复，旧档中的矿块也不计价。

## 区分装备派送

基地抛出的工具、帽子、服装和身体由 [Worker.Delivery](../mine-workers-system/SKILL.md) 独立记录，既不进入 `Airborne` 或地面分区，也不参与落矿受击、鼠标回收、淡出或入车。装备保留发射时的车位，车身压住落点时才临时避让到车道边界。检查 `MineRulesTests.EquipmentPickup` 中的空中点击和库存守恒。

## 地面寿命与淡出

- `Strike` 和 `DropCargo` 共用 `DropChunk`。前者传入随机落点与初速，后者按原手持矿级逐块从静止下落。抓起前的手持库存转为空中库存，`StockCount` 不变。拖起和自由下落中的搬运工不参与地面帽顶碰撞。

- `Land` 与测试布矿调用 `AddGround`，按模拟时钟 `groundTime` 登记落稳后 60 秒的 `FadeAt`。下落、弹跳、手持、回抛或投递不参与到期清理。移车、遮挡与重排不会重置时间。
- 制作人庆祝期间 `ScreenMine` 暂停调用 `MineWorld.Advance`，`MineView` 隐藏散矿和派送图标。检查退出后 `groundTime`、在途进度和预订从原状态继续，未售库存不因表演减少。
- `Advance` 在本步搬运派单前按全场及单列最近期限调用 `UpdateGround`、`UpdateColumn`。到期后未预订矿开始 1 秒线性淡出。首帧透明度仍为 1，点击和自动接单必须判断 `Fading`。背层露出时恢复剩余时间。淡完后按原顺序批量移除、修正索引，不触发收货、金币或音效。
- 锁定中的矿块保留原落点和完整外观，允许按原规则人工抢收。被砸晕时 `ReleaseReservation` 释放预订，若已超时，从解锁时刻开始完整淡出。解除预订前已取走的矿块继续正常交付。

## 批量绘制与拾取

- `FrontAt` 在 `Dirty` 时交换单列前景和复用缓冲。旧列表含刚落稳或重排到本列的活跃对象。`ShowChunk` 标记 `InFront` 并汇总 `HasFading`，随后只回收本列新遮挡且无预订的对象。跳过已回抛或已从活跃列表移除的对象。
- 子步寻矿、解锁和点击都能刷新单列。`FrontChanged` 保留到 `Surface()` 写回，即使 `Dirty` 已清除也要合并。`PublishedCount` 记录上一版中该列占用的长度，长度相同时原位更新，否则替换这一段。保持各列顺序和 `HasFadingGround` 一致，避免再次扫描全部活跃矿块。
- `GroundHit` 经 `CompactX` 定位鼠标所在列。拾取半径小于列宽且车道压缩只会缩短距离，倒序检查该列及左右各一列即可。按真实坐标判断图元与容错半径，按原层级跳过淡出矿。拖车、切屏和调倍率时 `GroundLayoutRevision` 变化，仍在原索引的矿块也需刷新几何。

[MineChunkGraphic](../../../Assets/Scripts/Mining/UI/MineChunkGraphic.cs) 每层用一张网格。`MineView` 在 `GroundRevision` 变化时采样地面 `Surface()`，逐帧采样空中 `Airborne`。移车、落稳、取走地面矿块、重排分区、可见矿开始或结束淡出都会触发地面更新。可见矿仅透明度改变时，`HasFadingGround` 使 `UpdateFade` 按缓存索引更新颜色。空中列表转空时要清掉上一帧的三角形。

`Sample` 按列表顺序将矿块中心、朝向和矿级转换为四角坐标及图集 UV，`UpdateGeometry` 按相同顺序提交复用的网格。两层都关闭 `raycastTarget`。`MineWorld.Pointer` 仍按真实坐标从前往后检查独立矿块，搬运预订仍指向原矿块。排查同位重叠时，核对点击取走的是画面最前方可拾取的那块。

## 尺寸和重排

`Lane` 保存扣除矿车通道后的相对横坐标。`Offset` 计算当前的 `GroundOffset`，`GroundX` 按实时车位还原屏幕坐标。`SetSize` 和切屏共用 `LayoutChunks`，从数组池借用缓冲区按原有堆叠顺序重排记录，仅修正活跃对象的 `Landing` 和 `Slot`，保留 `Owner` 和 `Reserved`。下落或弹跳的矿由 `Claim` 重建在途计数。拖车、切屏和缩放都不重新抽样。飞向车斗的矿块不占落点，倍率变化保留其位置和进度。

## 弹跳时序

- 首次触地从 `Falling` 转为 `Bouncing`，保留原 `Duration` 和累计 `Time`。由 `Chunk.Position` 读取本块的 `TargetX`，在 `GroundY = 2 + ChunkWidth / 2` 上叠加 `BounceHeight(Time - Duration) × SizeMultiplier`。默认地面中心 11.6，第一跳 0.2 秒约 8.9 像素，第二跳时长减半，高度变为四分之一。
- 两跳期间对象仍在 `Airborne`，点击检测优先于地面矿块。`SettleTime` 结束后才从空中列表移除并调用 `Land`。投向车斗的 `Flying` 直接入车，不弹跳。

`MoveChunks` 只在 `Falling` 期间向 `CheckImpact` 传入前后位置。按下降穿越帽顶的比例插值命中，避免慢帧跨过。落矿保留原落点和后续弹跳，`Flying` 不参加判定。`Pointer` 优先处理睡着的工人。点醒的短按不同时触发 `Collect`，后续点击可穿过感叹号拾取矿块。散矿覆盖矿脉时先点取可回收的矿块，飞向车斗后再点击可开采后方矿脉。

## 验证

- 执行 `BounceBeforePickup`、`ScatterSides`、`FreeDropLayout`、`RestartEmpty`、`DenseStock`、`CompactStock`、`GroundExpiry`、`ReservedExpiry`、`HiddenExpiry` 和 `IdleHour` 所在的编辑态回归。验证两次弹跳衰减、跳中切屏和点击、重叠与非等距落点、重开无矿且不补钱、点击一块仅售一块、到期保护、淡出期间禁止拾取、缩放与含过期数量的库存守恒。索引应满足 `c.Landing.Items[c.Slot].Active == c`。
- 编辑器内用 `PlaceGroundForTest(tier, x)` 按画布横坐标布置散矿，批量布置后调用 `Surface()` 激活前景。此方法仅在 `UNITY_EDITOR` 中可用。
- `FreeDropLayout` 中的 `CheckGroundSearch` 对照全前景倒序扫描，核对三种倍率、切屏、车道两侧、悬停、实际拾取对象和布局版本。`CheckDropVisibility` 另查子步先刷新后，解锁和等长前景替换仍能正确合并。
- [MineChunkGraphicTests.Run()](../../../Assets/Editor/MineChunkGraphicTests.cs) 在编辑态核对一至十级矿块的切片、重叠顺序、缩放、旋转、清空和复用。
- 确认飞向矿车的货物不能手动出售，落地或空中拾取后原预订立即可用。

配套流程见 [mine-ore-system](../mine-ore-system/SKILL.md)、[mine-haul-system](../mine-haul-system/SKILL.md)、[mine-view-system](../mine-view-system/SKILL.md)、[mine-save-system](../mine-save-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
