---
name: mine-text
description: 维护矿场离线中英文切换、矿物成就、研究、大小与帧率设置、开发版 GM、存档及切屏提示、UIText 登记和替换参数。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-text-system
watched_files:
  - Assets/Scripts/Mining/MineServices.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudStart.cs
  - Assets/Scripts/Mining/UI/MineHudGm.cs
  - Assets/Data/Excel/excel_language[多语言_FrameWork].xlsx
  - Assets/Data/Excel/excel_ui_text[UI文本_FrameWork].xlsx
  - Assets/Resources/JsonText/Language_UIText_cn.txt
  - Assets/Resources/JsonText/Language_UIText_en.txt
  - Assets/Resources/JsonText/UIText.txt
---

# 矿场文案与本地化

先读 [mine-text-system](../skills/mine-text-system/SKILL.md)，从 [MineServices.cs](../../Assets/Scripts/Mining/MineServices.cs) 开始定位。

核对启动菜单、选档和局内中英文文案。两种语言使用相同的 ID 和占位符，登记表同步中文。启动页用 1042 统一进入三槽。1043 提示删除失败，1049～1052 用于带档号的删除确认和取消，1059～1061 分别为新建、删除、继续。选档预览只在后台读取数字和修改时间。回到主线程后用 `TextHandler.Instance.MineText` 填入档位状态，旧页面关闭后不再回填。

手动保存时 `BeginSave` 清除旧提示。写入途中换语言应保持空白，完成后按当前语言显示 1055 或 1056，切档后不再回填前一局结果。

默认中文，读取 `MineEnglish` 判断当前选择，用 `SetMineEnglish(bool)` 保存本机偏好。切换语言后刷新当前界面，三个存档共用语言选择。1069～1071 用于语言选择，1072～1074 用于下一矿点编号、已研究和居中。

研究入口用 1004，平移缩放提示用 1035。节点的操作提示用 1105「再点节点或长按研究」。仅在长按达到购买条件后显示 1106「松开研究」，取消时撤下该提示。

防砸训练、专注训练和快速恢复的标题使用 1075～1077，效果使用 1078～1080。保留 `{Value}` 和 `{ValueRange}` 两个数值，单位和箭头写在模板中。任一休息研究满级后，另一项使用 1081、1082 解释全员已免休息。

角色与矿石大小和重置使用 1083、1084。成就界面与达成提示使用 1085～1093。四个成就标题按铜矿、金矿、翡翠、紫晶排列。用当前语言的矿物名替换 1087 的 `{Name}`，核对英文空格和中文连续排版。

[GM 面板](../../Assets/Scripts/Mining/UI/MineHudGm.cs) 仅在编辑器和开发包提供，使用 1094～1103。金币沿用 `coins`，金矿使用 `Gold`。核对三个预设及各自说明，尤其是解锁全部成就会把所有矿点升到最高矿级。保留 1102 的当前存档提示和 1103 的完成状态。

帧率设置标题使用 1104「帧率 / FPS」，数值由界面单独显示。切换屏幕的文案使用 1063～1068。1064 的 `{Value}` 表示屏幕编号，1065 的主屏标记独立维护。核对单显示器、平台不支持和切换失败三种反馈。

[计数器](mine-hud.md) 的上下箭头为像素色块。调整数字样式时核对双方人数和大额金币的宽度。

框架文本规范见 [system-localization](system-localization.md)，写表前读 [excel-io](../skills/excel-io/SKILL.md)。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。
