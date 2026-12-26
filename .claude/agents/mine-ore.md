---
name: mine-ore
description: 调整屏幕三边独立随机分布、重叠矿面命中、矿点重生、矿石等级与耐久、鼠标点击伤害。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-ore-system
watched_files:
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/MineWorld.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/UI/MineVeinGraphic.cs
  - Assets/Scripts/Mining/UI/MineSparkGraphic.cs
---

# 矿点生成与手动开采

先读 [mine-ore-system](../skills/mine-ore-system/SKILL.md)，从 [MineWorld.cs](../../Assets/Scripts/Mining/MineWorld.cs) 开始定位。

追踪 `Place`、`Anchor`、`Sync` 和 `Strike`，使手动与自动开采共享矿点耐久及重生流程。开局、读档、扩容及重生都独立抽取所属边与沿边位置。允许同边或完全重叠，只保留 `Anchor` 的安全边距。单次点击只扣最前一块可见矿面一点耐久。矿工申请换装后释放目标，保留矿点耐久。拾取矿镐后，装备页标题图标与实际镐伤才切到新等级。更换帽子、服装或身体都不改变镐伤。矿脉和命中区共用本局倍率，默认显示原始美术的 4/5，冒出时按 `Depth` 判断可见范围，切屏或调节大小时只更新最终锚点，避免重播。

贴边矿点由 `Place` 定位，`AnimateVein` 登记冒出和受击动画，`VeinRevision` 通知矿面与耐久网格同步，地面散矿由 `Strike` 逐块抽取落点，相关规则见 [mine-loot](mine-loot.md)。新员工须完成出洞、翻滚和起身才能预订矿点。

快速隐藏期间 `ScreenMine` 跳过矿场命中，矿工继续开采。`Press` 命中工人时保留短按目标。单击工人优先于敲击身后的矿脉，查看装备保留矿点预订，长按拖起才释放目标。`TapAt` 先检查休息员工，再由 `PickMineral` 查空中矿和附近地面矿。地面用 `GroundHit` 读取附近的 `FrontAt` 前景。淡出矿、背层和回抛中的矿块不拦截点击。最后按三边矿面最大探出深度排除中间空白，再对贴边候选倒序执行 `Contains`。调整冒出峰值时核对 `EmergeVeins` 的峰值内外命中。

制作人庆祝期间暂停自动开采和矿场点选，保留矿点预订、矿级与剩余耐久。

招募后检查 [MineVeinGraphic.Sample](../../Assets/Scripts/Mining/UI/MineVeinGraphic.cs) 是否按工人总数后移矿面。矿面在所有工人身后，矿点之间的显示与点击顺序仍由矿点序号决定。受损时检查耐久条的深紫底与亮绿填充，低耐久时转为亮黄。

敲击和击碎时，[MineSparkGraphic](../../Assets/Scripts/Mining/UI/MineSparkGraphic.cs) 在 GPU 上计算碎屑运动。碎屑只提供视觉反馈，不参与射线命中或库存结算。关闭特效后仍应能开采和拾取矿块。

工人接近路径归 [mine-workers](mine-workers.md)，矿石碎裂后的轨迹归 [mine-loot](mine-loot.md)。一至十级矿石共用逐点升级规则，矿种依次为煤矿、铜矿、银矿、金矿、钻石矿、琥珀、翡翠、宝石、紫金、星辉。改矿级时同步核对数值、精灵、文案和本局已掉落货物的等级，车斗在固定位置显示抵达时的矿级，直到该块按入车次序被替换。读档保留矿点等级，未售散矿不继承。

检查 [研究](mine-talent.md) 的逐点升级。按稳定序号匹配 `oreTiers`，重生时保留原序号和等级，扩容只增加一级矿点。

其他研究以某一矿级为前置时，看首个达到该等级的矿点。升级到下一矿级仍须补齐所有矿点。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

矿工亲自敲碎后判定休息。点击休息中的员工优先于采矿和拾取。点醒弹出感叹号时不扣身后矿脉的耐久，玩家破矿不会让原矿工休息。
