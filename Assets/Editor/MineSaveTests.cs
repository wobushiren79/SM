using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>存档回归。只在工程临时目录中的独立空文件夹读写，不操作玩家进度。</summary>
public sealed class MineSaveTests : MineStepInfoCfg
{
    #region 存档回归
    /// <summary>验证单槽新建与删除、后台读写、预览缓存、旧档兼容、未售矿物隔离与备份保护。</summary>
    public static string Run()
    {
        Check(!Application.isPlaying, "只支持编辑态");
        CheckSaveQueue();
        CheckSaveRetry();
        string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Temp", $"MineSlots-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            for (int i = 1; i <= MineSaveService.SlotCount; i++)
                Check(!MineSaveService.Inspect(i, folder).Exists, "空档显示为已有进度");
            Check(Directory.GetFiles(folder).Length == 0, "预览不应创建存档");

            var first = new MineSaveService(1) { StoragePath = folder };
            string legacy = Path.Combine(folder, "ScreenMiner.json");
            File.WriteAllText(legacy, "{\"gold\":123,\"miners\":2,\"porters\":1,\"levels\":[1,2,1,1,1,1,1,1],\"stock\":[{\"x\":0.3,\"tier\":1,\"count\":5}],\"freeDropPositions\":true}");
            var original = Task.Run(first.Open).GetAwaiter().GetResult();
            Check(original.sizeMultiplier == 1f, "旧档应使用 100% 大小");
            Check(original.oreTiers == null, "旧档应保留统一矿级的迁移标记");
            Check(original.gold == 123 && original.cartPosition == 1f, "旧存档未正确恢复");
            Check(first.Inspect().Gold == 123, "旧档预览不应补发未交付矿块的收入");

            for (int i = 2; i <= 3; i++)
            {
                var slot = new MineSaveService(i) { StoragePath = folder };
                var save = new MineSaveBean
                {
                    gold = i * 10, miners = 2, porters = i, cartPosition = (i - 2) * 0.5f,
                    sizeMultiplier = i == 2 ? MineGame.MinSize : MineGame.MaxSize,
                    oreTiers = new[] { 2, 1, 1 }
                };
                save.levels[(int)Talent.Stun] = i + 1;
                save.levels[(int)Talent.RestChance] = i + 2;
                save.levels[(int)Talent.RestTime] = i;
                Check(slot.Create(save), "新建失败");
                var info = MineSaveService.Inspect(i, folder);
                Check(info.Exists && info.Readable && info.Gold == save.gold && info.Miners == 2 &&
                    info.Porters == i && !string.IsNullOrEmpty(info.Modified), "摘要与存档内容不一致");
                var loaded = slot.Open();
                Check(loaded.levels.Length == 11 && loaded.levels[(int)Talent.Stun] == i + 1 &&
                    loaded.levels[(int)Talent.RestChance] == i + 2 && loaded.levels[(int)Talent.RestTime] == i,
                    "眩晕与休息研究没有独立保存");
                Check(loaded.sizeMultiplier == save.sizeMultiplier, "大小设置未按槽位保存");
                Check(Mathf.Approximately(loaded.cartPosition, save.cartPosition), "基地坐标异常");
                Check(loaded.oreTiers.Length == 3 && loaded.oreTiers[0] == 2 &&
                    loaded.oreTiers[1] == 1 && loaded.oreTiers[2] == 1, "逐点矿级未正确保存");
            }

            var unchanged = first.Open();
            Check(unchanged.gold == 123, "另两槽改写了旧档");
            Check(!first.Create(new MineSaveBean()) && first.Open()?.gold == 123, "新建覆盖了已有进度");
            var queue = new MineSaveQueue(first.SaveAtomic);
            queue.Queue(new MineSaveBean { gold = 860 }, null);
            Check(queue.Drain() && first.Open()?.gold == 860, "后台替换失败或等待结束时主档尚未写入");
            File.WriteAllText(legacy, "null");
            var preview = Task.Run(first.Inspect);
            var read = Task.Run(first.Open);
            Task.WaitAll(preview, read);
            Check(preview.Result.Gold == 123, "后台摘要没有回退至备份");
            var rescue = read.Result;
            Check(rescue.gold == 123, "主档损坏时未读回金币");
            File.WriteAllText(legacy, "{\"gold\":987,\"levels\":[1]}");
            Check(first.Inspect().Gold == 987, "预览没有重新检查替换后的主档");
            rescue.gold = 124;
            queue.Queue(rescue, null);
            Check(queue.Drain(), "恢复后无法后台保存");
            var rewritten = first.Open();
            Check(rewritten.gold == 124, "恢复后金币未保存");
            File.WriteAllText(legacy, "{\"levels\":[]}");
            Check(first.Open().gold == 123, "预览干扰了恢复状态，首次重新保存破坏了可用备份");
            File.WriteAllText($"{legacy}_Backup", "null");
            var broken = MineSaveService.Inspect(1, folder);
            Check(broken.Exists && !broken.Readable && first.Open() == null, "坏档被当成空档或新进度");
            File.Delete(legacy);
            Check(first.Exists() && !first.Create(new MineSaveBean()), "只剩损坏备份也不能新建");
            Check(MineSaveService.Inspect(2, folder).Gold == 20 && MineSaveService.Inspect(3, folder).Gold == 30,
                "主档损坏影响了其他槽");
            CheckDeleteSlot(folder);
            CheckPreviewCache(folder);
            long bytes = CheckWorldSave(first, original);
            var migration = CheckLargeLegacy(folder);
            return $"空场与积压 10 万块未售矿的主档一致，均为 {bytes} 字节。合成大旧档由 {migration.before} 字节缩至 {migration.after} 字节。后台读写、快照隔离、合并、重试、三槽预览、单槽删除与重建、旧档兼容、研究与矿级、设置与车位、备份修复与坏档保护通过。";
        }
        finally
        {
            foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
            Directory.Delete(folder);
        }
    }

    /// <summary>报告第一项不符合预期的存档行为。</summary>
    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
    }
    #endregion

    #region 预览与本局状态
    /// <summary>删除残留坏档或完整主备后本槽应为空，旧摘要与备份不能复活，其他槽保持原样。</summary>
    private static void CheckDeleteSlot(string folder)
    {
        var slot = new MineSaveService(1) { StoragePath = folder };
        string path = Path.Combine(folder, slot.FileName);
        string backup = $"{path}_Backup";
        Check(!slot.Inspect().Readable && slot.TryDelete() && !slot.Exists(), "未能清空仅有损坏备份的槽位");
        Check(slot.Create(new MineSaveBean { gold = 51 }), "清空后无法新建");
        var queue = new MineSaveQueue(slot.SaveAtomic);
        queue.Queue(new MineSaveBean { gold = 52 }, null);
        Check(queue.Drain() && slot.Inspect().Gold == 52 && File.Exists(backup), "离场保存未生成主备进度");

        if (Application.platform == RuntimePlatform.WindowsEditor)
        {
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                Check(!slot.TryDelete(), "主档被占用时误报删除成功");
            Check(slot.Open()?.gold == 52 && File.Exists(backup), "删除失败后主档或备份丢失");
        }

        var other = new MineSaveService(1) { StoragePath = folder };
        Check(slot.Inspect().Gold == 52 && other.TryDelete() && !File.Exists(path) && !File.Exists(backup) &&
            !slot.Inspect().Exists && slot.Open() == null, "删除后主备、摘要或可读进度仍存在");
        Check(other.Create(new MineSaveBean { gold = 53 }) && slot.Inspect().Gold == 53 && !File.Exists(backup),
            "重建后旧档或备份仍在");
        File.Move(path, backup);
        Check(slot.Open()?.gold == 53 && !slot.Create(new MineSaveBean()) && slot.TryDelete() && !slot.Exists(),
            "仅剩完好备份时未保护或未删除进度");
        Check(MineSaveService.Inspect(2, folder).Gold == 20 && MineSaveService.Inspect(3, folder).Gold == 30 &&
            Directory.GetFiles(folder, "*.tmp").Length == 0, "单槽删除影响其他进度或遗留临时文件");
    }

    /// <summary>旧档的大数组可能出现在进度字段之前。预览和读取均须跳过整段，首次保存轮换原档。</summary>
    private static (long before, long after) CheckLargeLegacy(string folder)
    {
        var slot = new MineSaveService(3) { StoragePath = folder };
        string path = Path.Combine(folder, slot.FileName);
        using (var writer = File.CreateText(path))
        {
            writer.Write("{\"miners\":2,\"porters\":3,\"stock\":[");
            for (int i = 0; i < 100_000; ++i)
            {
                if (i != 0) writer.Write(',');
                writer.Write("{\"x\":0.31415927,\"tier\":5,\"count\":1}");
            }
            writer.Write("],\"freeDropPositions\":true,\"gold\":1234567,\"levels\":[2,1,1,1,1,1,1,1],\"cartPosition\":0.25}");
        }
        long before = new FileInfo(path).Length;
        var preview = Task.Run(slot.Inspect).GetAwaiter().GetResult();
        var save = Task.Run(slot.Open).GetAwaiter().GetResult();
        Check(preview.Readable && preview.Gold == 1234567 && preview.Miners == 2 && preview.Porters == 3 &&
            save?.gold == preview.Gold && save.levels[0] == 2 && save.cartPosition == 0.25f,
            "旧档大批矿石前后的进度没有完整读出");
        var queue = new MineSaveQueue(slot.SaveAtomic);
        queue.Queue(save, null);
        Check(queue.Drain() && new FileInfo($"{path}_Backup").Length == before, "旧档首次精简时未保留原始备份");
        long after = new FileInfo(path).Length;
        Check(after < 1024 && slot.Open()?.gold == preview.Gold, "精简后主档仍含大批矿石或丢失余额");
        return (before, after);
    }

    /// <summary>固定主备时间戳，分别验证相同元数据下主动失效、实际重读和外部改动后的刷新。</summary>
    private static void CheckPreviewCache(string folder)
    {
        var slot = new MineSaveService(2) { StoragePath = folder };
        string path = Path.Combine(folder, slot.FileName);
        string backup = $"{path}_Backup";
        var time = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var save = new MineSaveBean { gold = 41 };
        Check(slot.SaveAtomic(save) && slot.SaveAtomic(save), "无法准备同长度的主备进度");
        File.SetLastWriteTimeUtc(path, time);
        File.SetLastWriteTimeUtc(backup, time);
        Check(slot.Inspect().Gold == 41, "初次预览失败");
        save.gold = 42;
        Check(slot.SaveAtomic(save), "替换进度失败");
        File.SetLastWriteTimeUtc(path, time);
        File.SetLastWriteTimeUtc(backup, time);
        Check(MineSaveService.Inspect(2, folder).Gold == 42, "主动保存后同时间同长度的旧摘要未失效");

        File.Copy(backup, path, true);
        File.SetLastWriteTimeUtc(path, time);
        Check(slot.Inspect().Gold == 42 && slot.Open()?.gold == 41, "跨服务预览未复用，或实际读档错误地复用了摘要");
        time = time.AddMinutes(1);
        File.SetLastWriteTimeUtc(path, time);
        Check(slot.Inspect().Gold == 41, "主档写入时间变化未刷新预览");
        File.WriteAllText(path, "{\"gold\":43,\"levels\":[1]}");
        File.SetLastWriteTimeUtc(path, time);
        Check(slot.Inspect().Gold == 43, "主档长度变化未刷新预览");
        File.WriteAllText(path, "null");
        Check(slot.Inspect().Gold == 41, "损坏主档未回退到备份");
        File.WriteAllText(backup, "{\"gold\":44,\"levels\":[1]}");
        Check(slot.Inspect().Gold == 44, "只更换备份未刷新摘要");
        File.Delete(backup);
        Check(!slot.Inspect().Readable && slot.Exists(), "备份移除后损坏主档仍显示可读");
    }

    /// <summary>对比空场及大批未售矿的实际存档。保存不改变本局货物，重开后不恢复或折现。</summary>
    private static long CheckWorldSave(MineSaveService slot, MineSaveBean save)
    {
        var original = dicData;
        try
        {
            var table = LoadResourcesUtil.SyncLoadData<TextAsset>($"JsonText/{fileName}");
            Check(table != null, "找不到矿场成长表");
            InitData(JsonUtil.FromJsonByNet<MineStepInfoBean[]>(table.text));
            var world = new MineWorld(new MineGame(save), save, 1280, 720, 13);
            Check(world.StockCount == 0 && save.gold == 123, "旧档未售矿块被恢复或补发了金币");
            world.MoveCart(0.25f);
            string path = Path.Combine(slot.StoragePath, slot.FileName);
            var queue = new MineSaveQueue(slot.SaveAtomic);
            queue.Queue(save, world);
            Check(queue.Drain(), "空场保存失败");
            string empty = File.ReadAllText(path);
            long bytes = new FileInfo(path).Length;
            world.PlaceGroundForTest(1, 150);
            world.PlaceGroundForTest(2, 760);
            var ground = world.Surface()[0];
            var flying = world.Surface()[1];
            Check(world.Pointer(flying.Position, true), "未能安排空中回抛");
            var porter = world.Workers.Find(w => w.Porter);
            porter.Cargo = 3;
            porter.Load = 1;
            int revision = world.GroundRevision;
            queue.Queue(save, world);
            Check(queue.Drain(), "真实矿场后台保存失败");
            Check(world.GroundRevision == revision && world.StockCount == 3 && world.Surface()[0] == ground &&
                world.Airborne.Count == 1 && world.Airborne[0] == flying && porter.Cargo == 3 && porter.Load == 1 &&
                save.gold == 123, "提交进度改变了地面、空中、持货状态或金币");
            var json = JObject.Parse(File.ReadAllText(path));
            Check(json["stock"] == null && json["freeDropPositions"] == null, "新档仍含未售矿块数据");
            const int total = 100_000;
            for (int i = 3; i < total; ++i) world.PlaceGroundForTest(i % 5 + 1, 500f + i % 700);
            world.Surface();
            queue.Queue(save, world);
            Check(queue.Drain() && world.StockCount == total && new FileInfo(path).Length == bytes &&
                File.ReadAllText(path) == empty, "未售矿数量改变了主档，或保存影响了局内库存");
            var loaded = Task.Run(slot.Open).GetAwaiter().GetResult();
            var reopened = new MineWorld(new MineGame(loaded), loaded, 1280, 720, 13);
            Check(reopened.StockCount == 0 && loaded.gold == 123 && reopened.CartPosition == 0.25f,
                "读档未正确区分本局库存、已结算金币与当前车位");
            return bytes;
        }
        finally
        {
            dicData = original;
        }
    }
    #endregion

    #region 后台保存
    /// <summary>暂停首笔写入，同时提交两次变更，验证快照隔离、串行合并和最新一次成功的结果。</summary>
    private static void CheckSaveQueue()
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var owner = Thread.CurrentThread;
        int writes = 0;
        bool firstVerified = false;
        var queue = new MineSaveQueue(snapshot =>
        {
            int order = Interlocked.Increment(ref writes);
            if (order == 1)
            {
                started.Set();
                firstVerified = Thread.CurrentThread != owner && release.Wait(10000) &&
                    snapshot.gold == 10 && snapshot.levels[0] == 1 && snapshot.oreTiers[0] == 2 &&
                    snapshot.cartPosition == 0.25f && !snapshot.muted;
                return false;
            }
            return order == 2 && firstVerified && snapshot.gold == 30 &&
                snapshot.levels[0] == 3 && snapshot.oreTiers[0] == 4 &&
                snapshot.cartPosition == 0.5f && snapshot.muted;
        });
        Check(queue.Drain() && !queue.Failed, "空队列不应报告写入失败");
        var save = new MineSaveBean { gold = 10, oreTiers = new[] { 2 }, cartPosition = 0.25f };
        bool success;
        try
        {
            queue.Queue(save, null);
            Check(started.Wait(10000), "后台写入未启动");
            save.gold = 20;
            queue.Queue(save, null);
            save.gold = 30;
            save.levels[0] = 3;
            save.oreTiers[0] = 4;
            save.cartPosition = 0.5f;
            save.muted = true;
            queue.Queue(save, null);
            save.gold = 40;
            save.levels[0] = save.oreTiers[0] = 5;
            save.cartPosition = 1f;
            save.muted = false;
        }
        finally
        {
            release.Set();
            success = queue.Drain();
        }
        Check(firstVerified, "入队阻塞主线程或后续操作修改了首笔快照");
        Check(writes == 2, "首笔写入完成前应只保留最新的待写请求");
        Check(success && !queue.Failed, "最新快照内容异常、并发写入或旧失败覆盖了新结果");
    }

    /// <summary>写入失败后重复等待仍应报告失败，重新提交成功后才清除失败状态。</summary>
    private static void CheckSaveRetry()
    {
        int attempts = 0;
        var queue = new MineSaveQueue(_ => ++attempts == 2);
        var save = new MineSaveBean();
        queue.Queue(save, null);
        Check(!queue.Drain() && queue.Failed && !queue.Drain(), "写入失败后丢失了失败状态");
        queue.Queue(save, null);
        Check(queue.Drain() && !queue.Failed && attempts == 2, "重新提交成功后未恢复正常状态");
    }
    #endregion
}
