---
name: mine-desktop-system
description: 修改 Windows 多屏切换、屏幕偏好、热插拔、MSAA 抗锯齿、色键透明与前景发白、置顶、鼠标穿透、工作区、矿场输入命中及固定目标帧率时使用。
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

1. `DesktopOverlay.Open` 只在 Windows 独立版调整本进程窗口。等待窗口建立，核对进程和显示器工作区，保存样式与边界，启用纯黑色键后置顶。放置或色键失败时复原。
2. `ScreenMine.Resize` 将画布缩放、正交相机和矿场宽高一起更新，逻辑坐标以左下角为原点。`Pointer` 将桌面指针换算为客户区坐标。
3. 启动阶段由当前可见的选档页或确认页拦截点击，切换后不保留上一页的命中范围。`Interactive` 根据按下、研究图拖动、`MineHud.HitTest` 和 `MineWorld.HitTest` 控制穿透。矿场命中包含可查看的工人和可点的矿物。`MineView.DrawDelivery` 的装备图标关闭射线，`MineWorld.HitTest` 不将其当作可拾取矿块。
4. 保持 `Dispose` 恢复窗口。调整呈现设置时核对 Windows 窗口模式、后台运行和 D3D11，避免界面出现会被色键滤掉的纯黑色块。个人调色可存纯黑。`WorkerRig.DisplaySkin` 仅对模型和色样提亮近黑色，通道数字和存档不改写。

## 工人单击和长按

- `BindInput` 复用框架 Click、RightClick、Point、ScrollWheel、ESC。`Click.performed` 进入 `OnPick`，先排除 HUD，再把按下位置传入 `MineWorld.Press`。仅 `HasPress` 成立时，在 `Update` 中按当前指针位置调用 `Hold`。按下、跟随、松开均以屏幕坐标除以 `canvas.scaleFactor`。
- `Click.canceled` 进入 `OnRelease`，用松手事件的位置和时间完成 `Release`。即便低帧率下两次事件同帧派发，按住时长也按事件时间差计算。失焦、设备重置、挂起、停用时调用 `CancelPress`，丢弃待定短按并放下已拖起的工人。

- `RightClick.performed` 调用 `OnRightClick`，左键按住时忽略。`MineHud.HandleRightClick` 在拖动、面板和计数箭头处拦截，车身不透明处或两个角标触发显隐。右键点击工人不再开窗。左键单击打盹的工人只唤醒，单击其他工人或长按拖起时由 `WorkerInspected` 打开装备页，`WorkerDragged` 跟随最后一次位置。
- 隐藏时 `OnPick` 跳过 `Press`，`Update` 跳过 `MineWorld.HitTest`。检查旧矿点和工人位置可穿透，眼睛和空车仍能恢复显示，轮间透明区不切换。
- 打开制作人名单的庆祝开关时取消已有矿场手势，表演期间跳过 `Press` 和 `MineWorld.HitTest`。核对工人与烟花不拦截桌面点击，矿车和名单仍可操作。

## 本机目标帧率

- `ScreenMine.Awake` 调用 `InitializeFrameRate`。运行时保存原始垂直同步和目标帧率，关闭垂直同步，并从 `PlayerPrefs` 的 `ScreenMiner.FrameRate` 读取目标。缺失或无效时使用 60 帧。编辑器只有进入 Play 后才应用。
- 设置页按只读列表 `DesktopOverlay.FrameRates` 展示 15、20、30、45、60、120 六档。`ScreenMine.ChangeFrameRate` 调用 `SetFrameRate`，变更时立即更新 `Application.targetFrameRate` 并保存偏好。重建 HUD 时按 `FrameRate` 回填。切换进度、失焦和挂机均保留玩家的选择。
- 帧率设置不依赖窗口句柄或透明模式。离开场景时由 `Dispose` 恢复进入前的帧率与垂直同步，保留下次启动用的本机偏好。

## 抗锯齿与桌面合成

- `InitializeAntiAliasing` 读取本机 `ScreenMiner.MSAA`。合法值为 1、2、4、8，1 表示关闭，也是默认值。`ProbeAntiAliasing` 核对当前 URP 渲染器、LDR 颜色和深度模板与硬件解析能力。`ResolveAntiAliasing` 限制最高档位。仅在玩家主动切换成功后写偏好。
- `ApplyAntiAliasing` 配对设置相机 `allowMSAA` 和临时 URP 副本的 `msaaSampleCount`。开启后换倍率复用同一副本，关闭或退出时由 `ReleasePipeline` 还原质量覆盖并释放副本。保持相机 HDR、后处理关闭，编辑器保留普通背景。
- Windows 独立版使用窗口模式、D3D11、禁用 Flip Model。所有采样档位都用 `ColorKeyBackground` 不透明黑底配合 `SetLayeredWindowAttributes` 的纯黑色键。切换档位不改清屏色或窗口样式。此前切到 DWM 扩展玻璃区域后，实测不透明 UI 和角色的 RGB 叠加了桌面底色。不要靠调暗素材补偿。色键只支持透明或不透明，浅色桌面上外轮廓可能稍深。
- `ApplyWindowStyle` 保持分层，只在空白处增加穿透标志，读回核对。穿透切换失败则恢复普通窗口和预览背景，保留抗锯齿。带 `-screenminer-reset-msaa` 启动一次可清除本机抗锯齿偏好，其他设置不变。

## 研究地图输入

- `BindInput` 将 `InputActionUIEnum.ScrollWheel` 绑定至 `InputSystemUIInputModule.scrollWheel`，`OnDestroy` 释放引用。研究视口内由 `MineResearchMap.OnScroll` 处理缩放。`ResearchPopup` 限位在视口内，所有子图元均不阻挡单击、滚轮和拖动。
- 切屏后将[自定义研究树](../mine-talent-system/SKILL.md)的远端节点移入视口，核对按钮命中与显示位置一致，裁剪区外的连线不参与 `HitTest`。
- `ResearchDragging` 期间维持交互，释放或失焦后重新按位置测试穿透。验证节点和空白都能拖动，拖动结束不能购买或移动矿车。

## 动态大小与成就

- 大小设置不改变桌面坐标转换，矿物和休息命中使用当前世界尺寸。在 50%、150% 和跨屏后检查侧边、顶边、落矿和叫醒。
- [开发包性能浮层](../../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs) 的 `OnGUI` 使用非纯黑的深紫底色和暖白文字，检查橙色竖条在浅色桌面上也完整可见。不要把性能行的矩形加入 `MineHud.HitTest` 或作为 `DesktopOverlay.Interactive` 的触发条件。切换不同分辨率后，检查浮层避开顶部矿点，空白处可点到桌面，休息中的工人或矿物仍按原规则命中。
- 烟花和横幅没有射线目标，`HitTest` 只处理层级中活跃的计数箭头。新矿成就提示期间仍可移动基地及操作研究。

## 验证

- 编辑器检查缩放后矿点和按钮对齐。空白处、透明边缘与只读计数器应允许桌面交互。箭头无论展开或收起都单独命中，车身在 `AdvanceCart` 更新后的矩形内按精灵透明度判断。检查空车上方可穿透，收货后可从新增矿石上拖车。出洞、矿块回抛途中切屏应保持相位，车斗继续接收货物。密集散矿跨屏重排后，复查矿车两侧的悬停与点击命中都和前景矿块一致。
- 执行 `MineRulesTests.Run()` 验证选屏顺序、断开回退与切屏后的矿块拾取。Windows 编辑器可只读枚举，真实窗口迁移由用户在独立版手动检查。
- [MineRenderTests.Run()](../../../Assets/Editor/MineRenderTests.cs) 校验帧率和抗锯齿档位、非法输入回退、离屏斜边的半覆盖像素和黑底上装备及 UI 的颜色。用 [MineResearchTests.Run()](../../../Assets/Editor/MineResearchTests.cs) 检查设置页回填与点击。开发版切换档位后对照性能行的 FPS，检查切屏、切档及重启后选中值。
- 用户在 Windows 独立版对照白色、深色和多色桌面，切换关、2×、4×、8×、关，确认设置面板和角色实色区域不随桌面变亮，检查帽檐和身体轮廓、空白穿透、矿车交互和跨屏移动。编辑态离屏测试不覆盖桌面合成。
- 请用户在独立版手动核对任务栏可见、拖动不丢失、失焦后重新点中与退出恢复。

配套流程见 [mine-cart-system](../mine-cart-system/SKILL.md)、[mine-session-system](../mine-session-system/SKILL.md)、[mine-ore-system](../mine-ore-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
