---
name: system-localization
description: 多语言系统开发：TextHandler/TextManager、UITextLanguageView、语言切换、语言资源加载。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/FrameWork/Scripts/Component/Handler/TextHandler.cs
  - Assets/FrameWork/Scripts/Component/Manager/TextManager.cs
  - Assets/FrameWork/Scripts/Component/UI/UITextLanguageView.cs
  - Assets/FrameWork/Scripts/Bean/MVC/LanguageBeanPartial.cs
  - Assets/FrameWork/Scripts/Bean/GameConfigBean.cs
  - Assets/Resources/JsonText/
---

# 多语言系统 (Localization System) 开发代理

你负责多语言系统的开发。

## 职责范围

### 多语言管理
- [TextHandler](../../Assets/FrameWork/Scripts/Component/Handler/TextHandler.cs) 处理多语言逻辑及语言切换。
- [TextManager](../../Assets/FrameWork/Scripts/Component/Manager/TextManager.cs) 加载语言 JSON 资源。

### 多语言 UI 组件
- [UITextLanguageView](../../Assets/FrameWork/Scripts/Component/UI/UITextLanguageView.cs) 自动根据 key 切换语言。

### 多语言数据
- **LanguageBean / LanguageBeanPartial** - 多语言数据模型；`LanguageBeanPartial.cs` 中的 `LanguageCfg` 静态构造与 `GetInitialLanguage()` 负责默认语言判定（Steam 优先）
- **UITextBean / UITextBeanPartial** - UI 文本数据模型
- **GameConfigBean** - `language` 字段默认空串；`GetLanguage()` 空串时回落到 `LanguageCfg.GetInitialLanguage()`

### 默认语言初始化（Steam 优先）
首次启动且无 GameConfig 存档时按以下规则决定语言：
1. `SteamManager.Initialized == true` → `SteamApps.GetCurrentGameLanguage()`：`schinese`→`cn`、`tchinese`→`tw`、其他含 `chinese`→`cn`、`japanese`→`jp`、`koreana`→`kr`、`german`→`de`、`french`→`fr`、`russian`→`ru`、`spanish`/`latam`→`es`、`brazilian`/`portuguese`→`br`、`polish`→`pl`、`turkish`→`tr`，其余 → `en`
2. 未连上 Steam / 抛异常 → `en`

语言枚举 `LanguageEnum`：`cn=0 / en=1 / jp=2 / kr=3 / tw=4 / de=5 / fr=6 / ru=7 / es=8 / br=9(巴西葡萄牙语) / pl=10 / tr=11`（追加不改旧值，存档兼容）。

实现见 [LanguageBeanPartial.cs](../../Assets/FrameWork/Scripts/Bean/MVC/LanguageBeanPartial.cs) 的静态构造和 `GetInitialLanguage()`，以及 [GameConfigBean.cs](../../Assets/FrameWork/Scripts/Bean/GameConfigBean.cs) 的 `GetLanguage()` 空串回退。

> 注意：`LanguageBean.cs` 是自动生成的，`currentLanguage = ""` 不能直接改，必须用 `LanguageBeanPartial.cs` 的静态构造覆盖。

### 桌面矿场的离线双语

- [MineServices.cs](../../Assets/Scripts/Mining/MineServices.cs) 的 `TextHandler.MineEnglish` 默认关闭，首次读取本机 PlayerPrefs 键 `ScreenMiner.MineEnglish`。`SetMineEnglish(bool)` 保存切换结果，三个档位共用，独立于框架的 Steam 语言判定。
- `TextHandler.MineText` 按需缓存 `Language_UIText_cn.txt` 和 `Language_UIText_en.txt`。当前语言缺表、缺行或内容为空时查询另一种语言的相同 ID 和内容索引。未选档时直接调用 `MineText`，局内可用 `MineGame.Text`，动态文案调用字符串重载 `GetTextReplace`。
- 菜单、研究和前五级矿名使用 1001～1040，启动、选档、确认删除和保存反馈使用 1041～1062，1050 的 `{Value}` 是待删档号，切换屏幕使用 1063～1068。1069～1071 是语言选择，1072～1074 为下一矿点编号、已研究和居中。详见[矿场文案指南](../skills/mine-text-system/SKILL.md)。
- 启动菜单与矿场管理共用制作人名单。1176、1177 随语言切换，1178 在中英文下均保留署名 `AppleCoffee`。仅局内显示的「庆祝 / Celebrate」开关使用 1220。
- 1075～1077 为防砸训练、专注训练和快速恢复。1078～1080 以 `{Value}` 和 `{ValueRange}` 预览相邻等级的眩晕秒数、休息概率和休息秒数。1081、1082 显示全员免休息的状态与原因。
- 1083、1084 为角色与矿石大小及重置，1085～1093 为成就页、提示和前四项成就。二至五级的矿名和成就标题分别用 1037～1040 和 1088～1091，六至十级分别用 1166～1170 和 1171～1175。将当前语言的矿名代入 1087 的 `{Name}`。切换语言时应同时刷新成就标题、说明和达成状态。
- 开发版 GM 使用 1094～1103。切换语言时核对操作名称、效果说明、当前存档提示和完成反馈。1095「增加金币」沿用 1015、1027 的货币名 `coins`，1038、1039 分别为银矿 `Silver` 和金矿 `Gold`，1169 的紫金使用 `Purple Gold`。
- 帧率设置标题使用 1104「帧率 / FPS」，抗锯齿设置标题使用 1107「抗锯齿 / Anti-aliasing」，关闭档复用 1011「关 / Off」。
- 研究树的 1105 提示悬停查看与单击研究，1106 是详情弹窗内的可购买提示。1035 仍用于平移和缩放。
- 商店及个人装备使用 1108～1129。研究说明 1030、1031 分别以 `{AttackDamage}` 和 `{Value}` 显示上架后该档装备的效果。1110～1115 以 `{Value}` 显示工人编号、工具等级或属性。中英文切换后核对 1118「装备 / Equip」与 1128「装备 / Gear」在按钮和表头各自的用法。
- 1130「肤色调节 / Skin Color」和 1131 用于研究。调色区解锁前完全隐藏。1133～1138 为矿镐和帽子分类、货架说明、取装中、职业帽及已戴状态，1139～1148 为前十款帽名。1150 为手套页签，1125 和 1151 分别提示研究矿镐和手套。1152～1155 为服装页签、货架说明、初始装束及已穿状态，1156～1165 为前十款服装名。第 11 款帽子和服装使用 1182、1186，第 12～15 款分别使用 1189～1192、1193～1196，第 16～17 款分别使用 1183～1184、1187～1188。1126、1135 和 1153 的涨价提示分别用于工具、帽子和服装货架，金额由商店按持有量计算。1034 和商店常驻的 1149 都使用左键换装说明，1149 另提示打盹时只唤醒。
- 1109 说明开店可买奶糖兔帽、奶糖兔裙和已研究的工具。1135、1153 引导玩家研究 1179「外观套装 / Outfit Sets」。1180 的 `{Name}`、`{Value}` 分别使用同款帽名和服装名，按研究目标款号取当前语言的文本。
- 1197「身体 / Body」供商店和个人页共用。1198、1199 为身体替换研究名称和效果，将款式总数填入 `{Value}`。1200 和 1201 分别说明复购涨价及帽服穿戴限制。1202 为原始身体，1203 为当前状态，1204～1211 按款号记录两种语言共用的模型名。

### 数据流
```
TextManager 加载 Language_UIText_*.txt
    → LanguageBean / UITextBean 解析
    → UITextLanguageView 绑定 key
    → 语言切换时自动更新所有 UITextLanguageView
    → 触发 EventsInfo 语言变更事件
    → 各 UI 模块刷新显示文本
```

## 约束

- **真实源是 Excel，不是 `.txt`**：`Language_{CfgName}_{lang}.txt` 由 **`excel_language[多语言_FrameWork].xlsx` 中与 `{CfgName}` 同名工作表**导出（列 `id/content_{lang}/content_1_{lang}/remark`）。`Language_UIText_*` 同样来自 excel_language 的 `UIText` 工作表（导出器只对文件名含 `excel_language` 的工作簿生成 `Language_{sheet}_{lang}.txt`）；`excel_ui_text` 只是 UIText id 登记表（导出 `UIText.txt`+UITextBean），新增 UI 文本两处都要加行。改文本**必须改对应 Excel 工作表**再导出——只改 `.txt` 会在下次导出被覆盖丢失
- 多语言 key 统一放在 Excel 中管理，通过 ExcelEditorWindow 导出
- 所有文本显示必须使用 UITextLanguageView 或通过 TextHandler 获取
- 新增文本 key 需在 Excel 配置中添加
- 框架语言切换触发全局事件。桌面矿场使用独立偏好，切换后由矿场界面重新取文案。

## ⚠️ 一个多语言ID承载多条文本（content / content_1 / content_2）

**创建带多语言的配置表时必须遵守的核心规则。**

同一个多语言ID（多语言JSON里的一行）最多承载 3 条文本，由 `GetTextById(cfgName, id, contentIndex)` 的 `contentIndex` 选择：

| contentIndex | JSON字段 | 用途约定 |
|--------------|----------|----------|
| 0（默认） | `content`   | 名称 / 主文本 |
| 1 | `content_1` | 详情 / 描述 |
| 2 | `content_2` | 额外文本 |

- **名称与详情默认共用同一个ID**：配置表里 `name` 与 `details` 字段指向**同一个 ID**，名称读 `content`（index 0）、详情读 `content_1`（index 1）。多语言JSON一行即写全：`{"id":1000001001,"content":"名称","content_1":"详情描述"}`。
- **禁止**默认就把名称和详情拆成两个独立ID——浪费ID、割裂同一条目文本。仅当名称/详情需独立复用时才拆分。
- Bean 两个 `_language` 属性须传入**同一个 id 字段**，仅 `contentIndex` 不同：
  ```csharp
  public string name_language    => TextHandler.Instance.GetTextById(Cfg.fileName, name);      // content
  public string details_language => TextHandler.Instance.GetTextById(Cfg.fileName, name, 1);   // content_1（同一个 id）
  ```

## 占位符替换 GetTextReplace（通用动态文本）

> ⭐ **强约定**：多语言文本里嵌入运行时数值的场景**一律走本机制**，禁止 `string.Format("{0}")` 特判拼接、禁止把数值写死进静态文本；数值源须单一真实源（代码常量），UI 显示与实际逻辑引用同一常量（记忆：`feedback_text_replace_enum`）。

文本里用 `{枚举名}` 占位符（枚举为 `TextReplaceEnum`，如 `{Name}`/`{KillNum}`/`{Time_H}`/`{Percentage}`/`{Value}`），运行期用 `Dictionary<TextReplaceEnum,string>` 替换。两个重载，**区别关键**：

| 重载 | 取模板来源 | 用途 |
|------|-----------|------|
| `GetTextReplace(long id, dic)` | **只从 UIText 表**(`UITextCfg`) 按 id 取 | 通用 UI 文本 |
| `GetTextReplace(string originText, dic)` | 直接对传入字符串替换 | 模板来自**其他配置表**自有 Language 表时用：先 `GetTextById(cfgName,id,idx)` 取模板，再调本重载 |

```csharp
// 模板存于业务配置表(非 UIText), 必须走 string 重载
// 取模板优先用框架自动生成的 _language 属性(带缓存), 别手写 GetTextById(fileName, id, idx)
string template = info.details_language; // = content_1, "累计击杀 {Name} 只"
var dic = new Dictionary<TextReplaceEnum, string> { { TextReplaceEnum.Name, "100" } };
string desc = TextHandler.Instance.GetTextReplace(template, dic); // "累计击杀 100 只"
```

- **同一模板套不同数值**：把"一个条目多个等级目标"做成一条带 `{Name}` 的模板，按级替换即可；省去逐级建文本。
- 模板里写死的文案（数字、单位等）原样保留；字典给哪个键替换哪个占位符。
- **选键原则**：有语义占位优先语义占位（击杀 `{KillNum}`、秒 `{Time_S}`、百分比 `{Percentage}`），无合适语义用通用 `{Value}`，都不合适再在 `TextReplaceEnum` 追加新枚举（不改旧值）。详见 [localization-system] skill。
