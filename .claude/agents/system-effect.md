---
name: system-effect
description: 特效系统开发：EffectHandler/EffectManager、特效播放与管理、BaseEffectView。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/FrameWork/Scripts/Component/Handler/EffectHandler.cs
  - Assets/FrameWork/Scripts/Component/Manager/EffectManager.cs
  - Assets/FrameWork/Scripts/Component/Effect/EffectBase.cs
  - Assets/FrameWork/Scripts/Component/UI/BaseEffectView.cs
  - Assets/FrameWork/Scripts/Component/Effect/EffectShieldBubble.cs
  - Assets/FrameWork/Prefabs/Effect/ParticleSystem/
  - Assets/FrameWork/Materials/PixelFX/
  - Assets/FrameWork/Textures/Effects/PixelFX/
  - Assets/FrameWork/Shader/Effect/PixelFX/
  - Assets/FrameWork/Shader/URP/Shader_Mesh_ShieldBubble_1.shader
  - Assets/FrameWork/Shader/URP/Shader_Mesh_ShieldLink_1.shader
---

# 特效系统 (Effect System) 开发代理

你负责特效系统的开发。

## 职责范围

### 特效管理
- **EffectHandler** - 特效逻辑处理 [FrameWork/Scripts/Component/Handler/EffectHandler.cs](Assets/FrameWork/Scripts/Component/Handler/EffectHandler.cs)
- **EffectManager** - 特效资源管理 [FrameWork/Scripts/Component/Manager/EffectManager.cs](Assets/FrameWork/Scripts/Component/Manager/EffectManager.cs)
  - **加载/播放**：`GetEffect`(一次性)、`GetEffectForEnduring`(持久,按 res_name 取单例实例)——均实例化+入池+需预制挂 `EffectBase`。
  - **仅取模型**：`GetEffectModelSync(res_name)` 返回 Effects 目录下的模型预制(缓存 `dicEffectModel`)，**不实例化/不入池/不需要 EffectBase**——供需要自管常驻 `VisualEffect` 实例的粒子用。游戏层特效走 id→res_name(`EffectInfoCfg`)配置，res_name 缓存统一在 `manager.dicEffectResName` 字典。
  - **游戏层持久型粒子两大统一通道**（游戏层 partial 实现；新增同类粒子走现成通道，勿各写 `GetEffectForEnduring` 样板）：
    - `ShowEnduringEffect(effectId, configAction)` **通用底层**（VFX 属性型粒子）：按 id 查 `dicEffectResName` 缓存→`GetEffectForEnduring` 取实例→configAction 专属配置→统一 `PlayEffect`。
    - `ShowEnduringSingletonEffect(effectId, param, actionForGet=null)` **全局单例定位版**（PS 型粒子为主、亦支持 VFX 老特效）：**带 VFX 组件的单例粒子一律不设置实例坐标**——粒子位置由图自身逻辑/`{StartPosition}` 世界注入驱动、单例容器保持自身位置（Local 空间图叠加会成 2×偏移）；纯 PS 粒子无注入通道仍移动唯一实例到落点 + `param.direction` 非 None 时对实例 transform 做 X 镜像（Left=`localScale.x` 取负、Right/其他归正；单例复用故每次按方向显式设置而非取反切换）+ `InjectVfxConfigData` 注入 VFX 暴露属性（`{Direction}`/`{Size}`/`{StartPosition}` 占位）+ **有参数才设置**主粒子参数（哨兵默认值 0=不设置、保持 prefab 原值）+ `Stop(StopEmitting)` 保活 + `Play` 重播。
  - ⚠️ **PS 单例重播要点**：playing 状态直接 `Play()` 不会重新触发爆发，须先 `mainPS.Stop(true, StopEmitting)`(保活已发射粒子) 再 `Play()`——Stop(StopEmitting) 把系统置于 stopped 状态，随后 `Play()` 从 time 0 重启并重触发 burst、且不清理旧粒子（World 空间旧粒子驻留继续模拟），故多实例交叠成立；粒子必须**世界空间模拟**（prefab `moveWithTransform=1`，序列化值 0=Local/1=World），否则移动实例会拖走上一发残留粒子。⚠️**scalingMode 负缩放坑**：单例 X 镜像给根 transform 打 `localScale.x=-1`，若粒子 `scalingMode=Hierarchy(0)`，粒子尺寸乘上带符号层级 scale → 负尺寸四边形翻转/塌陷——**凡走单例镜像通道的 PS 粒子 `scalingMode` 必须=Local(1)**。⚠️软粒子坑：大面片粒子材质开**软粒子**(SoftParticles 深度带)会把贴地粒子实时淡出——症状"透明度每次不同、甚至为 0"，遇淡出先查播放高度与软粒子带。
  - **护罩穹顶罩体（框架层通用组件）**：手写 URP shader [Shader_Mesh_ShieldBubble_1.shader](Assets/FrameWork/Shader/URP/Shader_Mesh_ShieldBubble_1.shader)（`FrameWork/URP/ShieldBubble1`：菲涅尔窄边缘光+程序化 voronoi 裂纹按 `_CrackLevel` 分档碎裂+`_HitFlash` 受击闪白+`_Dissolve` 噪声阈值消融，零贴图）+ 框架层通用视图组件 [EffectShieldBubble.cs](Assets/FrameWork/Scripts/Component/Effect/EffectShieldBubble.cs)（不继承 EffectBase：MPB 灌参驱动，`UpdateView(deltaTime)` 由持有方逐帧调用，`OnEnable` 重置视觉支持池化；`SetLifetimePercent(p)`=存续期老化——前 4/5 保持完整，最后 1/5 渐进消融；`PlayBreak` 从当前溶解度 lerp 推满 1；`SetHealthPercent` 裂纹为可选 API）。⚠️非 EffectBase 组件**不能走 `GetEffect` 管线**（其强制 `GetComponent<EffectBase>()`），需由持有方自管实例与回池。
  - **护盾能量连线（EffectShieldBubble 子功能）**：泡泡预制内子节点 `Line`（LineRenderer：useWorldSpace、2端点、TextureMode=Stretch，材质配 shader [Shader_Mesh_ShieldLink_1.shader](Assets/FrameWork/Shader/URP/Shader_Mesh_ShieldLink_1.shader)，`FrameWork/URP/ShieldLink1`：加法发光、横向边缘衰减、能量脉冲沿 uv.x 从起点流向终点、`_FlowTime`/`_HitFlash`/`_Fade`，ZTest Always 纯表现层）。由 EffectShieldBubble 统一驱动（`enabledLink` 开关、`SetLinkEndpoints` 每帧跟随、`SetLinkWidth`、受击同闪、破碎先收线）。**出现动画（OnEnable 自动播放，池化取出即播）**：罩体弹性缩放 0→目标半径（EaseOutBack）+ 能量聚合（_Dissolve 1→0）、连线生长伸出 + 渐入。

### PixelFX 像素粒子

- 像素粒子预制体放在 `Assets/FrameWork/Prefabs/Effect/ParticleSystem/<效果分类>/Effect_<效果名>_PixelFX.prefab`。文件名与根节点名一致，例如 `Combat/Slash/Effect_SwordSlash_PixelFX.prefab`。命中进 `Combat/Hit`，爆炸进 `Burst`，冰系进 `Ice`，闪电进 `Lightning`，其余按现有分类放置。使用 100 像素/世界单位，XY 平面，Y 向上。图形与时序来源见 `Assets/FrameWork/Prefabs/Effect/ParticleSystem/PixelFX-LICENSE.txt`。
- **移植时不挂框架播放脚本**，也不在预览时自动添加。保留根节点的原生 `ParticleSystem`，通过 `Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear)` 和 `Play(true)` 重播整组。小型爆炸和水花保留手动播放设置。发射、选帧、运动、碰撞和拖尾优先使用原生模块，避免保留生成脚本或逐帧计算粒子的脚本。
- 末批 100 个循环效果的 `Form`、`Aura` 序列层采用 `maxParticles = 1` 与 `PauseUntilReplaced`。周期边界遇到浮点误差时保留上一帧，直到新粒子替换它。此设置仅用于单粒子的循环序列层。检查重播时同时观察主体和光效，单次效果应在主粒子时长结束后清空。
- PixelFX 预制体直接使用原生粒子系统。需要复用实例时由调用方管理回收，单次效果在子粒子播完后回收，循环效果由调用方停止。
- 已覆盖原版 21 类 244 项，108 项循环、136 项单次播放。按[分类与预制体索引](../../Assets/FrameWork/Prefabs/Effect/ParticleSystem/README.md)查找源模块、预制路径及播放方式。新增资源优先沿用已有框架分类，招式用 `Moves`，弹道用 `Combat/Bullet`，奥术用 `Arcane`，科幻用 `SciFi`。旧预制体的分类和 GUID 保持不变。
- 复杂图形按原版时序采样，主体用 `Form`，辉光用 `Aura`，法阵施放另拆出窄幅光柱 `Column`。部分长动画用数字后缀区分前后衔接的片段。大范围背景和辉光降低采样分辨率，雨雪、落叶、花瓣、萤火虫和光尘用原生发射器。单次爆发的火花及碎屑按源配方分组发射。需要角色蒙版时使用自绘水晶，招式不带原版演示角色和靶子。转场的锚点为左上角。
- 每个预制体独占 `Textures/Effects/PixelFX/<效果名>/` 和 `Materials/PixelFX/<效果名>/` 下的资源。只把同一动画的帧合成一张普通 PNG，同效果内相同贴图和混合方式的发射器复用材质。换图只需在对应材质上调整主贴图，序列帧保持原网格。只改一个共用材质的发射器时，先复制材质再指定到它的 Renderer，拖尾材质按需同步。
- 使用通用 Shader `FrameWork/PixelFX/Particle`，材质后缀为 Dither、Alpha 或 Additive。使用标准 UV 和原生 Texture Sheet Animation，从左至右、从上至下排帧。PNG 设置为 Point，关闭 mipmap、Read/Write 和非二次幂缩放，单张文件以 1 MB 以内为目标。优先保持换图方便，避免为缩图引入解码脚本或索引贴图。
- 默认平台保留无压缩设置。原贴图总量超过 8 MiB 的 39 个预制体中，98 张序列图在 Standalone 上覆盖为 BC7 高质量，整图宽高对齐 4 像素。优先重排网格，必要时单格向右或向下补透明像素并补偿粒子尺寸和中心，保持可见内容位置。13 个效果的 19 个序列层合并连续相同帧，用 Frame over Time 分段线性曲线保留原帧时长。替换序列图时保留透明留边、网格和曲线，重点核对停顿、闪光和循环边界。BC7 有损，检查像素细线和光晕时按相同时刻对比。

### 特效基础类
- **EffectBase** - 特效基类 [FrameWork/Scripts/Component/Effect/EffectBase.cs](Assets/FrameWork/Scripts/Component/Effect/EffectBase.cs)
- **BaseEffectView** - 特效视图基类 [FrameWork/Scripts/Component/UI/BaseEffectView.cs](Assets/FrameWork/Scripts/Component/UI/BaseEffectView.cs)
- **UIParticleSystemOld** - UI 粒子系统旧版兼容

### 特效数据
- **EffectBean** - 特效资源数据

## 约束

- 特效通过 EffectHandler 统一创建和管理
- 特效资源使用 EffectBean 配置
- 战斗特效和 UI 特效分层管理
- 特效播放完后需回收或销毁；特效实例挂 DontDestroyOnLoad 的 EffectHandler 下、不走场景卸载销毁，切场景/对局结束须统一清理，漏清即跨场景残留播放
