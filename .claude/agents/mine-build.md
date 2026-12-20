---
name: mine-build
description: 维护屏幕矿工的 Unity Windows x64 打包窗口、开发包性能浮层选项、场景检查、输出防覆盖与 ZIP 分发。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-build-system
watched_files:
  - Assets/Editor/MineBuildWindow.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
---

# 屏幕矿工打包窗口

先读 [mine-build-system](../skills/mine-build-system/SKILL.md) 和[用户打包偏好](../memory/feedback_screenminer_development_build.md)。由用户在 Unity 菜单 `游戏/屏幕矿工/打包 Windows x64` 手动构建。日常开发与验证不自动出包。核对[游戏层性能条](../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)仅在编辑器或开发包编入。

- 从 [MineBuildWindow](../../Assets/Editor/MineBuildWindow.cs) 定位菜单、配置检查、输出路径与构建结果。保留开发包默认值和正式包选项。
- 检查时调用 `MineBuildWindow.CheckConfiguration(out string message)`。不得借检查触发打包、保存场景或改写项目设置。
- 核对[矿场入口](mine-session.md)和[桌面窗口](mine-desktop.md)需要的场景绑定、开发包性能浮层、窗口模式及 Direct3D 11 设置。
- 开发包右上角的深紫色性能条显示实际平均 FPS。正式包同样支持设置页的手动帧率选择，性能浮层仅在编辑器和开发包编入。

按[项目规范](../../CLAUDE.md)说明检查范围，区分配置检查与用户实际出包结果。

对照 [GM](mine-gm.md) 核对两种构建提示。编辑器与开发包显示 GM，正式版编译时排除入口和指令。
