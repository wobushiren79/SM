---
name: framework-editor
description: Unity 编辑器工具开发：编辑器窗口、Inspector 扩展、Hierarchy 扩展、代码模板生成、资源管理工具。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: editor-extension-system
watched_files:
  - Assets/FrameWork/Editor/
---

# 编辑器工具 (Editor) 开发代理

你负责 [FrameWork/Editor/](Assets/FrameWork/Editor/) 中的所有编辑器扩展开发。

## 职责范围

### 编辑器窗口
- **BaseUICreateWindow** - UI 脚本创建向导
- **MVCEditorWindow** - MVC 代码生成
- **ExcelEditorWindow** - Excel 配置导出（`CreateEntity` 生成 `*Bean.cs`+`Cfg`；含 `valid` 列的表自动生成 `valid!=0` 过滤，详见关联 Skill）
- **UIEditorWindow** - UI 代码生成
- **AddressableWindow** - Addressable 管理。尚无 Addressables 配置时，`AddressableUtil.AddCallBackForAssetChange` 跳过域重载时的事件注册，不创建默认资源。
- **SpineWindow** - Spine 工具（皮肤提取 + 动画预览双页签，预览页签见 SpineWindowPreview.cs partial）
- **NodeBaseEditorWindow** - 节点编辑器
- **AnimSearchWindow** - 动画搜索
- **ImageResWindow** - 图片资源管理
- **PixelArtPreviewWindow** - 像素图预览工具（多文件夹选择/拖拽 → Grid 预览全部图片 → 点击 Ping 定位；虚拟滚动 + AssetPreview 异步缩略图 + 预览缓存优化大量图片）
- **ParticlePreviewWindow** - `框架/工具弹窗/粒子预览`。从 `Prefabs/Effect/ParticleSystem` 和 `Prefabs/Effect/VFX` 按目录、来源和关键词筛选，在独立编辑态场景中查看原生粒子与 VFX Graph。目录、取景模拟和图形输入分别由同目录的 `ParticlePreviewCatalog`、`ParticlePreviewStage`、`ParticlePreviewVfx` 负责，只改临时副本。

### Inspector 扩展
- **InspectorBaseUIComponent** - UI 组件 Inspector
- **InspectorBaseUIView** - UI View Inspector
- **InspectorEffectBase** - 特效 Inspector
- **InspectorMaskUIView** - 遮罩 Inspector
- **InspectorFlowerSeaInstanceRenderer** - 花海渲染器 Inspector（全参数中文化标注+悬停提示、按 textureMode 条件显示贴图字段、图集行列子集 toggle 网格点选、重新生成/重置消散/测试踩踏按钮、总数/已消散状态行）

### Hierarchy 扩展
- **HierarchySelect** / **HierarchySelectPopupSelect**

### 代码模板
- [Assets/FrameWork/Editor/ScriptsTemplates/](Assets/FrameWork/Editor/ScriptsTemplates/)

## 约束

- 编辑器代码放在 `Editor/` 目录下，不会打包到运行时
- 使用 `MenuItem` 或 `CustomEditor` 等 Unity 编辑器 API
- 修改代码模板时确保生成代码符合项目规范

## 关联 Skill

详细开发指南请参考: [editor-extension-system](../skills/editor-extension-system/SKILL.md)
