---
name: mine-desktop
description: 处理 Windows 多显示器切换、热插拔、透明窗口、置顶、鼠标穿透、工作区缩放、失焦及矿场输入命中。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-desktop-system
watched_files:
  - Assets/Scripts/Mining/DesktopOverlay.cs
  - Assets/Scripts/Mining/DesktopDisplays.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
---

# 桌面窗口与鼠标输入

先读 [mine-desktop-system](../skills/mine-desktop-system/SKILL.md)，从 [DesktopOverlay.cs](../../Assets/Scripts/Mining/DesktopOverlay.cs) 开始定位。

定位桌面覆盖层与输入派发的边界，先区分 Windows 独立版窗口问题和 Unity 画布坐标问题。保持编辑器普通背景与其他进程窗口不受影响。

切屏时先查 [DesktopDisplays.cs](../../Assets/Scripts/Mining/DesktopDisplays.cs) 的设备选择与带符号工作区，再查窗口放置、屏幕偏好和断开回退。切屏只迁移本进程窗口，保留当前矿场和本局存档队列。设置按钮与状态回填归 [mine-settings](mine-settings.md)。

矿车拖拽归 [mine-cart](mine-cart.md)，矿石点击归 [mine-ore](mine-ore.md)。检查拖动中、释放后和窗口失焦时的命中行为。车身弹动后按当前轮廓命中，收起计数器时保留箭头的独立点击区。

研究树通过框架滚轮事件缩放。核对指针在图内、图外以及拖出视口时的穿透状态，避免影响桌面应用。

[成就](mine-achievement.md) 横幅及烟花允许穿透，横幅占用计数器位置时隐藏并停用箭头。拖动大小滑杆后核对矿物和休息员工的命中。

开发包的[性能浮层](../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)只显示采样结果。核对鼠标停在性能行上时，穿透状态由下方的实际交互目标决定。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。
