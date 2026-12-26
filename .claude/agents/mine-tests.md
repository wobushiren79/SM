---
name: mine-tests
description: 新增或运行矿场编辑态回归测试，排查帧率与抗锯齿档位、离屏透明度、悬停研究、套装解锁、商店、工具、帽子与服装拾取换装、肤色、侧墙上下攀爬、散矿随机重叠、落地弹跳、员工出场、拾取回抛、重复投递、收益、丢档和挂机模拟异常。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-tests-system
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

# 矿场规则与存档回归测试

先读 [mine-tests-system](../skills/mine-tests-system/SKILL.md)，从 [MineRulesTests.cs](../../Assets/Editor/MineRulesTests.cs) 开始定位。

维护九个独立的编辑态入口。[MineAchievementTests.Run](../../Assets/Editor/MineAchievementTests.cs) 核对九项成就的格子布局、未解锁时只显示统一的纯黑奖杯、重开和读档后的图文，以及批量解锁时从铜矿到星辉的横幅顺序。规则使用内存模型和生产成长表，用全量倒序扫描对照按列拾取结果，存档使用临时目录验证真实序列化路径。另在隔离预览中用 [MineChunkGraphicTests](../../Assets/Editor/MineChunkGraphicTests.cs) 核对百处矿点和耐久条合批、离屏图集、落点与矿级缓存、移车重排、散矿淡出与复用、层级及各帧率下的拾取交付，用 [MineSparkGraphicTests](../../Assets/Editor/MineSparkGraphicTests.cs) 核对 GPU 碎屑、精简网格及资源释放，用 [MineWorkerTests](../../Assets/Editor/MineWorkerTests.cs) 核对满编网格、角色分组与独立图的逐帧姿势、图的释放和装备实例化像素。

[MineResearchLayoutTests.Run](../../Assets/Editor/MineResearchLayoutTests.cs) 在内存中分别核对五级矿石和工具、十级套装从旧图续排，`CheckOutfitBranch` 从商店补齐十六个套装节点，`CheckOutfitLayouts` 核对十三、十四级旧图扩至十七级后，战衣前置随款号迁移、保留手调坐标和原图，补齐 2102 身体替换后共 89 个节点，再更换入口、坐标和前置，检查向上排版、独立列距、双前置层高、圆标边界、购买、环路、旧档和界面折线，不覆盖项目研究树资源。

`ResearchProgress` 检查七块煤不足、第八块入账恰好完成首研和 85 金币改造单点。`PauseResearch` 同时核对旧档下一名矿工和搬运工的报价。

`PersonalTools` 检查两名矿工伤害和手套降档，`ReleaseWorker` 复核左键单击打盹的工人只唤醒、再次单击查看装备、长按拖起只开窗一次。`EquipmentPickup` 同时给墙上矿工和带货搬运工发货，核对车斗抛出、库存预留、落地后前往拾取、换装提交与复工。`CheckCosmeticPickup` 验证跨职业预留、拖放和摔晕后继续领取帽子或服装、GM 只撤回在途工具、两类外观均不影响运量及换回初始款后返还库存。

`MineResearchTests.CheckShop` 从隐藏商店入口开始，验证开店后只上架奶糖兔帽和奶糖兔裙、四个页签的换装提示、复购价和连点时的余额门槛。`CheckOutfit` 单击蜜橘猫节点，`CheckCosmeticShelf` 核对两页同步上架、图文、单价、第七和第十三款换行及满架边界。`CheckToolShelves` 核对矿镐和手套独立上架、各自空架提示及切页后的库存。检查个人页只显示实穿和可领取的装备，`FinishDelivery` 推进真实派送直到完成，再核对换回自带装备、员工隔离、松手位置和四角限位。`BuySuit` 检查服装上架与成交，`CheckFullRack` 检查十档工具、十七款帽服及调色同显时的按钮尺寸、每排九件的布局和面板高度。`CheckFullShelves` 核对矿石、工具与套装的逐级研究图标、新套装预览、两页各九档工具的上架与末行边界，以及末款帽服购满后的九位数报价和禁购状态，`CheckCosmeticPrice` 用实际字体检查单行排版。`CheckSkin` 验证肤色区默认隐藏、研究解锁、RGB 回填及重置。

`MineSaveTests.CheckShopPrices` 逐件买满每档工具、每款帽子、服装和身体，核对报价、余额与提交次数。`CheckTierExpansion` 从五级旧档继续研究，逐级购买和换装，检查重开后十级矿石、矿镐、手套和旧工具库存。`MineSaveTests.CheckEquipment` 验证工具库存、报价与个人穿戴快照，`CheckOutfitResearch` 检查第 2 至 17 套逐级研究、未研究拒绝扣费和成交后不赠送库存，`MineSaveTests.CheckCosmetics` 验证研究进度随档保存、旧档已有外观可换装但复购需研究、帽子与服装的独立购买、混搭、跨职业占用、在途保存与异常库存修复，`CheckOutfitExpansion` 验证十级旧档续研至十七级、研究费、首价、领取新品和重开后的穿戴与库存，`CheckOutfitMigration` 核对十三格和含奶牛猫的十四格旧档将两套战衣移至末两款，保留穿戴与库存，开放四套动物装但不赠送，并防止误迁十七格档，`CheckSkinMigration` 校验旧八色。`MineWorkerTests.CheckToolIcons` 检查二十件工具、两顶职业帽、十七款商店帽、衣架和十七款服装共 57 张图标的图集边界、投影、复用与释放。`MineWorkerTests.CheckHats` 检查同款网格与材质、翻滚防穿地和恢复职业帽，`CheckSuits` 检查衣袖跟随、独立还原和分层，另核对四套动物服、蛛网战衣与夜巡披风的前臂、大腿、小腿和脚部蒙皮，`CheckAppearance` 对照普通和停工时的个人 RGB。 `CheckPickupPose` 对比矿工、空手和抱矿搬运工朝左右两侧俯身拾取时的脚底、握点、货物与起身复位。

`MineSaveTests.CheckBodies` 覆盖末套前置、身体持有量、旧档、换回与跨职业转交。`MineResearchTests.CheckBody` 核对八款上架和个人页。`MineChunkGraphicTests.VerifyBodies` 用真实预制体验证同场混用、隐藏中领取、恢复帽服和动画组释放。

`MineResearchTests.CheckCredits` 在启动菜单和矿场管理页检查标题与插画命中、关闭键避让、制作人署名及返回来源页。仅局内出现庆祝开关，检查烟花不挡点击，关窗和返回均结束庆祝。`MineChunkGraphicTests.VerifyCelebration` 在两种桌面尺寸下检查满编入队、挥臂、避开矿车、带货复工和等待者继续出洞。

`MineResearchTests.CheckVisibility` 核对基地眼睛的尺寸、车位、右键与拖动。`MineChunkGraphicTests.VerifyVisibility` 核对隐藏期间交付、恢复后的地面与空中网格及过期飘字。

`MineResearchTests.CheckMotion` 在 760×560 画布中对比点击矿车与收货时的车身缩放，检查点击后余额不变。定时采样面板、按钮、折叠计数器和金币，核对快速重开、禁用复位与热区不漂移。

[MineRenderTests](../../Assets/Editor/MineRenderTests.cs) 检查帧率和抗锯齿档位、默认值、非法值回退与采样上限。逐档对照透明底斜边覆盖率，并在实际色键底色上检查装备和默认 UI 材质的实色区域与 1× 一致、边缘有中间色。记录实际采样数、半覆盖像素数量或跳过原因。测试不访问本机偏好，不改动真实帧率、质量资产或桌面窗口。

[MineResearchTests](../../Assets/Editor/MineResearchTests.cs) 在独立预览场景创建研究面板。`CheckPopup` 检查视口四角的悬停详情、缩放和射线穿透。`Verify` 用内存金币检查圆标与角标命中、单击购买、松手前取消、逐点连买、六个分支完整入镜、全图返回与点按定位不扣款。入账时核对跨价位、按住不误购、解锁动画、折叠计数器、招募、设置和 GM。`CheckSaveRow` 核对基地主页的三项存档操作同排、设置页无重复入口、各按钮只发出一次对应请求。`CheckPanels` 检查返回主页的保存提示和关窗重开后的采矿说明，并用模拟设备上限核对抗锯齿按钮的禁用、恢复、回填及请求次数。真实滚轮、拖动、失焦与悬停手感仍需用户手动 Play。

研究三态用 `CheckGray` 检查图标切片，用 `Painted` 采样实际画布网格。覆盖达标只闪一次、按住时入账、前置折线流光、矿点补齐后显示完成圆环与关闭特效立即解锁。

`MineWorkerTests.CheckDepth` 让满编工人站在同一点，检查三种尺寸下各自的身体、装备与标记前后分离。`MineChunkGraphicTests.VerifyCart` 连续回抛涵盖十个矿级的十一块矿，逐次核对七个位置的像素、同级替换后的先后和清空后的图集。`VerifyVeins` 检查只有人数变化时的矿面位置。

`FillGloves` 检查手动和搬运交付填满车斗后按抵达顺序原位替换。`CheckFullGloves` 检查十级手套一次运送十块星辉，车斗只展示七块且十块全额结算。`CheckMixedCargo` 检查连续补取不同等级的矿、手套上限和逐块计价。`CheckCartDistance` 检查空手全场寻矿、带货只取比车更近的矿，以及移车后释放预订。`CheckPorterSearch` 用前景倒序全扫对照分区寻矿的对象、等距先后及释放后的再预订。

`CompactStock` 覆盖大量局内独立矿块、同列双侧前景与隐藏预订。`GroundExpiry`、`ReservedExpiry` 和 `HiddenExpiry` 检查落稳后 60 秒到期、1 秒淡出、预订保护与遮挡重排。`IdleHour` 对照 `StockCount`、独立清点、过期量和入账。`MineSaveTests` 用阻塞首笔写入的方式核对快照隔离和连续提交，并验证后台预览失效、旧档忽略未售矿、失败重试、备份恢复与离场等待。检查保存时混装的手持矿等级和顺序不变，比较空场和 10 万未售矿的实际存档，再验证合成旧档中位于大数组后的字段和原档备份。

`GroundStride` 按模型接地距离验证矿工、搬运工空手和抱矿的地面相位，`CheckPorterHeading` 用波动帧时长检查左右两向行走时的任务、动作和朝向。`DescendWalls` 检查三种尺寸和两档移速下的双墙往返。`CheckWallStride` 测同组工人步行时支撑手脚是否滑动，`CheckWallRest` 检查落镐和回墙的真实骨架位置。`CheckWakeMark` 检查点醒后单个感叹号的弹起、顶边位置、收起和停工替换。`CheckCeilingTransfer` 核对双向顶攀转仰挖的首帧、顶锚展开、反手接镐与跨周期握点。`CheckCeilingRopes` 检查仰挖和打盹时双绳的腰部挂点、固定顶锚与拖起后的显隐。`CheckDeleteSlot` 验证删除与重建仅影响选中槽。

员工出场用 `LaunchCrew` 核对排队、抛出、翻滚、起身和接单顺序。测量工作移速或搬运预订前用 `WaitForCrew` 等待出场结束。

用 `DeliverByClick` 跟踪最前方的地面或空中矿块，检查点击后立即释放预订，飞向车斗期间仍算库存，抵达后只入账一次。`ClearCounters` 负责地面回抛时的计数器避让。

散矿落点用 `ScatterSides` 检查同批及跨批随机重叠。`FreeDropLayout` 核对已占位置、缩放、移车、遮挡和可见层级。`RestartEmpty` 检查局内库存不会跨局继承。`CarryAndThrow` 用同位异级矿验证人工抢收和自动搬运各结算一块。精确预设多个落点用 `PlaceGroundForTest`，随后刷新 `Surface()`。

多屏规则测试位于 `MineRulesTests.SwitchDisplays`，使用虚拟屏幕验证选屏和跨屏库存，不操作真实桌面窗口。

不接触玩家真实进度，不通过 Play 或启动独立程序代跑。涉及桌面和动作反馈时列出用户的操作步骤。

37 组规则覆盖工人和矿物的显示比例、翻滚距离、矿面与散矿命中、三边冒出、双墙攀爬、落地弹跳、逐点研究和拾取换装。`RandomVeins`、`OverlapVeins` 检查独立随机生成和同位命中，[MineGmTests.Verify](../../Assets/Editor/MineGmTests.cs) 检查四种开发指令。`SizeAndHits`、`ScaleDuringWork` 验证动态尺寸与在途库存，[MineAchievementTests.Verify](../../Assets/Editor/MineAchievementTests.cs) 核对成就和倍率事件。`PauseResearch`、`RestAfterWork`、`FallingImpact` 覆盖研究互斥、点击唤醒和落矿碰撞。[存档用例](../../Assets/Editor/MineSaveTests.cs) 另查员工研究、混合矿级、尺寸、旧档缺字段及各槽独立的车位。

`DragMiner`、`DragPorter` 检查长按中断工作、释放目标和混级货物掉落时保留各自矿级、落稳后重计寿命。`ReleaseWorker` 用三种身高核对两职低处放下、高处下落与摔晕恢复，并验证矿工贴边落地后水平走回。`MineWorkerTests.CheckDragPoses` 对照挣扎、自由下落、摔晕与落矿砸晕的骨骼和装备。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。
