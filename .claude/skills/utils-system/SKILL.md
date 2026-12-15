---
name: utils-system
description: ScreenMiner 的工具类系统开发指南。使用此SKILL当需要创建或修改静态工具类(Util)、扩展方法(Extension)、工具类(Tools)等，包括框架层工具(Assets/FrameWork/Scripts/Utils,Extension,Tools)与游戏层工具(Assets/Scripts/Utils)的分层规范、纯函数原则、命名约定、避免热路径分配、多语言 textId 抽取、Sphere/Box/Ray 搜索工具等。
watched_files:
  - Assets/FrameWork/Scripts/Utils/
  - Assets/FrameWork/Scripts/Extension/
  - Assets/FrameWork/Scripts/Tools/
---

# 工具类系统开发指南

## 核心概念

项目工具代码按「框架层 / 游戏层」两层组织，按「Utils / Extension / Tools」三类区分用途：

```
框架层（通用、与业务无关）          游戏层（业务相关、依赖 Handler/Manager）
Assets/FrameWork/Scripts/           Assets/Scripts/
├── Utils/         静态工具函数      └── Utils/        游戏业务工具
├── Extension/     this 扩展方法                       （无独立 Extension 目录，扩展方法放框架层）
└── Tools/         构造/序列化工具
```

### 分类原则

| 类别 | 关键字 | 用途 | 示例 |
|------|--------|------|------|
| **Util** | `static class XxxUtil` | 纯函数，按业务领域聚合 | `MathUtil`、`RayUtil`、`AnimUtil` |
| **Extension** | `static class XxxExtension` + `this T` | 给已有类型挂方法，调用更自然 | `StringExtension.IsNull()`、`GameObjectExtension.SetActiveEX()` |
| **Tool** | `static class XxxTools` | 构造性/工厂性的工具集合 | `CreateTools`、`DataTools` |

---

## 框架层工具类清单

### Utils（`Assets/FrameWork/Scripts/Utils/`）

| 文件 | 用途 |
|------|------|
| **数据处理** | |
| JsonUtil | JSON 序列化/反序列化 |
| ExcelUtil | Excel 配置表读取 |
| BeanUtil | Bean 对象通用处理 |
| TypeConversionUtil | 类型转换 |
| GeneralDataUtil | 通用数据工具 |
| **图形渲染** | |
| TextureUtil | 纹理处理 |
| MeshUtil | 网格处理 |
| UGUIUtil | UGUI 工具 |
| **数学/随机** | |
| MathUtil | 数学计算 |
| RandomUtil | 随机数 |
| FastNoise | 快速噪声 |
| SimplexNoiseUtil | Simplex 噪声 |
| **游戏通用** | |
| GameUtil | 游戏通用工具 |
| SceneUtil | 场景工具 |
| RayUtil | 射线/范围检测（`OverlapToSphere/Box`、`RayToCastAllNonAlloc`（共享缓冲零 GC）等） |
| VectorUtil | 向量计算 |
| CptUtil | Component 工具 |
| DGEaseUtil | DOTween Ease 工具 |
| AnimUtil | 通用 Animator 工具（`GetAnimClipLength` 按片段名关键字读取动画时长）。`partial class`，可与游戏层同名 `AnimUtil` 共享：框架层放与业务无关的通用动画方法，游戏层放业务表现类动画方法 |
| **系统工具** | |
| FileUtil | 文件读写 |
| LogUtil | 日志（替代 Debug.Log） |
| SystemUtil | 系统信息 |
| TimeUtil | 时间格式化 |
| UnitUtil | 单位转换 |
| **反射/类型** | |
| ReflexUtil | 反射工具 |
| ClassUtil | 类型工具 |
| CheckUtil | 空值/有效性检查 |
| **资源加载** | |
| LoadAddressablesUtil | Addressables 加载 |
| LoadAssetUtil | 通用资源加载入口 |
| LoadResourcesUtil | Resources 加载 |
| LoadAssetBundleUtil | AssetBundle 加载 |
| LoadWWWUtil | WWW 加载 |
| UnityNewtonsoftJsonSerializer | Unity 适配的 Newtonsoft 序列化 |
| **异步任务** | |
| GTask | UniTask 门面（异步等待/发射/取消统一入口）：`Wait`/`WaitReal`（受/不受 timeScale 的秒级等待，负数按0、≤0仍跨一帧完成非同步返回）、`WaitFrame`/`WaitFrames(n)`/`WaitFrameEnd`（等到本帧 LateUpdate 之后，适合等 UI 布局重建完再读尺寸）、`WaitUntil`/`WaitWhile`、`WaitUntilTimeout`（带超时看门狗的条件等待，返回 bool：true=条件达成/false=超时，防永久挂起；可选 `ignoreTimeScale` 实时计时，timeScale=0 暂停场景必开否则看门狗冻结）、`WaitTween`（等 DOTween 播完，Kill/销毁也算结束；注意 DOTween 池复用：Kill 后勿再持有同一引用；均收 `GTaskCancel`，可空=不可取消）、`Run`（Forget 发射，仅用于「方法返回 `UniTask` 供他处 await、个别调用点又要发射即忘」的复用场景；发射即忘专用方法声明 `async UniTaskVoid`、调用点 `_ = Method()` 显式丢弃即可（消除未观察调用警告），OCE 静默、真异常由 UniTaskScheduler 记录，无需 try/catch；禁止 `async void`）、`WhenAll`/`WhenAny` 组合等待（直通 UniTask，组合本身不接管取消、各任务须自带取消源）、`NewCancel(gameObject)`/`NewCancelFor(Component)` 建取消源（独立命名防 null 字面量重载歧义 CS0121；链接销毁令牌自动收口，懒创建一次复用）+ `GTaskCancel.Reset()` 重建令牌/`Cancel()` 幂等取消（Cancel 后再用返回预取消令牌=立即取消，不 NRE；Cancel 内部先置空字段防回调重入、try/finally 保证 Dispose）。`CancellationToken` 为 internal 不外露。详见 CLAUDE.md「异步与定时逻辑规则」 |

### Extension（`Assets/FrameWork/Scripts/Extension/`）

| 文件 | 典型方法 |
|------|---------|
| CheckExtension | `IsNull` / `IsNotNull` |
| ColorExtension | `ToHexString` / `ToRGBAString` |
| ComponentExtension | `AddComponentEX` |
| EnumExtension | `GetEnumName` |
| GameObjectExtension | `SetActiveEX` / `FindChild` / `ShowObj` |
| ListArrayDicExtension | `ForEach` / `AddRange` |
| MonoExtension | `StartCoroutineEx` |
| RandomExtension | `RandomRange` / `RandomItem` |
| StringExtension | `IsNullOrEmpty` / `ToLong` |
| TypeExtension | 类型反射扩展 |
| VectorExtension | `ToVector2` / `ToVector3` |
| IEnumeratorAwaitExension | 协程 await 适配 |

### Tools（`Assets/FrameWork/Scripts/Tools/`）

| 文件 | 用途 |
|------|------|
| CreateTools | 通用对象构造工具 |
| DataTools | 数据处理工具 |
| RandomTools | 随机工具 |
| Serialization | 序列化工具 |
| WorldRandTools | 世界随机（确定性 seed） |

---

## 性能采样

[PerformanceUtil](../../../Assets/FrameWork/Scripts/Utils/PerformanceUtil.cs) 由当前项目的性能显示组件配对调用 `Init` 和 `Dispose`。通用界面使用 `FPSHandler`，屏幕矿工使用[游戏层性能条](../../../Assets/Scripts/Mining/UI/MinePerformanceOverlay.cs)，同一时间只由一处持有采样资源。显示时每帧 `CaptureFrame`，`Refresh` 内部每半秒更新一次。按 [Unity FrameTiming](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/FrameTiming.html) 的毫秒单位直接平均 CPU 主线程及 GPU 帧耗时。内存取 `Profiler.GetTotalReservedMemoryLong`。

Windows 使用进程处理器时间差和 PDH 的 GPU Engine 计数器。按次释放进程对象，首次查询所需缓冲时传零长度及空指针。初始化失败时关闭已创建的查询句柄。无有效读数时界面显示短横线。

## 游戏层工具类（`Assets/Scripts/Utils/`）

游戏层业务工具（依赖 Handler/Manager、读配置表的业务封装等）放在 `Assets/Scripts/Utils/`，按业务领域聚合命名（如 `XxxUtil`）。游戏层**不设独立 Extension 目录**，扩展方法统一放框架层 `Extension/`。具体业务工具清单随游戏层建立在各自业务 skill 中登记。

---

## 工具类编写规范

### 1. 类与方法签名

```csharp
public static class XxxUtil
{
    /// <summary>
    /// 方法用途说明
    /// </summary>
    /// <param name="xx">参数说明</param>
    /// <returns>返回值说明</returns>
    public static ReturnType MethodName(InputType input)
    {
        // ...
    }
}
```

- **类必须是 `static`**：禁止实例化
- **方法必须是 `static`**：纯函数风格
- **必须有 XML 注释**：遵循 CLAUDE.md「代码注释与分类规则」

### 2. 区域分组

按功能分 `#region`，不按可见性分：

```csharp
public static class GameUIUtil
{
    #region 颜色工具
    public static void SetGradientColor(Graphic graphic, string colorStr) { /* ... */ }
    #endregion

    #region 列表项 UI
    public static void SetItemUIForSimple(...) { /* ... */ }
    public static void SetItemUIForDetails(...) { /* ... */ }
    #endregion
}
```

### 3. 扩展方法归属

```csharp
// ❌ 错误：扩展方法写在 Utils 下
// Assets/Scripts/Utils/ItemsUtil.cs
public static class ItemsUtil
{
    public static string GetLanguageText(this MyTypeEnum value) { /* ... */ }
}

// ✅ 正确：扩展方法放 Extension 目录，类名带 Extension 后缀
// Assets/FrameWork/Scripts/Extension/MyEnumExtension.cs
public static class MyEnumExtension
{
    public static string GetLanguageText(this MyTypeEnum value) { /* ... */ }
}
```

### 4. 多语言 textId 不要硬编码

```csharp
// ❌ 错误：散落的魔法数
return TextHandler.Instance.GetTextById(1001);

// ✅ 正确：抽取为 const
private const int TextId_Skin_Head = 1001;
return TextHandler.Instance.GetTextById(TextId_Skin_Head);
```

### 5. 热路径性能约定（搜索/碰撞工具）

```csharp
// 循环外缓存频繁访问的上下文对象
var logic = GetSomeLogic();
for (int i = 0; i < hits.Length; i++)
{
    // 用缓存
    var target = logic.GetTargetById(...);
}

// 0 结果返回 null，不分配空 list
if (targetEntity == null) return null;
// 命中 1 个时按容量 1 分配，避免 List 默认 4 容量
return new List<T>(1) { targetEntity };
```

### 6. 禁止持有 UI 引用 / 可变静态状态

```csharp
// ❌ 错误：静态字段被多处修改
public static class GameUIUtil
{
    private static Graphic currentTarget;  // 不要这样做
}

// ✅ 正确：所有依赖通过参数传入
public static void SetGradientColor(Graphic graphic, string colorStr) { /* ... */ }
```

---

## 工具类 vs Handler/Manager 抉择

| 场景 | 选 Util | 选 Handler/Manager |
|------|---------|-------------------|
| 输入 → 输出的纯计算 | ✅ | ❌ |
| 不依赖 Unity 生命周期 | ✅ | ❌ |
| 需要持有缓存/状态 | ❌ | ✅ |
| 需要在 Inspector 暴露 | ❌ | ✅ |
| 跨场景常驻 | ❌ | ✅（单例） |
| 调用频率高、参数稳定 | ✅ | 看情况 |

---

## 常见反模式

### 1. Util 里调用 Handler 单例 → 隐藏依赖

```csharp
// ❌ Util 内部隐式依赖单例，难以单测
public static class XxxUtil
{
    public static void Do() { SomeHandler.Instance.xxx; }
}

// ✅ 把依赖作为参数传入
public static class XxxUtil
{
    public static void Do(SomeLogic logic) { logic.xxx; }
}
```

> 注：业务搜索类工具历史上常在内部取单例上下文，是历史原因；新工具应优先采用参数注入。

### 2. switch 漏 case → 静默返回 null

```csharp
// ❌ 枚举新增 case 后忘记同步外层 switch
switch (searchType)
{
    case MySearchType.AreaSphere: /* ... */ break;
    // 漏掉新增的其它形状分支
}
return null;  // 调用方拿到 null 不知道是空结果还是漏分支

// ✅ default 抛异常或写 LogUtil 标记未覆盖
switch (searchType)
{
    case MySearchType.AreaSphere: /* ... */ break;
    default:
        LogUtil.Log($"[XxxSearchUtil] 未处理的 searchType: {searchType}");
        return null;
}
```

### 3. 复制粘贴时类型交叉

按形状分组的搜索/命中工具曾出现「枚举名叫 Box 实际走 Sphere 检测」这类枚举名与实际几何形状不一致的复制粘贴事故。**新增 case 时要按枚举字面语义分组**，可以用枚举值的位运算掩码或独立的几何形状提取方法来避免。

---

## 关联模块

- 框架核心基类：[framework-core-system](../framework-core-system/SKILL.md)
- 资源加载工具（LoadXxxUtil）：[resource-loading-system](../resource-loading-system/SKILL.md)
- 配置表工具（ExcelUtil）：[excel-io](../excel-io/SKILL.md)
- 注释规范自动化：通过 `/Note` 命令触发 [csharp-auto-comment](../csharp-auto-comment/SKILL.md)
