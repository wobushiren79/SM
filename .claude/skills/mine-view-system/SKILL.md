---
name: mine-view-system
description: 调整或排查 ScreenMiner 游戏内显示时使用。覆盖 MineView 的模型与画布坐标换算、拖拽分层、休息和眩晕显示、矿点朝向和血条、散矿和抛掷显示、图元复用、特效开关、金币飘字跟随矿车。
watched_files:
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/UI/MineVeinGraphic.cs
  - Assets/Scripts/Mining/UI/MineChunkGraphic.cs
  - Assets/Scripts/Mining/UI/MineSparkGraphic.cs
  - Assets/Resources/MineSparkMotion.compute
  - Assets/Resources/MineSparkDraw.shader
  - Assets/Scripts/Mining/Art/WorkerRig.cs
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
---

# 矿场显示与反馈维护

## 先核对坐标和生命周期

ScreenMine 的 `workerPrefab` 指向原工人。个人 `GearSlot.Body` 为 0 时使用它，1～8 依次使用 `bodyPrefabs` 中的 DeepSeek、GPT、Claude、Gemini、Grok、Kimi、Qwen、GLM。某项引用缺失时显示原工人，保留实穿记录。整模沿用根坐标和 1.88 身高换算，各自使用覆盖控制器和独立图集。检查头顶标记与发饰的间距、侧挖时镐头和长发的遮挡。

[基地眼睛按钮与右键](../mine-cart-system/SKILL.md) 经 `ScreenMine.SetMineHidden` 调用 `MineView.SetHidden`。`models` 承载工人和矿脉，`minerals` 承载耐久条、散矿、空中矿块、派送和反馈。隐藏时两层停用，碎屑由 `OnDisable` 释放，已有飘字结束。`Draw`、`ShowHit` 和 `ShowCoin` 跳过隐藏时段。恢复时重置 `appliedSize` 并执行 `Draw(0)`，避免将隐藏期间的位移算成单帧攀爬。

[ScreenMine.Enter](../../../Assets/Scripts/Mining/ScreenMine.cs) 在选档成功后创建模型层、矿物层和 [MineView](../../../Assets/Scripts/Mining/UI/MineView.cs)，再创建覆盖在矿物层之上的矿车界面。`ScreenMine.Update` 每帧取 `dt = Mathf.Min(Time.unscaledDeltaTime, 0.5f)`，先 `world.Advance(dt)`，再 `view.Draw(dt)`。桌面帧率由玩家选择，目标为 15、20、30、45、60 或 120 FPS，默认 60。世界按实际经过的时间推进，每个模拟子步最长 1/30 秒。回到选档页时本局的世界和显示层一同释放，图集保留给下一局。涉及跨局事件时检查 [mine-session-system](../mine-session-system/SKILL.md) 的注销流程。

1. `Graphic<T>` 一律使用左下锚点。四个全幅容器按耐久、地面、空中、前景特效的顺序创建，复用图元时仍保持原层级。保持 `raycastTarget = false`，矿物命中由 [MineWorld.PickMineral](../../../Assets/Scripts/Mining/MineWorld.cs) 判断，工人命中由 [WorkerAt](../../../Assets/Scripts/Mining/MineWorldWorkers.cs) 判断。
2. `Draw` 按工人列表下标复用模型，按出洞顺序创建并跳过仍在队尾等待的工人。抛出、翻滚和起身的位移均由世界提供，避免再叠加高度。横纵坐标乘 0.01 转为世界单位，缩放使用 `world.WorkerHeight / (100 × WorkerRig.Height)`。模型与矿点同时偏移时，先查 `ScreenMine.Resize` 的画布比例、正交相机位置和尺寸。
3. 首次显示或 `game.ProgressRevision` 改变时，`SyncEquipment` 按职业与职业内序号读取身体和工具等级。缓存身体款号、实例及带符号的工具等级，镐为正、手套为负。只有原工人读取帽子和服装。身体改变时仅替换本人，以 `Join` 绑定同一奇偶分组和唤醒序号，再用 `Retire` 隐藏旧实例、移除输出并归还资源。隐藏期间完成拾取的，恢复首帧按新进度处理。每帧向 [WorkerRig.Present](../../../Assets/Scripts/Mining/Art/WorkerRig.cs) 传入工人、列表下标、缓存等级、`dt` 和倍率变化标记，再用 `SetSkin(game.SkinColor(w.Porter, w.Index))` 独立同步本人 RGB。循环结束后用两次 `AnimationGroup.Flush` 完成本帧已请求的采样。根位置有变化即写入。持续侧攀按行程、顶边取镐按首镐进度逐帧更新关节，常规骨骼、挂绳和标记按 30 Hz 节拍同步采样，低于 30 FPS 时每帧采样，换装、转向、落镐、离手、停工及复工立即刷新。动作错位时查 [mine-motion-system](../mine-motion-system/SKILL.md)，握点或外观问题查 [mine-gear-system](../mine-gear-system/SKILL.md)。
4. 将工人的 `Resting`、`Stunned`、`FallStunned` 和 `PauseTime` 原样传入。搬运工停工时先调用 [WorkerRigPause.FitGroundPause](../../../Assets/Scripts/Mining/Art/WorkerRigPause.cs)，按 `world.PauseInset(w)` 和 `world.WorkerHeight` 给靠边的手套和标记留出空间。侧挖时骨架向矿面移动 `MineWorld.MineReach` 倍身高，根坐标保留寻路位置，`WallReturn` 的横移由骨架执行。贴墙后才出现睡眠标记，唤醒命中与 `ClimbOffset` 共用 `WallReach`。顶边取镐时，`ApplyRopes` 从上一帧抓索间距逐渐展开顶锚，先近手、后远手转挂腰间。挂稳后及打盹时，双绳上端相对模型根固定，下端随腰部移动。缩放和转身时核对两绳向外分开，保持在工人所在深度。
5. 每名工人首次显示状态时创建三个可复用精灵，睡眠显示渐大的 Z，眩晕显示环绕星，恢复时隐藏。`Present` 发现 `WakeRevision` 改变时立即用首个精灵显示黄色感叹号，0.6 秒后收起。所有标记与脸部表情都不受 `game.Effects` 控制，最后一位使用者离场后回收共享资源。标记不接收射线，点击唤醒由世界层判断。

如果传给显示层的位置、目标或数量已有偏差，沿数据来源分别检查 [矿工沿边寻路](../mine-workers-system/SKILL.md)、[矿点和开采](../mine-ore-system/SKILL.md)、[掉落与独立拾取](../mine-loot-system/SKILL.md) 或 [搬运和交付](../mine-haul-system/SKILL.md)。

## 绘制顺序和矿点冒出

- 制作人页开启庆祝时，`SetCelebrating(true)` 让全部在册工人共用原来的模型层与动画组。`SetVeinsVisible(false)` 单独收起同层矿面，矿物画布整体停用。`DrawCelebration` 在四拍内将原工作点或车斗位置过渡到底边。队列避开车身、计数器，满编时按可用宽度限制身高。舞步只写骨架，模型深度和世界坐标数据不变。
- 关闭后恢复矿面、原显隐与缩放。等待者的模型暂时停用，正式出洞再核对装备。用 `MineChunkGraphicTests.VerifyCelebration` 检查隐藏时中途关闭、两种桌面、满编、挥臂、带货复工与等待序号。

- `Scale = ArtScale × SizeMultiplier`。设置为 100% 时沿用原始尺寸的 4/5，身高 49.6。`ApplySize` 只在倍率变化时同步已有工人根。矿点与耐久条随世界布局版本同步。散矿按新 `ChunkWidth` 采样，矿车、菜单和逻辑移速保持原值。
- 正交相机朝 +Z。工人根的 Z 为全局列表下标乘 `WorkerRig.DepthStep`，下标小的在前。间距按两倍最大身高计算，转向、缩放和新员工加入都不会改变已有工人的层次。仅 `Drag` 期间临时改为 `-DepthStep`，动画组与模型下标保留，松手即回原层。
- 拖起时清除骨架的贴墙横移与停工标记。拖拽与自由下落均以世界层脚底 XY 为准，关节按各自动作秒数采样。落地时 `FallStunned` 触发独立的屈膝与踉跄动作，标记与转圈眼复用 `Stunned` 显示。检查短距离松手、摔晕恢复和再受击时工具无残影。
- [MineVeinGraphic](../../../Assets/Scripts/Mining/UI/MineVeinGraphic.cs) 在模型层用一张动态网格绘制所有矿点，排序为 `short.MinValue`。`Sample` 先按含排队者的总人数将矿面放在最后一名工人后方，空场 Z 为 1。索引按矿点序号排列，受损矿点的水平耐久条在同一个画布图元中按相同顺序绘制。矿面重叠时大序号在前，`MineWorld.PickMineral` 逆序判断可见范围。共享 `MinePixels.VeinMaterial`，避免依赖场景光源。图集切片保持 100 PPU，坐标换算与工人一致。
- 矿点数量和 `VeinRevision` 都不变时跳过几何更新。容量按需扩充，位置、图集坐标分别更新变化的顶点区间。仅冒出或回缩时不刷新耐久条。销毁时释放模型网格，图集和材质由入口持有。
- 从 `Vein.Depth` 计算贴边位置和长度，先从屏幕外滑出，伸长时保持根部贴边，最后回到寻路锚点。可见中心由 `Vein.VisibleCenter` 提供。
- `Batch<T>` 把网格挂在左下轴心的全幅容器上。地面和空中分别用 [MineChunkGraphic](../../../Assets/Scripts/Mining/UI/MineChunkGraphic.cs) 共享 152×152 图集，矿面与散矿用 `WorkerGear.OreTiers` 缓存十级 UV。`Sample` 传入 `GroundLayoutRevision` 时采样地面，否则逐帧计算空中旋转。按绘制槽位缓存地面偏移和两层矿级，不持有矿块。`UpdateGeometry` 独立提交有变化的位置、UV 和颜色数组，数量相同时复用索引。仅透明度改变时复用位置和 UV。图层销毁时释放私有网格。检查 `effectLayer` 在空中层之后，碎屑在收入文字下方，两者都不盖住矿车菜单。

## 按现象定位

| 检查对象 | 修改入口与联动 |
| --- | --- |
| 矿点、耐久条 | `MineVeinGraphic.Sample` 按各自的 `Vein.Tier` 选择矿图和最大耐久。将默认 41.6×35.2 的矿点按 `-90° × Side` 旋转，顶部、左墙、右墙的 `Side` 分别为 0、-1、1。44×8 的耐久条按 `world.Scale` 缩放，默认 35.2×6.4，保持水平，满血隐藏。底色取 `MineHud.Night`，填充取 `MineHud.Mint`，剩余不超过三分之一时改用 `MineHud.Gold`。图案见 [mine-pixels-system](../mine-pixels-system/SKILL.md)。 |
| 落地散矿 | `GroundRevision` 变化时重采样前景，记录正在淡出的索引。其余帧仅在 `HasFadingGround` 时用 `UpdateFade` 从缓存前景取透明度，复用槽位前还原白色。每个分区宽 `world.ChunkWidth`，默认 19.2，保留前景 12 块。横跨车位时两侧分别计数。位置取 `Chunk.Position`，允许任意重叠。移车、切屏或缩放同步推进 `GroundLayoutRevision` 并重算所有地面位置。局部落点、移除或替换仅推进 `GroundRevision`。避免逐帧遍历全部库存或恢复合堆数字。 |
| 空中矿块 | 每个绘制帧将 `Airborne` 传给 `MineChunkGraphic.Sample`，转空时清除旧几何，连续空帧直接返回。空中旋转依赖 `Chunk.Time`，抛出起点和弧高见 [MineWorldWorkers.Throw](../../../Assets/Scripts/Mining/MineWorldWorkers.cs)。 |
| 装备派送 | `DrawDelivery` 通过 `MinePixels.EquipmentIcon` 按 `Delivery.Slot` 和 `Id` 取图，在前景按同时派送数复用无射线的 `Image`。中心取 `Delivery.Position`，转角由 `Flight` 与 `Direction` 决定，边长跟随 `EquipmentSize`，`Pickup` 拾取时缩小。俯身到最低点后 `Lift` 开始抬升，帽子朝面向一侧划弧绕过脸颊，服装直达胸前。提交后隐藏多余图元，关闭特效仍显示。 |
| 触地弹跳 | `Travel.Bouncing` 继续在空中网格显示。取 `Chunk.Position` 作为显示和点击位置，`Rotation` 在 `SettleTime` 内从首次接地的角度缓出转正。第二跳结束才进入地面网格。 |
| 碎屑 | `ShowHit` 向 [MineSparkGraphic](../../../Assets/Scripts/Mining/UI/MineSparkGraphic.cs) 提交中心和击碎标记。最多保留最近 16 次，普通敲击 4 粒，击碎 16 粒，精简路径击碎 8 粒。首帧最多推进 1/60 秒，最长 0.27 秒。关闭特效清空碎屑与飘字，出洞和回抛继续。 |
| 金币提示 | 手动点击和搬运投递都在抵达 `(CartX, 36)` 后由 `Collected` 通知 `ShowCoin`。`Caption` 使用 `MineHud.Night` 描边，`ShowCoin` 用 `MineHud.Gold` 显示收入。所有飘字沿 `CoinX` 跟随，向较宽的一侧偏移 147。车身弹动由 [矿车界面](../mine-cart-system/SKILL.md) 单独处理。 |

## 碎屑计算与资源

- [MineSparkMotion.compute](../../../Assets/Resources/MineSparkMotion.compute) 的 `Scatter` 每组 16 个线程，一组对应一个打击事件，输出中心与半径。修改容量时同时检查 `MaxHits`、`PerHit`、`_Hits` 和线程组大小。空闲时不派发。计算仅控制敲击点附近的视觉反馈，散矿保持单排，位置、拾取和交付由世界层处理。
- [MineSparkDraw.shader](../../../Assets/Resources/MineSparkDraw.shader) 用顶点 UV 的符号还原四角，用横分量绝对值取槽号。全屏 Overlay 的逻辑尺寸映射至裁剪空间。首次敲击和画布尺寸改变时生成固定网格，后续直接复用。包围盒覆盖画布，避免前景重排。运行时无 GPU 回读。禁用图层时释放本局缓冲、网格与材质，换屏时清除旧坐标下的短时碎屑。

## 验证

- `MineChunkGraphicTests.VerifyBodies` 在同场放置两名矿工和一名搬运工，检查八款身体头像随派送出现，领到前原模型保持可见，隐藏期间领取后恢复时使用新模型。切回原工人时检查原帽服与工具，换装后同组输出数保持不变。
- 编辑态调用 [MineRulesTests.Run()](../../../Assets/Editor/MineRulesTests.cs) 检查双墙上下爬、三边掉落、弹跳拾取、移车追踪、重开空场和局内库存守恒。该测试只覆盖数据逻辑。
- 运行 [MineChunkGraphicTests.Run()](../../../Assets/Editor/MineChunkGraphicTests.cs) 检查百处矿点、离屏纹理、耐久条、散矿淡出与复用、双层网格、图集和六档帧率下的逐帧飞行、入账与网格清空，运行 [MineSparkGraphicTests.Run()](../../../Assets/Editor/MineSparkGraphicTests.cs) 检查离屏像素、精简路径和释放。
- 分别观察顶部、左右墙和地面工人的状态提示。测试关闭特效、点击休息者、抱矿休息被落矿打断、眩晕恢复，检查标记和表情同步切换、货物无残影。
- 按 [项目规范](../../../CLAUDE.md) 请用户手动 Play。观察顶部和两侧矿点、局部重叠的点击次序、受击震动、耐久条、独立散矿和多块抛掷。拖动车斗、切换特效、缩放窗口后检查残影与错位。返回选档后确认上一局的工人和飘字已移除。
