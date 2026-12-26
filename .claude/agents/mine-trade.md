---
name: mine-trade
description: 调整矿场金币、商店上架与购买、装备库存与穿戴、招募价格、人数上限、成交顺序与交付收益。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-trade-system
watched_files:
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/MineEquipment.cs
  - Assets/Scripts/Mining/MineGm.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudEquipment.cs
  - Assets/Data/Excel/excel_mine_step[矿场成长].xlsx
  - Assets/Resources/JsonText/MineStepInfo.txt
---

# 矿场金币、装备商店与工人招募

先读 [mine-trade-system](../skills/mine-trade-system/SKILL.md)，从 [MineGame.cs](../../Assets/Scripts/Mining/MineGame.cs) 开始定位。

维护 `HireCost`、`Hire`、`BuyEquipment`、`Pay` 与 `Deposit` 的交易边界。`CommitProgress` 负责递增 `ProgressRevision`，包括零费用预设和换装。普通收款保留该版本，按缓存报价更新购买资格。招募行的深色槽用金色标出可付价格，余额不足时转为浅红，满员后隐藏金币并显示青绿色提示。修改每个职业的下一人价格时核对招募后的人数、余额、上限及即时保存。

肤色调节单独研究 1702，解锁后可免费编辑个人 RGB。`SetSkin` 仅触发 `Changed`，拖动滑条时不会逐帧写盘或刷新成交状态。

[MineEquipment](../../Assets/Scripts/Mining/MineEquipment.cs) 按第 14 组判断商店是否开启。矿镐和手套的二至十级研究分别决定各自九档商品的上架资格，第 15、16 组分别提供首价与加价百分比。[装备商店](../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 展示闲置量和持有总量。购买只入库，初始的矿镐、手套、帽子和服装四个页签都提示左键点击指定工人选择装备。开店时第 18 组帽子与第 19 组服装各上架奶糖兔一款。第 20 组套装研究从二级至十七级，每次让两页同时新增同款商品，按件购买，两职业共用，仅改外观。第 12～15 款为熊猫、小熊猫、企鹅和海豹，原两套英雄移到第 16、17 款。检查读档后已解锁的英雄仍能按原库存复购。`ShopCost` 按同档工具或同部位同款外观的持有总数报价，成交增加一件并刷新下一件价格。`EquipmentValue` 按个人穿戴等级算伤害或载量。检查默认工具、库存上限、余额不足、换装返还和重开恢复。

身体替换研究完成后商店增加第五个页签。第 22 组八款身体分别计价、按件购买，两职共享库存。`GearSlot.Body` 的零号为免费原身。AI 身体期间拒绝帽服派送，已穿帽服继续占用库存，换回原身后恢复。

`ReserveEquipment` 在抛出前按人预留，个人页只显示本人穿戴及可用件。绿色标记指向当前工具和可见的外观，取装途中保持不变。`CollectEquipment` 在工人抵达并拾取后替换指定工具或外观、返还旧物并提交快照。途中不改变穿戴或金币，重开按已购库存恢复。

招募只给新员工排队出洞。手动拾取和自动交付均在矿块抵达车斗时结算。矿场可见时由 [mine-cart](mine-cart.md) 播放收货反馈。矿场隐藏或计数器收起时也应更新余额。手动调整帧率不改变进车结算条件。

制作人庆祝暂停交付和派送，工人列队不改变货物、装备预留、余额或报价。

`MineHud.Refresh` 比较前后余额决定金币向上或向下翻动。数字和购买资格立即更新，不等待动效完成，读档不触发翻币。

排查跨屏操作导致的误购时，核对 [设置页](mine-settings.md) 的切换按钮、[矿车](mine-cart.md) 命中和招募回调是否独立。

调整 [成长表](../../Assets/Data/Excel/excel_mine_step%5B矿场成长%5D.xlsx) 后导出 JSON，数值只在源表维护。研究和招募调价用 `cost`。首个移速研究 40 金币，开店 75 金币，第二名矿工和搬运工分别为 70、60 金币。核对第 21 组身体替换研究费和第 22 组各款首价时分别取价。研究价格与前置归 [mine-talent](mine-talent.md)，运输规则归 [mine-haul](mine-haul.md)。

研究树编辑器配置各级的跨项前置。检查前置未满足时余额和 `ProgressRevision` 均不变。

研究交易按节点检查前置。矿级研究分矿点计价，扩容后新增矿点从最低级开始，旧矿块按自身等级入账。存档只记录已结算余额，旧档中的未售矿石直接忽略，不补发金币。

首次研究新矿种在交易完成后才发出成就事件，成就本身没有额外扣款或奖励。入账音统一使用 [mine-audio](mine-audio.md) 的金币碰撞声。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

第 9、10 组继续独立招募，新增三项员工研究来自 11～13 组。免休息后不能再购买无效的休息升级。

开发版 [GM](mine-gm.md) 加钱沿用饱和入账，批量操作为零费用，复用一次世界同步和即时存档。
