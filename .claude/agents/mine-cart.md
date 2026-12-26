---
name: mine-cart
description: ScreenMiner 矿车基地的底边拖动、出洞和收货弹动、右键和眼睛按钮快速显隐、计数箭头、弹窗跟随、桌面命中和矿场位置同步。排查拖动误点、跨分辨率偏移、搬运目标或入车飘字错位。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-cart-system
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

# 矿车位置与桌面交互

先读 [mine-cart-system](../skills/mine-cart-system/SKILL.md)。从 [MineHud](../../Assets/Scripts/Mining/UI/MineHud.cs) 检查手势与布局，从 [ScreenMine](../../Assets/Scripts/Mining/ScreenMine.cs) 跟踪 `CartMoved` 到 [MineWorld.MoveCart](../../Assets/Scripts/Mining/MineWorld.cs)。

- [基地矿车](mine-pixels.md)从空车开始，按抵达顺序填满七个固定位置。满载后，新矿在原位替换最早入车的那一块。切换语言保留位置和替换顺序。车身和右上菜单角标都能拖动，轮间空隙和车身外侧允许穿透。拖动期间保持捕获，释放后不能误开菜单。启动菜单、计数器和经营面板独立限制在屏幕内，菜单内容另查 [mine-hud](mine-hud.md)。
- 局内右下角的眼睛与菜单角标同为 18×18。单击眼睛或右键车身、任一角标切换显隐。拖动眼睛取消单击，不移车。隐藏时车斗留空，恢复时显示最新的 `CartTiers`。
- 在已隐藏的矿场开启制作人庆祝可临时看到工人。离开名单后恢复原来的显隐状态，操作眼睛或右键切换时先结束庆祝。
- 按下先判断矿车与菜单，未命中才能长按工人。从矿场拖人到车身上松手时，仍由矿场处理放下。拖起搬运工掉出的矿避开车道，不触发收货。
- [商店与个人装备](../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 共用面板命中逻辑。商店跟随矿车，切页或第七、十三套帽服上架增加一排时，面板底边距保持 150。研究身体替换后显示第五个页签，八款身体按四列两行排列，面板高 298。外观卡片的报价栏加宽后仍沿用原按钮和面板尺寸。同款涨价只刷新金额和购买状态，检查复购时面板与按钮仍在原位，十七套满架时三行分别为六、六、五件，末行居中。左键单击未打盹的工人时，个人装备页从工人位置打开，移车时保留在画布内的原位置。原始身体满库存时，检查帽服各十八格、身体九格和 RGB 同时展开后仍按工人坐标限位。换成 AI 身体后隐藏帽服区，重新检查缩短后的面板命中。商店和调色区未解锁时隐藏。点击换装成功会关窗并调用 `PulseCart(true)`，从当前车斗抛出装备，标记与落点均不属于矿石。
- 左键点击车身或菜单角标时，`ToggleMenu` 复用收货的 `PulseCart(false)` 下压回弹，选档前也有效。拖车、右键和眼睛按钮不触发该动画。`AdvanceCart` 同步推进面板、菜单角标和计数器，命中按当前面板与车身轮廓判断。角标和箭头只动内部图形，保留独立热区，拖动箭头不移车。
- [成就提示](../../Assets/Scripts/Mining/UI/MineHudAchievements.cs) 播放期间隐藏计数器和箭头，提示全部播完后恢复原折叠状态。隐藏期间箭头不参与桌面命中。连续解锁时管理页的九颗宝石和三列成就册立即更新，矿车上方的横幅仍逐条播放。
- 点击「开始游戏」进入三槽，空槽沿用菜单车位，确认删除不移动基地。游戏内位置随档位保存，读档时按原车位出发，未入车的矿块不继承也不计价。工人与矿物使用各槽位保存的倍率，100% 对应原始尺寸的 4/5，车斗、角标与菜单保持原尺寸。搬运工、矿块落点、抛掷和入车金币提示都以当前车位为准。
- `CartX` 由 `MoveCart` 和 `Layout` 更新。拖车只让新旧分界列的前景失效，所有列的实际横坐标仍按当前车位计算。移车时检查 `GroundRevision` 和 `GroundLayoutRevision` 是否一同递增并触发 [MineView](../../Assets/Scripts/Mining/UI/MineView.cs) 更新地面网格。拖车跨过密集散矿再移回，核对落点、遮挡顺序、搬运预订和淡出进度。消失的矿块不触发收货弹动或飘字。空中矿块逐帧更新，金币飘字在上浮期间也应跟随车位。
- [切换屏幕](mine-settings.md) 时保留归一化车位。工作区尺寸改变后核对 `Resize`、`SetCart` 和设置页命中区域。

[研究树](mine-talent.md)的节点坐标只用于研究面板内的图层。拖动矿车应带动整个面板，保持节点间距。

核对研究区拖动与移车各自独立，切换语言后车位、计数器展开状态与当前矿场不变。

- 验证左端、中点、右端、窗口尺寸变化及重新读档。按 [项目规范](../../CLAUDE.md) 请用户手动 Play 检查实际拖动和桌面穿透。

拖动车位不会唤醒休息者或解除眩晕，复工后按最新车位返程。带货时，若移车使预订矿与车等距或更远，`MovePorter` 释放预订，重新寻找更近的矿或返程。搬运工追车途中按剩余距离确定朝向，帧时长波动不应导致反复转身。员工身体唤醒命中在 HUD 命中之后，点醒时出现的感叹号不拦截拖车。

[开发包 GM 面板](mine-gm.md) 沿用车位跟随和命中。矿点允许重叠，生成时仍保留基地和计数器区域。满编后新员工依次从实时车位出洞。
