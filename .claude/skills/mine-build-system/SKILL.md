---
name: mine-build-system
description: 修改、检查或排查 ScreenMiner 的 Windows x64 打包窗口、开发和正式构建选项、场景依赖、输出目录及 ZIP 生成时使用。
watched_files:
  - Assets/Editor/MineBuildWindow.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
---

# Windows x64 打包工具维护

## 入口与用户操作

用户通过 Unity 菜单 `游戏/屏幕矿工/打包 Windows x64` 打开 [MineBuildWindow](../../../Assets/Editor/MineBuildWindow.cs)。游戏层编辑器工具放在 `Assets/Editor`。默认开发包，可选正式包，按需勾选 ZIP。遵循[打包偏好](../../memory/feedback_screenminer_development_build.md)，用户自行发起构建，日常改动不自动打包。

## 修改入口

- `Open` 只打开窗口。`CheckConfiguration` 和 `CheckScene` 只读检查编译及导入状态、Windows 模块及目标、[桌面配置](../mine-desktop-system/SKILL.md)、矿场数据、[启动场景](../../../Assets/Scenes/SampleScene.unity)及输出位置。打开的启动场景额外检查未保存改动、唯一激活的 `ScreenMine`、工人和相机绑定。关闭的场景只检查资源依赖。
- `Build` 由窗口按钮触发。使用单次 `BuildPlayerOptions` 固定 Windows x64 玩家和启动场景。开发包传 `BuildOptions.Development`，[ScreenMine.AlignPerformance](../../../Assets/Scripts/Mining/ScreenMine.cs) 在画布上复用 [MinePerformanceOverlay](../../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)，显示共享的性能采样数据。正式包不编入矿场性能条。保留项目级构建设置和帧率。
- `OutputRoot` 默认为项目下的 `Builds`，使用 `EditorPrefs` 按工程记住选择。`Destination` 使用版本类型和时间戳，同名文件、目录或 ZIP 存在时追加序号。不要清理历史目录。
- `BuildReport` 成功后核对开发标志、`ScreenMiner.exe` 与 `ScreenMiner_Data`。`Archive` 保留运行文件的目录结构，跳过 Unity 标记的调试目录，临时文件写完后才改名。压缩失败时保留完整程序。

## 开发包帧率

[MinePerformanceOverlay](../../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs) 按实际经过的时间和 `Time.frameCount` 差值计算一秒平均 FPS。CPU、GPU 和内存沿用框架采样，画布停用时释放 `PerformanceUtil`。

开发包和正式包共用[本机目标帧率](../mine-desktop-system/SKILL.md)，正式包排除性能行。用户在开发包调整设置页档位后，查看左侧带橙色竖条的性能行，用 FPS 核对实际表现，再重启检查本机选择。打包工具本身不修改运行时档位或项目设置。

## 开发包 GM

[GM 维护说明](../mine-gm-system/SKILL.md) 列出菜单与测试指令。开发包使用 `DEVELOPMENT_BUILD`，编辑器另有 `UNITY_EDITOR`。正式版不编入 GM 入口与方法。切换构建类型时检查说明与编译条件一致，窗口不会自行执行测试指令。

## 验证

1. 检查编辑器脚本编译，调用 `string message; bool ok = MineBuildWindow.CheckConfiguration(out message);`。检查不创建目录、不保存场景、不切换构建平台。检查通过不代表实际写入或打包成功。
2. 核对输出路径防护、历史版本重名时的序号、开发与正式标志、取消与失败反馈。按[项目规范](../../../CLAUDE.md)由用户自行打包、解压和运行，检查性能浮层、桌面透明和矿车交互。

相关文档见[编辑器扩展](../editor-extension-system/SKILL.md)和[矿场会话](../mine-session-system/SKILL.md)。
