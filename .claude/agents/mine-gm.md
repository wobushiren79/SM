---
name: mine-gm
description: 维护屏幕矿工开发包和编辑器的矿车 GM 面板、加金币、一键最强、全成就、全员满编与正式包隔离。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-gm-system
watched_files:
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/MineEquipment.cs
  - Assets/Scripts/Mining/MineGm.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudGm.cs
  - Assets/Editor/MineGmTests.cs
  - Assets/Editor/MineBuildWindow.cs
---

# 开发版 GM

先读 [mine-gm-system](../skills/mine-gm-system/SKILL.md)。从 [MineHudGm](../../Assets/Scripts/Mining/UI/MineHudGm.cs) 追踪按钮、完成标识和槽号，再检查 [MineGm](../../Assets/Scripts/Mining/MineGm.cs) 的批量操作。仅编辑器或 Development Build 可以访问，入口在基地主页的成就与存档按钮之间。正式构建移除面板、按钮、指令和调用。

- 新预设应基于现有成长表，保留未交付货物与偏好。本机帧率由设置页独立选择，预设不改写。一次批量变化只向当前档位提交一份进度快照，未交付货物仅在本局保留，预设完成状态按游戏进度判断。独立验证零金币、已有研究、重复使用和扩容补级。
- `GmApply` 直接写入目标等级，允许跳过[研究树](mine-talent.md)的跨项前置。单独满编给新员工一级工具与默认白色。一键最强还会开放商店和肤色调节，将外观套装研究升至十七级，使全部十七款帽子和服装上架，并解锁身体替换。八款 AI 身体按原库存报价，不赠送或强制替换。它会补齐两职十级工具库存并全员穿戴，保留低档库存与现有 RGB。最高档工具在商店显示已购满，其他商品的复购价不变。切回低档后按钮应重新可用，调色不影响完成状态。`EquipBest` 撤回未完成的工具预留，保留外观库存、个人帽服穿戴和在途帽子、服装和身体。
- 余额沿用矿车计数器文本，快速隐藏矿场后仍可核对。开窗或 `Pay(0)` 等成交使经营进度变化后重新判断各预设，验证免费操作仍能禁用已完成按钮。
- `GmRow` 将深绿色完成标记放在米色键面右侧，通过 `ActionBar` 输出的根按钮禁用预设，检查成交时立即恢复原尺寸。
- 制作人名单的「庆祝」开关也在正式版提供，开发版可先执行全员满编检查两职工人能否排成一行。
- 对照 [研究](mine-talent.md)、[成就](mine-achievement.md)、[结算](mine-trade.md) 与 [打包](mine-build.md)。开发版功能在 [编辑态测试](mine-tests.md) 验证，不接触玩家的进度。
- 按 [项目规范](../../CLAUDE.md) 将运行时体验和实际性能留给用户手动 Play 或自行构建。
