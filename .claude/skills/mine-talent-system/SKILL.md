---
name: mine-talent-system
description: 维护研究树编辑器、等级节点、逐点矿级、跨项前置、移速、镐伤、运量、成长价格或等级上限，以及排查研究树平移缩放、购买和解锁动画时使用。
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

# 矿场研究与成长表维护

## 源码与数据

[MineGame.cs](../../../Assets/Scripts/Mining/MineGame.cs) · [MineHud.cs](../../../Assets/Scripts/Mining/UI/MineHud.cs) · [excel_mine_step[矿场成长].xlsx](../../../Assets/Data/Excel/excel_mine_step%5B矿场成长%5D.xlsx) · [MineStepInfo.txt](../../../Assets/Resources/JsonText/MineStepInfo.txt) · [MineStepInfoBean.cs](../../../Assets/Scripts/Bean/MVC/Game/MineStepInfoBean.cs) · [MineStepInfoBeanPartial.cs](../../../Assets/Scripts/Bean/MVC/Game/MineStepInfoBeanPartial.cs)

## 修改步骤

1. `MineStepInfo` 的 id 为组号乘 100 加目标等级。第 1～8 组依次为 Speed、Dig、Ore、Crew、Veins、Pick、Glove、Drop。保持组内等级从 1 连续，cost 是到达该级的费用，amount 是效果。矿物另读 hp 和 coins。
2. 移速 101～108 的 amount 为每秒 34、56、88、128、176、230、263、300 逻辑像素。`Advance` 直接读表，两职共用。手动帧率仅调整更新频率，按秒计算移动和挖掘进度。挖速按每分钟镐数配置。调数值后导出并逐行比对。
3. 初始图以移速二级为入口，价格 40，等于八块煤的入车收入。完成后可见移速三级及挖速、人数、矿级、手套二级以及商店。实际顺序取自 [MineResearchLayout.asset](../../../Assets/Resources/MineResearchLayout.asset)。`ParentOf` 只查询二级入口的前置研究项，具体节点由 `Visible` 校验。
4. 新研究同步 `levels`、`maxLevels`、`TalentIcons`、`Defaults`、`Columns`、标题和说明。旧枚举只追加。`Visible` 保留已研究等级，下一步需满足同项顺序与跨项前置。`Completed` 判断完成情况。`Upgrade(t, level)` 校验可见性、`NextLevel` 和余额，防止跨级及重复购买。

## 商店与装备上架

- `Talent.Shop`，存档下标 11。成长表 1401 为初始关闭，1402 花费 75 金币，`amount` 从 0 变为 1。初始图挂在 102 左上方 (-660, 84)，矿级与手套各占一列。商店标题及说明为 1108、1109，图标复用 `coin`。研究后才显示商店入口。开店时检查矿镐、手套、帽子和服装四个页签都显示 1149。矿镐和手套未研究时各自显示 1125 和 1151，研究其中一项只更新对应页。第 18、19 组分别为帽子和服装的商品行，开店时只有奶糖兔帽和奶糖兔裙可买。
- 6、7 组的二至十级节点各自解锁对应商品。商店研究和装备研究可以先后完成，缺一时禁止成交。1030、1031 仅填该档伤害或运量。第 15、16 组是商品行，没有研究节点。与第 18、19 组共用首价 `cost` 和单次加价百分比 `amount`。研究费与复购价分开计算。`ResearchIcon` 按档位显示在售工具的模型缩略图，矿石显示目标矿块。十级镐伤 512，手套容量 10。研究费与首价按等级分别查表，二级矿镐为 160、80，手套为 125、65。十级矿镐为 660,000,000、300,000,000，手套为 520,000,000、240,000,000。每件加价仍为首价的 25%。
- `Talent.Skin` 追加在商店之后，存档下标 12。`StepId` 跳过两组商品价格，取 1701、1702。初始关闭，完成商店后在 (-792, 168) 显示肤色调节。花费 100 金币使 `amount` 从 0 变成 1，个人页才显示 RGB 调节。标题与说明为 1130、1131。已有肤色仍能显示。
- `Talent.Outfit` 使用存档下标 13。`StepId` 跳过商品组 18、19，取 2001～2017。`amount` 为最高可购款号，与等级一致。2001 是初始款，不生成节点。2002 在商店左上方 (-924, 168)，后续每级上架同款帽子和服装。研究费由第 20 组 `cost` 独立配置。2012～2015 为熊猫、小熊猫、企鹅、海豹，费用依次为 890,000、2,200,000、5,400,000、13,200,000。2016 和 2017 是蛛蛛侠、百特曼，费用为 32,400,000 和 80,000,000。圆标取 `HatIcon(false, level)`，标题 1179，说明 1180 填入两件商品名称。
- `Level(Pick/Glove)` 表示已解锁的最高上架档位。工人伤害、容量与模型通过 [MineEquipment](../../../Assets/Scripts/Mining/MineEquipment.cs) 按个人穿戴读取。高级工具购买后进背包，工人拾取后才更新属性。见[商店与交易](../mine-trade-system/SKILL.md)。

- `Talent.Body` 占 `levels[14]`，2101 的 `amount` 为 0，2102 花费 320,000,000 金币变为 1。默认图将 2102 接至套装最高级 2017，扩图在迁移英雄前置后补这个节点。即使编辑器改线，`MeetsPrerequisite` 也要求商店已开且帽服全部上架。标题 1198，说明 1199 填八款，研究图及编辑器用可读的 DeepSeek 头像。完成后显示身体页和个人身体栏，商品 2201～2208 仍需逐件购买。

## 研究树编辑器

- 点击工具栏最右侧「操作说明」打开 `OperationHelp` 速查表。弹窗可独立滚动，按 Esc、点击「关闭」或点击外部退出。修改快捷键或按钮行为时同步说明，并核对开关弹窗不改变选中节点、视角和草稿。
- 在「游戏 → 屏幕矿工 → 研究树编辑器」打开 [窗口](../../../Assets/Editor/MineResearchEditorWindow.cs)。[画布](../../../Assets/Editor/MineResearchCanvas.cs) 支持滚轮缩放、空白或中键平移、F 定位、A 看全图。打开时适配全图，悬停显示研究名、等级和编号。拖圆标改位置，Shift 拖所有后继。右侧可按名称或成长表行号查找、输入坐标和跳转前后节点。
- 蓝线是同项必需的上一级。由前置圆标右上角的 + 拖到目标或在右侧选等级，替换目标的绿色跨项前置。Delete 仅断开跨项前置。二级无前置即开局可见，多入口时优先居中距原点最近者。「设为唯一入口」把其他入口接到选中的二级节点后。自动排版和恢复默认共用 `MineResearchLayout.Arrange`。每项研究独占一列，移速在中轴，列距 132。同项与跨项前置取较深者，向上增加 84。自动排版保留连线，恢复默认同时重置连线。两种操作都支持撤销。
- Ctrl+Z / Ctrl+Y 撤销和重做。Ctrl+S 写入独立资源。保存前校验成长表行号、前置、包含同项边的循环和至少 8 像素的间距。成长表扩级时，游戏和编辑器读取旧图后用 `MineResearchLayout.ExtendBranches` 在副本上沿各分支末端向上续排，保留已存的坐标和前置。十级版本为矿石、镐子和手套各补五个节点，旧图从 57 个节点增至 72 个。缺少整条套装分支时，再从最左列向左留一列，在商店上方一层接入 2002，向上续至 2017，先补至 88 个节点，再从最后一套左上方接入 2102，共 89 个节点。已有 2010 的旧图沿原分支补齐 2011～2017。十三、十四级旧图最后两级均为英雄。`MoveHeroLinks` 在副本上把英雄自身的跨项前置移至 2016 和 2017，并把引用这两套的前置改接新款号。原有坐标按等级保留，新增等级沿末端续排。用 `CheckOutfitLayouts` 检查双向依赖迁移。中间缺级仍交给校验处理。需要自定义布局时重新载入、检查连线并显式保存。互斥的专注和恢复研究任一满级后另一条无法继续购买，安排后续时要单独检查这两种路线。
- [MineResearchLayout](../../../Assets/Scripts/Mining/MineResearchLayout.cs) 的节点用 `MineGame.StepId` 对应成长表，`parentId` 为 0 时无跨项前置，`point` 以圆标中心为准，Y 向上。`ScreenMine.Enter` 每局读取一次。资源缺失或校验失败回退到初始图，规则测试省略布局也使用初始图。旧档已购进度不受改线影响，跨项矿级取最高已达等级。用 [MineResearchLayoutTests.Run](../../../Assets/Editor/MineResearchLayoutTests.cs) 检查换入口和双前置。

## 眩晕与休息

- 原存档下标 0～7 和成长组 1～8 保持不变。9、10 组为招募。`Stun`、`RestChance`、`RestTime` 存档下标为 8～10，`Step` 从组 11～13 取值。每组 6 档，时间用十分之一秒，概率用百分数。`Seconds` 为界面和模拟共用的秒数换算。
- 初始图中手套二级向左上接防砸训练，矿镐二级向右上接专注训练，矿点数量二级向右上接快速恢复。名称用 1075～1077，效果用 1078～1080，模板的 `Value`、`ValueRange` 分别填前后数值。图标依次是盾牌、靶心和沙漏。
- 任一休息参数降为零后，`NoBreaks` 生效。`Redundant` 令另一分支未购买节点显示 1081、1082，`Cost` 返回零并拒绝购买。已研究等级仍可查看。升级时 `Sync` 重算当前等待，见[员工状态](../mine-pause-system/SKILL.md)。

## 逐点矿级

- `oreTiers` 按矿点序号保存等级。`RestoreOreTiers` 让旧档继承原统一矿级，扩容时仅新增一级矿点。`Level(Ore)` 是最高等级，`NextLevel(Ore)` 取最低等级加一，全部完成后返回等级上限加一。
- `OreSlot` 返回最低级中序号最小的矿点，编号从 1 开始，满级返回 0。`OreCountAtLeast(level) / OreSlots` 显示完成度。每次仅改造一处，单价由 `Cost` 将目标等级价格按初始矿点数均摊并向上取整。研究扩容后仍按初始数量计算单价。当前铜矿、银矿、金矿、钻石矿单点依次为 85、1,280、22,500、336,000 金币。六至十级对应琥珀、翡翠、宝石、紫金、星辉，单点依次为 1,680,000、8,400,000、33,600,000、132,000,000、504,000,000 金币。
- 矿级历史节点在扩容后可能暂未完成，只有当前目标等级可买。尚未开始的更高一级可暂时隐藏，已出现的掉落分支继续开放。
- [存档](../mine-save-system/SKILL.md)只保存研究和逐点矿级等进度，忽略旧档落矿。局内研究或扩容时保留已掉落矿块的等级。

## 面板与连线

`CreateNode` 将 [MineResearchPress](../../../Assets/Scripts/Mining/UI/MineResearchPress.cs) 绑定到固定按钮，过滤圆标、等级签和状态角标以外的射线。圆标直径 54，居中显示 32 像素图标，多级研究下沿显示数字。`UseIcon` 只弹动图标。`StyleNode` 为不可买项置灰加锁，为有正价且余额足够的项显示金边和箭头，为 `Completed` 项显示薄荷绿圆环。悬停显示亮环并沿可见前置高亮路径。

[MineHudResearch](../../../Assets/Scripts/Mining/UI/MineHudResearch.cs) 按本局图坐标和 `ResearchStart` 定位节点，`Connect` 通过 [MineResearchPath](../../../Assets/Scripts/Mining/MineResearchPath.cs) 为同项和跨项分别绘制直角连接。696×326 的视口内，`ResearchPopup` 与 `Graph` 同级，保持 336×104 且不接收射线。`PlacePopup` 优先放在圆标旁边，再选择上方或下方，并在四边限位。顶部提示用 1105，弹窗显示名称、等级、效果、价格、矿点进度、完成状态或 1106 单击提示。余额不足时，价格槽用浅红数字，浅色底板用暗红提示。矿点编号用 1072，未补齐时用 1016 提示先研究的等级。

全图只适配已揭示节点，点圆标放大定位，返回恢复原视角。普通视图悬停只预览，左键单击经 `TakeClick`、`Research` 和 `Upgrade(t, level)` 购买指针下的等级。按下与同卡松开时均需可买，每次最多扣费一次。同级矿点可原地连买，成交后更新当前节点的进度与下一矿点。移出、拖动、缩放或居中会取消按压，关窗和失焦时 `ResetInput` 同时清除悬停。`ResearchDragging` 期间 `MineHud.HandleRightClick` 拦截右键，拖出视口经过基地时不切换显隐。

`Reveal` 仅在新增节点越界时移动[研究视口](../../../Assets/Scripts/Mining/UI/MineResearchMap.cs)，尽可能保留原倍率和位置。无新增节点的逐点改造、满级、交付收入和悬停预览均不移动镜头。裁剪和手势见 [HUD](../mine-hud-system/SKILL.md)。

`Research` 先结束上一轮并记录各圆标的 `wasVisible`。`Upgrade` 经 `Changed` 同步刷新计数器，返回后统一刷新一次树与悬停详情。成功后对比可见性，收集本次新增或重新开放的节点。[MineResearchEffects](../../../Assets/Scripts/Mining/UI/MineResearchEffects.cs) 通过 `ResearchWire.PointAt` 沿同项和跨项的可见前置折线取样，流光耗时随线长变化，最多 0.29 秒。`DrawUnlock` 在抵达时调用 `StyleNode` 切换圆标并回弹，向上展开新线路和圆标。无前置直接回弹，详情即时更新矿点进度，补齐全部矿点后才点亮完成圆环。关闭特效时直接呈现结果，计费、购买资格和解锁均不等待动画。

`RefreshTree` 在 `pricedNodes` 留下各分支有正价的下一个圆标。单纯入账时 `RefreshResearchPrices` 比较余额，仅在跨价位时更新购买资格、颜色及悬停提示。`Hint` 仅在从不足变为足够时错峰亮一次。打开面板、读档和持续收款不会重复触发。核对按下时余额不足而松开前入账的圆标仍只预览。

## 新矿成就

`Upgrade` 在改写最高等级前判断首次发现，成功购买后发出等级。成就进度与当前节点的完成度分开，参见 [新矿成就](../mine-achievement-system/SKILL.md)。[成就回归](../../../Assets/Editor/MineAchievementTests.cs) 覆盖扩容补点。

制作人名单的庆祝独立于节点购买和新矿解锁。用初始进度开启再关闭，检查各矿点等级、研究进度与成就状态保持不变。

## GM 操作

[开发版预设](../mine-gm-system/SKILL.md) 根据 `maxLevels`、`Current(Veins)` 与 `Capacity` 一次更新。全员满编只提升人数分支，全成就只提升现有矿点。最强预设会将两条免休息分支同时填满，为全员配齐最高档装备。正常研究购买继续按互斥和逐点规则判断。

## 验证

- 检查开局单节点、六个后续选择依次显现、商店完成后同时揭示肤色调节和蜜橘猫套装、连续购买与关窗收尾、满级、余额不足、旧档和越界校正。初始三处煤矿第一次改造后核对 1/3 和下一矿点 2/3，补齐后开放三级。扩容后检查缺口提示、连线与掉落分支。
- 收起计数器后升级人数研究，确认现有工人不重复出洞。展开后两职上限和金币与 `MineGame` 一致，箭头操作不改变研究进度。
- 在[设置页](../mine-settings-system/SKILL.md)切换到较小屏幕后重开研究树，核对四角弹窗、节点价格与按钮命中。`SetDisplay` 仅回填屏幕信息，研究状态由 `RefreshTree` 从当前进度读取。
- `MineRulesTests.Run()` 应覆盖开局速度、前置、逐级购买、矿级变化与实际产出。

配套流程见 [mine-trade-system](../mine-trade-system/SKILL.md)、[mine-text-system](../mine-text-system/SKILL.md)、[mine-workers-system](../mine-workers-system/SKILL.md)、[mine-hud-system](../mine-hud-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
