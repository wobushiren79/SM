---
name: mine-workers
description: 修改两种工人出洞、基地抛出装备与个人拾取、长按拖放、高处摔落和复工调度，以及矿工选矿、独占目标、沿边行走、爬墙转角、待命或挥镐节奏。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-workers-system
watched_files:
  - Assets/Scripts/Mining/MineWorldWorkers.cs
  - Assets/Scripts/Mining/MineWorld.cs
---

# 矿工寻路与自动开采

先读 [mine-workers-system](../skills/mine-workers-system/SKILL.md)，从 [MineWorldWorkers.cs](../../Assets/Scripts/Mining/MineWorldWorkers.cs) 开始定位。

左键单击工人查看装备，保留当前工作。单击打盹的工人只唤醒。开始拖动和查看都发出 `WorkerInspected`，后续 `WorkerDragged` 附带身体中心，松手补采后窗口原地保留。矿工在落镐时按本人的 `EquipmentValue` 扣耐久。

检查换装时沿 `RequestEquipment → AdvanceEquipment → FetchEquipment` 跟踪本人 `Delivery`。`GearSlot.Tool`、`Hat`、`Suit` 分别派送工具、帽子和服装。每人同时只接收一件，预占成功才释放工作目标。装备从发射时的车斗抛到地上，矿工经 `MoveOnLoop` 沿边回到底部，两职共用 `WalkGround` 走到落点。抬起后才由 `CollectEquipment` 换装，旧件重新可用。搬运工取装备时保留每块矿的等级，换装后按实穿手套容量和当前车距决定是否继续拾取。用 `MineRulesTests.EquipmentPickup` 检查途中拖车、缩放、停工和预设覆盖。

检查 `Press → Hold → Release`。短按点醒时 `WakeRevision` 仅通知骨架显示感叹号，工人照常接单。抓起时 `ReleaseVein` 解除矿点和矿工的双向绑定并清空蓄力。拖动与下落期间不接单。松手看脚底离地高度，超过两倍当前身高才进入 `Fall`，触地后按[眩晕时钟](mine-pause.md)恢复。贴边落地时先沿地面走回寻路范围。

从 `MoveMiner` 检查行走、攀爬、命中状态切换，同一矿点同一时间只允许一个矿工。选定目标后当步复用寻路时算出的脚底位置，切屏或缩放后按新尺寸重新定位。完全重叠的两个矿点可各派一人，按对象检查预订。击碎后散矿落点独立抽取，搬运目标见 [mine-haul](mine-haul.md)。`Follow` 按墙面和行进方向区分上爬与下爬。调整距离或节拍时核对左右墙升降、顶部和转角。

到达侧面矿点时即开始第一轮蓄力，`WorkerRig` 复用该相位编排横移取镐。侧挖骨架向矿体靠近 0.24 倍身高，提早换点后按攀爬路程收镐。核对视觉动作时保持脚底路径和结算时机一致。

进入矿场或招募时先查 `Sync`、`EnterMine` 和 `PositionEntrance`。区分等待出洞和正在翻滚的员工。新员工离开等待后才加入本局动画组，分组不改变工人任务或到达判定。所有入场阶段结束后再分配工作，升级不应打断在岗员工。两职均按目标剩余距离判断到达，排查左右转身时先对照各子步的朝向与位移。

搬运工逻辑见 [mine-haul](mine-haul.md)，动作姿态见 [mine-motion](mine-motion.md)。两职开局每秒走 34 逻辑像素。`AdvanceStride` 用于地面步行、抱矿和顶边，每周期分别为身高的 0.333、0.333 和 1.1 倍。侧墙每升降 0.48 倍身高换手两次，上爬相位递增，下爬递减。工人身高、翻滚距离和步幅跟随本局 `Scale`，`SetSize` 保留任务、攀附面和动作进度，每秒行进距离和挖掘频率由成长表提供。核对同一局的开采产量时，用 `StockCount` 计入背层矿、淡出中的散矿、在途和手持库存，已消失的矿单独计数。车斗中展示的矿已计入销售。重开后员工空手排队，未售矿不折算金币。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

矿工敲碎矿脉后、搬运工逐块装货时由 `TryRest` 判定打盹。侧挖触发后先走 `WallReturn` 收镐回墙，贴墙后才开始计时。停工计时、唤醒和受击规则见 [mine-pause](mine-pause.md)。
