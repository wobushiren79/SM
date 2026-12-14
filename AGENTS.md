# ScreenMiner - 开发规范

## 每次开始项目任务

1. 用中文沟通。完整读取 [CLAUDE.md](CLAUDE.md)，遵循 Claude 和 Codex 共用的项目规范及下方代码规范。
2. 查看[共享记忆索引](.claude/memory/MEMORY.md)，按任务读取相关条目。新增或修改项目记忆时，在 `.claude/memory/` 中维护正文和索引。
3. 直接搜索 `.claude/agents/*.md` 和 `.claude/skills/*/SKILL.md` 文件头中的 `name`、`description`、`watched_files`。根据任务领域和涉及的文件选择相关角色与技能，完整读取所选文档。

## 共用 Agent 和 Skill

- 用户指定名称、`$名称` 或 `/命令` 时，按原文中的名称、描述和命令别名定位。标记 `disable-model-invocation: true` 的技能仅在用户显式调用时使用。
- 用户点名 Agent 时，由当前助手按角色说明处理任务，同时读取其 `skill` 或 `skills` 指向的文档。需要实际委派时，将原文路径、任务范围和共用规范交给可用的子代理。总结中列出实际使用的 Agent、Skill 和具体工作，区分读取角色指南与实际委派。
- 只在 `.claude/` 维护角色和技能。每次按当前目录内容查找，无需另建索引、注册文件或目录联接。
- 本仓库根目录就是 Unity 项目目录。`Assets/`、`Packages/`、`.claude/` 和项目脚本命令均以此为基准。文档相对链接及技能自带资源从原文所在目录解析。
- 遵循当前用户指令和运行环境要求。角色或技能说明与 `CLAUDE.md` 冲突时，以项目总规则为准。旧示例与当前源码、生成模板不符时，以源码和模板为准。例如，[普通面板](Assets/FrameWork/Editor/ScriptsTemplates/UI_BaseUI.txt) 继承 `BaseUIComponent`，[子视图](Assets/FrameWork/Editor/ScriptsTemplates/UI_BaseUIView.txt) 继承 `BaseUIView`。

## 工具和 Hook

将 Claude 文档中的读写、搜索、执行、委派和提问操作映射到当前可用工具。Claude 的工具清单、模型配置及授权说明不改变 Codex 的权限。Codex 不会自动执行 Claude 的 Hook，以下检查由助手主动完成。

- 优先使用 PowerShell 7。运行 Python 时统一通过 `.claude/scripts/run-python.ps1`，委派任务时也传达此约定。
- 修改文件前检查 `AUTO-GENERATED-DO-NOT-EDIT` 标记。按 `CLAUDE.md` 处理 Unity 序列化资源，检测连接用 `.claude/scripts/check-unity-mcp.ps1 -CheckOnly`。断开时先询问再启动，Play 验证由用户手动进行。
- 调用付费服务前核对用户授权。使用 PixelLab 前确认 MCP 可用，按项目规则每隔 60 秒轮询一次。
- 修改受关注的代码或数据后，运行 `.claude/scripts/check-watched.ps1 -Json`，核对本次任务命中的文档并同步原文。另按 `watched_files` 补查新增、暂存及 `Assets/FrameWork` 子模块内的改动。

## 代码规范

### 字符串拼接

**规范**：字符串拼接必须使用 `$""` 插值语法，不要使用 `+` 连接符。

**示例**：
```csharp
// ✅ 推荐
string result = $"{name} {value}";

// ❌ 不推荐
string result = name + " " + value;
```
