---
name: mine-desktop-system
description: 修改 Windows 多屏切换、屏幕偏好、热插拔、透明窗口、置顶、鼠标穿透、工作区、矿场输入命中及固定目标帧率时使用。
watched_files:
  - Assets/Scripts/Mining/DesktopOverlay.cs
  - Assets/Scripts/Mining/DesktopDisplays.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
  - Assets/Editor/MineRenderTests.cs
---

# 桌面窗口与鼠标输入维护

## 源码与数据

[DesktopOverlay.cs](../../../Assets/Scripts/Mining/DesktopOverlay.cs) · [ScreenMine.cs](../../../Assets/Scripts/Mining/ScreenMine.cs)

## 选择显示器

- [DesktopDisplays.Read](../../../Assets/Scripts/Mining/DesktopDisplays.cs) 调用 EnumDisplayMonitors 和 GetMonitorInfoW，按设备编号排序，相同区域的镜像屏只保留一个。Bounds 用于显示整屏分辨率，Work 用于窗口定位。保留主屏左侧和上方的负坐标。
- `DesktopDisplays.Select` 首次按窗口所在屏定位，之后按本机 PlayerPrefs 的 `ScreenMiner.DesktopDisplay` 设备名恢复。目标丢失时回到主屏。仅在成功手动切换后写偏好，不把瞬时句柄或列表下标写入矿场存档。
- `MineHud.SwitchDisplayRequested` 调用 `DesktopOverlay.SwitchDisplay`，按序循环并用 SetWindowPos 移动当前窗口。`Aligned` 比较四条边。跨 DPI 时可再次校正，失败时保留原屏并允许重试。
- `Open` 通过 GTask 每两秒复查连接与工作区，跳过最小化状态。屏幕信息变动经 `DisplayChanged` 回填设置。`ScreenMine.Update` 用实际渲染尺寸驱动 Resize。不要切换系统主屏、重建矿场或移动编辑器。

## 修改步骤

1. `DesktopOverlay.Open` 只在 Windows 独立版调整本进程窗口。等待窗口建立，核对进程和显示器工作区，保存样式与边界，按纯黑色键透明并置顶，失败时复原。
2. `ScreenMine.Resize` 将画布缩放、正交相机和矿场宽高一起更新，逻辑坐标以左下角为原点。`Pointer` 将桌面指针换算为客户区坐标。
3. 启动阶段由当前可见的选档页或确认页拦截点击，切换后不保留上一页的命中范围。`Interactive` 根据按下、研究图拖动、`MineHud.HitTest` 和 `MineWorld.Pointer(point, false)` 控制穿透。`BindInput` 使用框架 Click、Point、ScrollWheel、ESC，实际按下在 `OnPick` 中派发一次。
4. 保持 `Dispose` 恢复窗口。调整呈现设置时核对 Windows 窗口模式、后台运行和 D3D11，避免界面出现会被色键滤掉的纯黑色块。

## 本机目标帧率

- `ScreenMine.Awake` 调用 `InitializeFrameRate`。运行时保存原始垂直同步和目标帧率，关闭垂直同步，并从 `PlayerPrefs` 的 `ScreenMiner.FrameRate` 读取目标。缺失或无效时使用 60 帧。编辑器只有进入 Play 后才应用。
- 设置页按只读列表 `DesktopOverlay.FrameRates` 展示 15、20、30、45、60、120 六档。`ScreenMine.ChangeFrameRate` 调用 `SetFrameRate`，变更时立即更新 `Application.targetFrameRate` 并保存偏好。重建 HUD 时按 `FrameRate` 回填。切换进度、失焦和挂机均保留玩家的选择。
- 帧率设置不依赖窗口句柄。透明模式失败只调用 `RestoreWindow`。离开场景时由 `Dispose` 恢复进入前的帧率与垂直同步，保留下次启动用的本机偏好。

## 研究地图输入

- `BindInput` 将 `InputActionUIEnum.ScrollWheel` 绑定至 `InputSystemUIInputModule.scrollWheel`，`OnDestroy` 释放引用。滚轮仅在研究视口内交给 `MineResearchMap.OnScroll`。
- `ResearchDragging` 期间维持交互，释放或失焦后重新按位置测试穿透。验证节点和空白都能拖动，拖动结束不能购买或移动矿车。

## 动态大小与成就

- 大小设置不改变桌面坐标转换，矿物和休息命中使用当前世界尺寸。在 50%、150% 和跨屏后检查侧边、顶边、落矿和叫醒。
- [开发包性能浮层](../../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs) 的 `OnGUI` 只绘制数据。不要把性能行的矩形加入 `MineHud.HitTest` 或作为 `DesktopOverlay.Interactive` 的触发条件。切换不同分辨率后，检查浮层避开顶部矿点，空白处可点到桌面，休息中的工人或矿物仍按原规则命中。
- 烟花和横幅没有射线目标，`HitTest` 只处理层级中活跃的计数箭头。庆祝期间仍可移动基地及操作研究。

## 验证

- 编辑器检查缩放后矿点和按钮对齐。空白处、透明边缘与只读计数器应允许桌面交互。箭头无论展开或收起都单独命中，车身以 `AdvanceCart` 更新后的矩形为准。出洞、矿块回抛途中切屏应保持相位，车斗继续接收货物。密集散矿跨屏重排后，复查矿车两侧的悬停与点击命中都和前景矿块一致。
- 执行 `MineRulesTests.Run()` 验证选屏顺序、断开回退与切屏后的矿块拾取。Windows 编辑器可只读枚举，真实窗口迁移由用户在独立版手动检查。
- [MineRenderTests.Run()](../../../Assets/Editor/MineRenderTests.cs) 只校验六档顺序、默认值和非法偏好回退。开发版切换档位后对照性能行的 FPS，检查切屏、切档及重启后设置页选中值，实际帧率受设备负载和系统调度影响。
- 请用户在独立版手动核对任务栏可见、拖动不丢失、失焦后重新点中与退出恢复。

配套流程见 [mine-cart-system](../mine-cart-system/SKILL.md)、[mine-session-system](../mine-session-system/SKILL.md)、[mine-ore-system](../mine-ore-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
