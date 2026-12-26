---
name: mine-tests-system
description: 新增或运行矿场编辑态回归测试，排查帧率与抗锯齿档位、离屏透明度、悬停研究、套装解锁、商店、工具、帽子与服装拾取换装、肤色、侧墙上下攀爬、散矿随机重叠、落地弹跳、员工出场、拾取回抛、重复投递、收益、丢档和挂机模拟异常。涉及 MineRulesTests.cs、MineRenderTests.cs 等测试变更时使用。
watched_files:
  - Assets/Editor/MineRulesTests.cs
  - Assets/Editor/MineAchievementTests.cs
  - Assets/Editor/MineGmTests.cs
  - Assets/Editor/MineSaveTests.cs
  - Assets/Editor/MineChunkGraphicTests.cs
  - Assets/Editor/MineSparkGraphicTests.cs
  - Assets/Editor/MineWorkerTests.cs
  - Assets/Editor/MineRenderTests.cs
  - Assets/Editor/MineResearchTests.cs
  - Assets/Editor/MineResearchLayoutTests.cs
---

# 矿场规则与存档回归测试维护

## 源码与数据

[MineRulesTests.cs](../../../Assets/Editor/MineRulesTests.cs) · [MineSaveTests.cs](../../../Assets/Editor/MineSaveTests.cs)

## 修改步骤

1. 先检查 Unity MCP 实例与编辑器状态，确保在 ScreenMiner 且未处于 Play。刷新代码后核对 Console 和 `Assembly-CSharp-Editor` 已包含入口。
2. 执行 `MineRulesTests.Run()`，当前 37 组。测试使用固定种子，临时设置 `MineStepInfoCfg` 缓存并在 finally 还原。新增场景应验证可重复的行为，例如预订释放与余额变化，不能只检查无异常。
3. 执行 `MineSaveTests.Run()`。每次使用工程 Temp 下唯一目录并注入 `StoragePath`，所有 `Inspect` 调用传同一目录。异常和正常返回都要清理此次文件。
4. 长时模拟按分钟统计 `Hit`、`Collected` 和 `CountStock`。核对挖出量减去库存和过期量 `ExpiredCount` 后乘单价等于实际入账。修改移速或掉落分布时不要用固定产量替代守恒断言。
5. `SwitchDisplays` 使用模拟的左侧竖屏、主屏和上方同尺寸副屏，覆盖多位编号排序、循环、断开回退、屏幕为空、回抛途中切屏及入账。出场中两次调用 `Resize`，分别核对相位和发射次数不变，最后检查全员落地未越界。真实屏幕只读枚举和用户独立版验证见 [桌面窗口指南](../mine-desktop-system/SKILL.md)。

## 出场与拾取

- `LaunchCrew` 在首次 `Advance` 前订阅 `WorkerLaunched`。检查每人通知一次，从右侧抛出首人后把矿车移到左侧。已离车的员工沿原轨迹翻滚，仍在 `Waiting` 的员工从最新车位抛出。检查 `Eject → Roll → Rise` 的相位和脚底高度，出场期间不能预订。
- `WaitForCrew` 按 `Entering` 状态限步推进，再留一帧给分配逻辑。验搬运预订时，把测试矿块放在远离出场落点的位置。验升级和招募时，用 `UpgradeAndHire` 核对原员工与目标的引用，只允许新员工加入队列。
- `ClickAndCollect`、`BounceBeforePickup` 和 `ScatterSides` 共用 `DeliverByClick`。点击最前一块后，该对象从当前位置转为 `Flying`，立即释放落点或地面分区。原位置可能仍有其他矿，只在单块场景检查原处不能重复拾取。按该块 `Duration` 采样弧线，途中移动矿车，核对 `Collected` 的次数、金额及实时车斗坐标。
- `ClearCounters` 在车位靠左和靠右时分别测试四个距离。地面回抛要有明显弧顶，在计数器覆盖区域内矿块顶部低于面板下沿，抵达后金额正确。调整矿块尺寸或面板位置时一起核对。
- `CarryAndThrow` 对分散、完全同位的两块异级矿分别调用 `VerifyCargo`。抢先拾取应同时解除 `Owner` 与 `Reserved`，保留另一名搬运工的预订。`VerifyRestart` 核对另一局从空场和空手排队开始，原局在途货物仍可交付，余额不提前增加。

## 散矿落点、层级与旧档

- `CompactStock` 在当前矿场布置 9020 块未售矿，核对跨车位两侧各显示 12 块。移车后被盖住的预订矿仍有活跃对象，取走前景后按层级补位。检查切屏、缩放后全部落点与矿级。用 `StockCount` 核对库存，`Chunks.Count` 只计活跃对象。
- `FreeDropLayout` 用 `CheckGroundSearch` 对照全量倒序拾取，核对三档倍率、移车切屏、悬停、点击目标和布局版本。`CheckDropVisibility` 检查子步提前刷新、被遮住的预订解除以及前景等长替换。`EmergeVeins` 覆盖冒出峰值的边缘命中。
- `GroundExpiry` 检查落稳计时、60 秒首帧禁止点击和预订、1 秒淡出、消失无入账及临界拾取。`ReservedExpiry` 检查超时预订的搬运、解锁和点击穿过同位淡出矿时的人工抢收。`HiddenExpiry` 检查移车、重排和重新露出的剩余时间。
- `DenseStock` 在 12000 块密集散矿下测试缩放往返、单次交付与批量过期。`RestartEmpty` 覆盖遮挡、预订和回抛期间重开，原局状态保持。

- `ScatterSides` 在三边各抽样 32 个固定种子，每次从同一位置连挖两批，每批五块。检查顶部向下、侧面向内上抛、空中预订、落稳和索引。按实际横坐标排除固定等距排列，检查不同掉落序号的分布区间相交，同批和跨批都能出现小于矿块宽度 35% 的非零间距。
- `FreeDropLayout` 在同种子下分别向空地和已落矿区域投放，确认每个落点都可重复使用。`CheckPositions` 核对全局与分区索引，再对排序后的横坐标逐项比较。缩放和切屏往返不吸附网格。矿车跨过时暂移 168 像素，移回后复位。
- `CheckDropVisibility` 用 760 宽画布和居中车位，验证左侧 290 与右侧 468 的十二块同时显示。另将两块放在 100 和 112，点击 100 要取到正中的一块。`CheckDropOrder` 先收走远处矿，再往返缩放，同位的钻石矿仍应盖在煤矿上，点击一次只取钻石矿。
- 需要精确布置矿块时调用编辑器专用 `PlaceGroundForTest(tier, x)`，位置为画布横坐标，批量布置后用 `Surface()` 刷新前景。旧 JSON 兼容性由 `MineSaveTests` 检查。

## 矿脉独立随机与重叠

- `RandomVeins` 抽样 96 个固定种子，分别记录开局各序号、扩容与重生能否取到左、顶、右三边，检查开局同边及各阶段出现自然重叠。保留安全边界，不要求同一局三边齐全。
- `OverlapVeins` 在每条边分别安排两处同位矿脉。核对各派一人、点击只伤前矿、未露出部分能点到后矿、前景散矿优先、独立掉落及重生。
- 依赖指定墙面、相对路径或可见命中区域的用例先调用 `ArrangeEdges`。保持生产代码的随机生成规则，避免假定某个种子必然在指定位置生成。

## 矿点冒出和比例

- `SizeAndHits` 通过 `SizeChanged` 驱动 `SetSize`，核对三边触边命中、50%～150% 倍率、矿场隔离、下落中位置、两跳与在途重开。`ScaleDuringWork` 核对最窄画布上的翻滚、侧挖、双向预订与按身高点击唤醒。
- `EmergeVeins` 核对默认 4/5 比例下工人高度 49.6、矿脉 41.6×35.2、矿块边长 19.2 和落地中心高度 11.6。三边均测试横向边界内外 0.1 像素的命中，并验证冒出、火花原点、回落、扩容、切屏和破碎后的再生。开采完整矿面的用例先推进 `MineWorld.EmergeTime`。
- `LaunchCrew` 用首个翻滚帧的相位还原着地点，检查实际滚动行程 84 像素。`ClearCounters` 在 50%、100%、150% 下核对拾取半径和回抛避让，`FillGloves` 用五块非等距且部分同位的散矿验证装满手套。默认首跳相对地面约 8.9 像素。`DenseStock` 反复缩放密集库存，检查落点和双向索引。
- 图层顺序另外通过编辑态独立预览检查，覆盖新建、复用、慢帧火花以及左右墙取镐。用户手动 Play 观察运动连续性。

## 攀爬、落地与研究

- [MineResearchLayoutTests.Run](../../../Assets/Editor/MineResearchLayoutTests.cs) 使用内存配置和独立预览场景。`CheckExtendedLayout` 检查五级矿石和工具、十级套装分别扩至十级和十七级后保留原位置与前置、沿手调分支续排、原始列表未变、缺失中间等级仍触发校验。`CheckOutfitBranch` 核对旧图缺少整条套装分支时，自动补入 2002～2017 并接在 1402 后，保留商店原位置和前置。`CheckOutfitLayouts` 验证十三、十四级旧图扩至十七级，两套战衣自身的跨项前置和其他研究对战衣的依赖均随款号移至 2016、2017，保留手调坐标和原始列表。身体替换 2102 接在 2017 之后，默认图和迁移后图均为 89 个节点。核对自环、隐含上一级的环路、缺失前置、重叠、独立列距与向上层高、圆标和等级签命中、换入口后定位、双前置的两种购买顺序、旧档、首处矿点解锁与折线绕行。原规则和手势回归继续使用初始图，不依赖策划当前保存的配置。

- `GroundStride` 内的 `CheckPorterHeading` 在 15、30、60 FPS 的标准帧时长上交替增减 0.15 毫秒。左右两端分别检查走向待命点、预订矿和抱矿返程，逐帧核对真实位移、预订、负载、姿态与朝向。只用固定帧时长会漏掉极短子步导致的转身。
- `DescendWalls` 在三档尺寸和初始、满级移速下改变左右墙目标高度，检查朝向、位移、下爬相位、原路返回的抓点及任务保持。`BounceBeforePickup` 核对两次弹跳、切屏、抢先拾取和落稳后的搬运。按屏宽与实际速度预留往返时长。
- [MineAchievementTests.Verify](../../../Assets/Editor/MineAchievementTests.cs) 由规则入口在 `ResearchProgress` 后调用，验证首次研究解锁、扩容不重复颁发、旧档成就与尺寸事件顺序。
- 另运行 `MineAchievementTests.Run()`，用 760×560 画布检查九项成就互不重叠、未解锁时只有纯黑奖杯且无文字。初始煤矿不计成就。按铜矿、银矿、金矿、钻石矿、琥珀、翡翠、宝石、紫金、星辉的顺序核对解锁后的矿名、成就标题和解锁条件，覆盖再次打开、读档与批量解锁的横幅顺序。
- [MineGmTests.Verify](../../../Assets/Editor/MineGmTests.cs) 在成就用例之后检查金币上限、单独满编、全成就、一键最强、重复指令与库存保留，并核对两职员工完整出场。
- `ResearchProgress` 覆盖七块煤拒购、第八块入账后首研扣清 40 金币、入口揭示、越级拒绝、单点铜矿扣清 85 金币、重生、混合等级、扩容补升及旧版进度。`UpgradeAndHire` 确认矿石、矿镐、手套上限均为十级，按全部在场矿点逐级核对耐久、售价与花费。
- [MineResearchTests.Run()](../../../Assets/Editor/MineResearchTests.cs) 单独创建预览场景，使用真实 HUD 按钮和内存档。`CheckPopup` 检查开窗无底栏与默认详情，视口四角最大倍率下弹窗不被裁剪、不遮住当前圆标且图文不拦截射线。移出后弹窗收起。
- `Verify` 核对圆标、角标与透明角命中，悬停显示名称、效果、单价与状态，单击只扣一次，已完成节点仍能查看。检查移出再移回、拖动、缩放、失焦和关窗取消按压，松手前入账只更新报价提示。逐点连买时检查下一矿点编号，补齐后首次点击新等级即可购买。`CheckVisible` 检查一次揭示的六条分支完整入镜，再核对全图返回恢复视角、单击定位不扣费。编辑态显式调用输入清理，真实鼠标派发由用户手动 Play 验证。
- `CheckGray` 读取缺钱圆标的灰度图标切片。`Painted` 读取 `CanvasRenderer` 的网格，配合 `MineResearchEffects.Advance` 和 `MineResearchMap.SampleReveal` 检查箭头轻跳、跨价位一次性亮边、回弹扫光、折线流光与详情恢复。矿级连买时检查上一笔即时结算、详情即时显示进度、流光抵达才换色、补齐后显示薄荷绿圆环。关闭特效时静态标记保留，新分支立即可点。
- `MineSaveTests` 验证缺少 `oreTiers` 的旧档兼容、三槽逐点矿级和车位、主备恢复。`CheckWorldSave` 比较空场与 10 万块未售矿的实际主档，地面、手持和空中矿块不写入。保存时检查手中三级和一级矿的顺序不变，重开时不发钱。`CheckLargeLegacy` 另用 10 万条旧记录检查数组后面的字段、读取前后的余额与备份轮换。系统滚轮、语言切换和真实帧率仍需用户运行验证。

## 商店、装备和肤色回归

- `MineSaveTests.CheckBodies` 从十四项旧档续研，覆盖前置、复购、在途保存、换回、转交和损坏库存。`CheckSaveQueue` 核对 `bodies` 和个人 `body` 隔离。`MineResearchTests.CheckBody` 使用九张真实头像，核对研究详情、第五页、原身常显、库存预留、拾取、帽服禁用与还原。`CheckFullRack` 另含八款身体及原身。
- `MineChunkGraphicTests.VerifyBodies` 让原版、DeepSeek 和 GPT 同场，跑八款派送和中途隐藏，核对同组输出、职业工具、帽服恢复及旧实例释放。

- `PersonalTools` 分别为两位矿工保留一级和穿上二级工具，对照同次挥镐的真实扣血。降级手套后检查在手库存和双向预订。`WithGloves` 通过编辑器专用 `Equip` 准备运输用例的初始穿戴，`IdleHour` 使用一键最强配齐全员。
- `EquipmentPickup` 让墙上矿工和带货搬运工同时请求换装。核对无效请求与重复请求、库存预留、矿点和散矿预订释放、手持矿保留、从车斗抛出、空中不可当散矿回收、移车后不追车和缩放后的落地高度。逐帧检查到达与抬起阶段保持旧装备，拾取完成只提交一次、返还旧件、余额不变并复工。
- `CheckCosmeticPickup` 对帽子和服装各运行一次，核对唯一库存无法被两种职业同时预留。出场、休息、拖放和摔晕期间保留任务。GM 最强预设仅撤回在途工具，复工后领取外观不改变运量。换回职业帽或初始装束后才返还旧件。
- `MineResearchTests.CheckShop` 检查管理页商店默认隐藏，悬停研究只显示说明，单击开店后只上架奶糖兔帽和奶糖兔裙，研究图同时揭示调色和蜜橘猫。`CheckToolShelves` 从帽子页切换到矿镐和手套页，核对工具页与帽子页互斥、1149 常驻、两种工具的空架提示和分别研究上架。购买矿镐后切页再返回，检查库存与新报价。重开商店保留手套页，余额不足时关闭购买射线，入账后恢复。`BuySuit` 切换到第四页，检查奶糖兔裙和帽子独立计价及成交后余额。`CheckOutfit` 预览同款帽服名称，单击研究蜜橘猫再重开商店，核对第 2 款两件同时上架且库存为空。`CheckCosmeticShelf` 在开店、解锁一套、第七和第十三款换行前后及满级时核对上架范围、名称、图标、单价、六列货架边界和 116×100 的间距。一至三行面板分别高 198、298、398。成交后核对下一件价格。两倍首价连点同款帽子只成交一次，补足差额后重新开放购买。换回自带装备不回退价格。未购买的高级工具、帽子和服装不出现在个人页。核对工具、帽子和服装图标与商店一致，切换职业时二级矿镐与二级手套图标应同步切换。
- `FinishDelivery` 从真实按钮请求开始，逐帧推进矿场直到工人完成拾取，核对面板收起、唯一一件已派出时其他人无法领取、帽服独立穿脱、换回自带工具或任一初始外观后旧件可用。`ReleaseWorker` 在三种倍率下检查单击唤醒、再次单击查看装备和眩晕时查看。按下后才打盹或松手前自然醒都不开窗，拖起只开窗一次，同帧松手仍补采位置。`CheckShop` 另核对个人页松手位置和回弹时的四角限位。`CheckFullRack` 补齐十档工具、十七款帽服与调色，核对 760×560 下按钮各自可见、不重叠且可选，初始款保留，满仓时每个部位含初始款分两排各九件，各按钮宽度至少 20。`CheckFullShelves` 核对矿石、矿镐、手套至十级和套装至十七级的图标、等级签，悬停 2011～2017 检查同款帽服名称。焦糖犬及两套英雄沿用 1182～1184 和 1186～1188，熊猫、小熊猫、企鹅、海豹使用 1189～1192 和 1193～1196。切到矿镐、手套货架，检查九档工具、购买状态和末行位置。最后分别买满末款帽服，检查九位数复购价、库存、禁购状态和射线。`CheckCosmeticPrice` 对实际标签排版，核对首价和末件价均单行完整显示。
- `MineResearchTests.CheckSkin` 验证未研究时整块调色区和解锁提示均隐藏。悬停 1702 后单击购买，复用同一面板检查高度、三个通道、十六进制色值、跨职业隔离与重置。`MineSaveTests.CheckSkinMigration` 核对旧八色、未研究禁止调色和 RGB 读写。
- `MineSaveTests.CheckShopPrices` 以同一份内存档遍历第 15、16、18、19、22 组，验证各款独立、按首价线性加价、仅最终向上取整。每件先差一枚再补齐，核对余额与 `ProgressRevision`，买满后保持末件价并拒绝扣款。
- `MineSaveTests.CheckEquipment` 覆盖旧档、无效数据、单件占用、转交、库存上限、肤色和读写。`CheckTierExpansion` 验证旧五级工具各四格库存扩至九格，保留已有穿戴。逐级研究矿石、矿镐和手套，核对购买和换装后原工具归还。隔离档回读时检查九项成就、镐伤 512、运量 10。`CheckOutfitResearch` 核对兔套可直接购买，第 2 至 17 套未研究时拒购，逐级研究只扣一次款，两件同时上架但不自动入库。`MineSaveTests.CheckCosmetics` 核对开店前禁止购买、帽服各十七款逐件扣费、职业帽和初始装束不可购买、跨职业预留、研究进度与混搭、在途一起保存。缺少套装研究的旧档保留已购外观与穿戴，允许继续换装，复购时仍须满足研究条件。原局保留预留，读档只恢复已穿戴与已购总量。两项回读均核对复购价。损坏库存须限制上下界并清除重复穿戴。`CheckOutfitExpansion` 从穿戴第十套的十级旧档继续研究第十一至十七套，按成长表第 20、18、19 组分别验证研究费、帽服首价和实际扣款，检查新款购入、预留、领取和旧件返还，重开后保留满级进度、穿戴、旧库存和复购价。`CheckOutfitMigration` 验证任一库存为十四格的未标记旧档移除原第十一款并恢复该部位的默认穿戴。此类旧档和版本 1 的十三格档均保留原十款与焦糖犬，战衣库存、穿戴和已解锁等级移至第十六、十七款，新增四套动物服同步开放购买但不赠送。检查单侧库存的解锁边界、重开后版本 2 和迁移结果，未标记的十七格档保留熊猫帽与小熊猫服。`MineGmTests.Verify` 区分满编和最强的工具配置。
- `MineWorkerTests.CheckToolIcons` 在无工人时检查二十件工具、两顶职业帽、十七款外观帽、衣架和十七款服装共 57 张图标的图集边界、透明边距、相邻空格透明度、轮廓、明暗、复用与释放。`MineWorkerTests.CheckHats` 和 `CheckSuits` 轮换十对工人覆盖十七套。`CheckHats` 核对同款跨职业共享网格与材质、拖拽与抱矿时可见、翻滚不穿地、换回职业帽恢复原网格，再调用 `CheckDepth` 检查各尺寸。`CheckSuits` 检查网格和材质复用、每人单独绑定骨骼和还原服装不影响帽子。`SuitBones` 为全部服装选取左右上臂，第 12～17 套的四款动物服、蛛网战衣与夜巡披风另查两侧的前臂、大腿、小腿和脚。`CheckSuitBinding` 对比站立和拖起时的烘焙顶点，每根骨骼须至少有 8 个顶点随之移动且在骨骼局部坐标中保持位置。`CheckAppearance` 检查同组工人调色不串色、近黑保护、停工表情和拖拽后恢复工具。 `CheckPickupPose` 对比矿工、空手和抱矿搬运工朝左右两侧俯身拾取时的脚底、握点、货物与起身复位。
- 编辑态使用预览场景与临时存档。由用户在真实桌面手动验证左键查看、单击唤醒、右键基地显隐、长按、松手后选色、装备抛出和拾取动作、帽服混搭及跨屏命中。

## 员工停工回归

- `PauseResearch` 从旧八项数组迁移，检查第 9～10 组招募、三种新研究前置和六档效果。分别升满专注和恢复，确认另一条不扣费、当前员工立即恢复。
- `RestAfterWork` 对两职各取 64 个固定种子，核对最后一镐和每次装货的触发条件。侧挖须先回墙，贴墙后才开始计时，旧矿面不再命中身体。检查悬停、点击唤醒与矿脉重叠、超时和复工。对照 `WakeRevision`，只有短按点醒才递增一次。`ReleaseWorker` 另查取消和长按不递增。`GroundStride` 用实际接地行程核对初始移速和三种身高下两职的步幅。`FillGloves` 和 `MoveBase` 用免休息档单测原定运输时序。
- `FallingImpact` 按三种尺寸在帽顶附近分步推进真实轨迹，验证预订释放、持货、眩晕优先于休息、不可点醒和 5 秒或 0.5 秒后自动复工。`MineSaveTests` 另验三项等级按槽位保存。

## 长按拖拽回归

- `DragMiner` 在侧挖身体与矿脉的重叠处分别短按和长按。短按只打开装备页，保留矿点预订与耐久，点击露出的矿面仍扣一点耐久。跨过 `DragHoldTime` 时双向解除占用，清除挥镐进度，另一名矿工可接手。检查拖起后取消仍会落下。
- `DragPorter` 在落稳 55 秒后装入两块异级矿并预订第三块。抓起后原预订矿按原期限过期，手中两块从原处下落，空中和落稳后都要保留各自矿级，落稳后各保留 60 秒再淡出，不产生收益。另在投掷前摇中抓起，短按工人身前的移动矿块，检查原目标只结算一次且不打开装备页。
- `ReleaseWorker` 用 `Press`、`Hold` 和 `Release` 检查短按唤醒、取消、按松手帧取最后位置及两倍身高的临界值。三档尺寸均检查两职触地后才按 `StunSeconds` 计时，并核对两侧贴边放下矿工后的第一步。
- `MineWorkerTests.CheckDragPoses` 在独立预览中比较两职上臂旋转、工具显隐和根节点深度，拖拽超过一秒仍应挣扎。真实鼠标长按、跨出窗口、失焦和动作连贯性由用户手动 Play 验证。

## 验证

- `VerifyCelebration` 对照第 0、2、4 拍的脚底位置，验证集合过渡。隐藏矿场时再次集合，第一拍确认只露出舞队，中断后仍保持隐藏，重新显示再核对原有出洞次序。

- `MineResearchTests.CheckCredits` 分别用无存档的启动 HUD 和内存档的管理 HUD，按 `Vault.raycastPadding` 检查标题、插画和关闭键的命中范围。点击页眉后核对名单标题、职务和 `AppleCoffee`。只有局内显示 1220 庆祝开关。点按后名单保持打开，第五拍检查烟花网格非空且不挡点击，关闭特效时仅隐藏烟花。关窗、重开并返回后检查庆祝复位。
- `MineChunkGraphicTests.VerifyCelebration` 沿用混合身体场景，给搬运工一块银矿，补招至满编。分别用 1920×1080 靠右车位和 760×560 居中车位放大到 150% 的工人检查全员站在底边、互不重叠、避开矿车，半拍后检查挥臂。退出后核对原模型位置、缩放、工具、手持矿及库存，等候者继续按序出洞。音乐循环与实际舞步由用户手动 Play 核对。
- `MineResearchTests.CheckVisibility` 检查 760×560 左右两端的眼睛与菜单角标对齐、单击和右键各发一次请求、拖动取消、箭头与轮间空白不误触。
- `MineChunkGraphicTests.VerifyVisibility` 在回抛途中收起模型层和矿物画布，核对余额和库存继续更新。恢复时读取地面和空中网格，检查新落点和旧飘字清理。
- [MineResearchTests.CheckMotion](../../../Assets/Editor/MineResearchTests.cs) 分别在收货弹动和点击矿车后推进 0.12 秒，检查车身下压幅度相同、余额不变，快速重开后车身和面板复原。手动推进 `AdvanceCart` 和 `MineHudButton.Advance`，核对开窗中断、悬停文字恢复原尺寸、按压回弹、禁用和折叠箭头热区。以 15 FPS 步长检查金币翻动、合并连续收款与关闭特效。`Verify` 另检查研究面板回弹期间的关闭按钮，以及图标弹动不影响边框和圆标热区。

- `MineChunkGraphicTests.VerifyCart` 在 56×36 切片上逐次采样十一块回抛矿，覆盖十个矿级。取各矿块从左上角起的 (5, 3) 实色像素，与车斗中对应位置比对。核对首块居中、填空时旧矿不移位、第八块原位替换第一块。第九块替换同级矿后，第十块仍须替换第三块。检查角标留白，清空后比较整张图集和原精灵引用。`VerifyVeins` 在矿点版本不变时添加 20 名排队员工，检查矿面与末位工人之间留有足够空间。
- `MineWorkerTests.CheckDepth` 使用同一脚底坐标，在 100%、150%、50% 下检查 20 人的根位置和渲染器包围盒。转向和缩放不能换层，后排的身体、装备、挂绳、货物和休息标记不能穿入前排。
- `MineSaveTests.CheckDeleteSlot` 用隔离目录核对删除主备、仅有备份、坏档、重建、缓存失效与其他槽隔离。Windows 编辑器中占用主档会触发一次预期的删除失败警告，需核对备份回滚。
- `MineSaveTests.CheckSaveQueue` 通过同步信号暂停首笔写入，验证连续三次提交只写首笔和末笔，后续修改数组、套装迁移版本 `outfitVersion`、车位或设置不能污染快照。`CheckPreviewCache` 验证主备变更刷新、主动失效以及 `Open` 重新读取。`CheckSaveRetry` 检查写入失败、重复等待与重新提交成功。实际临时文件替换和备份修复也须等待队列完成后核对。

- [MineChunkGraphicTests.Run()](../../../Assets/Editor/MineChunkGraphicTests.cs) 用内存档从三处矿点扩至 100 处，验证单网格、原图集、三边几何、离屏颜色、血条、复位与释放。`VerifyGroundCache` 在数量不变时分别替换矿级、落点和车位，核对延迟提交及静止时不重复刷新。`VerifyFade` 每隔四分之一秒核对不透明度、静态几何复用及新矿恢复不透明。散矿另使用 512 块混级库存。正式显示层只建立地面和空中两张矿块网格，静止帧跳过重复提交，单击后有一块进入空中。遍历 `DesktopOverlay.FrameRates`，每档拾取一块同位前景，以 `dt = 1f / fps` 逐帧调用 `Advance(dt)` 和 `Draw(dt)` 共一秒。按飞行时长核对网格位置和角度、抵达时的余额、库存及连续空帧的网格清理。另检查原始 UV、重叠次序、三种尺寸、旋转缓出、采样后源数据改变、转空及复用。
- [MineSparkGraphicTests.Run()](../../../Assets/Editor/MineSparkGraphicTests.cs) 在预览场景检查着色器诊断、慢帧首发、连击上限、开关、换屏和停用。GPU 路径将画布顶点另行上传到离屏网格，检查两个不同高度的敲击位置，再模拟不支持计算的精简路径。像素回读只用于编辑态测试。
- `FillGloves` 检查在途不显示、五块同批只收款一次且首块不移位。剩一个空位时，同一步内五级矿先到填空，四级、二级同时到达按空中列表顺序分别替换前两块。`VerifyRestart` 检查重开清空车斗。`CheckFullGloves` 用十级手套从同一落点一次运走十块星辉，检查仅合并收款一次、全额入账和七个车斗位置均已更新。
- `CheckMixedCargo` 让三级手套依次装入二、九、四级矿，首块和第二块相距 100 像素。检查满载后不预订第四块，按拾取顺序入车、逐块计价并合并收款。构造手持货物时用 `CargoTiers.Add(tier)`，用 `Clear()` 清空。`Load` 取列表长度，`Cargo` 显示最后一块的等级，空手为零。
- `CheckCartDistance` 验证空手可越过车距寻矿，带货时只补距自己比车更近的矿，等距或更远时不取，拖近矿车后释放不再符合条件的补货预订。`CheckPorterSearch` 对照 `FindAvailable` 与 `Surface()` 的倒序全扫，按对象引用比较三种倍率、五次移车、跨列等距、同位预订与释放、手捡和混级补货。
- [MineWorkerTests.Run()](../../../Assets/Editor/MineWorkerTests.cs) 在隔离预览中检查两职各十人穿戴十级工具时的身体、头发、装备网格、面数预算与单槽共享。`CheckCeilingTransfer` 从左右两向各取横移相位 0.25 和 0.75，检查转仰挖的首帧与原姿势一致、顶锚展开时仍背镐、相位 0.33 贴手接镐及慢帧跨周期后继续握镐。`CheckCeilingRopes` 从双向横移切入仰挖，检查蓄力、落镐和打盹时两条绳从腰部两侧斜向固定顶锚，拖起后同时隐藏。`CheckWallRest` 对照双墙落镐时镐尖和脚尖位置、回墙中点、贴墙休息与起身后的骨架。`CheckWakeMark` 在分组采样后核对侧墙、顶边与抱矿时的单个感叹号，覆盖跟随弹起、双绳居中、到期隐藏和再次停工替换。`CheckWallStride` 在同组另一人步行时检查左右墙升降，支撑手和对侧脚尖每半周的纵向漂移应小于一像素。另在最小尺寸下验证 20 FPS 跨周期下爬时首帧即收镐贴墙。对奇偶下标分别用手动图推进原控制器，核对 60 帧窗口的脚步、30 次关节采样、逐帧根位移与落镐、离手。`CheckAnimationGroups` 让搬运工混装二级和五级矿，离手时清空货物。对照两组工人和独立图的控制器进度、根位置与整套蒙皮骨骼，覆盖中途加入、独立变速、六档帧率切换、零时间重排、侧攀、顶边首镐、停工与末位释放。设备支持实例化时对十顶不同朝向的安全帽做离屏逐像素对照。实际自动合批及帧耗时由用户手动 Play 核对。
- [MineRenderTests.Run()](../../../Assets/Editor/MineRenderTests.cs) 核对 15、20、30、45、60、120 FPS 顺序、初始 60 FPS 和 `NormalizeFrameRate` 的合法值保留与非法值回退。抗锯齿按 1、2、4、8 排列，默认 1 表示关闭。`CheckAntiAliasing` 交叉测试请求和设备上限，合法时取较小值，任一非法时回退到 1。
- `CheckCoverage` 以 [MineGear.shader](../../../Assets/Resources/MineGear.shader) 在 32×32 ARGB32 临时纹理上画不透明三角形。对照 1× 和设备支持的所有多重采样档位。透明底按原尺寸解析后，角落 Alpha 应为 0、中心应为 255，只有多重采样应出现半覆盖像素。设备不支持时，报告跳过原因。
- `CheckColorKey` 使用 `DesktopOverlay.ColorKeyBackground` 检查装备与默认 UI 材质的钢蓝色样本。背景必须纯黑，全部像素 Alpha 为 255，中心 RGB 各通道与 1× 的差值不得超过 2，多重采样斜边应有中间色。回读只发生在编辑态，结束后释放资源并还原活动纹理与异步编译设置。
- `MineResearchTests.CheckSaveRow` 在隔离预览中核对 `Management` 的 `Save`、`Home`、`Quit` 位于 GM 下方同一行，检查顺序、边界、文案和各自的事件，确保 `Settings` 没有重复入口。用内存回调检查失败与重试，无需写盘或退出。`CheckPanels` 还要核对写入结果在返回主页时可见，关窗重开后恢复采矿提示。
- [MineResearchTests.CheckPanels](../../../Assets/Editor/MineResearchTests.cs) 模拟 4× 和 8× 上限，检查 8× 按钮置灰与恢复。分别点击 2×、4×、8× 和关闭，每次应只请求对应值一次。选中项禁用，回填和重复点击不发请求，不触发帧率或存档操作。
- 上述渲染设置测试不读写 `PlayerPrefs`，不更改帧率、质量资产或真实窗口。实际帧率、主相机采样、桌面外轮廓合成和鼠标穿透仍由用户在 Windows 独立版验证。
- 九处入口均应返回成功文本，测试目录没有残留，预览场景关闭，控制台没有新增错误。
- 对照具体变更列出需要用户手动验证的现象，例如窗口穿透、鼠标拖动、动画和切槽。

配套流程见 [mine-workers-system](../mine-workers-system/SKILL.md)、[mine-save-system](../mine-save-system/SKILL.md)、[mine-loot-system](../mine-loot-system/SKILL.md)、[mine-haul-system](../mine-haul-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
