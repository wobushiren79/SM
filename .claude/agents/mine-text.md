---
name: mine-text
description: 维护矿场离线中英文切换、矿物成就、研究、商店、换装与肤色、大小、帧率与抗锯齿设置、开发版 GM、存档及切屏提示、UIText 登记和替换参数。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: mine-text-system
watched_files:
  - Assets/Scripts/Mining/MineServices.cs
  - Assets/Scripts/Mining/UI/MineHud.cs
  - Assets/Scripts/Mining/UI/MineHudEquipment.cs
  - Assets/Scripts/Mining/UI/MineHudResearch.cs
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

核对启动菜单、选档和局内中英文文案。两种语言使用相同的 ID 和占位符，登记表同步中文。启动页用 1042 统一进入三槽。1043 提示删除失败，1049～1052 用于带档号的删除确认和取消，1059～1061 分别为新建、删除、继续。选档行和深色页眉的短档号共用 1046，核对英文档号与右侧插画的间距。选档预览只在后台读取数字和修改时间。回到主线程后用 `TextHandler.Instance.MineText` 填入档位状态，旧页面关闭后不再回填。

基地主页底部横排 1053「手动保存」、1054「保存并返回选档」和 1012「保存并退出」。提示行默认显示 1034，手动保存时 `BeginSave` 清除旧提示。写入途中换语言应保持空白，完成后按当前语言显示 1055 或 1056，切档后不再回填前一局结果。

默认中文，读取 `MineEnglish` 判断当前选择，用 `SetMineEnglish(bool)` 保存本机偏好。切换语言后刷新当前界面，三个存档共用语言选择。矿车右下角眼睛只用图案，重建界面时保留开合状态。管理页导航的中文排在图标右侧，英文排在图标下方。1069～1071 用于语言选择，1072～1074 用于下一矿点编号、已研究和居中。

研究入口用 1004，平移缩放提示用 1035。1105 提示悬停查看与单击研究，1106 只在弹窗内表示可购买。余额不足和已完成复用 1015、1073。卡片标题右侧预留金箭头或完成勾章，检查中英文长标题与图案的间距。逐矿点研究仍显示已完成数与总数。

[商店与换装](../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 使用 1108～1129。1030、1031 说明研究解锁售卖和装备后的属性，1034 提示右键工人换装。1126 与 1135 分别提示同款工具、帽子再次购买时价格会上涨。切换语言后核对工人编号、肤色、空闲量和持有量、下一件报价以及装备状态。未购买、没有闲置的非本人装备隐藏，不显示锁定或购买引导。

核对 1130「肤色调节」和 1131 研究说明。解锁后显示 1116「肤色」和 1084「重置」。1133～1138 用于工具、帽子、纯外观说明、取装中、职业帽和已戴。1139～1148 按帽款序号取名，检查两种语言下的卡片宽度与名称。

防砸训练、专注训练和快速恢复的标题使用 1075～1077，效果使用 1078～1080。保留 `{Value}` 和 `{ValueRange}` 两个数值，单位和箭头写在模板中。任一休息研究满级后，另一项使用 1081、1082 解释全员已免休息。

角色与矿石大小和重置使用 1083、1084。成就界面与达成提示使用 1085～1093。四个成就标题按铜矿、金矿、翡翠、紫晶排列。用当前语言的矿物名替换 1087 的 `{Name}`，核对英文空格和中文连续排版。

[GM 面板](../../Assets/Scripts/Mining/UI/MineHudGm.cs) 仅在编辑器和开发包提供，使用 1094～1103。金币沿用 `coins`，金矿使用 `Gold`。核对三个预设及各自说明，尤其是解锁全部成就会把所有矿点升到最高矿级。保留 1102 的当前存档提示和 1103 的完成状态。

帧率与抗锯齿的设置标题分别使用 1104「帧率 / FPS」和 1107「抗锯齿 / Anti-aliasing」。抗锯齿关闭档复用 1011「关 / Off」，数值档位由界面单独显示。切换屏幕的文案使用 1063～1068。1064 的 `{Value}` 表示屏幕编号，1065 的主屏标记独立维护。核对单显示器、平台不支持和切换失败三种反馈。

[计数器](mine-hud.md) 的上下箭头为像素色块。调整数字样式时核对双方人数和大额金币的宽度。按钮文字在 `Face` 下，悬停稳定后按原尺寸显示。

框架文本规范见 [system-localization](system-localization.md)，写表前读 [excel-io](../skills/excel-io/SKILL.md)。

交付时报告改动范围和已验证的行为。遵循 [项目规范](../../CLAUDE.md)，需要 Play 的项目由用户手动验证。
