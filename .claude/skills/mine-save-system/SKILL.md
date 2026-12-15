---
name: mine-save-system
description: 维护矿场三槽 JSON 存档、摘要、手动保存、损坏回退、旧档兼容和未售库存。 涉及 MineServices.cs 的相关变更时使用。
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
2. `Inspect` 只返回摘要，不创建文件。点击读档时直接调用 `Open` 先读主档再读备份，缺少 `levels` 或空数组视为不可用。新建前用 `Exists()` 复核文件是否存在，只有损坏备份也必须确认覆盖。
3. 字段追加在手写 `MineSaveBean`。`levels` 顺序对应 `Talent` 枚举。旧数据没有 `cartPosition` 时默认为 1。矿块按归一化位置恢复，工人持货和已抛未入车的矿也要计入。
4. `ScreenMine.Flush` 将进度提交到本局的 `MineSaveQueue`。交易立即提交，自动保存每 15 秒检查变更和写入失败。新建槽仍先同步保存成功才进场。框架 `BaseDataService.SaveAtomic` 轮换备份。从备份恢复后沿用同一服务，首次成功写入保留有效备份。
5. `cartPosition` 是各档独立的归一化车位。显示器设备名由 [桌面窗口](../mine-desktop-system/SKILL.md) 用本机 PlayerPrefs 单独记录，切屏和断开回退都不会改写槽位文件。切换存档后检查车位随进度恢复，屏幕保持不变。
6. 出洞队列、动作进度、车身弹动与计数器展开状态仅在本局生效。招募后立刻提交新人数，每次读档从基地重新发射全体员工。手动回抛中的矿块按原等级和起抛位置保存，重开时在底边恢复，禁止提前加钱。

## 后台写入与退出

- 主线程在 `Queue` 中复制所有标量和独立的 `levels`、`oreTiers` 数组，调用 `MineWorld.Snapshot` 收集本局库存和车位。新增存档字段要同步这里。读档使用的原始库存列表在进场后释放，不能作为下一次保存的来源。
- 后台 `WritePending` 串行调用已绑定的 `SaveAtomic`。不在锁内序列化或写文件，不从后台读取世界和界面。只复用已写完的缓冲区，连续购买可覆盖尚未开始写的快照。主线程提交后清除本次脏标记，后台不得覆盖新变更。
- 手动保存先清空旧提示，再用 `GTask.WaitUntil` 等本局队列空闲并回填结果。切档与退出用 `Drain` 等到最后一笔完成，写入失败时保留本局。挂起、销毁时即使没有新变更也要等待在途写入。

## 库存落点兼容

- `freeDropPositions` 只标记当前槽的库存。旧档缺少该字段时为 false，`Inspect` 和 `Open` 保持原始记录，首次进入[矿场](../../../Assets/Scripts/Mining/MineWorld.cs)时才打散旧版整齐排列的矿块。
- `MineWorld.Snapshot` 将标记置为 true，随库存一并保存。新旧档的 `Stock.x` 都是归一化横坐标。成功写盘后按保存落点恢复，无需重复打散。
- 单块记录全部恢复到分区，超过 8192 条也保留前景顺序。只有旧档合堆记录需要限制展开数量。隐藏矿块随分区逐块输出，库存总量用 `StockCount` 核对，`Chunks` 只保留活跃对象。
- `MineSaveTests.Run()` 核对第一槽及其备份保留原矿堆和缺省标记，第二、三槽各自读回 true，两个相近的归一化落点按原值逐项比较。

## 研究兼容

- `levels` 继续按既有枚举顺序保存。旧档缺少 `oreTiers` 时，将旧矿级赋给全部已有矿点。已有数组时按矿点数量调整长度，每项限制在有效等级内，新增槽为一级，并重算最高矿级。
- `MineSaveTests` 分别验证旧档缺字段、混合矿级读写和备份恢复。`MineRulesTests.ResearchProgress` 检查扩容和迁移。弹跳相位不入档，未售矿块按库存恢复。
- `ScreenMiner.MineEnglish` 保存在本机 PlayerPrefs，切换槽位和返回入口后保持语言。

存档 `levels[8..10]` 分别是防砸训练、专注训练和快速恢复，旧档由 `MineGame` 补为一级。三种等级独立写回。`PauseTime` 为本局状态，读档时不保留，手中矿石通过 `Snapshot` 恢复。

## 大小与成就

- `sizeMultiplier` 默认 1，`MineGame.ClampSize` 校验 0.5～1.5，非有限值回到 1。`MineSaveTests` 检查旧档缺字段及两个端点分槽保存。
- [新矿成就](../mine-achievement-system/SKILL.md) 随最高矿级一并保存。无需额外标记或写盘，重新进入不补放烟花。

## 验证

- 执行编辑态 `MineSaveTests.Run()`，验证隔离目录中三个槽、旧档、坏档和原子写回。
- 切换槽位并重开，确认基地位置、等级、金币和库存独立。保存失败时不能离开当前局。

配套流程见 [mine-session-system](../mine-session-system/SKILL.md)、[mine-hud-system](../mine-hud-system/SKILL.md)、[mine-loot-system](../mine-loot-system/SKILL.md)。按 [项目规范](../../../CLAUDE.md) 核对关注文件和用户手动 Play 项目。
