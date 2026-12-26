---
name: mine-desktop
description: 处理 Windows 多显示器切换、热插拔、MSAA 抗锯齿、色键透明与前景发白、置顶、鼠标穿透、工作区缩放、失焦、矿场输入命中和本机固定帧率。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-desktop-system
watched_files:
  - Assets/Scripts/Mining/DesktopOverlay.cs
  - Assets/Scripts/Mining/DesktopDisplays.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
  - Assets/Editor/MineRenderTests.cs
---

# 桌面窗口与鼠标输入

先读 [mine-desktop-system](../skills/mine-desktop-system/SKILL.md)，从 [DesktopOverlay.cs](../../Assets/Scripts/Mining/DesktopOverlay.cs) 开始定位。

定位桌面覆盖层与输入派发的边界，先区分 Windows 独立版窗口问题和 Unity 画布坐标问题。保持编辑器普通背景与其他进程窗口不受影响。

切屏时先查 [DesktopDisplays.cs](../../Assets/Scripts/Mining/DesktopDisplays.cs) 的设备选择与带符号工作区，再查窗口放置、屏幕偏好和断开回退。切屏只迁移本进程窗口，保留当前矿场和本局存档队列。设置按钮与状态回填归 [mine-settings](mine-settings.md)。

矿车拖拽归 [mine-cart](mine-cart.md)，矿石点击归 [mine-ore](mine-ore.md)。[工人](mine-workers.md)悬停通过 `MineWorld.HitTest` 关闭穿透。长按后拖过空白处应持续跟随，松手或失焦后恢复按位置命中。启动阶段检查三槽列表、行内删除和删除确认页各自的命中范围。车身弹动或收货后按车身和矿堆的实时轮廓命中，收起计数器时保留箭头的独立点击区。

`InputActionUIEnum.RightClick` 经 `OnRightClick` 交给 `MineHud.HandleRightClick`，右键基地切换显隐。左键单击可见工人查看装备，打盹时只唤醒。矿场隐藏时跳过 `MineWorld.HitTest` 和 `Press`，保留基地与菜单的命中。装备页和商店同样参与 HUD 命中，按下时优先拦截背后目标。验证四个角落、左键点醒和查看眩晕工人、拖起松手与调整窗口大小后的显示范围。调节 RGB 至纯黑时，核对工人与色样仍可见。

研究树通过框架滚轮事件缩放。悬停详情不拦截节点单击，拖出视口后松手不购买。基地抛出的装备图标只用于显示，不扩大桌面拦截区域。

制作人名单开启庆祝后，`ScreenMine` 取消矿场手势，保留 HUD 命中，舞队与烟花均可穿透。

[研究树](mine-talent.md)使用图内坐标，切换显示器时沿用本局布局。检查视口外的节点和连线不会扩大桌面拦截区域。

[成就](mine-achievement.md) 横幅及烟花允许穿透，横幅占用计数器位置时隐藏并停用箭头。拖动大小滑杆后核对矿物和休息员工的命中。

目标帧率由玩家在设置页选择，所有矿场共用本机偏好。检查 `ScreenMine.Awake` 初始化和 `DesktopOverlay.Dispose` 还原，透明窗口启动失败仅恢复窗口。菜单、失焦、挂机和最小化不调整目标帧率。

抗锯齿按本机 `ScreenMiner.MSAA` 选择关、2×、4×、8×，默认关。核对 `InitializeAntiAliasing` 的支持上限、主相机开关和临时 URP 副本，关闭或退出恢复原管线。Windows 独立版所有档位保持不透明黑底和纯黑色键。切换倍率不改窗口样式，避免桌面颜色叠加到 UI 和角色。用 `-screenminer-reset-msaa` 启动一次可重置抗锯齿偏好。检查切屏、点击区域和空白穿透。

开发包的[性能浮层](../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)显示实际平均 FPS，深紫底板和橙色竖条都不参与命中。用 [MineRenderTests.Run()](../../Assets/Editor/MineRenderTests.cs) 核对帧率、抗锯齿降档、离屏斜边和色键底上的前景颜色。桌面合成最终效果由用户在独立版核对。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。
