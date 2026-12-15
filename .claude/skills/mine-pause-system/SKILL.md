---
name: mine-pause-system
description: 为 ScreenMiner 增改员工打盹、手动唤醒、落矿砸中或眩晕恢复，排查停工期间丢矿和动作不同步时使用。
watched_files:
  - Assets/Scripts/Mining/MineWorldWorkers.cs
  - Assets/Scripts/Mining/MineWorld.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/Art/WorkerRigPause.cs
---

# 员工停工规则

## 事件与时钟

1. [工人模拟](../../../Assets/Scripts/Mining/MineWorldWorkers.cs)的 `MoveMiner` 仅在最后一镐令 `Strike` 返回真时判定一次。`MovePorter` 每装入一块且解除预订后判定一次。初始 50% 休息 5 秒。重叠矿脉独立派工，只有击碎自己目标的矿工判定休息。玩家手动破矿和回抛不触发判定。
2. [矿场](../../../Assets/Scripts/Mining/MineWorld.cs)在 `MoveChunks` 中按每块矿的下降轨迹与帽顶平面的交点检查搬运工。连续随机落点允许重叠，判定使用当步实际坐标。跳过未完成出洞的员工、回抛、投递和落地弹跳。受击释放双向预订、打断前摇、保留货物、覆盖休息。被盖住的预订矿也要解除 `Owner`，下次刷新前景可释放其活跃对象，地面记录和 `StockCount` 不变。再次挨砸重新计时。
3. `Advance` 统一推进 `PauseTime`。`WorkTime` 仅返回当步可工作的剩余时间。购买后 `Sync` 以零步长应用新时限。切屏保留状态，重新读档则按库存恢复矿块，全员重新出洞。
4. `Pointer` 首先检查 `WakeAt`。悬停只报告可点性，按下才唤醒最近的休息者，单击只处理一个对象。休息者与多块矿脉重叠时，先唤醒一人，所有矿脉耐久保持不变。普通员工、眩晕中员工和头顶图元不拦截鼠标。
5. 按本局 `WorkerHeight` 和 `ChunkWidth` 计算帽顶和命中半径。最外侧搬运工停工时，`PauseInset` 统一给身体点击、落矿碰撞及骨架显示提供靠边补偿。调节尺寸后保留 `PauseTime`、手中货物和工作状态。

## 研究和表现

- [经营逻辑](../../../Assets/Scripts/Mining/MineGame.cs)读取第 11～13 组。防砸训练缩短眩晕至 0.5 秒，专注训练降低概率，快速恢复缩短休息。任一休息参数为零后立即免休息，已购买等级保留。参见[研究](../mine-talent-system/SKILL.md)。
- [动作](../../../Assets/Scripts/Mining/Art/WorkerRigPause.cs)使用同一状态时钟。检查左右攀附与顶部单绳打盹、搬运工抱矿打盹和眩晕。复工后恢复眼睛材质、隐藏标记、保留手中货物。特效开关只控制额外装饰。

## 验证

执行 [MineRulesTests.Run](../../../Assets/Editor/MineRulesTests.cs) 中的 `PauseResearch`、`RestAfterWork`、`FallingImpact` 和长时守恒测试。按[项目规范](../../../CLAUDE.md)由用户手动检查桌面点击、表情和动作切换。
