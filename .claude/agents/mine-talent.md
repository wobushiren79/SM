---
name: mine-talent
description: 修改十一项研究、逐级节点、分支前置、逐点矿级、研究树布局与解锁动画、矿工和搬运工移速、镐伤、运量、成长价格或等级上限。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-talent-system
watched_files:
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/MineGm.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudResearch.cs
  - Assets/Scripts/Mining/UI/MineResearchMap.cs
  - Assets/Scripts/Mining/UI/MineResearchPress.cs
  - Assets/Data/Excel/excel_mine_step[矿场成长].xlsx
  - Assets/Resources/JsonText/MineStepInfo.txt
  - Assets/Scripts/Bean/MVC/Game/MineStepInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/MineStepInfoBeanPartial.cs
---

# 矿场研究与成长表

先读 [mine-talent-system](../skills/mine-talent-system/SKILL.md)，从 [MineGame.cs](../../Assets/Scripts/Mining/MineGame.cs) 开始定位。

检查配置行、`Talent` 顺序、`ParentOf`、`Visible` 与 [研究面板](../../Assets/Scripts/Mining/UI/MineHudResearch.cs) 的连线和效果预览。保持旧存档下标稳定。新档移速一级为每秒 34 逻辑像素，首个研究节点是移速二级，每个目标等级独立显示。

防砸训练由手套 2 级解锁，专注训练由矿镐 2 级解锁，快速恢复由矿点数量 2 级解锁。对应存档下标 8～10、成长表第 11～13 组。两条休息研究任一满级后停止另一条的购买，见 [mine-pause](mine-pause.md)。

矿石每次只提升一个最低级矿点。区分最高已达等级、各矿点完成度和下一次可购买等级。扩容新增煤矿时保留掉落分支，重新检查历史等级的进度。各档保留 `levels` 和 `oreTiers`。旧档的未售矿石不参与矿级迁移。

首次单击预览，再点同一节点、长按 0.4 秒后松开或点击底栏均通过 `Research` 购买一次。[节点按压](../../Assets/Scripts/Mining/UI/MineResearchPress.cs) 不拦截拖动。手动选中的同级矿点可连续点击，每次只改造一处。自动选中下一级后需重新点选。

`Research` 在购买前记录可见节点，成交并确定下一次选择后刷新一次研究树。仅点亮本次购买的卡片、首次出现或重新开放的分支。新节点可见时保持视口，越界时只移动必要距离。矿点部分改造和满级也有购买反馈。普通入账仅检查当前报价，保留解锁动画和按下时的购买资格。

调整[研究视口](../../Assets/Scripts/Mining/UI/MineResearchMap.cs)后检查节点与空白区拖动、缩放锚点、自动跟随和成交通知。手动切换帧率不改变研究计费和解锁条件。窗口及语言切换见 [mine-hud](mine-hud.md)。

按 [excel-io](../skills/excel-io/SKILL.md) 维护源表。自动生成的配置 Bean 只读，手写扩展放 Partial。招募价格见 [mine-trade](mine-trade.md)。

[新矿成就](mine-achievement.md) 只在首个矿点达到更高矿级时触发。补齐同级或扩容后的进度只播放研究反馈。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

开发版 [GM 一键最强](mine-gm.md) 读取各分支上限，先完成矿点扩容再设定每一处矿级。正常研究仍逐点购买。
