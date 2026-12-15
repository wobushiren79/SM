# 矿工与搬运工共用角色

将 `Assets/LoadResources/Characters/Worker/Worker.prefab` 拖入场景。角色约 1.88 个 Unity 单位高，原点在脚底，面朝局部 −Z。项目默认相机可直接看到正脸。要接近预览效果，可将角色的 Y 轴旋转设为 −28°，正交相机从水平线向下俯视约 17°。

![左侧待机、右侧原地移动](Worker.gif)

## 动画

`Worker.controller` 默认播放 `Idle`，通过布尔参数 `IsMoving` 在两段循环之间切换。两段动画都保存在 `Worker.fbx` 中。待机周期为 2.4 秒，移动周期为 0.8 秒。两者都不驱动根节点位移。游戏逻辑负责移动角色，标准比例下可从约 0.89 单位/秒的移动速度开始匹配步幅。

```csharp
animator.SetBool("IsMoving", isMoving);
```

## 外观

选中 `Skin.mat` 可调所有共用该材质的小人。只改某个实例时，给它的 `Skin` 节点设置 `MaterialPropertyBlock`。保留已有属性，在外观变化时更新一次即可。

| Shader 属性 | 用途 |
| --- | --- |
| `_BaseColor` | 肤色，默认纯白。明暗由 Shader 计算，发色使用独立的 `Hair.mat`。 |
| `_BodyWidth` | 0.80 至 1.30，默认 1。只沿身体的横轴变化，头、脸、发型保持原尺寸。 |
| `_Expression` | 0 默认，1 微笑，2 专注，3 闭眼。 |
| `_ExpressionMap` | 256×64 的 R8 单通道遮罩，横排四格，每格 64×64。替换时使用黑底白图案，选择 Single Channel 的 Red 通道，关闭 sRGB 并设置 Clamp。 |
| `_InkColor`、`_OutlineWidth` | 控制五官与轮廓的颜色、外描边宽度。 |

```csharp
var skin = worker.transform.Find("Skin").GetComponent<SkinnedMeshRenderer>();
var appearance = new MaterialPropertyBlock();
skin.GetPropertyBlock(appearance);
appearance.SetColor("_BaseColor", Color.white);
appearance.SetFloat("_BodyWidth", 1.15f);
appearance.SetFloat("_Expression", 1f);
skin.SetPropertyBlock(appearance);
```

![体宽从左到右为 0.80、1.00、1.30](Widths.png)

在 `Rig/Hips/Spine/Head/Hair` 下替换 `SidePart` 即可换发，也可以关闭整个 `Hair`。挂点位于头部中心。新发型按原发型的局部坐标制作。动画只驱动头骨，无需重做动画。

体宽只改变渲染顶点。碰撞体和手部挂点不会自动缩放。以后使用 `Grip.L` 或 `Grip.R` 挂道具时，可将挂点世界位置换算到角色根节点的局部空间，将局部 X 乘以同一体宽后再转换回世界坐标，并将结果应用到道具。

## 模型源文件

`Worker.blend` 使用 Blender 4.5 制作，包含蒙皮、骨架、两段 Action 和打包的表情图。表情使用第二套 UV。顶点色 `Shape` 的 R、G、B 分别控制环境遮蔽、体宽影响和脸部遮罩。请保留这些数据和骨骼路径。

修改并保存源文件后，可从项目根目录用 Blender 后台导出。

```powershell
blender --background --factory-startup --python ArtSource/Worker/ExportWorker.py
```

脚本在源文件旁输出 `Worker.fbx`，自动减面并生成反向描边层。确认成果后用它替换 Unity 目录里的同名 FBX，保留原有 `.meta`。表情贴图可直接在 Unity 中替换。预览中的地面与接触阴影只用于展示。

## 矿场使用的轻量网格

换模后，在 Unity 编辑态执行「游戏 → 屏幕矿工 → 重建工人轻量网格」。[生成工具](../../Assets/Editor/MineWorkerMeshes.cs) 从预制体读取原模型，更新 `Assets/Resources/MineWorkerBody.asset` 和 `MineWorkerHair.asset`。身体保留脸部、脚底、反向描边和四权重蒙皮。游戏只在绑定矿场工人时换用这两张共享网格，直接预览预制体仍可看到原模型。更换发型节点或骨骼时同时核对 [WorkerRig.BindMeshes](../../Assets/Scripts/Mining/Art/WorkerRig.cs)。
