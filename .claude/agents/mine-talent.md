---
name: mine-talent
description: 维护研究树编辑器、十三项研究的逐级节点与跨项前置、逐点矿级、布局和解锁动画、移速、镐伤、运量、成长价格或等级上限。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-talent-system
watched_files:
  - Assets/Editor/MineResearchEditorWindow.cs
  - Assets/Editor/MineResearchCanvas.cs
  - Assets/Scripts/Mining/MineResearchLayout.cs
  - Assets/Scripts/Mining/MineResearchPath.cs
  - Assets/Resources/MineResearchLayout.asset
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/MineEquipment.cs
  - Assets/Scripts/Mining/MineGm.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudEquipment.cs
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

在「游戏 → 屏幕矿工 → 研究树编辑器」调整路径和坐标。[编辑窗口](../../Assets/Editor/MineResearchEditorWindow.cs) 保存到 [研究布局](../../Assets/Resources/MineResearchLayout.asset)。`ScreenMine.Enter` 进入矿场时传入配置，`MineGame.Visible` 同时检查指定前置和本项等级。[研究面板](../../Assets/Scripts/Mining/UI/MineHudResearch.cs) 按同一张图绘制。保持 `Talent` 存档下标稳定，价格与效果仍在成长表维护。

工具栏右侧「操作说明」可随时查看连线、布局、定位和保存方法。调整交互或快捷键时同步窗口内的 `OperationHelp`。

初始图以移速 2 级为入口，商店 1402 位于正下方，肤色调节 1702 接在商店下方。防砸训练接手套 2 级，专注训练接矿镐 2 级，快速恢复接矿点数量 2 级。对应存档下标 8～10、成长表第 11～13 组。两条休息研究任一满级后停止另一条的购买，避免将必经研究挂到可能被锁的节点，见 [mine-pause](mine-pause.md)。

商店默认关闭，研究 `Shop` 后开放。矿镐、手套二至五级研究只上架新档位，单件购买分别取第 15、16 组。实际伤害和运量取[个人装备](mine-trade.md)等级，职业研究等级只决定上架范围。第 17 组仅用于 `Talent.Skin`，研究后可在装备页给每位工人单独调节 RGB。

矿石每次只提升一个最低级矿点。区分最高已达等级、各矿点完成度和下一次可购买等级。扩容新增煤矿时保留掉落分支，重新检查历史等级的进度。各档保留 `levels` 和 `oreTiers`。旧档的未售矿石不参与矿级迁移。

首次单击预览，再点同一节点、长按 0.4 秒后松开或点击底栏均通过 `Research` 购买一次。[节点按压](../../Assets/Scripts/Mining/UI/MineResearchPress.cs) 不拦截拖动。手动选中的同级矿点可连续点击，每次只改造一处。自动选中下一级后需重新点选。

卡片根按钮与按压组件共用固定区域。[MineHudButton.UseIcon](../../Assets/Scripts/Mining/UI/MineHudButton.cs) 只弹动研究图标，外框仍由成交动画控制。

`Research` 在购买前记录可见节点，成交并确定下一次选择后刷新一次研究树。仅点亮本次购买的卡片、首次出现或重新开放的分支。新节点可见时保持视口，越界时只移动必要距离。矿点部分改造和满级也有购买反馈。普通入账仅检查当前报价，保留解锁动画和按下时的购买资格。

调整[研究视口](../../Assets/Scripts/Mining/UI/MineResearchMap.cs)后检查节点与空白区拖动、缩放锚点、自动跟随和成交通知。手动切换帧率不改变研究计费和解锁条件。窗口及语言切换见 [mine-hud](mine-hud.md)。

按 [excel-io](../skills/excel-io/SKILL.md) 维护源表。自动生成的配置 Bean 只读，手写扩展放 Partial。招募价格见 [mine-trade](mine-trade.md)。

[新矿成就](mine-achievement.md) 只在首个矿点达到更高矿级时触发。补齐同级或扩容后的进度只播放研究反馈。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

开发版 [GM 一键最强](mine-gm.md) 读取各分支上限，先完成矿点扩容再设定每一处矿级。正常研究仍逐点购买。
