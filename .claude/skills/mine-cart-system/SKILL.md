---
name: mine-cart-system
description: 调整或排查 ScreenMiner 矿车基地时使用。涵盖出洞与收货弹动、快速隐藏与恢复、计数器箭头、矿车和菜单角标沿底边拖动、局部穿透、面板跟随、分辨率适配、坐标存档和搬运目标同步。
watched_files:
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudEquipment.cs
  - Assets/Scripts/Mining/UI/MineHudAchievements.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Mining/MineWorld.cs
  - Assets/Scripts/Mining/MineWorldWorkers.cs
  - Assets/Scripts/Mining/UI/MineView.cs
  - Assets/Scripts/Mining/UI/MineChunkGraphic.cs
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
---

# 矿车拖动与坐标同步

## 输入和布局

[MineHud](../../../Assets/Scripts/Mining/UI/MineHud.cs) 挂在铺满 Overlay 画布的节点上。基地使用[独立矿车图](../mine-pixels-system/SKILL.md)，车斗居中，双轮贴底。车身和三个横杠组成的菜单角标都可点击或拖动。车身按 0.5 透明度阈值命中，轮间及矿石外的空白处不应拦截指针。

1. `OnBeginDrag` 只允许从车身或右上菜单角标左键移车。UGUI 超过拖动阈值后取消 `eligibleForClick`，保留发起拖动的指针编号与起始车位。
2. `OnDrag` 把按下点与当前点转换成画布局部坐标。横向位移除以可移动宽度，叠加起始车位后限制在 0～1。`SetCart` 只布置界面，用户拖动才触发 `CartMoved`，恢复位置时不重复派发。
3. `HitTest` 在拖动中保持命中。`OnEndDrag` 应用最后一段位移并释放捕获，失焦时清理指针。平时先检查可见面板、计数器箭头和角标，再按矿车实时矩形与精灵透明度判断。数字底板可穿透，拖动箭头只取消单击。[ScreenMine.Update](../../../Assets/Scripts/Mining/ScreenMine.cs) 汇总鼠标按下、HUD 和矿物命中，再调用 [DesktopOverlay.Interactive](../../../Assets/Scripts/Mining/DesktopOverlay.cs)。

4. `ScreenMine.OnPick` 先排除 HUD，矿场可见时才允许 `MineWorld.Press` 锁定工人。已拖起工人时，`OnRelease` 即使指针在车身上也要交给矿场。核对两种拖动不会互相触发。搬运工脱手的矿按 `CartGap` 避开车道，不计收入。
5. 局内 `ToggleMine` 与 `Menu` 共用 18×18 的 `BadgeSize`，左下角分别位于 `(center + 38, 0)` 和 `(center + 38, 54)`。拖动眼睛取消点击。单击眼睛或右键两个角标、车身不透明处，都经 `VisibilityRequested` 切换显隐。
6. 矿场隐藏时，从制作人名单开启庆祝可临时显示舞队。离开名单后应恢复原来的显隐状态。点击眼睛或右键车身时，先结束庆祝，再按原状态切换一次。

布局按画布逻辑单位计算。宽度为 W 时，车斗坐标为 `(64 + (W - 128) × cartPosition, 36)`。设置中的尺寸倍率仅用于工人和矿物，保留 `CartPosition`、车斗和菜单位置。矿车静止时宽 112、高 72，左右各保留 8。`SetCart` 将矿车底边中心放在地面，角标单独定位。`FollowCart` 分别约束计数器与跟车面板，含商店。菜单结构见 [mine-hud-system](../mine-hud-system/SKILL.md)。

[个人装备页](../../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 在左键单击未打盹的工人或长按拖起工人时打开。它与商店共用 `visible`，定位按工人位置和画布边界计算。将矿车移到屏幕另一端，检查装备页没有被移到车位。未研究和已研究肤色调节时，分别在 760×560 四角检查 `PlaceEquipment` 的开窗回弹与限位。原始身体满库存时，帽子和服装含默认款各十八格，身体含原始款共九格。与十档工具和 RGB 同时展开时，检查两排帽子、两排服装、一排身体的末格均可点击。换成 AI 身体后帽服区隐藏，提示行显示，核对画布四角缩短后的面板边界与命中范围一致。

从管理页进入商店，切换矿镐、手套、帽子、服装和解锁后的身体页，检查高度变化后面板仍跟车且页签可点击。两类工具均解锁十级时，九行商品面板高 403，底边距 150。商店宽 728。帽服页每排最多六件，面板随一至三排商品分别高 198、298、398，底边距仍为 150。在第七、十三款上架时检查新增一排后整张面板仍可命中，满架时第三排五件居中。研究身体替换后，第五页按四列两行居中排列八款身体，面板高 298，底边距 150。成就册宽 720，在画布两端复查跟车限位。矿车靠边时连买同款帽子、服装或身体，检查含千分位的九位数复购价和库存留在 112×96 卡片内，按钮不偏移。

派送成功时 `SelectEquipment` 收起个人页并复用 `PulseCart(true)`。`EquipmentDrop` 锁定发射时的相对车位，落点被拖动的车身覆盖时暂让到车旁，移开恢复。取装由指定员工完成，不产生收款。

## 车身弹动

- 面板围绕中心短暂弹出，`FollowCart` 从静止左边距加上轴心偏移定位。角标的三条横杠在 0.16 秒内折成关闭符号，18×18 的射线区域不变。快速开关或拖到最左、最右时核对角标及面板命中。
- `Readout` 以箭头中心为轴，收起需 0.12 秒，展开需 0.22 秒，中途反向从当前缩放继续。箭头根始终固定，`CountersExpanded` 在点击时立即切换，切换语言时直接恢复目标状态。

- 左键点击车身或菜单角标时，`ToggleMenu` 调用 `PulseCart(false)`，开关菜单都播放一次收货弹动。选档前没有计数器也能下压回弹。点击不调用 `ReceiveOre`，不刷新矿堆、不入账。拖动、右键和点击眼睛不触发菜单弹动。
- 矿场可见时，`WorkerLaunched` 经 `ScreenMine.LaunchWorker` 调用 `PulseCart(true)` 拉伸车身，`Collected` 经 `ReceiveOre` 调用 `PulseCart(false)` 下压车身。`ReceiveOre` 每个有收入的子步只刷新一次矿堆并弹动一次。过期消失没有收货、飘字或车身反馈。
- `MoveChunks` 汇集本步抵达的手动回抛和搬运投递。`RecordDeliveries` 按抵达时间、`Airborne` 原序号依次写入 `CartTiers`。下标对应七个固定位置，零表示空位。`nextCartSlot` 先指向下一个空位，满载后指向最早入车的矿块。同级替换也前进一格，其余矿块不动。隐藏时 `SetMineHidden` 只清空车斗图案，入车和结算照常，出洞与收货不再触发弹动。恢复时读取当前 `CartTiers`。`BuildHud` 换语言时保留显隐，返回选档时清空车斗。
- `AdvanceCart(dt)` 在每帧命中测试前更新。低帧率下复查拖动松手、面板跟随与点选帧率按钮，调帧不应触发移车。车底固定，0.08 秒到主形变，0.18 秒反弹，0.28 秒复原。连发从当前缩放继续，保持车斗坐标、角标、箭头和弹窗位置不变。
- 出洞时只读计数区快速降至 18% 不透明度，第 0.33 秒开始恢复，第 0.52 秒恢复完成。连续出洞可延长，收货不改变计时。核对收起计数器后出洞不会重新展开。
- [MineHudAchievements.ShowAchievement](../../../Assets/Scripts/Mining/UI/MineHudAchievements.cs) 先刷新成就册，再判断是否已有横幅在播。连续解锁时册内立即显示所有已达成项，未达成项保持纯黑奖杯。播放期间暂时隐藏 `stats`，计数器和箭头一起退出显示及命中。横幅的奖杯、文字和右侧矿物槽都允许穿透。`AdvanceAchievement` 在最后一条播完后恢复父节点，保留原来展开或折叠的状态。分别检查连续解锁、播放中切换语言及隐藏箭头处的点击穿透。

## 世界与存档联动

| 来源 | 处理方式 |
| --- | --- |
| `ScreenMine.MoveCart` | 启动阶段仅保留下一次新建的位置。统一列表中空档以当前车位新建，继续游戏读取档内车位，取消或确认删除不移车。游戏中调用 `world.MoveCart` 并标记待存档。调整分辨率时 `Resize` 将相同归一化位置应用到新尺寸。 |
| [MineWorld](../../../Assets/Scripts/Mining/MineWorld.cs) | `MoveCart` 和 `Layout` 更新 `CartX`，与 HUD 使用同一换算。`MoveCart` 给矿车左右各留 84 像素间隙，`GroundX` 在车位跨过某块矿时将它平移 168 像素，移回后复位。移动后仅标记新旧车位分界列刷新，`FrontAt` 在跨车位的分区左右两侧分别取前景。移车或调整倍率后，紧凑存储的隐藏矿块仍保留独立落点、前后顺序和淡出进度，移车操作本身保留预订。已抛出的矿块飞向实时车位，抵达后入账。 |
| [MineWorldWorkers](../../../Assets/Scripts/Mining/MineWorldWorkers.cs) | `Camp` 根据左右空位安排待机位置，`MovePorter` 依据当前车位跟随、转向和抛投。空手全场寻矿，带货时逐步复核补货目标。若目标距工人不再严格小于工人到 `CartX` 的距离，就释放预订，另找更近的矿或返程。走回待命点和追车期间按剩余距离确定朝向，帧尾子步很短时也要保持方向。 |
| [MineView](../../../Assets/Scripts/Mining/UI/MineView.cs) | 地面和空中各用一张 [MineChunkGraphic](../../../Assets/Scripts/Mining/UI/MineChunkGraphic.cs) 网格。移车递增 `GroundRevision` 与 `GroundLayoutRevision`，下一次绘制只重算分界列的前景，但要按当前车位重算所有地面顶点，未变的矿级复用 UV。空中层逐帧采样 `Airborne`。两层都不拦截射线。 |
| `MineView.CoinX` | 入账飘字上浮期间按实时车位更新横坐标。拖过屏幕中线时，飘字应移到矿车空位较宽的一侧，避开入口和计数器。 |
| [MineSaveBean](../../../Assets/Scripts/Bean/Game/MineSaveBean.cs) | `MineSaveQueue.Queue` 从 `world.CartPosition` 读取车位，未绑定矿场时沿用进度的 `cartPosition`。未售矿块只保留在当前矿场。提交快照后继续拖车，下一次保存应捕获新车位，已提交的快照保持不变。读档恢复该槽的位置，旧档缺字段时默认靠右。 |

从[设置页](../mine-settings-system/SKILL.md)切换显示器时，`RefreshDisplay` 只更新屏幕信息。实际窗口大小改变后由 `ScreenMine.Resize` 和 `OnRectTransformDimensionsChange` 重新定位。以画布宽度换算车位，保留原归一化值。切换到同分辨率的其他屏幕时也需核对指针命中，特别是副屏位于主屏左侧的情况。

## 研究与语言

- 拖动研究图时由 `MineResearchMap` 捕获指针，不能触发 `CartMoved`。拖出视口后释放，检查桌面恢复穿透。
- 将[研究树](../mine-talent-system/SKILL.md)分支摆到视口外，移车至左右两端后分别平移研究图。检查 `FollowCart` 只调整面板位置，研究图平移不改变 `CartPosition`。
- 切换语言时用 `SetCart` 回填归一化位置，`RestoreSettings` 恢复箭头和计数器。矿块落地弹跳只改变矿块姿态，到车时才触发收货弹动。

拖动车身经过休息或眩晕中的搬运工时，位置更新只影响投递目标和让出车位的散矿。持货者原地保留货物。点醒感叹号不参与 `HitTest`，移车本身也不触发唤醒。眩晕打断投掷前摇，复工按当前 `CartX` 追车。

## 开发版入口与矿点

- [GM 面板](../mine-gm-system/SKILL.md) 跟随矿车并保留屏幕边距。满编保留原员工，新增员工按队列出洞，移动车位后核对剩余员工的起点。
- [矿点生成](../mine-ore-system/SKILL.md) 在三边独立采样且可重叠，仍保留原来的基地和转角安全距离。散矿落点继续避开车身。

## 验证

检查最小逻辑尺寸 760×560 及宽屏两端的布局。由用户按 [项目规范](../../../CLAUDE.md) 手动 Play，分别拖动矿车和角标，确认按下点无跳变、松手无额外点击。再检查搬运途中移动基地、飞行中改车位、切换档位、缩放及失焦恢复。Windows 透明与穿透效果在独立程序中核对。
