---
name: feedback-pixelfx-prefabs
description: PixelFX 原生粒子预制体的命名、目录和脚本挂载约定
metadata:
  type: feedback
---

后续移植的预制体放在 `Assets/FrameWork/Prefabs/Effect/ParticleSystem/<效果分类>/`。文件名和根节点名统一用 `Effect_<效果名>_PixelFX`，例如 `Effect_SwordSlash_PixelFX`。

移植和预览阶段都直接使用 Unity 原生粒子系统，不自动添加播放脚本。需要对象池时由使用方接入。查找效果时使用[预制体索引](../../Assets/FrameWork/Prefabs/Effect/ParticleSystem/README.md)。请沿用[特效系统中的 PixelFX 约定](../agents/system-effect.md#pixelfx-像素粒子)。
