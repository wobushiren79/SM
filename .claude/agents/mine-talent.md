---
name: mine-talent
description: 维护研究树编辑器、十五项研究的逐级节点与跨项前置、逐点矿级、布局和解锁动画、移速、镐伤、运量、成长价格或等级上限。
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
  - Assets/Scripts/Mining/UI/MineResearchEffects.cs
  - Assets/Scripts/Mining/UI/MineResearchPress.cs
  - Assets/Data/Excel/excel_mine_step[矿场成长].xlsx
  - Assets/Resources/JsonText/MineStepInfo.txt
  - Assets/Scripts/Bean/MVC/Game/MineStepInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/MineStepInfoBeanPartial.cs
---

# 矿场研究与成长表

先读 [mine-talent-system](../skills/mine-talent-system/SKILL.md)，从 [MineGame.cs](../../Assets/Scripts/Mining/MineGame.cs) 开始定位。

在「游戏 → 屏幕矿工 → 研究树编辑器」调整路径和坐标。成长表扩级后，游戏和编辑器通过 `MineResearchLayout.ExtendBranches` 保留原坐标和前置，沿分支末端向上补齐新等级。旧图的 57 个节点可直接扩至 89 个，已有 72 个节点的图补整条外观套装分支，81 个节点的图续接最后七套。十三、十四级旧图保留原坐标，`MoveHeroLinks` 把两套英雄的跨项前置和依赖它们的连线迁到 2016、2017。旧图续排套装并迁移英雄连线后，2102 接到最后一套 2017 的左上方。只有编辑器显式保存才写回资源。[编辑窗口](../../Assets/Editor/MineResearchEditorWindow.cs) 保存到 [研究布局](../../Assets/Resources/MineResearchLayout.asset)。`ScreenMine.Enter` 进入矿场时传入配置，`MineGame.Visible` 同时检查指定前置和本项等级。[研究面板](../../Assets/Scripts/Mining/UI/MineHudResearch.cs) 按同一张图绘制。保持 `Talent` 存档下标稳定，价格与效果仍在成长表维护。挂机困难版首研花费 40 金币，按每块煤 5 金币计算需入车 8 块。检查矿级时用单点实付价，初始三处铜矿改造共需 255 金币。

工具栏右侧「操作说明」可随时查看连线、布局、定位和保存方法。调整交互或快捷键时同步窗口内的 `OperationHelp`。

初始图以移速 2 级为底部入口。`MineResearchLayout.Arrange` 将同项固定在一列，列距 132，层高 84。商店 1402 在入口左上方，肤色调节 1702 和外观套装 2002 并列接在商店左上方。防砸训练接手套 2 级，专注训练接矿镐 2 级，快速恢复接矿点数量 2 级。对应存档下标 8～10、成长表第 11～13 组。两条休息研究任一满级后停止另一条的购买，避免将必经研究挂到可能被锁的节点，见 [mine-pause](mine-pause.md)。

商店入口默认隐藏，研究 `Shop` 后开放。开店即显示左键换装提示，无需先研究工具。矿镐、手套二至十级研究只在各自的页签上架新档位，购买首价和复购加价百分比分别配置在第 15、16 组。实际伤害和运量取[个人装备](mine-trade.md)等级，工人拾取后才更新。第 17 组用于 `Talent.Skin`，研究后才显示装备页的个人 RGB 调节。第 18、19 组分别配置帽子和服装的售价。奶糖兔随开店上架，第 20 组 `Talent.Outfit` 的 2002～2017 逐套解锁其余十六款帽服，2012～2015 依次为熊猫、小熊猫、企鹅、海豹，最高两级依次是蛛蛛侠、百特曼。每次研究同时上架两件，仍需分别购买，均无属性加成。

第 21 组 `Talent.Body` 使用存档下标 14。商店已开且十七套全部上架后可研究 2102「身体替换」，无需买齐帽服。一次研究解锁第 22 组八款身体的购买入口，不赠送模型。

矿石、矿镐和手套均为十级。矿石节点按等级配对 `OreName(level)` 和 `Chunk(level)`，三级银矿、四级金矿、五级钻石矿的顺序与成长表行号 303～305 一致。矿石每次只提升一个最低级矿点。区分最高已达等级、各矿点完成度和下一次可购买等级。扩容新增煤矿时保留掉落分支，重新检查历史等级的进度。各档保留 `levels` 和 `oreTiers`。旧档的未售矿石不参与矿级迁移。

游戏和编辑器共用直径 54 的圆标，常显图标和等级，单级项不标等级。悬停任意已显示节点时，`ShowResearchPopup` 在深色点阵视口内展示浅色详情卡，无报价时收起整个价格槽。移出、拖动、失焦或关窗时收起。详情不接收射线，已完成节点仍可查看。无需预先点选，单击可买节点直接通过 `Research` 购买一次，同级矿点可连点，每次只改造一处。

圆标根按钮与[节点按压](../../Assets/Scripts/Mining/UI/MineResearchPress.cs)共用圆形、等级签和状态角标的命中区域，按下与松开都须有购买资格。移出、拖动、缩放或居中会取消此次按压。[MineHudButton.UseIcon](../../Assets/Scripts/Mining/UI/MineHudButton.cs) 只弹动研究图标，悬停高亮外环和已显示的前置路径。全图中点圆标只放大定位，返回可恢复原视角。

`Research` 在购买前记录可见节点，成交后刷新一次研究树和当前悬停详情。仅点亮本次购买的圆标、首次出现或重新开放的分支。新节点可见时保持视口，越界时只移动必要距离。矿点部分改造和满级也有购买反馈。普通入账仅检查当前报价，保留解锁动画和按下时的购买资格。

[研究特效](../../Assets/Scripts/Mining/UI/MineResearchEffects.cs) 只为有正价且可购买的圆标绘制上箭头，余额从不足变为足够时闪一次。暂不可购买时置灰并加锁，已研究用薄荷绿圆环，逐点矿级以 `Completed` 为准。成交时沿当前布局的可见前置传光，特效开关不影响扣款、矿点进度和分支解锁。

调整[研究视口](../../Assets/Scripts/Mining/UI/MineResearchMap.cs)后检查节点与空白区拖动、缩放锚点、自动跟随和成交通知。拖动经过基地时右键不应切换矿场显隐。手动切换帧率不改变研究计费和解锁条件。窗口及语言切换见 [mine-hud](mine-hud.md)。

按 [excel-io](../skills/excel-io/SKILL.md) 维护源表。自动生成的配置 Bean 只读，手写扩展放 Partial。招募价格见 [mine-trade](mine-trade.md)。

[新矿成就](mine-achievement.md) 只在首个矿点达到更高矿级时触发。补齐同级或扩容后的进度只播放研究反馈。

制作人名单的「庆祝」开关进入矿场即可使用，独立于研究树，播放烟花不改变任何节点进度。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

开发版 [GM 一键最强](mine-gm.md) 读取各分支上限，先完成矿点扩容再设定每一处矿级。正常研究仍逐点购买。
