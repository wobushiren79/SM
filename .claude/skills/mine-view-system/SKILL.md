---
name: mine-view-system
description: 调整或排查 ScreenMiner 游戏内显示时使用。覆盖 MineView 的模型与画布坐标换算、休息和眩晕显示、矿点朝向和血条、散矿和抛掷显示、图元复用、特效开关、金币飘字跟随矿车。
watched_files:
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/UI/MineChunkGraphic.cs
  - Assets/Scripts/Mining/UI/MineSparkGraphic.cs
  - Assets/Resources/MineSparkMotion.compute
  - Assets/Resources/MineSparkDraw.shader
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
---

# 矿场显示与反馈维护

## 先核对坐标和生命周期

[ScreenMine.Enter](../../../Assets/Scripts/Mining/ScreenMine.cs) 在选档成功后创建模型层、矿物层和 [MineView](../../../Assets/Scripts/Mining/UI/MineView.cs)，再创建覆盖在矿物层之上的矿车界面。每帧先调用 `world.Advance(dt)`，再调用 `view.Draw(dt)`。回到选档页时本局的世界和显示层一同释放，图集保留给下一局。涉及跨局事件时检查 [mine-session-system](../mine-session-system/SKILL.md) 的注销流程。

1. `Graphic<T>` 一律使用左下锚点。四个全幅容器按耐久、地面、空中、前景特效的顺序创建，复用图元时仍保持原层级。保持 `raycastTarget = false`，矿物命中由 [MineWorld.Pointer](../../../Assets/Scripts/Mining/MineWorld.cs) 统一判断。
2. `Draw` 按工人列表下标复用模型，按出洞顺序创建并跳过仍在队尾等待的工人。抛出、翻滚和起身的位移均由世界提供，避免再叠加高度。横纵坐标乘 0.01 转为世界单位，缩放使用 `world.WorkerHeight / (100 × WorkerRig.Height)`。模型与矿点同时偏移时，先查 `ScreenMine.Resize` 的画布比例、正交相机位置和尺寸。
3. 调用 [WorkerRig.Pose](../../../Assets/Scripts/Mining/Art/WorkerRig.cs) 时保留动作、朝向、相位和货物等级。矿镐传正等级，手套传负等级。只在某个动作错位时查 [mine-motion-system](../mine-motion-system/SKILL.md)，握点或外观问题查 [mine-gear-system](../mine-gear-system/SKILL.md)。
4. 将工人的 `Resting`、`Stunned`、`PauseTime` 原样传入。搬运工停工时先调用 [WorkerRigPause.FitGroundPause](../../../Assets/Scripts/Mining/Art/WorkerRigPause.cs)，按 `world.PauseInset(w)` 和 `world.WorkerHeight` 给靠边的手套和标记留出空间。模型根坐标始终与逻辑位置对齐。
5. 每名工人首次停工创建三个可复用精灵，睡眠显示渐大的 Z，眩晕显示环绕星。两者与脸部表情都不受 `game.Effects` 控制，恢复时隐藏，最后一位使用者离场后回收共享资源。标记不接收射线，点击唤醒由世界层判断。

如果传给显示层的位置、目标或数量已有偏差，沿数据来源分别检查 [矿工沿边寻路](../mine-workers-system/SKILL.md)、[矿点和开采](../mine-ore-system/SKILL.md)、[掉落与独立拾取](../mine-loot-system/SKILL.md) 或 [搬运和交付](../mine-haul-system/SKILL.md)。

## 绘制顺序和矿点冒出

- `Scale = ArtScale × SizeMultiplier`。设置为 100% 时沿用原始尺寸的 4/5，身高 49.6。`ApplySize` 只在倍率变化时同步已存在的工人根和耐久条。散矿按新 `ChunkWidth` 采样，矿车、菜单和逻辑移速保持原值。
- `DrawRock` 以 `SpriteRenderer` 把矿点挂在模型层，局部 Z 为 1，工人和工具在前。`sortingOrder` 从 `short.MinValue` 开始随矿点序号递增，耐久条按相同顺序创建。重叠时大序号在前，`MineWorld.Pointer` 逆序判断可见范围。共享 `MinePixels.VeinMaterial`，避免依赖场景光源。图集切片保持 100 PPU，坐标换算与工人一致。
- 从 `Vein.Depth` 计算贴边位置和长度，先从屏幕外滑出，伸长时保持根部贴边，最后回到寻路锚点。可见中心由 `Vein.VisibleCenter` 提供。
- `Batch<T>` 把网格挂在左下轴心的全幅容器上。地面和空中分别用 [MineChunkGraphic](../../../Assets/Scripts/Mining/UI/MineChunkGraphic.cs) 共享原 128×128 图集。`Sample` 按列表顺序记录本帧的四角和 UV，`UpdateGeometry` 整层提交数组，数量相同时复用索引和颜色。图层销毁时释放私有网格。检查 `effectLayer` 在空中层之后，碎屑在收入文字下方，两者都不盖住矿车菜单。

## 按现象定位

| 检查对象 | 修改入口与联动 |
| --- | --- |
| 矿点、耐久条 | `DrawRock` 按各自的 `Vein.Tier` 选择矿图和最大耐久。将默认 41.6×35.2 的矿点按 `-90° × Side` 旋转，顶部、左墙、右墙的 `Side` 分别为 0、-1、1。44×8 的耐久条按 `world.Scale` 缩放，默认 35.2×6.4，保持水平，满血隐藏，剩余不超过三分之一时显示琥珀色。图案见 [mine-pixels-system](../mine-pixels-system/SKILL.md)。 |
| 落地散矿 | `GroundRevision` 变化时才读取 `Surface()`。每个分区宽 `world.ChunkWidth`，默认 19.2，保留前景 12 块。横跨车位时两侧分别计数。位置取 `Chunk.Position`，允许任意重叠。新增移动落点或清空库存的路径时，应让世界层更新版本号。避免逐帧遍历全部库存或恢复合堆数字。 |
| 空中矿块 | 每帧将 `Airborne` 传给 `MineChunkGraphic.Sample`，转空时清除旧几何，连续空帧直接返回。空中旋转依赖 `Chunk.Time`，抛出起点和弧高见 [MineWorldWorkers.Throw](../../../Assets/Scripts/Mining/MineWorldWorkers.cs)。 |
| 触地弹跳 | `Travel.Bouncing` 继续在空中网格显示。取 `Chunk.Position` 作为显示和点击位置，`Rotation` 在 `SettleTime` 内从首次接地的角度缓出转正。第二跳结束才进入地面网格。 |
| 碎屑 | `ShowHit` 向 [MineSparkGraphic](../../../Assets/Scripts/Mining/UI/MineSparkGraphic.cs) 提交中心和击碎标记。最多保留最近 16 次，普通敲击 4 粒，击碎 16 粒，精简路径击碎 8 粒。首帧最多推进 1/60 秒，最长 0.27 秒。关闭特效清空碎屑与飘字，出洞和回抛继续。 |
| 金币提示 | 手动点击和搬运投递都在抵达 `(CartX, 36)` 后由 `Collected` 通知 `ShowCoin`。全部文字粒子沿 `CoinX` 跟随，向较宽的一侧偏移 147。车身弹动由 [矿车界面](../mine-cart-system/SKILL.md) 单独处理。 |

## 碎屑计算与资源

- [MineSparkMotion.compute](../../../Assets/Resources/MineSparkMotion.compute) 的 `Scatter` 每组 16 个线程，一组对应一个打击事件，输出中心与半径。修改容量时同时检查 `MaxHits`、`PerHit`、`_Hits` 和线程组大小。空闲时不派发。计算仅控制敲击点附近的视觉反馈，散矿保持单排，位置、拾取和交付由世界层处理。
- [MineSparkDraw.shader](../../../Assets/Resources/MineSparkDraw.shader) 用顶点 UV 的符号还原四角，用横分量绝对值取槽号。全屏 Overlay 的逻辑尺寸映射至裁剪空间。首次敲击和画布尺寸改变时生成固定网格，后续直接复用。包围盒覆盖画布，避免前景重排。运行时无 GPU 回读。禁用图层时释放本局缓冲、网格与材质，换屏时清除旧坐标下的短时碎屑。

## 验证

- 编辑态调用 [MineRulesTests.Run()](../../../Assets/Editor/MineRulesTests.cs) 检查双墙上下爬、三边掉落、弹跳拾取、移车追踪、旧档恢复和长期库存守恒。该测试只覆盖数据逻辑。
- 运行 [MineChunkGraphicTests.Run()](../../../Assets/Editor/MineChunkGraphicTests.cs) 检查双层网格和图集，运行 [MineSparkGraphicTests.Run()](../../../Assets/Editor/MineSparkGraphicTests.cs) 检查离屏像素、精简路径和释放。
- 分别观察顶部、左右墙和地面工人的状态提示。测试关闭特效、点击休息者、抱矿休息被落矿打断、眩晕恢复，检查标记和表情同步切换、货物无残影。
- 按 [项目规范](../../../CLAUDE.md) 请用户手动 Play。观察顶部和两侧矿点、局部重叠的点击次序、受击震动、耐久条、独立散矿和多块抛掷。拖动车斗、切换特效、缩放窗口后检查残影与错位。返回选档后确认上一局的工人和飘字已移除。
