---
name: mine-trade
description: 调整矿场金币、招募价格、人数上限、成交顺序与手动拾取、自动交付收益。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-trade-system
watched_files:
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/MineGm.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Data/Excel/excel_mine_step[矿场成长].xlsx
  - Assets/Resources/JsonText/MineStepInfo.txt
---

# 矿场金币与工人招募

先读 [mine-trade-system](../skills/mine-trade-system/SKILL.md)，从 [MineGame.cs](../../Assets/Scripts/Mining/MineGame.cs) 开始定位。

维护 `HireCost`、`Hire`、`Pay` 与 `Deposit` 的交易边界。`Pay` 成交时递增 `ProgressRevision`，包括零费用预设。普通收款保留该版本，按缓存报价更新购买资格。修改每个职业的下一人价格时核对招募后的人数、余额、上限及即时保存。

招募只给新员工排队出洞。手动拾取和自动交付均在矿块抵达车斗时结算，并由 [mine-cart](mine-cart.md) 播放收货反馈。计数器收起时也应更新余额。手动调整帧率不改变进车结算条件。

排查跨屏操作导致的误购时，核对 [设置页](mine-settings.md) 的切换按钮、[矿车](mine-cart.md) 命中和招募回调是否独立。

调整 [成长表](../../Assets/Data/Excel/excel_mine_step%5B矿场成长%5D.xlsx) 后导出 JSON，数值只在源表维护。移速第 1～5 级只调 `amount`，首个移速研究仍需 15 金币。研究价格与前置归 [mine-talent](mine-talent.md)，运输规则归 [mine-haul](mine-haul.md)。

研究交易按节点检查前置。矿级研究分矿点计价，扩容后新增矿点从最低级开始，旧矿块按自身等级入账。存档只记录已结算余额，旧档中的未售矿石直接忽略，不补发金币。

首次研究新矿种在交易完成后才发出成就事件，成就本身没有额外扣款或奖励。入账音统一使用 [mine-audio](mine-audio.md) 的金币碰撞声。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

第 9、10 组继续独立招募，新增三项员工研究来自 11～13 组。免休息后不能再购买无效的休息升级。

开发版 [GM](mine-gm.md) 加钱沿用饱和入账，批量操作为零费用，复用一次世界同步和即时存档。
