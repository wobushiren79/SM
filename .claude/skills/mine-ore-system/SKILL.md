---
name: mine-ore-system
description: 调整屏幕三边独立随机分布、重叠矿面命中、矿点重生、矿石等级与耐久、鼠标点击伤害。 涉及 MineWorld.cs 的相关变更时使用。
watched_files:
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/MineWorld.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/UI/MineVeinGraphic.cs
  - Assets/Scripts/Mining/UI/MineSparkGraphic.cs
---

# 矿点生成与手动开采维护

## 源码与数据

[MineWorld.cs](../../../Assets/Scripts/Mining/MineWorld.cs) · [MineGame.cs](../../../Assets/Scripts/Mining/MineGame.cs) · [MineView.cs](../../../Assets/Scripts/Mining/UI/MineView.cs)

## 修改步骤

1. `Sync` 根据 `Talent.Veins` 填充矿点，开局三处、读档、扩容和击碎重生都调用 `Place`。每块等概率抽取左、顶、右之一，`Side` 分别为 -1、0、1。再独立抽取沿边位置 `Along`，切屏和缩放沿用。
2. `Place` 每次只抽一次边和位置，允许任意多块同边、交叠或原地重生。`Anchor` 在顶部两端各留 94，左右墙在底边与顶边分别留 226、130，避开基地和拐角。
3. `ScreenMine.OnPick` 调用 `Press`。未按到工人就立即执行 `Pointer`，按到工人则由 `TapAt` 记住短按目标，松手才执行 `Tap`。单击工人时，前景散矿可优先拾取，背景矿脉不会受击。休息员工优先，`PickMineral` 再检查下落、弹跳和地面矿，跳过飞往车斗或正在淡出的矿。`GroundHit` 从右向左倒序检查鼠标列及左右各一列的 `FrontAt`。矿块未命中时，排除远离左右墙和顶部的空白区域，再从 `Veins` 尾部向前判断 `Contains`，首个命中即结束。`Strike` 在耐久耗尽时先释放双方预订，再逐块抽取可重叠的[散矿落点](../mine-loot-system/SKILL.md)并刷新原矿点。检查员工出洞期间手动点击仍能破矿、回抛与重生。
4. 升级矿物时按剩余耐久比例向上取整。已掉落的矿块保留原等级和售价，地面背层再次露出时从 `GroundItem.Tier` 恢复，入车时 `RecordDeliveries` 将 `Chunk.Tier` 写入车斗的下一个位置。矿点升级不改变已入车矿块的位置或矿级。伤害、耐久、售价与矿点数取自成长表。301～310 依次对应煤矿、铜矿、银矿、金矿、钻石矿、琥珀、翡翠、宝石、紫金、星辉，十级耐久 3200，单块售价 165000。矿面与散矿的 UV 均按 `WorkerGear.OreTiers` 缓存。`MoveMiner` 每次落镐按 `EquipmentValue(false, w.Index)` 结算。研究、购买和发货都保留原镐伤，`CollectEquipment` 拾取矿镐后才切换等级。更换帽子、服装或身体不影响伤害，手动敲击固定一点。左键查看工人和拖动 RGB 滑杆都不调用 `Strike`。

## 矿点序号和矿级

- `MineGame.OreTierAt(i)` 对应 `Veins[i]`，`MineWorld.Sync` 只对等级有变化的矿点按比例换算耐久。保持原矿工、未变化矿点和本局已掉落的货物。读档按 `oreTiers` 恢复矿点等级，忽略旧散矿，余额不补发。
- `Place` 重选位置、补满该矿级的耐久并重置冒出进度。重生、切屏、升级或读档都不能用屏幕位置推断矿级。
- [研究树](../mine-talent-system/SKILL.md)的跨项前置用 `Level(Talent.Ore)` 判断。扩容新增煤矿后，已满足的矿级前置仍成立，`NextLevel(Talent.Ore)` 则按最低矿级安排补点。
- 初始三点依次改造后才可研究更高一档。扩容时检查新矿点从煤矿开始，优先补齐最低矿级。参见 [ResearchProgress](../../../Assets/Editor/MineRulesTests.cs)。

## 贴边冒出与命中

快速隐藏时 `MineView.SetHidden` 关闭矿脉画面，`ScreenMine` 同时跳过矿场点选和桌面命中。恢复时按当前冒出深度重画。

制作人名单开启庆祝时，`ScreenMine` 跳过矿场命中和 `MineWorld.Advance`。核对耐久条暂时隐藏，关闭庆祝后原矿点的耐久、预订和冒出进度延续。

- `MineVeinGraphic.Sample` 在判断 `VeinRevision` 前按工人总数调整网格 Z，给排队的员工也留出间距。矿面相对工人的前后位置与矿脉伸入屏幕的长度 `Vein.Depth` 独立。只招募时不用重建矿面几何或修改点击区域。
- `Place` 和受击时用 `AnimateVein` 登记活动矿点，连续敲击只入列一次。`AdvanceVeins` 只推进活动列表，包含最后一次复位。矿级、位置和动画变化递增 `VeinRevision`，[批量显示](../mine-view-system/SKILL.md) 沿用原矿点序号和重叠顺序。
- 开局、读档、扩容新点和破碎重生共用 `Place`。约 0.30 秒内，`Vein.Depth` 沿 `Inward` 伸至 112% 再落稳，`Flash` 叠加短暂回缩。升矿和切屏保持原 `Age`。
- `Position` 固定为目标锚点。三边预筛范围使用 `2 × OreInset × EmergePeak`，另留舍入余量。`Contains` 先查横向宽度，再按当前实际探出深度判断。用 `EmergeVeins` 核对冒出峰值内外的桌面穿透。火花和矿块由 `VisibleCenter` 发出。
- `Strike` 通过 `Hit` 发送受击位置和击碎标记。[MineSparkGraphic](../../../Assets/Scripts/Mining/UI/MineSparkGraphic.cs) 单独绘制敲击和击碎的碎屑，由 GPU 计算运动，关闭射线命中。实际掉落的矿块由 `MineWorld` 逐块模拟，另由 `MineChunkGraphic` 批量绘制。
- 尺寸取所属矿场的 `Scale`、`OreInset` 与 `OreWidth`。100% 时，静止矿面的横向宽度为 41.6 像素，探入屏内的深度为 35.2 像素。命中半宽为 20.8 像素，左右墙的横向沿屏幕纵轴。每个 `Vein` 持有创建时的矿场引用。`SetSize` 按 `Along` 更新位置，保留生命值、矿级、冒出进度和预订。调整矿点时联查 `WallInset`、`Top` 与工人落镐距离。

`Strike` 返回本次是否击碎矿脉，只有 `MoveMiner` 使用返回值判定打盹。抢先点碎、长按抓起矿工和成功申请换装共用 `ReleaseVein` 清空矿点占用和挥镐进度。抓起矿工或短按唤醒休息工人都不扣耐久。点醒时 `Tap` 递增 `WakeRevision` 显示感叹号，标记本身不参与 `PickMineral`。

## 验证

- `RandomVeins` 检查开局、扩容与重生的独立分布。`OverlapVeins` 检查同位矿脉的独立派工、前后遮挡、点击一次只扣一点耐久和单独重生。
- 对比受击时的耐久条方向和矿点位置。剩余耐久不超过三分之一时，填充由亮绿转为亮黄，重生满耐久时隐藏。切换特效后核对扣血与掉落数量一致，碎屑经过重叠矿面时点击仍命中最前方的可交互目标。

配套流程见 [mine-workers-system](../mine-workers-system/SKILL.md)、[mine-loot-system](../mine-loot-system/SKILL.md)、[mine-view-system](../mine-view-system/SKILL.md)、[mine-talent-system](../mine-talent-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
