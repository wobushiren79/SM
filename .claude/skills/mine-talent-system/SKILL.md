---
name: mine-talent-system
description: 修改研究树、等级节点、逐点矿级、分支前置、移速、镐伤、运量、成长价格或等级上限，以及排查研究树平移缩放、购买和解锁动画时使用。
watched_files:
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/MineGm.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudResearch.cs
  - Assets/Scripts/Mining/UI/MineResearchMap.cs
  - Assets/Data/Excel/excel_mine_step[矿场成长].xlsx
  - Assets/Resources/JsonText/MineStepInfo.txt
  - Assets/Scripts/Bean/MVC/Game/MineStepInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/MineStepInfoBeanPartial.cs
---

# 矿场研究与成长表维护

## 源码与数据

[MineGame.cs](../../../Assets/Scripts/Mining/MineGame.cs) · [MineHud.cs](../../../Assets/Scripts/Mining/UI/MineHud.cs) · [excel_mine_step[矿场成长].xlsx](../../../Assets/Data/Excel/excel_mine_step%5B矿场成长%5D.xlsx) · [MineStepInfo.txt](../../../Assets/Resources/JsonText/MineStepInfo.txt) · [MineStepInfoBean.cs](../../../Assets/Scripts/Bean/MVC/Game/MineStepInfoBean.cs) · [MineStepInfoBeanPartial.cs](../../../Assets/Scripts/Bean/MVC/Game/MineStepInfoBeanPartial.cs)

## 修改步骤

1. `MineStepInfo` 的 id 为组号乘 100 加目标等级。第 1～8 组依次为 Speed、Dig、Ore、Crew、Veins、Pick、Glove、Drop。保持组内等级从 1 连续，cost 是到达该级的费用，amount 是效果。矿物另读 hp 和 coins。
2. 移速 101～108 的 amount 为每秒 105、125、148、173、200、230、263、300 逻辑像素。`Advance` 直接读表，两职共用。挖速按每分钟镐数配置。调数值后导出并逐行比对。
3. 新档唯一入口是移速二级，价格 15。完成后可见移速三级及挖速、人数、矿级、手套二级。`ParentOf` 决定分支入口。挖速二级揭示矿镐，人数二级揭示矿点，首次提升一处矿点至二级揭示掉落。旧档已开启分支由 `Unlocked` 保留。
4. 改分支时同步 `levels`、`maxLevels`、`TalentIcons`、`NodePoint`、标题和说明。旧枚举只追加。`Visible` 包含已研究等级和当前下一步，`Completed` 判断完成情况。`Upgrade(t, level)` 校验可见性、`NextLevel` 和余额，防止跨级及重复购买。

## 眩晕与休息

- 原存档下标 0～7 和成长组 1～8 保持不变。9、10 组为招募。`Stun`、`RestChance`、`RestTime` 存档下标为 8～10，`Step` 从组 11～13 取值。每组 6 档，时间用十分之一秒，概率用百分数。`Seconds` 为界面和模拟共用的秒数换算。
- 手套二级向右接防砸训练，矿镐二级向左接专注训练，矿点数量二级向右接快速恢复。名称用 1075～1077，效果用 1078～1080，模板的 `Value`、`ValueRange` 分别填前后数值。图标依次是盾牌、靶心和沙漏。
- 任一休息参数降为零后，`NoBreaks` 生效。`Redundant` 令另一分支未购买节点显示 1081、1082，`Cost` 返回零并拒绝购买。已研究等级仍可查看。升级时 `Sync` 重算当前等待，见[员工状态](../mine-pause-system/SKILL.md)。

## 逐点矿级

- `oreTiers` 按矿点序号保存等级。`RestoreOreTiers` 让旧档继承原统一矿级，扩容时仅新增一级矿点。`Level(Ore)` 是最高等级，`NextLevel(Ore)` 取最低等级加一，全部完成后返回等级上限加一。
- `OreSlot` 返回最低级中序号最小的矿点，编号从 1 开始，满级返回 0。`OreCountAtLeast(level) / OreSlots` 显示完成度。每次仅改造一处，单价由 `Cost` 将目标等级价格按初始矿点数均摊并向上取整。研究扩容后仍按初始数量计算单价。
- 矿级历史节点在扩容后可能暂未完成，只有当前目标等级可买。尚未开始的更高一级可暂时隐藏，已出现的掉落分支继续开放。
- [旧库存迁移](../mine-save-system/SKILL.md)按本槽的 `freeDropPositions` 判断。落点打散与逐点矿级迁移相互独立，研究或扩容时保留已掉落矿块的等级。

## 面板与连线

[MineHudResearch](../../../Assets/Scripts/Mining/UI/MineHudResearch.cs) 以研究项和目标等级定位节点。`NodePoint` 给出图坐标，`Previous` 取前一级或分支入口，`Connect` 在线路层绘制直角连接。选中只刷新固定底栏，使用 1025～1032 预览上一级到目标等级的变化。矿点编号用 1072，未补齐时用 1016 提示先研究的等级。

研究成功后自动选中同分支的下一步。`Reveal` 把已购买节点与新揭示分支一起放入[研究视口](../../../Assets/Scripts/Mining/UI/MineResearchMap.cs)。仅交付收入或点选节点时保持视口。裁剪和手势见 [HUD](../mine-hud-system/SKILL.md)。

`Upgrade` 会经 `Changed` 同步刷新界面。`Research` 先结束上一轮并记录各卡片的 `wasVisible`，成功后对比可见性，收集本次新增或重新开放的节点。`DrawUnlock` 让购买卡片放大 8% 再回弹，`DrawPath` 依父节点到子节点的顺序展开直线或三段折线，随后新节点错峰淡入。矿点部分升级和满级时保留购买反馈。单纯刷新、读档和购买失败均不启动动画。

## 新矿成就

`Upgrade` 在改写最高等级前判断首次发现，成功购买后发出等级。成就进度与当前节点的完成度分开，参见 [新矿成就](../mine-achievement-system/SKILL.md)。[成就回归](../../../Assets/Editor/MineAchievementTests.cs) 覆盖扩容补点。

## GM 操作

[开发版预设](../mine-gm-system/SKILL.md) 根据 `maxLevels`、`Current(Veins)` 与 `Capacity` 一次更新。全员满编只提升人数分支，全成就只提升现有矿点。最强预设会将两条免休息分支同时填满。正常研究购买继续按互斥和逐点规则判断。

## 验证

- 检查开局单节点、五个后续选择依次显现、连续购买与关窗收尾、满级、余额不足、旧档和越界校正。初始三处煤矿第一次改造后核对 1/3 和下一矿点 2/3，补齐后开放三级。扩容后检查缺口提示、连线与掉落分支。
- 收起计数器后升级人数研究，确认现有工人不重复出洞。展开后两职上限和金币与 `MineGame` 一致，箭头操作不改变选中节点。
- 在[设置页](../mine-settings-system/SKILL.md)切换到较小屏幕后重开研究树，核对原选中项、节点价格与按钮命中。`SetDisplay` 仅回填屏幕信息，研究状态由 `RefreshTree` 从当前进度读取。
- `MineRulesTests.Run()` 应覆盖开局速度、前置、逐级购买、矿级变化与实际产出。

配套流程见 [mine-trade-system](../mine-trade-system/SKILL.md)、[mine-text-system](../mine-text-system/SKILL.md)、[mine-workers-system](../mine-workers-system/SKILL.md)、[mine-hud-system](../mine-hud-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
