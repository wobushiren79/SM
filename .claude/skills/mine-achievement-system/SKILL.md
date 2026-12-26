---
name: mine-achievement-system
description: 调整每档首次研究新矿的成就、矿车菜单进度、解锁提示和烟花，排查补级或读档重复庆祝时使用。
watched_files:
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/MineGm.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudAchievements.cs
  - Assets/Scripts/Mining/UI/MineFireworks.cs
  - Assets/Scripts/Mining/Art/MinePixels.cs
  - Assets/Editor/MineAchievementTests.cs
---

# 新矿成就维护

## 解锁条件与保存

1. [MineGame](../../../Assets/Scripts/Mining/MineGame.cs) 用最高矿级减一计算已获成就，矿级上限减一计算总数。煤矿是初始矿种，二至十级的铜矿、银矿、金矿、钻石矿、琥珀、翡翠、宝石、紫金、星辉各有一项成就。恢复旧档时沿用 [逐点矿级](../mine-talent-system/SKILL.md) 的迁移结果。
2. `Upgrade` 检查前置和余额，写入前比较目标与原最高级。`Pay` 统一扣费和刷新，通过 `Purchased` 提交本局快照。`Upgrade` 随后发出 `AchievementUnlocked(tier)`，无需等待写盘。单点补齐已有矿种不发奖。若将来允许矿级重置或增加其他类型成就，先设计独立的持久化进度和旧档迁移。
3. [ScreenMine](../../../Assets/Scripts/Mining/ScreenMine.cs) 按局订阅和解绑。`Celebrate` 转发到当前 HUD，换语言时 `ResumeAchievement` 接续原时间，返回选档时销毁原提示。继续该档不补发庆祝，确认删除后新建的档位不继承旧矿级和成就，其他档的成就不变。

## 界面与烟花

- 制作人名单开启庆祝后，`MineHud.DrawCelebration` 用另一张 `MineFireworks` 网格调用 `SampleDance`。工人集合后每拍左右轮放，小节首拍双发，第十六拍加发金色烟花。绽放点随名单位置避让，沿用特效开关。成就仍走车斗 `Sample`，两个时钟相互独立。

- 成就册沿用面板中心弹出，横幅仍使用左下停靠的 `Frame`。核对 `FollowCart` 在两端对齐两种轴心。横幅隐藏计数器期间，金币数字继续更新，新入账不启动翻币动画。

- [MineHudAchievements](../../../Assets/Scripts/Mining/UI/MineHudAchievements.cs) 在管理页同时显示进度数字和九个宝石槽。`RefreshProgress` 依已获数量从左至右显示 `Skin.Gem`，其余保留 `Skin.Socket`。首次打开成就册时创建 720×382 的三列九宫格，`Plate` 底板与 `Discovery` 内容分层。未解锁的卡片只显示居中的 32×32 纯黑奖杯，不使用各矿种轮廓，也不创建文字组件。
- 同一档内已获数量只增不减。`RefreshProgress` 只为新增的已达成卡片隐藏奖杯、绘制彩色矿物并创建文字。1087 使用 `{Name}` 填矿种，1088～1091 对应二至五级，1171～1175 对应六至十级，1092 为已解锁状态，未解锁不显示 1093。加新矿级时同步行数、文案映射、面板高度及图集。见 [本地化](../mine-text-system/SKILL.md)。
- [MinePixels](../../../Assets/Scripts/Mining/Art/MinePixels.cs) 的 `trophy` 使用 16×16 图标，矿物图标复用 `Chunk(tier)`。横幅在计数器位置停留 2.6 秒，连续发现按当前播放等级到最高矿级顺次展示，结束后恢复计数器原状态。`SetCart` 始终按车身中心定位横幅，矿堆变化不改变锚点，隐藏箭头时停用命中。
- [MineFireworks](../../../Assets/Scripts/Mining/UI/MineFireworks.cs) 需要 `CanvasRenderer`。`AdvanceCart` 逐帧按实际经过时间推进横幅和五次错峰绽放，手动调节目标帧率时保持原有时长，单个 UGUI 网格使用局部像素坐标。特效关闭仅隐藏烟花，横幅保持。两个图层均不拦截指针，不消耗世界随机数。

## 开发版批量解锁

[GM 预设](../mine-gm-system/SKILL.md) 将相关矿点一次升满。`Pay(0)` 返回后按矿级升序补发缺失的成就，`AdvanceAchievement` 根据已解锁的最高矿级接续提示。扩容后补齐同级不重播。

## 验证

- 庆祝期间检查 `ScreenMine.OnPick` 的命中顺序。成就册面板拦截按下，透过横幅与烟花左键单击工人仍可查看装备，打盹时只唤醒，长按仍可拖起。快速隐藏期间工人不接收输入。悬停矿级节点、研究商店或肤色、购买与拾取工具、帽子或服装后，核对最高矿级、奖杯数和横幅队列不变。
- 用自定义研究树核对矿级前置，首处矿点实际升至新矿级时才发出成就。只传存档构造 `MineGame` 的编辑态回归使用默认树。
- [MineAchievementTests.Verify](../../../Assets/Editor/MineAchievementTests.cs) 随 [规则回归](../mine-tests-system/SKILL.md) 运行，检查余额不足、逐点升级、扩容补齐、旧档继承、档位独立和倍率通知。
- 单独运行 `MineAchievementTests.Run()`，在隔离预览场景用内存档核对纯黑奖杯和空白文字区、首次解锁、重复打开、读档重建及接续横幅时 GM 批量解锁。解锁后的图标与三段文字应匹配矿级和当前语言。
- 手动 Play 从矿石等级 2 的第一处开始检查。悬停不触发庆祝。单击升级首处有新矿横幅，再单击补升同级只有研究动画。连升时留意顺序。切换中英文、关闭特效、拖动矿车至屏幕两端、收起计数器后复查，最后读档验证只恢复已达成状态。
