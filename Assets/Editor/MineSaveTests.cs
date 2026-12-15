using System;
using System.IO;
using System.Threading;
using UnityEngine;

/// <summary>存档回归。只在工程临时目录中的独立空文件夹读写，不操作玩家进度。</summary>
public static class MineSaveTests
{
    #region 存档回归
    /// <summary>验证后台保存、选档、旧档兼容、分槽库存落点、备份与错误处理，清理本次创建的文件。</summary>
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
            File.WriteAllText(legacy, "{\"gold\":123,\"miners\":2,\"porters\":1,\"levels\":[1,2,1,1,1,1,1,1],\"stock\":[{\"x\":0.3,\"tier\":1,\"count\":5}]}");
            var original = first.Open();
            Check(original.sizeMultiplier == 1f, "旧档应使用 100% 大小");
            Check(original.oreTiers == null, "旧档应保留统一矿级的迁移标记");
            Check(original.gold == 123 && original.cartPosition == 1f, "旧存档未正确恢复");
            CheckLegacyStock(original);

            for (int i = 2; i <= 3; i++)
            {
                var slot = new MineSaveService(i) { StoragePath = folder };
                float firstX = i == 2 ? 0.237451f : 0.736829f;
                float secondX = firstX + 0.00001f;
                var save = new MineSaveBean
                {
                    gold = i * 10, miners = 2, porters = i, cartPosition = (i - 2) * 0.5f,
                    sizeMultiplier = i == 2 ? MineGame.MinSize : MineGame.MaxSize,
                    oreTiers = new[] { 2, 1, 1 },
                    freeDropPositions = true,
                    stock =
                    {
                        new MineSaveBean.Stock { x = firstX, tier = 1, count = 1 },
                        new MineSaveBean.Stock { x = secondX, tier = 2, count = 1 }
                    }
                };
                save.levels[(int)Talent.Stun] = i + 1;
                save.levels[(int)Talent.RestChance] = i + 2;
                save.levels[(int)Talent.RestTime] = i;
                Check(slot.SaveAtomic(save), "新建失败");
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
                Check(loaded.freeDropPositions, $"存档 {i} 丢失自由落点标记");
                Check(loaded.stock.Count == 2 && loaded.stock[0].x == firstX && loaded.stock[1].x == secondX,
                    $"存档 {i} 的相邻归一化落点被合并或取整");
            }

            var unchanged = first.Open();
            Check(unchanged.gold == 123, "另两槽改写了旧档");
            CheckLegacyStock(unchanged);
            Check(first.Exists(), "已有存档未触发覆盖保护");
            var queue = new MineSaveQueue(first.SaveAtomic);
            queue.Queue(new MineSaveBean { gold = 860 }, null);
            Check(queue.Drain() && first.Open()?.gold == 860, "后台替换失败或等待结束时主档尚未写入");
            File.WriteAllText(legacy, "null");
            Check(MineSaveService.Inspect(1, folder).Gold == 123, "摘要没有回退至备份");
            var rescue = first.Open();
            Check(rescue.gold == 123, "主档损坏时未读回金币");
            CheckLegacyStock(rescue);
            rescue.gold = 124;
            queue.Queue(rescue, null);
            Check(queue.Drain(), "恢复后无法后台保存");
            var rewritten = first.Open();
            Check(rewritten.gold == 124, "恢复后金币未保存");
            CheckLegacyStock(rewritten);
            File.WriteAllText(legacy, "{\"levels\":[]}");
            Check(first.Open().gold == 123, "首次重新保存破坏了可用备份");
            File.WriteAllText($"{legacy}_Backup", "null");
            var broken = MineSaveService.Inspect(1, folder);
            Check(broken.Exists && !broken.Readable && first.Open() == null, "坏档被当成空档或新进度");
            File.Delete(legacy);
            Check(first.Exists(), "只剩损坏备份也必须提示覆盖");
            Check(MineSaveService.Inspect(2, folder).Gold == 20 && MineSaveService.Inspect(3, folder).Gold == 30,
                "主档损坏影响了其他槽");
            return "后台快照隔离、连续保存合并、失败重试、三槽隔离、只读预览、旧档兼容、自由落点、眩晕和休息研究、逐点矿级、大小设置、基地位置、备份修复与坏档保护通过";
        }
        finally
        {
            foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
            Directory.Delete(folder);
        }
    }

    /// <summary>只读旧槽及其备份时，保留待打散的原始矿堆，交给世界恢复。</summary>
    private static void CheckLegacyStock(MineSaveBean save)
    {
        Check(!save.freeDropPositions, "旧档缺少落点标记时应为 false");
        Check(save.stock.Count == 1 && save.stock[0].x == 0.3f && save.stock[0].tier == 1 &&
            save.stock[0].count == 5, "读档服务改变了旧矿堆的归一化坐标、等级或数量");
    }

    /// <summary>报告第一项不符合预期的存档行为。</summary>
    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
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
                    snapshot.stock.Count == 1 && snapshot.stock[0].tier == 2;
                return false;
            }
            return order == 2 && firstVerified && snapshot.gold == 30 &&
                snapshot.levels[0] == 3 && snapshot.oreTiers[0] == 4 &&
                snapshot.stock.Count == 1 && snapshot.stock[0].tier == 4;
        });
        Check(queue.Drain() && !queue.Failed, "空队列不应报告写入失败");
        var save = new MineSaveBean
        {
            gold = 10, oreTiers = new[] { 2 },
            stock = { new MineSaveBean.Stock { x = 0.3f, tier = 2, count = 1 } }
        };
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
            save.stock[0] = new MineSaveBean.Stock { x = 0.5f, tier = 4, count = 1 };
            queue.Queue(save, null);
            save.gold = 40;
            save.levels[0] = save.oreTiers[0] = 5;
            save.stock.Clear();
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
