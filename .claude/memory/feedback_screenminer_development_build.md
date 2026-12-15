---
name: feedback-screenminer-development-build
description: ScreenMiner 由用户自行打包，默认开发包显示游戏层性能条
metadata:
  type: feedback
---

用户今后自行打包。日常开发、修复和验证结束后不自动构建或压缩游戏。除非用户当次明确要求代为打包，否则只做必要的编译和配置检查。

Unity 菜单 `游戏/屏幕矿工/打包 Windows x64` 打开[打包窗口](../skills/mine-build-system/SKILL.md)。默认开发包，`ScreenMine.AlignPerformance` 在编辑器和开发包中复用画布上的 [MinePerformanceOverlay](../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)，由游戏层控制避让、配色和帧率显示。CPU、GPU 和内存数据沿用框架 `PerformanceUtil`，矿场不创建 `FPSHandler`。正式包和 ZIP 可按需选择。
