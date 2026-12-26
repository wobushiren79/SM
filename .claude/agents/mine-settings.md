---
name: mine-settings
description: 修改矿车设置页、音量与角色矿物大小滑条、静音、特效开关、手动帧率、抗锯齿、中英文切换、多显示器切换，核对基地主页保存的档内设置。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-settings-system
watched_files:
  - Assets/Scripts/Mining/MineServices.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudStart.cs
  - Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs
  - Assets/Scripts/Mining/MineGame.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
---

# 矿场设置与偏好

先读 [mine-settings-system](../skills/mine-settings-system/SKILL.md)，从 [MineHud.cs](../../Assets/Scripts/Mining/UI/MineHud.cs) 开始定位。

确认 `BuildSettings` 读写当前档位的 `MineGame`，并让音量、静音和特效在运行时立即生效。设置页 360×334，音量和大小滑杆上方只显示文字标签与数值，大小行另有重置键。最后一行为语言选择。开窗回填全部设置，之后只更新变化项。入账时保留滑条、主页保存结果及声音通道。预览与初始化不能意外修改进度。

`BuildDisplay` 和 `SetDisplay` 处理局内屏幕信息、按钮可用性和错误提示。`BuildSettingRow` 提供 15、20、30、45、60、120 FPS 和抗锯齿「关、2×、4×、8×」两行本机偏好。默认 60 FPS、抗锯齿关闭。点击即时应用，换语言、换档和重启沿用本机选择。帧率与抗锯齿按生效值点亮单选圆点，超过采样上限的选项置灰。透明合成、窗口移动、热插拔和设备记忆由 [mine-desktop](mine-desktop.md) 负责。

「手动保存」「保存并返回选档」「保存并退出」只在[基地主页](mine-hud.md)横排显示。存档读写归 [mine-save](mine-save.md)，短音通道归 [mine-audio](mine-audio.md)。手动保存时核对当前槽的设置与车位，未交付矿块继续留在本局。保存并返回成功后直接显示三槽列表，失败时留在本局。删除只清除该槽进度与档内设置，本机语言、帧率、抗锯齿和显示器不变。重开时从空地面开始。修改面板尺寸时保留最小画布上的完整操作空间。

[研究树](mine-talent.md)的位置与前置由项目资源配置，独立于本机偏好和档内设置。调整角色与矿物大小时保留研究节点间距。

切换语言后从矿场管理页眉打开制作人名单，检查标题和职务已更新，署名保留 `AppleCoffee`。局内名单底部的 1220「庆祝 / Celebrate」沿用当前档位的音量、静音和特效设置，开关本身不保存。设置页眉只显示标题和档号。

金币与人数的收起箭头由 [mine-hud](mine-hud.md) 独立管理。折叠时保持设置页打开。

帧率、抗锯齿与切屏使用固定按钮，文字和标记随面层弹动。回填禁用项时检查面层归位。特效关闭时停止翻币，保留基础操作反馈。

`LanguageButton` 提供中文与 English，用绿色底边标出当前语言。跟踪 `LanguageRequested` 至 `ScreenMine.ChangeLanguage`，确认当前档位、矿车位置、矿场显隐和车斗记录不变，设置页保持打开，返回主页后以新语言显示最近的保存结果。商店与个人调色区分别在对应研究完成后显示。切换语言或重置大小保留当前档的工具、帽子、服装、身体、肤色与在途换装。

`SettingSlider` 为音量与角色矿石大小设置范围，底层 `BuildSlider` 也供个人 RGB 调色使用。大小按档保存，100% 代表现有 4/5 尺寸，范围 50%～150%。重置只改大小。编辑器和开发包放大矿物时，沿 `ScreenMine.ResizeArt` 检查[性能行的顶边间距](../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)。关闭特效仍显示成就名，切换语言后核对六至十级的新矿名与成就标题。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。

粒子开关关闭时，员工的闭眼、旋涡眼、蓝色 Z 和星星仍保留，方便判断能否点击唤醒。调整大小后核对左键单击工人查看装备、打盹时只唤醒、长按命中与两倍身高的释放边界。

[GM](mine-gm.md) 位于开发版基地管理页，独立于设置页。应用预设不会重置音量、特效、语言、显示器或大小。
