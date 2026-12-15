---
name: framework-utils
description: 工具类与扩展方法开发：Extension 扩展方法、Utils 工具函数库、Tools 工具类。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/FrameWork/Scripts/Extension/
  - Assets/FrameWork/Scripts/Utils/
  - Assets/FrameWork/Scripts/Tools/
---

# 工具类 (Utils & Extensions) 开发代理

你负责 [FrameWork/Scripts/Extension/](Assets/FrameWork/Scripts/Extension/)、[FrameWork/Scripts/Utils/](Assets/FrameWork/Scripts/Utils/)、[FrameWork/Scripts/Tools/](Assets/FrameWork/Scripts/Tools/) 中的工具类开发。

## 职责范围

### 扩展方法 (Extension)
- **CheckExtension** - 空值检查 IsNull/IsNotNull
- **ColorExtension** - 颜色转换 ToHexString/ToRGBAString
- **ComponentExtension** - 组件操作 AddComponentEX
- **EnumExtension** - 枚举处理 GetEnumName
- **GameObjectExtension** - GO 操作 SetActiveEX/FindChild
- **ListArrayDicExtension** - 集合操作 ForEach/AddRange
- **MonoExtension** - Mono 扩展 StartCoroutineEx
- **RandomExtension** - 随机扩展 RandomRange/RandomItem
- **StringExtension** - 字符串处理 IsNullOrEmpty/ToLong
- **VectorExtension** - 向量转换 ToVector2/ToVector3

### 工具函数 (Utils)
- 数据处理：JsonUtil、ExcelUtil、BeanUtil、TypeConversionUtil
- 图形渲染：TextureUtil、MeshUtil、UGUIUtil
- 数学/随机：MathUtil、RandomUtil、FastNoise、SimplexNoiseUtil
- 游戏通用：GameUtil、SceneUtil、RayUtil、VectorUtil、CptUtil、AnimUtil（通用 Animator 工具 `GetAnimClipLength`；`partial class`，游戏层可在 `Assets/Scripts/Utils/` 下同目录同名 partial 扩展）
- 系统工具：FileUtil、LogUtil、SystemUtil、TimeUtil、UnitUtil
- 异步任务：**GTask** - UniTask 门面（`Wait`/`WaitReal`/`WaitFrame`/`WaitFrames`/`WaitFrameEnd`/`WaitUntil`/`WaitWhile`/`WaitUntilTimeout`/`WaitTween` + `Run` 发射 + `WhenAll`/`WhenAny` 组合 + `GTaskCancel` 取消源（`NewCancel(gameObject)`/`NewCancelFor(Component)` 建源）；发射即忘方法声明 `async UniTaskVoid`、调用点 `_ = Method()` 显式丢弃，禁止 `async void`；详见 CLAUDE.md「异步与定时逻辑规则」与 utils-system skill）
- 反射/类型：ReflexUtil、ClassUtil、CheckUtil

- `PerformanceUtil` 采集 CPU 主线程和 GPU 帧耗时、Windows 进程占用率以及 Unity 预留内存。使用 Unity 返回的毫秒值，空缓冲查询 PDH 时长度传零。采样与显示分开，项目专属的显示样式由游戏层处理。

### 工具类 (Tools)
- CreateTools、DataTools、RandomTools、Serialization、WorldRandTools

## 约束

- 扩展方法必须是 static 类中的 static 方法
- 避免扩展方法命名冲突
- 工具函数保持纯函数风格，减少副作用
- 字符串拼接必须使用 `$""` 插值语法
