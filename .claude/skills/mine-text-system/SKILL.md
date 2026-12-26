---
name: mine-text-system
description: 维护矿场离线中英文切换、矿物成就、研究、商店、换装、身体替换与肤色、大小、帧率与抗锯齿设置、开发版 GM、存档及切屏提示、UIText 登记和替换参数。涉及 MineServices.cs、MineHudEquipment.cs 或 MineHudGm.cs 的文案变更时使用。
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

# 矿场文案与本地化维护

## 源码与数据

[MineServices.cs](../../../Assets/Scripts/Mining/MineServices.cs) · [MineHud.cs](../../../Assets/Scripts/Mining/UI/MineHud.cs) · [MineHudStart.cs](../../../Assets/Scripts/Mining/UI/MineHudStart.cs) · [语言源表](../../../Assets/Data/Excel/excel_language%5B多语言_FrameWork%5D.xlsx) · [登记表](../../../Assets/Data/Excel/excel_ui_text%5BUI文本_FrameWork%5D.xlsx) · [中文 JSON](../../../Assets/Resources/JsonText/Language_UIText_cn.txt) · [英文 JSON](../../../Assets/Resources/JsonText/Language_UIText_en.txt) · [UIText.txt](../../../Assets/Resources/JsonText/UIText.txt)

## 修改步骤

1. 两张源表均使用 UIText 工作表。`excel_language` 的 `content_cn` 和 `content_en` 分别填写中英文，`excel_ui_text` 的 `content[language]` 和 `remark_content` 记录同一 ID 和中文。按 ID 升序插入，导出后逐行核对三份 JSON。
2. 1001～1016 为经营操作和状态，1017～1032 对应最初八项研究的名称与说明，1033～1035 为提示，1036～1040 和 1166～1170 分别为一至五级、六至十级矿名。1041～1062 为启动、三槽存档和操作反馈。1042 为开始游戏，1043 为删除失败。1049～1052 为确认删除、带 `{Value}` 的档号问题、不可恢复警告和取消。1059～1061 为新建、删除和继续。选档预览和读档等待期间用省略号，后台任务不访问语言表，回填与错误提示均在主线程完成。
3. `MineHud.SlotText` 直接调用 `TextHandler.MineText`，局内 `MineGame.Text` 也走此路径。动态文案用 `GetTextReplace` 的字符串重载填入 `TextReplaceEnum` 参数。

从启动菜单和矿场管理的页眉分别打开制作人名单，核对 1176「制作人名单 / Credits」、1177「制作人 / Producer」和 1178 `AppleCoffee`。两处共用同一组文案，选档前也应完整显示，切换语言后署名不变。进入矿场后，名单底部另显示 1220「庆祝 / Celebrate」开关。切到英文后检查标签与开关不重叠，返回启动菜单后检查该行已隐藏。

## 本机语言与研究

- `TextHandler.Instance.MineEnglish` 首次从 PlayerPrefs 的 `ScreenMiner.MineEnglish` 读取选择，默认中文。`SetMineEnglish(bool)` 在选择变化时立即保存。启动菜单与所有存档共享语言。切换后由界面重新取文本，保持当前进度。
- `ReadMineText` 按需缓存两张语言表，沿用 `LanguageBean` 的三个内容字段。表缺失或解析失败时缓存空表。缺行或字段内容为空时，`MineText` 尝试另一种语言相同 ID 和索引，仍无内容则返回空串。保留离线启动，避免调用 `LanguageCfg` 触发 Steam 语言判定。
- 1069 是语言设置标题，1070、1071 在两种语言下均显示自身名称「中文」和「English」。
- 1004 是「研究 / Research」入口，1035 提示拖动平移和滚轮缩放。1072 在研究弹窗显示「下一矿点 {Value}/{ValueRange}」或「Next site {Value}/{ValueRange}」，其中 `{Value}` 是下一次升级的矿点编号，`{ValueRange}` 是总数。当前进度单独显示在详情底部左侧，1073、1074 为完成状态与居中操作。
- 1105「悬停查看，单击研究 / Hover for details. Click to research.」常驻普通研究视图标题。全图模式显示当前余额，弹窗用 1074 表示点击定位。普通视图弹窗根据状态显示 1106「单击研究 / Click to research」、1015「金币不足」或 1073「已研究」。
- 研究圆标只保留图标和数字等级，商店、肤色调节和身体替换不标等级。悬停详情内核对「挖掘速度 / Mining Speed」和等级不挤压右侧报价。检查矿级名称、效果、已完成矿点数、下一矿点编号和状态在两种语言下均完整。

## 商店与个人装备

[研究面板](../../../Assets/Scripts/Mining/UI/MineHudResearch.cs) 的 1030、1031 说明商店上架和装备后的属性。传入目标等级的镐伤 `{AttackDamage}` 或运量 `{Value}`。1108 兼作商店入口、标题和研究名称，1109 说明开店即可购买奶糖兔帽、奶糖兔裙和已研究的工具。

[个人装备与商店](../../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 共用同一组物品名称和数值。调整界面时检查以下对应关系。

| ID | 文案用途 |
|---|---|
| 1110～1115 | 矿工和搬运工编号、矿镐和手套等级、伤害和运量，均替换 `{Value}` |
| 1116～1121 | 肤色、已装备、装备。未研究、去购买及使用中三条旧提示保留编号，个人页隐藏无库存的其他物件 |
| 1122～1124 | 购买、空闲 / 持有、已购满，空闲数排在持有总数之前 |
| 1125～1127 | 矿镐空架提示、同款工具涨价及拾取后装备的说明，未开店时隐藏入口及旧提示 1127 |
| 1128、1129 | 装备和当前单价表头，英文用 Gear 区别于 1118 的 Equip |
| 1130～1132 | 肤色调节研究名称与说明，1132 保留但不显示 |
| 1133～1138 | 矿镐、帽子、外观套装研究与同款涨价提示、取装中、职业帽、已戴 |
| 1139～1148 | 与成长表 1801～1810 按序对应的前十款帽名，职业共用 |
| 1149 | 各页签共用的左键换装提示，说明工人打盹时单击只会唤醒 |
| 1150、1151 | 手套页签和手套未上架时的研究提示 |
| 1152～1155 | 服装页签、外观套装研究与同款涨价提示、初始装束、已穿 |
| 1156～1165 | 与成长表 1901～1910 按序对应的前十款服装名，职业共用 |
| 1179、1180 | 外观套装 / Outfit Sets 研究标题与商店上架说明，`{Name}` 填帽名，`{Value}` 填同款服装名 |
| 1182、1186 | 第 11 款焦糖犬和犬仔飞行服，对应 1811、1911 |
| 1189～1192 | 第 12～15 款帽名，依次为熊猫、小熊猫、企鹅、海豹，对应 1812～1815 |
| 1193～1196 | 第 12～15 款服装名，依次为竹叶背心、栗尾短衫、企鹅礼服、浪花水手服，对应 1912～1915 |
| 1183～1184、1187～1188 | 第 16、17 款的帽名和服装名，分别对应 1816～1817、1916～1917 |
| 1197 | 身体 / Body，解锁后的第五个货架与个人装备区共用 |
| 1198、1199 | 身体替换 / Body Swap 研究名称与说明，`{Value}` 填 `MineGame.BodyCount` |
| 1200、1201 | 货架提示同款复购涨价，个人页提示换回原始身体后可穿戴帽服 |
| 1202、1203 | 原始身体 / Original 与当前 / Active |
| 1204～1211 | 与 2201～2208 对应，依次为 DeepSeek、GPT、Claude、Gemini、Grok、Kimi、Qwen、GLM |

完成外观套装 2017 后，检查身体替换 2102 的悬停说明显示八款。研究前隐藏身体页签，研究后检查 1197、1200 在中英文下都能与 1149 同时完整显示。换用 AI 身体时，个人页隐藏帽子和服装并显示 1201。换回原始身体后，核对 1201 消失、帽服选项恢复，1203 标记随当前身体切换。

外观套装的第 1 款奶糖兔没有研究节点。按成长表 2002～2017 的款号，将当前语言的帽名和服装名填入 1180。重点检查熊猫与小熊猫的英文名 Panda、Red Panda 及对应的 Bamboo Vest、Ringtail Coat。十六级上架蛛蛛侠和蛛网战衣，十七级上架百特曼和夜巡披风，英文分别为 Web Hero 与 Web Suit、Night Sentinel 与 Night Cape。切换语言后，提示中的名称应与商店卡片一致。帽服与身体价格使用 `Amount`，两种语言均需在 64 像素内单行显示带分隔符的九位数报价。

商店研究完成后，检查 1702 节点使用 1130「肤色调节 / Skin Color」和 1131 的逐人调色说明。购买研究前，色样、滑杆和研究提示均不可见。解锁后核对 1116「肤色 / Skin tone」和 1084「重置 / Reset」。重置只影响当前工人的肤色，设置页重置大小的文案也继续使用 1084。

## 眩晕与休息研究

| 名称 ID | 中英文标题 | 效果 ID | [成长表](../../../Assets/Data/Excel/excel_mine_step%5B矿场成长%5D.xlsx) 的数值单位 |
|---|---|---|---|
| 1075 | 防砸训练 / Resilience | 1078 | 1101～1106 以十分之一秒记录搬运工被落矿砸中后的眩晕时长 |
| 1076 | 专注训练 / Focus | 1079 | 1201～1206 以百分比记录全员休息概率 |
| 1077 | 快速恢复 / Recovery | 1080 | 1301～1306 以十分之一秒记录全员休息时长 |

[研究面板](../../../Assets/Scripts/Mining/UI/MineHudResearch.cs) 为 `{Value}` 和 `{ValueRange}` 分别传入上一级和目标等级的数字。时长换算成秒，概率使用百分数。两种语言各自提供箭头和单位。核对眩晕最后一级显示 1 → 0.5 秒，专注训练最后一级显示 10% → 0%。

专注训练或快速恢复任一满级，全员都不再休息。另一分支显示 1081「已免休息 / No breaks」和 1082 的原因说明。英文标题最多 10 个字符，避免挤压详情底部的矿点信息。

## 大小、帧率、抗锯齿设置与矿物成就

1083 为角色与矿石大小，1084 为重置。1104 为「帧率 / FPS」，1107 为「抗锯齿 / Anti-aliasing」。抗锯齿关闭档复用 1011「关 / Off」，其余档位由界面显示采样倍数。切换语言时检查两个标题与关闭档文案更新，英文标题不截断，帧率与抗锯齿的选中状态不变。

1085 是成就列表标题，1086 是达成提示，1092、1093 分别表示已达成、未达成。

| 矿物 ID | 矿种 | 成就标题 ID | 中文 | 英文 |
|---|---|---|---|---|
| 1037 | 铜矿 | 1088 | 铜光破晓 | Copper Sunrise |
| 1038 | 银矿 | 1089 | 银光初现 | Silver Lining |
| 1039 | 金矿 | 1090 | 点石成金 | Struck Gold |
| 1040 | 钻石矿 | 1091 | 璀璨如钻 | Diamond Gleam |
| 1166 | 琥珀 | 1171 | 凝固时光 | Time in Amber |
| 1167 | 翡翠 | 1172 | 石中藏翠 | Jade in the Rough |
| 1168 | 宝石 | 1173 | 宝光流转 | Gem Glow |
| 1169 | 紫金 | 1174 | 紫金熔光 | Purple Gold Rush |
| 1170 | 星辉 | 1175 | 星落人间 | A Fallen Star |

九项共用 1087 的 `首次解锁{Name}` 和 `Unlock {Name} for the first time`。将 [MineGame.OreName](../../../Assets/Scripts/Mining/MineGame.cs) 取到的矿物名填入 `TextReplaceEnum.Name`，两种语言各自保留所需的空格。一级煤矿没有对应成就。

## 开发版 GM

[MineHudGm.cs](../../../Assets/Scripts/Mining/UI/MineHudGm.cs) 仅在编辑器和开发包编译。入口与面板共用 1094 作为 GM 标题，1095 为「增加金币 / Add coins」。货币译为 `coins`，金矿译为 `Gold`，紫金译为 `Purple Gold`。`GmRow` 的标题和说明按下表配对。

| 操作 ID | 操作名称 | 说明 ID | 效果 |
|---|---|---|---|
| 1096 | 一键最强 / Max everything | 1099 | 研究全部满级、解锁成就并招满两个工种、配齐顶级装备 |
| 1097 | 解锁全部成就 / Unlock all achievements | 1100 | 所有矿点升至最高矿级 |
| 1098 | 全员满编 / Fill both crews | 1101 | 人数上限升满，招满矿工和搬运工 |

1102 提醒玩家 GM 修改会保存到当前存档。语言设置在三个存档间共用，核对 1102 仍然明确指向当前存档。`RefreshGm` 按当前预设是否完成显示 1103「已完成 / Done」，加金币可以重复操作。

## 切换屏幕

| ID | 文案 | 使用位置 |
|---|---|---|
| 1063 | 切换屏幕 | 设置项标题 |
| 1064 | 屏幕 {Value} | 用 `TextReplaceEnum.Value` 填入屏幕编号 |
| 1065 | 主屏 | 标记主显示器 |
| 1066 | 仅一台显示器 | 只有一台显示器时提示 |
| 1067 | 仅 Windows 独立版可用 | 当前平台不支持时提示 |
| 1068 | 切换失败，请重试 | 切换未成功时提示 |

## 验证

- `ActionBar` 返回的 `Face` 承载按钮文字，悬停停稳后只整像素上移。检查两种语言下档位摘要和右侧独立删除按钮之间的间距，以及开发版预设完成标识是否完整。

- 检查 1046 的 `{Value}` 在选档行和 `SlotIndicator` 中分别填入行号和当前档号。1050 填待删除的档号，1062 的「当前存档」模板保留在表中。基地主页的 1053、1054、1012 依次为手动保存、保存并返回选档和保存并退出，检查中英文均单行显示。按钮下方默认显示 1034，手动保存写入成功后用深绿色显示 1055，保存失败用暗红色显示 1056，读取失败显示 1057。核对切换语言后仍按最近的保存结果显示，GM 预设的 1103 只表示预设已完成。
- 核对 1064 取屏幕编号，避免复用存档槽号。确认两张表的 1068 都保留中文逗号。
- 比对两种语言的每个 ID、非空文案与占位符集合。核对初始页不依赖 Steam 或已加载进度，研究说明无残余花括号。
- 核对切换语言后打开新菜单、返回选档、进入另一档及重启时语言一致，英文选项和失败提示不截字。隐藏矿场再切换语言，检查眼睛仍闭合，点击后能恢复显示。
- 按矿石等级 2～10 替换 1087，检查九项成就的标题和矿名一一对应。英文布局重点核对 `Jade in the Rough` 和 `Unlock Diamond Ore for the first time`。
- 开发版切换语言后打开 GM，检查 1097 的英文标题在 220 像素内显示完整，1099 的 `Max research & gear, full crews, all achievements` 在 304 像素内可读，并核对 1102、1103 的用途。
- 核对 1034 提示点击采矿或拾取、左键点击工人换装。切换货架时，1149 应始终在货架说明上方单行显示。让另一名同职业工人占用最后一件已购装备，确认个人页隐藏该行，商店 1123 下空闲量为零。帽子和服装还要检查跨职业共用库存、两种外观分开显示。
- `BuildCounters` 使用色块绘制箭头，无需额外字形和文本 ID。核对两侧人数的 45 像素宽度、长金额的 `Amount` 格式和重新展开后的数值。

配套流程见 [mine-hud-system](../mine-hud-system/SKILL.md)、[mine-talent-system](../mine-talent-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
