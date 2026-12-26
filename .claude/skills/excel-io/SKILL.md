---
name: excel-io
description: 使用 openpyxl 读取和写入 Excel (.xlsx) 配置表。当需要直接读取或修改 Assets/Data/Excel/ 下的配置表数据时使用此 SKILL。
tools: Read, Write, Edit, Glob, Grep, Bash
---

# Excel 读写操作指南 (openpyxl)

## 核心规则

- **唯一允许的库**：`openpyxl`，禁止使用 `xlrd`、`xlwt`、`xlwings`、`pandas.read_excel`
- **编码**：UTF-8（openpyxl 默认行为，无需额外指定）
- **脚本存放位置**：`.claude/scripts/`
- **写入前必须确认**：修改配置表前先读取确认内容，写入后告知用户已变更的行列
- **写入前建议加 `--backup`**：自动生成 `*.bak`；任务完成后视情况清理或保留
- **新增数据按 id 升序插入**：新增配置行时，不要直接追加到表格末尾，而要根据 id 由小到大插入到中间对应位置，保证整张表 id 始终升序。`excel_add_row.py` 已默认按 id 排序插入（仅当新 id 比所有现有 id 都大时才落到末尾）；除特殊需求外，禁止用 `--append` 强制追加打乱排序。

## 配置表行布局（重要规范）

**所有配置表统一使用 3 行表头**，数据从第 4 行开始：

| 行号 | 用途 | 示例 |
|------|------|------|
| 1 | **列名**（英文） | `id`, `class_entity`, `hp` |
| 2 | **数据类型** | `long`, `string`, `int`, `float` |
| 3 | **中文说明** | `序号`, `类型1:攻击模块...` |
| 4+ | **实际数据** | `1001`, `BuffPreEntityForHPRateLess`, ... |

所有项目脚本默认 `--header-rows 3`，无需手动指定；如某张表布局不同可显式覆盖该参数。

## 配置表目录

```
Assets/Data/Excel/                   # 原始 Excel 配置表
Assets/Resources/JsonText/           # 导出的 JSON 文本（由编辑器工具生成）
```

## 通用工具脚本

| 脚本 | 用途 | 说明 |
|------|------|------|
| `.claude/scripts/excel_read.py` | 读取 Excel 全表/列/前 N 行 | 输出包含 3 行表头，便于查看类型与说明 |
| `.claude/scripts/excel_schema.py` | 查看 Sheet 列表 / 单 Sheet 表头 / 样例数据 | 自动跳过类型行/说明行展示数据样例 |
| `.claude/scripts/excel_find.py` | 按列条件查询/过滤行 | 支持精确/包含/范围匹配，跳过表头 |
| `.claude/scripts/excel_add_row.py` | 新增配置行 | 默认 id 查重，并按 id 由小到大插入正确位置（非追加末尾） |
| `.claude/scripts/excel_write.py` | 修改已有单元格 | 支持按行列、按 ID 单列、按 ID 多列三种模式 |
| `.claude/scripts/excel_delete_row.py` | 删除配置行 | 表头行受保护，支持 `--dry-run` 预览 |

> 下文示例为简洁写作 `python .claude/scripts/...`；实际执行时一律通过包装脚本（裸 `python` 不一定在 PATH，且写死 python.exe 绝对路径违反 CLAUDE.md「Python 执行规则」）：
> `powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".claude/scripts/run-python.ps1" .claude/scripts/excel_xxx.py [参数...]`

## 1. 查看表结构 (excel_schema.py)

```bash
# 列出文件内所有 Sheet 及行列数
python .claude/scripts/excel_schema.py --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx"

# 查看指定 Sheet 的表头（列名 + 类型 + 中文说明）
python .claude/scripts/excel_schema.py --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" \
  --sheet ExampleInfo --sample 3
```

## 2. 读取数据 (excel_read.py)

```bash
# 前 5 行（含类型/说明行）
python .claude/scripts/excel_read.py --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" --rows 5

# 只输出指定列
python .claude/scripts/excel_read.py --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" \
  --col id --col name --col remark
```

## 3. 查询过滤 (excel_find.py)

```bash
# 精确匹配
python .claude/scripts/excel_find.py --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" \
  --where id=1001 --col id --col name

# 多条件 AND
python .claude/scripts/excel_find.py --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" \
  --where item_type=1 --col id --col name

# 包含匹配（子串）
python .claude/scripts/excel_find.py --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" \
  --like remark=测试 --col id --col remark

# 数值范围
python .claude/scripts/excel_find.py --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" \
  --gt id=1000 --lt id=2000 --col id --col name
```

## 4. 新增配置行 (excel_add_row.py)

```bash
# col=value 形式（推荐）
python .claude/scripts/excel_add_row.py \
  --path "Assets/Data/Excel/excel_example_pre_info[示例前置信息].xlsx" \
  --set id=999001 --set class_entity=MyEntityForTest --set remark=测试备注 \
  --backup

# JSON 形式（适合大量字段；PowerShell 内层引号需转义）
python .claude/scripts/excel_add_row.py \
  --path "Assets/Data/Excel/excel_example_pre_info[示例前置信息].xlsx" \
  --json '{"id":999001,"class_entity":"MyEntityForTest","remark":"测试备注"}' \
  --backup
```

- 默认拒绝重复 `id`，可用 `--allow-duplicate-id` 关闭
- **默认按 `id` 由小到大插入到正确位置**（不再无脑追加末尾）；新 id 比所有现有 id 都大时才落到末尾
- 如确需强制追加到末尾（不排序），加 `--append`（一般不推荐，会打乱 id 升序）
- 未指定的列保持空值

## 5. 修改单元格 (excel_write.py)

```bash
# 模式一：按行列号修改
python .claude/scripts/excel_write.py \
  --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" \
  --row 5 --col 4 --value 500 --backup

# 模式二：按 ID 修改单列
python .claude/scripts/excel_write.py \
  --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" \
  --find-col id --find-id 1001 --set-col hp --value 500 --backup

# 模式三：按 ID 批量修改同行多列（推荐用于多字段更新）
python .claude/scripts/excel_write.py \
  --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" \
  --find-col id --find-id 1001 --set hp=500 --set atk=80 --set remark=示例 \
  --backup
```

## 6. 删除配置行 (excel_delete_row.py)

```bash
# 先预览（不写入）
python .claude/scripts/excel_delete_row.py \
  --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" \
  --id 1001 --dry-run

# 真正删除（表头第 1~3 行受保护，会被拒绝）
python .claude/scripts/excel_delete_row.py \
  --path "Assets/Data/Excel/excel_example_info[示例信息].xlsx" \
  --id 1001 --backup
```

## 配置表速查

本项目配置表随业务逐步建立，**不内置固定清单**。用 `excel_schema.py` 现场查看任意表的 Sheet 列表与表头：

```bash
# 列出某 Excel 文件内所有 Sheet 及行列数
python .claude/scripts/excel_schema.py --path "Assets/Data/Excel/<文件名>.xlsx"
```

## 典型工作流

### 工作流 A：新增一条配置（以某前置条件表为例）
1. `excel_schema.py --sheet <SheetName> --sample 1` 查看列结构和样例值
2. `excel_find.py` 检查目标 id 是否已存在
3. `excel_add_row.py --set ... --backup` 新增
4. `excel_find.py --where id=<新id>` 验证
5. Unity Editor → `Custom/工具弹窗/Excel编辑器` 重新导出 JSON

### 工作流 B：批量调整某行数值
1. `excel_find.py --where id=<id>` 看当前值
2. `excel_write.py --find-col id --find-id <id> --set col1=v1 --set col2=v2 --backup`
3. `excel_find.py --where id=<id>` 复核
4. Unity Editor 导出 JSON

### 多级研究与双语配置联动

1. 先核对成长表的分组用途。矿场组 9、10 留给招募，组 11～13 为员工研究，组 14、17、21 分别为商店、肤色调节和身体替换研究，`amount` 用 0、1 表示关闭和开放。每组按 `组号 × 100 + 等级` 插入，检查等级连续、费用和效果单位。组 3、6、7 分别配置一至十级矿石、矿镐和手套。组 15、16 只售二至十级工具，一级工具自带。校验商品等级与组 6、7 的研究等级一一对应，属性值仍取研究行。第 18、19、22 组分别配置帽子、服装和身体。五组商品的 `cost` 填首价，`amount` 填每件加价占首价的百分数（当前为 25）。导出后按[交易规则](../mine-trade-system/SKILL.md)核对首件、复购和末件。
2. 两张 UIText 工作表按相同 ID 升序插入。语言表填写中英文，登记表同步中文和引用 ID。核对每个模板两种语言中的占位符及出现次数。将 1037～1040 和 1166～1170 的中英文矿名依次代入 1087，核对九项成就标题（1088～1091、1171～1175）与矿种一一对应。调整矿种顺序时保留等级对应的文本 ID，例如三级银矿使用 1038，成就「银光初现」使用 1089。
3. 导出后重新读取成长表、两种语言和登记表的 JSON，逐行比对字段。矿场换算规则见[矿场文案维护](../mine-text-system/SKILL.md)。

外观套装研究用 2001～2017，按款号核对 `level` 与 `amount`。2001 费用为零，1402 开店后默认上架第 1 款奶糖兔。2002～2017 的 `cost` 独立填写研究费，依次解锁第 2～17 款帽子和服装。将同款帽名、服装名分别代入 UIText 1180 的 `{Name}`、`{Value}`，核对每级说明与商品行一致。按下表检查文本编号，英雄移到最后两级后仍使用原编号。

| 款号 | 帽子商品 / UIText | 服装商品 / UIText |
|---|---|---|
| 1～10 | 1801～1810 / 1139～1148 | 1901～1910 / 1156～1165 |
| 11 | 1811 / 1182 | 1911 / 1186 |
| 12～15 | 1812～1815 / 1189～1192 | 1912～1915 / 1193～1196 |
| 16～17 | 1816～1817 / 1183～1184 | 1916～1917 / 1187～1188 |

身体替换的 2101 为免费初始状态，2102 的研究费为 320,000,000，2201～2208 的首价均为 160,000,000。研究费和单件首价独立取值。第 22 组 `level` 为款号 1～8，名称依次取 UIText 1204～1211。用款式总数替换 1199 的 `{Value}`，确认两种语言与商品行数一致。第 21 组的 `amount` 只记录是否解锁。

局内制作人名单的开关在两张 UIText 工作表中使用 1220「庆祝 / Celebrate」。庆祝曲在 AudioInfo 中使用 1000001，核对 `name_res` 与 `AudioEnum.MineCelebration` 一致，`audio_type` 为 1，`volume_scale` 为 0.65。

开发版 GM 在两张 UIText 工作表中使用 1094～1103。按工作表分别校验 ID 唯一性。UIText 的 1101～1103 与 MineStepInfo 的同号成长记录相互独立。只更新 GM 文案时核对两种语言的 Language_UIText 和 UIText 登记，不改动成长表。

### 工作流 C：删除废弃配置
1. `excel_find.py --where id=<id>` 确认要删的内容
2. `excel_delete_row.py --id <id> --dry-run` 预览
3. `excel_delete_row.py --id <id> --backup` 删除
4. Unity Editor 导出 JSON

## 内联 Python 写法（仅供特殊场景）

```python
import openpyxl, shutil

path = "Assets/Data/Excel/excel_example_info[示例信息].xlsx"
shutil.copy2(path, path + ".bak")
wb = openpyxl.load_workbook(path)
ws = wb.active

# 列名 -> 列号映射（基于第 1 行）
headers = {cell.value: cell.column for cell in ws[1]}
HEADER_ROWS = 3  # 项目统一表头规范

# 按 ID 修改
for row_idx in range(HEADER_ROWS + 1, ws.max_row + 1):
    if ws.cell(row=row_idx, column=headers["id"]).value == 1001:
        ws.cell(row=row_idx, column=headers["hp"]).value = 500
        break

wb.save(path)
wb.close()
```

## 注意事项

1. **配置表修改后必须重新导出 JSON**：Unity 编辑器菜单 `Custom/工具弹窗/Excel编辑器`
2. **read_only=True**：只读场景下使用，性能更好，但不能修改
3. **空行/表头**：数据从第 4 行开始，第 2 行是类型、第 3 行是中文说明
4. **文件名含中文/方括号**：PowerShell 操作时使用 `Copy-Item -LiteralPath`、`Remove-Item -LiteralPath` 避免方括号被解析为通配符
5. **PowerShell 传 JSON**：内层双引号需转义，如 `--json '{\"id\":1,\"name\":\"x\"}'`；推荐用 `--set` 形式
6. **不要修改 Bean 文件**：`*InfoBean.cs` 和 `*Bean.cs` 是自动生成的，修改 Excel 后由编辑器工具重新生成
