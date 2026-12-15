---
name: mine-save-system
description: 维护矿场三槽 JSON 存档、空槽新建、确认删除、摘要缓存、后台读写、损坏回退及旧档兼容。涉及 MineServices.cs 的相关变更时使用。
watched_files:
  - Assets/Scripts/Mining/MineServices.cs
  - Assets/Scripts/Bean/Game/MineSaveBean.cs
  - Assets/Scripts/Mining/ScreenMine.cs
  - Assets/Editor/MineSaveTests.cs
---

# 三槽存档与恢复维护

## 源码与数据

[MineServices.cs](../../../Assets/Scripts/Mining/MineServices.cs) · [MineSaveBean.cs](../../../Assets/Scripts/Bean/Game/MineSaveBean.cs) · [ScreenMine.cs](../../../Assets/Scripts/Mining/ScreenMine.cs) · [MineSaveTests.cs](../../../Assets/Editor/MineSaveTests.cs)

## 修改步骤

1. 按 1～3 校验槽位。第一槽使用 `ScreenMiner.json`，其余使用 `ScreenMiner_2.json`、`ScreenMiner_3.json`。目录是 `Application.persistentDataPath`，备份后缀为 `_Backup`。
2. `Inspect` 只返回摘要，不创建文件。点击已有进度时用 `Open` 先读主档再读备份，缺少 `levels` 或空数组视为不可用。空档调用 `Create`，在同槽锁内用 `Exists()` 复核主备均为空再写入。预览后出现的文件和只剩损坏备份的槽位都不能覆盖。
3. 字段追加在手写 `MineSaveBean`。`levels` 顺序对应 `Talent` 枚举。旧数据没有 `cartPosition` 时默认为 1。只保存已入账的金币，未售矿块随本局结束而清除。
4. `ScreenMine.Flush` 将进度提交到本局的 `MineSaveQueue`。交易立即提交，自动保存每 15 秒检查变更和写入失败。新建槽仍先同步保存成功才进场。框架 `BaseDataService.SaveAtomic` 轮换备份。从备份恢复后沿用同一服务，首次成功写入保留有效备份。
5. `cartPosition` 是各档独立的归一化车位。帧率使用本机 `ScreenMiner.FrameRate`，调整时不标记进度变更。显示器设备名由 [桌面窗口](../mine-desktop-system/SKILL.md) 用本机 PlayerPrefs 单独记录，切屏和断开回退都不会改写槽位文件。切换存档后检查车位随进度恢复，屏幕保持不变。
6. 出洞队列、动作进度、车身弹动与计数器展开状态仅在本局生效。招募后立刻提交新人数，每次读档从基地重新发射全体员工。

## 删除单个存档

- 离场前 `SaveCurrent` 通过 `Drain` 等待本局队列完成。仅在没有活动矿场的[选档页](../mine-hud-system/SKILL.md)由玩家确认档号后调用对应服务的 `TryDelete()`。已损坏的档位也允许确认删除。
- 删除与读写共用槽锁并使旧摘要失效。存在备份时先改为同目录临时名，主档删除失败时移回原名。成功后主备均应消失，回到选档页重新预览。失败时提示玩家并核对磁盘现状。仅清理指定槽，不修改其他槽或本机偏好。

## 后台读取与预览

- 主线程创建 `MineSaveService`，由基类读取 Unity 存档目录。后台调用实例 `Inspect()` 或 `Open()`，两者通过文件流和 Newtonsoft 依次尝试主档及备份。静态 `Inspect(slot, folder)` 会构造服务，供主线程和隔离测试使用。
- 同槽的预览、读档与文件替换共用一把锁，每槽只保留一份可读摘要。主档绝对路径确定备份路径，两份文件分别比较 UTC 修改时间、长度和存在状态。写入时主动失效。外部以同大小、同时间戳替换文件可能保留旧预览，`Open()` 始终重新解析。
- 只有 `Open()` 决定是否需要保护有效备份。后台预览完成时应确认选档界面仍有效，再回到主线程显示结果。

## 后台写入与退出

- 主线程在 `Queue` 中复制所有标量和独立的 `levels`、`oreTiers` 数组，车位取 `world?.CartPosition ?? data.cartPosition`。新增存档字段要同步这里。提交成本与未售矿块数量无关。
- 后台 `WritePending` 串行调用已绑定的 `SaveAtomic`。序列化和写盘期间不持有队列锁，不从后台读取世界和界面。只复用已写完的缓冲区，连续购买可覆盖尚未开始写的快照。主线程提交后清除本次脏标记，后台不得覆盖新变更。
- 手动保存先清空旧提示，再用 `GTask.WaitUntil` 等本局队列空闲并回填结果。切档与退出用 `Drain` 等到最后一笔完成，写入失败时保留本局。挂起、销毁时即使没有新变更也要等待在途写入。

## 旧版未售矿物

- 旧档和旧备份里的 `stock`、`freeDropPositions` 作为未知字段跳过，不恢复矿块、不补发金币。新主档不再写这两项，不主动清洗旧备份。
- 每次进入[矿场](../../../Assets/Scripts/Mining/MineWorld.cs)从空库存开始。自动保存、手动保存和购买时的提交均不改变当前地面、手持、下落与回抛中的矿块。

## 研究兼容

- `levels` 继续按既有枚举顺序保存。旧档缺少 `oreTiers` 时，将旧矿级赋给全部已有矿点。已有数组时按矿点数量调整长度，每项限制在有效等级内，新增槽为一级，并重算最高矿级。
- `MineSaveTests` 分别验证旧档缺字段、混合矿级读写和备份恢复。`MineRulesTests.ResearchProgress` 检查扩容和迁移。
- `ScreenMiner.MineEnglish` 保存在本机 PlayerPrefs，切换槽位和返回入口后保持语言。

存档 `levels[8..10]` 分别是防砸训练、专注训练和快速恢复，旧档由 `MineGame` 补为一级。三种等级独立写回。`PauseTime` 为本局状态，读档时不保留。

## 大小与成就

- `sizeMultiplier` 默认 1，`MineGame.ClampSize` 校验 0.5～1.5，非有限值回到 1。`MineSaveTests` 检查旧档缺字段及两个端点分槽保存。
- [新矿成就](../mine-achievement-system/SKILL.md) 随最高矿级一并保存。无需额外标记或写盘，重新进入不补放烟花。

## 验证

- `CheckDeleteSlot` 仅用测试目录，核对仅剩损坏或完好备份、完整主备、跨服务摘要失效、空槽重建和另外两槽的余额。Windows 编辑器另用文件占用触发一次预期失败，检查两份文件仍在且无临时残留。
- 执行编辑态 `MineSaveTests.Run()`，验证隔离目录中三个槽、旧档、后台回退和原子写回。`CheckPreviewCache` 验证同时间同长度的主动失效及外部变更，`CheckWorldSave` 对比提交前后和重开时的矿块、金币、车位与 JSON 字段，同一进度空场和积压 10 万块矿的主档内容与长度必须相同。`CheckLargeLegacy` 构造 10 万条旧库存，核对数组前后的字段、精简后的主档和原始备份。
- 切换槽位并重开，确认基地位置、等级、金币独立，未售矿块不跨局。保存失败时不能离开当前局。

配套流程见 [mine-session-system](../mine-session-system/SKILL.md)、[mine-hud-system](../mine-hud-system/SKILL.md)、[mine-loot-system](../mine-loot-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
