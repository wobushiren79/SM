---
name: mine-tests
description: 新增或运行矿场编辑态回归测试，排查帧率与抗锯齿档位、离屏透明度、悬停研究、商店、工具与帽子拾取换装、肤色、侧墙上下攀爬、散矿随机重叠、落地弹跳、员工出场、拾取回抛、重复投递、收益、丢档和挂机模拟异常。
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

维护九个独立的编辑态入口。[MineAchievementTests.Run](../../Assets/Editor/MineAchievementTests.cs) 核对未解锁时只显示统一的纯黑奖杯，以及解锁、重开和读档后的图文。规则使用内存模型和生产成长表，用全量倒序扫描对照按列拾取结果，存档使用临时目录验证真实序列化路径。另在隔离预览中用 [MineChunkGraphicTests](../../Assets/Editor/MineChunkGraphicTests.cs) 核对百处矿点和耐久条合批、离屏图集、落点与矿级缓存、移车重排、散矿淡出与复用、层级及各帧率下的拾取交付，用 [MineSparkGraphicTests](../../Assets/Editor/MineSparkGraphicTests.cs) 核对 GPU 碎屑、精简网格及资源释放，用 [MineWorkerTests](../../Assets/Editor/MineWorkerTests.cs) 核对满编网格、角色分组与独立图的逐帧姿势、图的释放和装备实例化像素。

[MineResearchLayoutTests.Run](../../Assets/Editor/MineResearchLayoutTests.cs) 在内存中更换入口、坐标和前置，检查购买、环路、旧档和界面折线，不覆盖项目研究树资源。

`PersonalTools` 检查两名矿工伤害和手套降档，`ReleaseWorker` 复核右键与拖起只打开一次。`EquipmentPickup` 同时给墙上矿工和带货搬运工发货，核对车斗抛出、库存预留、落地后前往拾取、换装提交与复工。`CheckHatPickup` 验证跨职业预留、拖放和摔晕后继续取帽、GM 只撤回在途工具、帽子不影响运量及换回职业帽后返还库存。

`MineResearchTests.CheckShop` 从隐藏商店入口开始，验证开店后十款外观、空工具架、研究上架、复购价刷新和连点时的余额门槛。检查个人页只显示实穿和可领取的装备，`FinishDelivery` 推进真实派送直到完成，再核对换回自带装备、员工隔离、松手位置和四角限位。`CheckSkin` 验证肤色区默认隐藏、研究解锁、RGB 回填及重置。

`MineSaveTests.CheckShopPrices` 逐件买满每档工具和每款帽子，核对报价、余额与提交次数。`MineSaveTests.CheckEquipment` 验证工具库存、报价与个人穿戴快照，`MineSaveTests.CheckHats` 验证十款帽子购买、跨职业占用、在途保存与异常库存修复，`CheckSkinMigration` 校验旧八色。`MineWorkerTests.CheckToolIcons` 检查十件工具、两顶职业帽和十款商店帽的投影、复用与释放。`MineWorkerTests.CheckHats` 检查同款网格与材质、翻滚防穿地和恢复职业帽，`CheckAppearance` 对照普通和停工时的个人 RGB。 `CheckPickupPose` 对比矿工、空手和抱矿搬运工朝左右两侧俯身拾取时的脚底、握点、货物与起身复位。

`MineResearchTests.CheckVisibility` 核对基地眼睛的尺寸、车位、右键与拖动。`MineChunkGraphicTests.VerifyVisibility` 核对隐藏期间交付、恢复后的地面与空中网格及过期飘字。

`MineResearchTests.CheckMotion` 在 760×560 画布中定时采样面板、按钮、折叠计数器和金币，核对快速重开、禁用复位与热区不漂移。

[MineRenderTests](../../Assets/Editor/MineRenderTests.cs) 检查帧率和抗锯齿档位、默认值、非法值回退与采样上限。逐档对照透明底斜边覆盖率，并在实际色键底色上检查装备和默认 UI 材质的实色区域与 1× 一致、边缘有中间色。记录实际采样数、半覆盖像素数量或跳过原因。测试不访问本机偏好，不改动真实帧率、质量资产或桌面窗口。

[MineResearchTests](../../Assets/Editor/MineResearchTests.cs) 在独立预览场景创建研究面板。`CheckPopup` 检查视口四角的悬停详情、缩放和射线穿透。`Verify` 用内存金币检查单击购买、松手前取消、逐点连买和视口跟随。入账时核对跨价位、按住不误购、解锁动画、折叠计数器、招募、设置和 GM。`CheckSaveRow` 核对基地主页的三项存档操作同排、设置页无重复入口、各按钮只发出一次对应请求。`CheckPanels` 检查返回主页的保存提示和关窗重开后的采矿说明，并用模拟设备上限核对抗锯齿按钮的禁用、恢复、回填及请求次数。真实滚轮、拖动、失焦与悬停手感仍需用户手动 Play。

研究三态用 `CheckGray` 检查图标与金币切片，用 `Painted` 采样实际画布网格。覆盖达标只闪一次、按住时入账、前置折线流光、矿点补齐盖章与关闭特效立即解锁。

`MineWorkerTests.CheckDepth` 让满编工人站在同一点，检查三种尺寸下各自的身体、装备与标记前后分离。`MineChunkGraphicTests.VerifyCart` 连续回抛十块矿，逐次核对七个位置的像素、同级替换后的先后和清空后的图集。`VerifyVeins` 检查只有人数变化时的矿面位置。

`FillGloves` 检查手动和搬运交付填满车斗后按抵达顺序原位替换。`CheckPorterSearch` 用原前景倒序全扫作为基准，对照分区寻矿的对象、等距先后、严格 42 像素边界及释放后的再预订。

`CompactStock` 覆盖大量局内独立矿块、同列双侧前景与隐藏预订。`GroundExpiry`、`ReservedExpiry` 和 `HiddenExpiry` 检查落稳后 60 秒到期、1 秒淡出、预订保护与遮挡重排。`IdleHour` 对照 `StockCount`、独立清点、过期量和入账。`MineSaveTests` 用阻塞首笔写入的方式核对快照隔离和连续提交，并验证后台预览失效、旧档忽略未售矿、失败重试、备份恢复与离场等待。比较空场和 10 万未售矿的实际存档，再验证合成旧档中位于大数组后的字段和原档备份。

`GroundStride` 按模型接地距离验证矿工、搬运工空手和抱矿的地面相位，`CheckPorterHeading` 用波动帧时长检查左右两向行走时的任务、动作和朝向。`DescendWalls` 检查三种尺寸和两档移速下的双墙往返。`CheckWallStride` 测同组工人步行时支撑手脚是否滑动，`CheckWallRest` 检查落镐和回墙的真实骨架位置。`CheckWakeMark` 检查点醒后单个感叹号的弹起、顶边位置、收起和停工替换。`CheckCeilingRopes` 检查仰挖和打盹时双绳的腰部挂点、固定顶锚与拖起后的显隐。`CheckDeleteSlot` 验证删除与重建仅影响选中槽。

员工出场用 `LaunchCrew` 核对排队、抛出、翻滚、起身和接单顺序。测量工作移速或搬运预订前用 `WaitForCrew` 等待出场结束。

用 `DeliverByClick` 跟踪最前方的地面或空中矿块，检查点击后立即释放预订，飞向车斗期间仍算库存，抵达后只入账一次。`ClearCounters` 负责地面回抛时的计数器避让。

散矿落点用 `ScatterSides` 检查同批及跨批随机重叠。`FreeDropLayout` 核对已占位置、缩放、移车、遮挡和可见层级。`RestartEmpty` 检查局内库存不会跨局继承。`CarryAndThrow` 用同位异级矿验证人工抢收和自动搬运各结算一块。精确预设多个落点用 `PlaceGroundForTest`，随后刷新 `Surface()`。

多屏规则测试位于 `MineRulesTests.SwitchDisplays`，使用虚拟屏幕验证选屏和跨屏库存，不操作真实桌面窗口。

不接触玩家真实进度，不通过 Play 或启动独立程序代跑。涉及桌面和动作反馈时列出用户的操作步骤。

37 组规则覆盖工人和矿物的显示比例、翻滚距离、矿面与散矿命中、三边冒出、双墙攀爬、落地弹跳、逐点研究和拾取换装。`RandomVeins`、`OverlapVeins` 检查独立随机生成和同位命中，[MineGmTests.Verify](../../Assets/Editor/MineGmTests.cs) 检查四种开发指令。`SizeAndHits`、`ScaleDuringWork` 验证动态尺寸与在途库存，[MineAchievementTests.Verify](../../Assets/Editor/MineAchievementTests.cs) 核对成就和倍率事件。`PauseResearch`、`RestAfterWork`、`FallingImpact` 覆盖研究互斥、点击唤醒和落矿碰撞。[存档用例](../../Assets/Editor/MineSaveTests.cs) 另查员工研究、混合矿级、尺寸、旧档缺字段及各槽独立的车位。

`DragMiner`、`DragPorter` 检查长按中断工作、释放目标和手持矿落稳后重计寿命。`ReleaseWorker` 用三种身高核对两职低处放下、高处下落与摔晕恢复，并验证矿工贴边落地后水平走回。`MineWorkerTests.CheckDragPoses` 对照挣扎、自由下落、摔晕与落矿砸晕的骨骼和装备。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。
