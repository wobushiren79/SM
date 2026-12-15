---
name: mine-ore-system
description: 调整屏幕三边独立随机分布、重叠矿面命中、矿点重生、矿石等级与耐久、鼠标点击伤害。 涉及 MineWorld.cs 的相关变更时使用。
watched_files:
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/MineWorld.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/UI/MineSparkGraphic.cs
---

# 矿点生成与手动开采维护

## 源码与数据

[MineWorld.cs](../../../Assets/Scripts/Mining/MineWorld.cs) · [MineGame.cs](../../../Assets/Scripts/Mining/MineGame.cs) · [MineView.cs](../../../Assets/Scripts/Mining/UI/MineView.cs)

## 修改步骤

1. `Sync` 根据 `Talent.Veins` 填充矿点，开局三处、读档、扩容和击碎重生都调用 `Place`。每块等概率抽取左、顶、右之一，`Side` 分别为 -1、0、1。再独立抽取沿边位置 `Along`，切屏和缩放沿用。
2. `Place` 每次只抽一次边和位置，允许任意多块同边、交叠或原地重生。`Anchor` 在顶部两端各留 94，左右墙在底边与顶边分别留 226、130，避开基地和拐角。
3. 鼠标经过 `ScreenMine.OnPick` 后进入 `Pointer`。先判定休息员工，再检查下落或地面矿块，跳过正飞往车斗的矿块，再从 `Veins` 尾部向前逐一判断 `Contains`，首个命中即结束。`press=false` 只做命中判断。`Strike` 在耐久耗尽时先释放双方预订，再逐块抽取可重叠的[散矿落点](../mine-loot-system/SKILL.md)并刷新原矿点。检查员工出洞期间手动点击仍能破矿、回抛与重生。
4. 升级矿物时按剩余耐久比例向上取整。已掉落的矿块保留原等级和售价，地面背层再次露出时从 `GroundItem.Tier` 恢复，不能套用升级后的矿点等级。伤害、耐久、售价与矿点数取自成长表。

## 矿点序号和矿级

- `MineGame.OreTierAt(i)` 对应 `Veins[i]`，`MineWorld.Sync` 只对等级有变化的矿点按比例换算耐久。保持原矿工、未变化矿点和历史货物。
- `Place` 重选位置、补满该矿级的耐久并重置冒出进度。重生、切屏、升级或读档都不能用屏幕位置推断矿级。
- 初始三点依次改造后才可研究更高一档。扩容时检查新矿点从煤矿开始，优先补齐最低矿级。参见 [ResearchProgress](../../../Assets/Editor/MineRulesTests.cs)。

## 贴边冒出与命中

- 开局、读档、扩容新点和破碎重生共用 `Place`。约 0.30 秒内，`Vein.Depth` 沿 `Inward` 伸至 112% 再落稳，`Flash` 叠加短暂回缩。升矿和切屏保持原 `Age`。
- `Position` 固定为目标锚点。点击按 `Contains` 测试可见深度与横向宽度，火花和矿块由 `VisibleCenter` 发出。仍隐藏时保持桌面可穿透。
- `Strike` 通过 `Hit` 发送受击位置和击碎标记。[MineSparkGraphic](../../../Assets/Scripts/Mining/UI/MineSparkGraphic.cs) 单独绘制敲击和击碎的碎屑，由 GPU 计算运动，关闭射线命中。实际掉落的矿块由 `MineWorld` 逐块模拟，另由 `MineChunkGraphic` 批量绘制。
- 尺寸取所属矿场的 `Scale`、`OreInset` 与 `OreWidth`。100% 时，静止矿面的横向宽度为 41.6 像素，探入屏内的深度为 35.2 像素。命中半宽为 20.8 像素，左右墙的横向沿屏幕纵轴。每个 `Vein` 持有创建时的矿场引用。`SetSize` 按 `Along` 更新位置，保留生命值、矿级、冒出进度和预订。调整矿点时联查 `WallInset`、`Top` 与工人落镐距离。

`Strike` 返回本次是否击碎矿脉，只有 `MoveMiner` 使用返回值判定打盹。抢先点碎会清空原矿工目标。核对贴边休息时 `WakeAt` 不会同时消耗矿点耐久。

## 验证

- `RandomVeins` 检查开局、扩容与重生的独立分布。`OverlapVeins` 检查同位矿脉的独立派工、前后遮挡、点击一次只扣一点耐久和单独重生。
- 对比受击时的耐久条方向、矿点位置和重生后的新耐久。切换特效后核对扣血与掉落数量一致，碎屑经过重叠矿面时点击仍命中最前方的可交互目标。

配套流程见 [mine-workers-system](../mine-workers-system/SKILL.md)、[mine-loot-system](../mine-loot-system/SKILL.md)、[mine-view-system](../mine-view-system/SKILL.md)、[mine-talent-system](../mine-talent-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
