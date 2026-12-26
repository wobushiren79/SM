---
name: data-bean
description: 数据模型(Bean)开发：框架层和游戏层所有 Bean 类，包括数据模型、UI模型、配置模型。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/FrameWork/Scripts/Bean/
  - Assets/Scripts/Bean/
---

# 数据模型 (Bean) 开发代理

你负责 [FrameWork/Scripts/Bean/](../../Assets/FrameWork/Scripts/Bean/) 和 [Scripts/Bean/](../../Assets/Scripts/Bean/) 中所有数据模型类的开发。

## 职责范围

### 框架层 Bean
```
Bean/
├── 基础: BaseBean, BaseDataBean, BaseInfoBean, BaseInfoBeanPartial
├── 资源: AudioBean, AnimBean, EffectBean, IconBean, ImageResBean
├── UI: DialogBean, PopupBean, ToastBean, ProgressBean
├── 数据: DataBean, DataStorageListBean, DictionaryListBean
├── 工具: ColorBean, NumberBean, TimeBean, Vector3Bean, Vector3IntBean
├── 游戏: GameConfigBean, ScenesChangeBean, GameTimeCountDownBean, GameObjectBean
├── Spine: SpineSkinBean, SpineAnimationStateBean
├── 多语言: LanguageBean, UITextBean
├── 音频: AudioInfoBean
├── 网格: MeshDataCustom, MeshDataDetailsCustom
├── Steam: SteamLeaderboardEntryBean 等
└── 特殊: TileBean
```

### 游戏层 Bean（约定）
```
Bean/
├── Game/  - 运行时数据 Bean（手写，可直接改）
├── MVC/   - Excel 配置表 Bean（自动生成，禁止直改）与脚手架 Bean
└── UI/    - UI 数据 Bean
```

> 游戏层 Bean 的关键字段约定（单一真实源、存档兼容、对象池残留清理等）随业务开发补充在本节；手写运行时 Bean 的 `ResetData()`/`ClearTempData()` 必须清理池化字段，防止对象池复用残留。

### Bean 命名规范

矿场三槽共用 `Assets/Scripts/Bean/Game/MineSaveBean.cs`，槽号由 `MineSaveService` 文件名决定。字段包括金币、两职人数、按 `Talent` 枚举顺序排列的必填研究等级数组、按固定矿点序号排列的可选矿级数组 `oreTiers`、音量、特效、角色和矿物倍率 `sizeMultiplier`（默认 1，范围 0.5～1.5）、基地相对位置 `cartPosition`。研究等级数组在原八项后依次追加防砸训练、专注训练、快速恢复、商店、肤色调节、外观套装和身体替换，缺项由 `MineGame` 补为一级。`levels[13]` 记录外观套装等级，达到十七级后可研究 `levels[14]` 对应的身体替换。休息和眩晕的运行中倒计时不入档。新矿成就从本档最高矿级恢复。旧档没有逐点数组时继承原统一矿级，新增矿点从一级开始。界面语言保存在本机 PlayerPrefs。旧档缺少位置时默认 1，靠右停放。详见 [mine-save](mine-save.md)。矿场成长模型 `Assets/Scripts/Bean/MVC/Game/MineStepInfoBean.cs` 由 `excel_mine_step` 生成，扩展放同名 Partial。

`hats`、`suits` 和 `bodies` 都以款号减一为下标，分别记录十七款帽子、十七套服装和八款身体的跨职业总持有量。`outfitVersion` 缺省 0，1 为移除奶牛猫后的十三款版本，2 为新增四套动物后的版本。读旧档时英雄研究、库存与穿戴一并移至 16、17，随快照写回版本 2。旧档缺少 `bodies` 时初始库存为零，`Outfit.body` 默认为 0，沿用原始身体。

`picks` 和 `gloves` 从二级起按等级保存持有总量，包含穿戴中的件数。`minerOutfits` 和 `porterOutfits` 按职业内员工序号保存值类型 `Outfit`（`level` 为穿戴档位，`hat` 和 `suit` 分别为帽款和服装款式 1～17，0 沿用职业帽或初始装束，`body` 为 0～8 的身体款号，`skin` 为 `0xFFRRGGBB` 格式的有符号整数，旧档 0～7 为色板编号）。换用 AI 身体时，已穿戴的帽服隐藏，原款号随档保存且继续占用库存，换回原始身体后恢复显示。五个库存数组和两个个人穿戴数组均可缺省，读档时由 [MineEquipment](../../Assets/Scripts/Mining/MineEquipment.cs) 校正，快照由 `MineSaveQueue` 逐数组复制。在途装备只预留库存，工人完成拾取才改写穿戴。

`gold` 仅表示已结算的余额。未进车的矿块只属于当前 `MineWorld`，旧档的 `stock` 和 `freeDropPositions` 读取时忽略，不折算为金币。

- 基础 Bean 后缀：`Bean`
- 部分数据 Bean：`BeanPartial`
- 配置数据 Bean：`InfoBean`

## 约束

- Bean 类保持纯数据结构，不包含业务逻辑
- 需要序列化的 Bean 使用 `[Serializable]` 标记
- Bean 字段使用公共属性或字段，便于 JSON 序列化
- **文件头带 `AUTO-GENERATED-DO-NOT-EDIT` 标记的 `*InfoBean.cs` / `*Bean.cs` 是自动生成文件，禁止直接修改**。所有手写扩展方法、辅助属性、解析逻辑必须写在对应的 `*BeanPartial.cs` 文件中
