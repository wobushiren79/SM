---
name: localization-system
description: ScreenMiner 的多语言(Localization)系统开发指南。使用此SKILL当需要添加新的多语言文本、创建带多语言的配置表、在UI中显示多语言文本、切换语言等。
watched_files:
  - Assets/FrameWork/Scripts/Bean/MVC/LanguageBean.cs
  - Assets/FrameWork/Scripts/Bean/MVC/LanguageBeanPartial.cs
  - Assets/FrameWork/Scripts/Bean/MVC/UITextBean.cs
  - Assets/FrameWork/Scripts/Bean/GameConfigBean.cs
  - Assets/FrameWork/Scripts/Enums/BaseGameEnum.cs
  - Assets/FrameWork/Scripts/Component/Manager/TextManager.cs
  - Assets/FrameWork/Scripts/Component/Handler/TextHandler.cs
  - Assets/FrameWork/Scripts/Component/UI/UITextLanguageView.cs
  - Assets/Resources/JsonText/
---

# 多语言系统开发指南

## 核心概念

### 系统架构

```
LanguageBean              - 多语言数据基础类
LanguageCfg               - 多语言配置管理（按语言/配置表分类存储）
TextManager               - 文本管理器（底层获取逻辑）
TextHandler               - 文本处理器（上层接口）
UITextLanguageView        - UI多语言组件（自动更新Text）
LanguageEnum              - 语言类型枚举
```

### 多语言文件存储

```
Assets/Resources/JsonText/
├── Language_UIText_cn.txt              - UI通用文本（中文）
├── Language_UIText_en.txt              - UI通用文本（英文）
├── Language_{CfgName}_{lang}.txt       - 通用命名格式（lang ∈ cn/en/jp/kr/tw/de/fr/ru/es/br/pl/tr）
└── ...
```

> ⚠️ **真实源是 Excel，不是 `.txt`**：`Language_{CfgName}_{lang}.txt` 都是从 **`excel_language[多语言_FrameWork].xlsx` 里与 `{CfgName}` 同名的工作表**导出的产物（每个工作表列：`id / content_{lang} / content_1_{lang} / remark`）。**`Language_UIText_*` 也不例外**——它来自 excel_language 的 `UIText` 工作表（导出器只对文件名含 `excel_language` 的工作簿生成 `Language_{sheet}_{lang}.txt`）；`excel_ui_text[UI文本_FrameWork].xlsx` 只是 UIText 的 id 登记表（导出 `UIText.txt` + UITextBean，`content[language]` 列存的值=多语言 id），**新增 UI 文本两处都要加行**。**新增/修改文本必须改对应 Excel 工作表**，再用 ExcelEditorWindow 导出；只改 `.txt` 会在下次导出时被**覆盖丢失**。下文示例若直接写 `.txt` 仅为说明字段结构，落地务必同步 Excel 工作表。

### 支持的语言

```csharp
LanguageEnum
├── cn = 0    - 简体中文
├── en = 1    - 英文
├── jp = 2    - 日语
├── kr = 3    - 韩语
├── tw = 4    - 繁体中文
├── de = 5    - 德语
├── fr = 6    - 法语
├── ru = 7    - 俄语
├── es = 8    - 西班牙语
├── br = 9    - 巴西葡萄牙语
├── pl = 10   - 波兰语
└── tr = 11   - 土耳其语
```

### 新增一种语言的完整流程

1. **枚举**：`LanguageEnum` 末尾追加新值（**只能追加，禁止改已有值**，展示名数组 `languageShowNames` 顺序与之绑定）。
2. **展示名**：`LanguageBeanPartial.cs` 的 `languageShowNames` 末尾追加 `简称/该语言自称`（如 `es/Español`）。
3. **Steam 映射**：`LanguageCfg.GetInitialLanguage()` 补充 Steam 语言串→新枚举的映射（见下文）。
4. **Excel**：给 `excel_language` **全部工作表**加列——单内容列结构的表加 `content_{lang}`，含详情列的表加 `content_{lang}` 与 `content_1_{lang}`；元数据行（第 2 行类型 `string`、第 3 行中文描述）一并补齐。
5. **导出**：ExcelEditorWindow 导出后自动生成 `Language_{sheet}_{lang}.txt`（导出器按 `EnumExtension.GetEnumNames<LanguageEnum>()` 驱动，加完枚举即自动识别新列，无需改导出代码）。
6. **字体**：新增其他文字体系的语言时，先核对主 UI 字体的 SDF 回退链字符覆盖。

---

## 默认语言初始化（Steam 优先）

### 初始化策略

新用户（无 GameConfig 存档）首次启动时按下列优先级决定语言，已有存档则保留用户保存的偏好：

```
1. Steam 已连上（SteamManager.Initialized == true）
   └─ SteamApps.GetCurrentGameLanguage() 返回值
      ├─ schinese → cn   tchinese → tw   其他含 chinese → cn
      ├─ japanese → jp   koreana → kr
      ├─ german → de     french → fr     russian → ru
      ├─ spanish/latam → es   brazilian/portuguese → br
      ├─ polish → pl     turkish → tr
      └─ 其他（english / ...）→ en
2. 未连上 Steam 或异常 → en
```

### 关键代码

**[LanguageBeanPartial.cs](../../../Assets/FrameWork/Scripts/Bean/MVC/LanguageBeanPartial.cs)** — 在 `LanguageCfg` 中提供 `GetInitialLanguage()` 和静态构造（覆盖自动生成文件中的 `currentLanguage = ""`）。

**[GameConfigBean.cs](../../../Assets/FrameWork/Scripts/Bean/GameConfigBean.cs)** — `language` 默认空串，`GetLanguage()` 空串时回落到 Steam 检测。

```csharp
//语言（留空时由 LanguageCfg.GetInitialLanguage 判定）
public string language = "";

public LanguageEnum GetLanguage()
{
    string lang = string.IsNullOrEmpty(language) ? LanguageCfg.GetInitialLanguage() : language;
    return EnumExtension.GetEnum<LanguageEnum>(lang);
}
```

### 初始化时序

```
BaseLauncher.Start()
└─ TextHandler.Instance.InitData()
   └─ GameDataHandler.Instance.manager.GetGameConfig()
      ├─ Load() 成功 → 用户保存的 language
      └─ Load() == null → new GameConfigBean() → language = ""
   └─ gameConfig.GetLanguage()
      └─ language 为空时 → LanguageCfg.GetInitialLanguage()
   └─ ChangeLanguageEnum(language)
      └─ LanguageCfg.ChangeLanguageData(language)
```

### 注意事项

1. **`LanguageBean.cs` 是自动生成文件**：`public static string currentLanguage = "";` 不能直接改，必须通过 `LanguageBeanPartial.cs` 的静态构造覆盖。
2. **静态构造时机**：静态构造在首次访问 `LanguageCfg` 任意成员时触发，由 C# 运行时保证在字段初始化器之后执行。
3. **`GameConfigBean.language` 不硬编码**：旧存档中字面值为空串的会触发 Steam 检测，已显式存了的不变。

---

## 使用现有文本

### ScreenMiner 桌面矿场

桌面矿场从 [MineServices.cs](../../../Assets/Scripts/Mining/MineServices.cs) 的 `TextHandler.Instance.MineEnglish` 读取本机语言。默认中文，调用 `SetMineEnglish(true)` 选英文，传 `false` 切回中文。偏好保存在 PlayerPrefs 的 `ScreenMiner.MineEnglish`，三个存档共用。切换后由矿场界面重新取文案，无需初始化 Steam 和 GameConfig。

矿场的 `MineGame.Text` 调用 `TextHandler.MineText`。中英文表 `Language_UIText_cn.txt`、`Language_UIText_en.txt` 各在首次使用时解析一次。缺表、解析失败、缺少 ID 或指定内容为空时，查询另一种语言的相同字段。两者均缺失返回空串。

启动、三槽选择、删除确认、拖动提示及保存反馈使用 1041～1062。1042 统一进入选档，1043 用于删除失败。1059～1061 分别为新建、删除和继续。`MineHudStart.cs` 中的 `MineHud.SlotText` 在创建 MineGame 前即可调用 `TextHandler.Instance.MineText`，1046、1050、1062 将存档编号填入 `{Value}`。两份 UIText 工作表须按相同 ID 升序更新。

制作人名单在选档前和局内共用 UIText 1176～1178。标题和职务分别取 1176、1177，署名 1178 在两张语言表中均为 `AppleCoffee`。局内名单底部的开关使用 1220，中文为「庆祝」，英文为「Celebrate」。

切换屏幕的设置项使用 1063～1068。用 `TextReplaceEnum.Value` 替换 1064 的屏幕编号，按显示器的主屏属性决定是否显示 1065。1066～1068 分别说明只有一台显示器、平台不支持和切换失败。详见 [矿场文案维护](../mine-text-system/SKILL.md)。

1001～1016 为菜单与购买提示，1017～1024 和 1025～1032 分别对应最初八项研究的名称和说明，1033～1035 为操作提示，1036～1040 和 1166～1170 分别对应一至五级、六至十级矿名。1069～1071 为语言选项，1072～1074 对应下一矿点编号、已研究和居中。研究说明使用 `GetTextReplace(模板, 字典)` 的字符串重载。两种语言的模板在 `excel_language` 的 UIText 工作表里共用 ID，`excel_ui_text` 同步登记 ID 和中文。

1075～1077 是防砸训练、专注训练和快速恢复。对应的 1078～1080 使用 `{Value}` 和 `{ValueRange}` 分别接收上一级与目标等级的数字。模板提供箭头及单位，眩晕和休息时长换算成秒后填入，休息概率填百分数。任一休息研究满级后，另一项显示 1081、1082 的免休息提示。

1083、1084 用于角色与矿石大小及重置。1085、1086 是成就列表标题和达成提示，1092、1093 是状态。一级煤矿没有成就，二至五级成就标题使用 1088～1091，六至十级使用 1171～1175。成就说明共用 1087，将对应等级的 `MineGame.OreName` 填入 `TextReplaceEnum.Name`。英文保留 `Unlock {Name} for the first time` 的词间空格，检查多词矿名 `Diamond Ore` 与 `Purple Gold` 的完整显示，中文使用 `首次解锁{Name}`。

开发版 GM 的 1094～1103 沿用两种语言的 UIText 表。1094 为标题，1095 为增加金币，1096～1098 与 1099～1101 按相同顺序提供三个操作名称和效果说明。1102 提示改动会保存到当前存档。1103「已完成 / Done」表示操作结束，1073「已研究 / Completed」仅表示研究状态。

帧率与抗锯齿设置的标题分别使用 UIText 1104「帧率 / FPS」和 1107「抗锯齿 / Anti-aliasing」。抗锯齿关闭档复用 1011「关 / Off」。切换语言后保留帧率和抗锯齿档位。

[研究节点](../../../Assets/Scripts/Mining/UI/MineHudResearch.cs)使用 1105 提示悬停查看与单击研究，弹窗用 1106 显示可购买状态。两条提示与平移缩放说明 1035 分开维护。

[商店与换装](../../../Assets/Scripts/Mining/UI/MineHudEquipment.cs) 采用 1108～1129。矿镐和手套的研究说明 1030、1031 使用单个目标属性值，分别替换 `{AttackDamage}`、`{Value}`。1110～1115 的 `{Value}` 分别代表工人编号、装备等级或属性。1123 按「空闲 / 持有」显示数量，1118 为操作动词 Equip，1128 为表头名词 Gear。详见[矿场文案维护](../mine-text-system/SKILL.md)。

肤色调节研究采用 1130、1131，未解锁时不显示调色控件与旧提示 1132。解锁前后切换语言，确认「Skin Color」与研究节点名称一致。调整区标题 1116 保留「肤色 / Skin tone」，重置操作复用 1084。

1109 提示开店可买奶糖兔帽、奶糖兔裙和已研究的工具。商店初始四个页签按矿镐、手套、帽子、服装排列，依次取 1133、1150、1134、1152。两种工具的空架提示分别用 1125 和 1151。1135～1138 为货架说明、取装中、职业帽及已戴状态。1139～1148 与成长表 1801～1810 依次对应前十款帽子。1154、1155 为初始装束与已穿，1156～1165 与 1901～1910 对应前十款服装。第 11 款用 1182 和 1186，第 12～15 款用 1189～1192 取帽名、1193～1196 取服装名。第 16～17 款的帽名和服装名仍用 1183～1184 和 1187～1188。1126、1135 和 1153 提示同款商品涨价。1126 还说明拾取工具后才装备，1135 和 1153 引导研究外观套装。切换语言后检查 1034 和商店的 1149 都提示左键点击工人，1149 还要说明打盹时只唤醒。价格随持有量变化，避免写进固定文案。

外观套装研究标题 1179 供游戏与研究树编辑器共用。效果模板 1180 在二至十七级分别以 `TextReplaceEnum.Name` 和 `TextReplaceEnum.Value` 接收对应帽名和服装名。切换语言后核对两件商品都使用当前语言的商店名称。

身体替换研究用 1198「身体替换 / Body Swap」和 1199，`TextReplaceEnum.Value` 取 `MineGame.BodyCount`。解锁后第五个页签和个人页共用 1197「身体 / Body」。1200 是复购与帽服限制提示，1201 在使用 AI 身体时显示。个人页的 1203「当前 / Active」也是 `StyleName` 取名的基准编号，减一得到 1202「原始身体 / Original」，加款号 1～8 得到 1204～1211。两张 UIText 工作表要保留这段连续编号，两种语言使用相同的模型名。

### 通过ID获取文本

```csharp
// 获取UI通用文本
string text = TextHandler.Instance.GetTextById(1001);

// 获取指定配置表的文本
string name = TextHandler.Instance.GetTextById("XxxInfo", 10001);
```

### 在配置Bean中使用多语言

配置表字段存储文本ID，通过属性获取本地化文本：

```csharp
public partial class XxxInfoBean : BaseBean
{
    public long name;           // 文本ID
    public long content;        // 描述文本ID
    
    [JsonIgnore]
    public string name_language { 
        get { return TextHandler.Instance.GetTextById(XxxInfoCfg.fileName, name); } 
    }
    
    [JsonIgnore]
    public string content_language { 
        get { return TextHandler.Instance.GetTextById(XxxInfoCfg.fileName, content); } 
    }
}
```

使用方式：
```csharp
XxxInfoBean info = XxxInfoCfg.GetItemData(10001);
string name = info.name_language;      // 获取本地化名称
string desc = info.content_language;   // 获取本地化描述
```

### UI中显示多语言

**方式1：使用UITextLanguageView组件（推荐静态文本）**

```csharp
// 在Prefab的Text组件上挂载UITextLanguageView
// 设置textId字段为对应的文本ID
```

**方式2：代码动态设置**

```csharp
// 普通Text
Text textUI = GetComponent<Text>();
textUI.text = TextHandler.Instance.GetTextById(1001);

// TextMeshProUGUI
TextMeshProUGUI tmpText = GetComponent<TextMeshProUGUI>();
tmpText.text = TextHandler.Instance.GetTextById(1001);
```

---

## ⚠️ 一个多语言ID承载多条文本（content / content_1 / content_2）

**这是创建带多语言的配置表时必须遵守的核心规则。**

### 规则说明

同一个多语言ID（多语言JSON里的**一行**）最多可以承载 **3 条文本**：

| contentIndex | JSON字段 | 用途约定 |
|--------------|----------|----------|
| 0（默认） | `content`   | 名称 / 主文本 |
| 1 | `content_1` | 详情 / 描述 |
| 2 | `content_2` | 额外文本（备注等） |

由 [TextManager.GetTextById](../../../Assets/FrameWork/Scripts/Component/Manager/TextManager.cs) 的 `contentIndex` 参数选择读取哪一列。textId=0 表示无文本，静默返回空串。

**因此「名称」和「详情」应当共用同一个多语言ID**，分别用 `content`（index 0）和 `content_1`（index 1）取值，**而不是分配两个独立ID**。

### 正确示例（名称+详情共用一个ID —— 标准做法）

配置表 `XxxInfo.txt`：`name` 与 `details` 指向**同一个ID**：
```json
{"name":1000001001,"details":1000001001,"id":1000001001, ...}
```

多语言表 `Language_XxxInfo_cn.txt`：一行同时给出名称和详情：
```json
{"id":1000001001,"content":"条目名称","content_1":"条目详情描述"}
```

Bean 中名称读 index 0、详情读 index 1（注意两个属性传入**同一个 id 字段**）：
```csharp
[JsonIgnore]
public string name_language {
    get { return TextHandler.Instance.GetTextById(XxxInfoCfg.fileName, name); }          // content
}
[JsonIgnore]
public string details_language {
    get { return TextHandler.Instance.GetTextById(XxxInfoCfg.fileName, name, 1); }        // content_1（同一个 id）
}
```

### 错误示例（应避免 —— 拆成两个ID）

```json
// ❌ 名称和详情各占一个独立ID，浪费ID、割裂同一条目的文本
{"id":4001001,"content":"条目名称 I"}
{"id":4001002,"content":"条目详情描述"}
```

### 何时仍可拆分

仅当名称和详情**确实需要独立复用 / 独立维护**（例如多个条目共享同一个名称但详情不同）时，才使用独立ID。**默认一律共用一个ID + content_1。**

---

## 添加新多语言文本

### 1. 添加到现有配置表

**步骤1：修改配置Bean（Partial）**

```csharp
public partial class XxxInfoBean : BaseBean
{
    // 添加新的文本ID字段
    public long new_field;
    
    [JsonIgnore]
    public string new_field_language { 
        get { return TextHandler.Instance.GetTextById(XxxInfoCfg.fileName, new_field); } 
    }
}
```

**步骤2：在Excel配置表中添加文本ID数据**（`excel_language` 对应工作表加文本行 + 配置表加 id 列值）

**步骤3：ExcelEditorWindow 导出**（生成/刷新 `Language_XxxInfo_*.txt` 与 Bean）

### 2. 创建全新的多语言配置表

**步骤1：创建配置Bean类**

```csharp
// Assets/Scripts/Bean/MVC/Game/MyFeatureInfoBean.cs
using System;
using Newtonsoft.Json;

[Serializable]
public partial class MyFeatureInfoBean : BaseBean
{
    public long name;           // 名称+详情共用的文本ID（推荐：一个ID承载 content/content_1）
    
    [JsonIgnore]
    public string name_language { 
        get { return TextHandler.Instance.GetTextById(MyFeatureInfoCfg.fileName, name); }        // content（index 0）
    }
    
    [JsonIgnore]
    public string description_language { 
        get { return TextHandler.Instance.GetTextById(MyFeatureInfoCfg.fileName, name, 1); }     // content_1（index 1，同一个 id）
    }
}
```

**步骤2：创建多语言数据**

在 `excel_language` 中加 `MyFeatureInfo` 同名工作表（名称+详情共用一个ID）：
```
id | content_cn | content_en | content_1_cn | content_1_en | ...
1  | 功能名称    | Feature    | 功能描述内容  | Feature desc | ...
```
导出后生成 `Language_MyFeatureInfo_{lang}.txt`。

**步骤3：使用**

```csharp
MyFeatureInfoBean data = MyFeatureInfoCfg.GetItemData(1);
string name = data.name_language;
string desc = data.description_language;
```

---

## 文本替换（动态参数）

当文本中包含变量时使用文本替换功能。

> ⭐ **强约定**：凡是「多语言文本里嵌入运行时数值」的场景，**一律优先使用本机制**（`TextReplaceEnum` 占位符 + `GetTextReplace`），**禁止** `string.Format("{0}")` 特判拼接、也**禁止**把数值写死进静态文本（调数值后全语种文本全部过期）。数值源须单一真实源（代码常量），UI 显示与实际逻辑引用同一常量。记忆：`feedback_text_replace_enum`。

### 定义带占位符的文本

```json
{"content":"击杀{KillNum}个敌人","id":1001}
{"content":"造成伤害{AttackDamage}","id":1002}
{"content":"生命值低于{HPRateLess}%","id":1003}
```

### 代码中使用

```csharp
// 创建替换字典
Dictionary<TextReplaceEnum, string> replaces = new Dictionary<TextReplaceEnum, string>
{
    { TextReplaceEnum.KillNum, "10" },
    { TextReplaceEnum.AttackDamage, "500" }
};

// 获取替换后的文本
string text = TextHandler.Instance.GetTextReplace(1001, replaces);
// 结果: "击杀10个敌人"
```

> **两个重载（重要区别）**：
> - `GetTextReplace(long id, dic)` —— **只从 UIText 表**(`UITextCfg`) 按 id 取模板再替换。仅适用于通用 UI 文本。
> - `GetTextReplace(string originText, dic)` —— 直接对**传入的字符串**替换。当模板来自**其他配置表**（自有 Language 表）时，必须**先**用 `GetTextById(cfgName, id, contentIndex)` 取到模板字符串，**再**调本重载。例：
>
> ```csharp
> // 优先用框架自动生成的 _language 属性取模板(带缓存), 不要手写 GetTextById(fileName, id, idx)
> string template = info.details_language; // = content_1, "累计击杀 {Name} 只"
> var dic = new Dictionary<TextReplaceEnum, string> { { TextReplaceEnum.Name, "100" } };
> string desc = TextHandler.Instance.GetTextReplace(template, dic); // "累计击杀 100 只"
> ```
>
> 占位符语法是 `{枚举名}`（如 `{Name}`/`{KillNum}`/`{Time_H}`），与 `TextReplaceEnum` 值同名；字典里给哪个键就替换哪个占位符，模板里写死的文案原样保留。

### 可用的替换类型

```csharp
TextReplaceEnum
├── Name              - 名字
├── Percentage        - 百分比
├── Time_S            - 时间（秒）
├── Time_M            - 时间（分钟）
├── Time_H            - 时间（小时）
├── KillNum           - 击杀数
├── UnderAttackDamage - 承受伤害
├── AttackDamage      - 造成伤害
├── HPRateLess        - 生命值低于百分比
├── RegainHPReceived  - 累计被治疗HP
├── RegainHPCast      - 累计施放治疗HP
├── OnFieldTime       - 在场存活时间(秒)
├── Value             - 通用数值占位（无专属语义枚举时的默认选择）
└── ValueRange        - 数值范围或双值模板中的第二个数
```

> **选键原则**：有语义占位的优先用语义占位（击杀→`KillNum`、秒→`Time_S`、百分比→`Percentage`），无合适语义时用通用 `Value`；都不合适再在 `TextReplaceEnum`（BaseGameEnum.cs）**追加**新枚举值（不改旧值）。同一数值可同时挂多个键。

---

## 切换语言

### 玩家入口约定

在合适的 UI（主界面/设置界面）提供语言选择列表：
- 按 LanguageEnum 数量实时生成列表项，展示名用 `LanguageCfg.GetLanguageShowName(language)`（"英文简称/该语言自称"，如 `cn/中文`、`en/English`），展示名数组在 LanguageBeanPartial.cs（顺序与 LanguageEnum 一致）。
- **点击切换**：`TextHandler.ChangeLanguageEnum` → `SaveGameConfig` 立即持久化 → `RefreshAllUI` + 当前 UI 重启刷新。

### 运行时切换语言

```csharp
// 切换到英文
TextHandler.Instance.ChangeLanguageEnum(LanguageEnum.en);

// 切换到中文
TextHandler.Instance.ChangeLanguageEnum(LanguageEnum.cn);
```

### 获取当前语言

```csharp
string currentLang = LanguageCfg.currentLanguage;  // "en" 或 "cn"
LanguageEnum langEnum = GameDataHandler.Instance.manager.GetGameConfig().GetLanguage();
```

### 语言切换后刷新UI

切换语言后需要手动刷新UI显示：

```csharp
// 方案1：遍历所有UITextLanguageView组件
UITextLanguageView[] textViews = FindObjectsByType<UITextLanguageView>(FindObjectsSortMode.None);
foreach (var view in textViews)
{
    view.RefreshUI();
}

// 方案2：发送全局事件通知UI刷新
EventHandler.Instance.TriggerEvent(EventsInfo.Language_Change);
```

---

## 常用代码模板

### 快速添加多语言支持到UI

```csharp
public class MyUIComponent : BaseUIComponent
{
    public Text titleText;
    public Text descText;
    
    public void SetData(long titleId, long descId)
    {
        titleText.text = TextHandler.Instance.GetTextById(titleId);
        descText.text = TextHandler.Instance.GetTextById(descId);
    }
}
```

### 带参数的多语言文本

```csharp
public string GetLevelText(int level)
{
    Dictionary<TextReplaceEnum, string> replaces = new Dictionary<TextReplaceEnum, string>
    {
        { TextReplaceEnum.Name, level.ToString() }
    };
    return TextHandler.Instance.GetTextReplace(1001, replaces);
}
```

### 防止文本换行（空格替换为不间断空格）

```csharp
// 将普通空格替换为不间断空格，防止在空格处换行
string text = TextHandler.Instance.GetTextByIdNoBreakingSpace("XxxInfo", 10001);
```

---

## 文件位置速查

| 功能 | 文件路径 |
|------|----------|
| 多语言数据Bean（自动生成） | `Assets/FrameWork/Scripts/Bean/MVC/LanguageBean.cs` |
| 多语言Bean手写扩展（含 Steam 默认语言判定） | `Assets/FrameWork/Scripts/Bean/MVC/LanguageBeanPartial.cs` |
| UI文本Bean | `Assets/FrameWork/Scripts/Bean/MVC/UITextBean.cs` |
| 游戏配置（含 language 字段、`GetLanguage()` 空串回退） | `Assets/FrameWork/Scripts/Bean/GameConfigBean.cs` |
| 语言枚举 | `Assets/FrameWork/Scripts/Enums/BaseGameEnum.cs` |
| 文本管理器 | `Assets/FrameWork/Scripts/Component/Manager/TextManager.cs` |
| 文本处理器 | `Assets/FrameWork/Scripts/Component/Handler/TextHandler.cs` |
| UI多语言组件 | `Assets/FrameWork/Scripts/Component/UI/UITextLanguageView.cs` |
| 多语言JSON文件 | `Assets/Resources/JsonText/Language_*.txt` |
| Bean代码模板 | `Assets/FrameWork/Editor/ScriptsTemplates/Excel_LanguageEntity.txt` |

---

## 注意事项

1. **文本ID唯一性**：同一配置表内的文本ID必须唯一，不同配置表可以重复
2. **textId=0 保留为「无文本」约定**：`GetTextById` 对 id=0 静默返回空串，不报「没有找到文本」错误。不需要名字的字段应配 0，而不是指向不存在的行
3. **一个ID承载多条文本**：名称与详情应共用同一个ID（`content` / `content_1` / `content_2`，最多3条），通过 `GetTextById(..., contentIndex)` 区分，禁止默认就拆成两个独立ID（详见上方 ⚠️ 专章）
4. **JSON格式**：多语言JSON文件必须使用UTF-8编码，确保中文正常显示
5. **字段命名**：配置表中的文本字段名建议与多语言属性名对应（如`name`对应`name_language`）
6. **延迟加载**：多语言文本是按需加载的，首次访问时会从JSON文件读取
7. **编辑器预览**：在Editor中可以直接使用`UITextLanguageView`预览多语言效果
