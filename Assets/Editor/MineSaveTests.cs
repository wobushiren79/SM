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
    /// <summary>验证单槽新建与删除、后台读写、预览缓存、旧档兼容、套装研究与穿戴、肤色、未售矿隔离与备份保护。</summary>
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
                Check(loaded.levels.Length == Enum.GetValues(typeof(Talent)).Length && loaded.levels[(int)Talent.Stun] == i + 1 &&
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
            return $"空场与积压 10 万块未售矿的主档一致，均为 {bytes} 字节。合成大旧档由 {migration.before} 字节缩至 {migration.after} 字节。后台读写、快照隔离、合并、重试、三槽预览、单槽删除与重建、旧档兼容、研究与矿级、商店与个人装备、肤色、设置与车位、备份修复与坏档保护通过。";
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

    /// <summary>对比空场及大批未售矿的存档，并用同一隔离档回读工具、套装扩级、两版旧档迁移和换装进度。</summary>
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
            porter.CargoTiers.Add(3);
            porter.CargoTiers.Add(1);
            int revision = world.GroundRevision;
            queue.Queue(save, world);
            Check(queue.Drain(), "真实矿场后台保存失败");
            Check(world.GroundRevision == revision && world.StockCount == 4 && world.Surface()[0] == ground &&
                world.Airborne.Count == 1 && world.Airborne[0] == flying && porter.Load == 2 &&
                porter.CargoTiers[0] == 3 && porter.CargoTiers[1] == 1 &&
                save.gold == 123, "提交进度改变了地面、空中、持货状态或金币");
            var json = JObject.Parse(File.ReadAllText(path));
            Check(json["stock"] == null && json["freeDropPositions"] == null, "新档仍含未售矿块数据");
            const int total = 100_000;
            for (int i = (int)world.StockCount; i < total; ++i) world.PlaceGroundForTest(i % 5 + 1, 500f + i % 700);
            world.Surface();
            queue.Queue(save, world);
            Check(queue.Drain() && world.StockCount == total && new FileInfo(path).Length == bytes &&
                File.ReadAllText(path) == empty, "未售矿数量改变了主档，或保存影响了局内库存");
            var loaded = Task.Run(slot.Open).GetAwaiter().GetResult();
            var reopened = new MineWorld(new MineGame(loaded), loaded, 1280, 720, 13);
            Check(reopened.StockCount == 0 && loaded.gold == 123 && reopened.CartPosition == 0.25f,
                "读档未正确区分本局库存、已结算金币与当前车位");
            CheckSkinMigration();
            CheckShopPrices();
            CheckEquipment(slot);
            CheckTierExpansion(slot);
            CheckCosmetics(slot);
            CheckBodies(slot);
            CheckOutfitExpansion(slot);
            CheckOutfitMigration(slot);
            return bytes;
        }
        finally
        {
            dicData = original;
        }
    }
    #endregion

    #region 商店与装备
    /// <summary>旧档的八色编号均应保留原样。缺少肤色研究只禁止编辑，重复读档不再转换。</summary>
    private static void CheckSkinMigration()
    {
        Color32[] palette =
        {
            new(255, 255, 255, 255), new(255, 217, 182, 255), new(225, 157, 96, 255), new(156, 94, 67, 255),
            new(255, 138, 157, 255), new(126, 224, 175, 255), new(104, 196, 252, 255), new(187, 155, 248, 255)
        };
        var save = new MineSaveBean
        {
            miners = palette.Length, levels = new[] { 2, 1, 1, 6, 1, 1, 1, 1, 1, 1, 1, 2 },
            minerOutfits = new MineSaveBean.Outfit[palette.Length]
        };
        for (int i = 0; i < palette.Length; ++i) save.minerOutfits[i].skin = i;
        var game = new MineGame(save);
        Check(game.ShopOpen && !game.SkinUnlocked && !game.SetSkin(false, 1, palette[0]),
            "旧商店档丢失开店进度或未经研究就能换肤");
        var reopened = new MineGame(save);
        for (int i = 0; i < palette.Length; ++i)
            Check(reopened.SkinColor(false, i).Equals(palette[i]), $"旧档肤色 {i} 迁移错误");
    }

    /// <summary>同一档依次买满所有商品，验证各自从首价起算、每次向上取整、失败无扣款且不推进价格。</summary>
    private static void CheckShopPrices()
    {
        var save = new MineSaveBean();
        Array.Fill(save.levels, 99);
        var game = new MineGame(save);
        foreach (var item in dicData.Values)
        {
            long group = item.id / 100;
            if (group is not (15 or 16 or 18 or 19 or 22)) continue;
            int id = item.level;
            var part = group switch { 18 => GearSlot.Hat, 19 => GearSlot.Suit, 22 => GearSlot.Body, _ => GearSlot.Tool };
            int limit = group >= 18 ? game.CosmeticLimit : game.EquipmentLimit;
            Func<long> quote = () => group >= 18 ? game.CosmeticCost(part, id) : game.EquipmentCost(group == 16, id);
            Func<bool> buy = () => group >= 18 ? game.BuyCosmetic(part, id) : game.BuyEquipment(group == 16, id);
            long previous = 0;
            for (int owned = 0; owned < limit; ++owned)
            {
                long expected = item.cost + (item.cost * owned * item.amount + 99) / 100;
                Check(quote() == expected && expected > previous, $"商品 {item.id} 持有 {owned} 件时报价错误");
                int revision = game.ProgressRevision;
                save.gold = expected - 1;
                Check(!buy() && game.Gold == expected - 1 && game.ProgressRevision == revision && quote() == expected,
                    $"商品 {item.id} 余额不足仍成交或涨价");
                ++save.gold;
                Check(buy() && game.Gold == 0 && game.ProgressRevision == revision + 1, $"商品 {item.id} 未按报价成交");
                previous = expected;
            }
            save.gold = long.MaxValue;
            Check(quote() == previous && !buy() && game.Gold == long.MaxValue, $"商品 {item.id} 购满后仍涨价或扣款");
        }
    }

    /// <summary>旧五级档保留矿点与个人穿戴，逐级购买新工具后从隔离档回读十级进度。</summary>
    private static void CheckTierExpansion(MineSaveService slot)
    {
        var save = new MineSaveBean
        {
            gold = long.MaxValue,
            oreTiers = new[] { 5, 5, 5 },
            picks = new[] { 0, 0, 0, 1 }, gloves = new[] { 0, 0, 0, 1 },
            minerOutfits = new MineSaveBean.Outfit[] { new() { level = 5 } },
            porterOutfits = new MineSaveBean.Outfit[] { new() { level = 5 } }
        };
        save.levels[(int)Talent.Speed] = save.levels[(int)Talent.Dig] = save.levels[(int)Talent.Shop] = 2;
        save.levels[(int)Talent.Ore] = save.levels[(int)Talent.Pick] = save.levels[(int)Talent.Glove] = 5;
        var game = new MineGame(save);
        Check(game.EarnedAchievements == 4 && game.NextLevel(Talent.Ore) == 6 &&
            game.EquipmentValue(false, 0) == 16 && game.EquipmentValue(true, 0) == 5 &&
            save.picks.Length == 9 && save.gloves.Length == 9, "旧档扩容改变了五级进度或工具属性");
        for (int level = 6; level <= 10; ++level)
        {
            for (int i = 0; i < game.OreSlots; ++i)
                Check(game.Upgrade(Talent.Ore, level), $"旧档无法继续研究 {level} 级矿石");
            foreach (bool porter in new[] { false, true })
            {
                var talent = porter ? Talent.Glove : Talent.Pick;
                Check(!game.BuyEquipment(porter, level) && game.Upgrade(talent, level) && game.Owned(porter, level) == 0 &&
                    game.BuyEquipment(porter, level) && game.EquipmentLevel(porter, 0) == level - 1 &&
                    game.Equip(porter, 0, level) && game.EquipmentValue(porter, 0) == (porter ? level : 1 << (level - 1)) &&
                    game.Available(porter, level - 1) == 1, $"{talent} {level} 级上架、购买、换装或归还异常");
            }
        }
        var queue = new MineSaveQueue(slot.SaveAtomic);
        queue.Queue(save, null);
        Check(queue.Drain(), "保存十级进度失败");
        var restored = new MineGame(slot.Open());
        Check(restored.Gold == game.Gold && restored.Completed(Talent.Ore, 10) && restored.EarnedAchievements == 9 &&
            restored.EquipmentValue(false, 0) == 512 && restored.EquipmentValue(true, 0) == 10 &&
            restored.Available(false, 5) == 1 && restored.Available(true, 5) == 1, "读档丢失十级进度或旧工具");
    }

    /// <summary>只有奶糖兔开店即售，其余款式逐级研究后同时上架两件商品，研究不赠送库存。</summary>
    private static void CheckOutfitResearch(MineGame game, GearSlot[] parts)
    {
        Check(game.Level(Talent.Outfit) == 1 && game.MaxLevel(Talent.Outfit) == MineGame.HatCount &&
            game.MaxLevel(Talent.Outfit) == MineGame.SuitCount && game.ParentOf(Talent.Outfit) == Talent.Shop,
            "套装研究的初始等级、上限或前置错误");
        foreach (var part in parts)
            Check(game.CosmeticCost(part, 1) > 0 && game.OwnedCosmetics(part, 1) == 0, $"奶糖兔 {part} 未默认上架或已自动发放");
        for (int style = 2; style <= MineGame.HatCount; ++style)
        {
            long gold = game.Gold, cost = game.Cost(Talent.Outfit);
            int revision = game.ProgressRevision;
            foreach (var part in parts)
                Check(game.CosmeticCost(part, style) == 0 && !game.BuyCosmetic(part, style) &&
                    game.OwnedCosmetics(part, style) == 0, $"未研究就能购买 {part} {style}");
            Check(!game.Upgrade(Talent.Outfit, style + 1) && game.Gold == gold && game.ProgressRevision == revision,
                $"套装 {style} 未研究时越级购买或扣款");
            Check(MineGame.StepId(Talent.Outfit, style) == 2000 + style && cost > 0 && game.Upgrade(Talent.Outfit, style) &&
                !game.Upgrade(Talent.Outfit, style) && game.Gold == gold - cost && game.ProgressRevision == revision + 1,
                $"套装 {style} 研究分组或扣费错误");
            foreach (var part in parts)
                Check(game.CosmeticCost(part, style) > 0 && game.OwnedCosmetics(part, style) == 0,
                    $"研究套装 {style} 后未上架或直接赠送了 {part}");
        }
    }

    /// <summary>从旧档的倒数第二套续研，核对身体上架、两职业争用、拾取、在途与换回原身的快照。</summary>
    private static void CheckBodies(MineSaveService slot)
    {
        const GearSlot body = GearSlot.Body;
        var save = new MineSaveBean { gold = long.MaxValue, levels = new int[(int)Talent.Body] };
        save.levels[(int)Talent.Shop] = save.levels[(int)Talent.Pick] = save.levels[(int)Talent.Glove] = 2;
        save.levels[(int)Talent.Outfit] = MineGame.HatCount - 1;
        var game = new MineGame(save);
        long gold = game.Gold;
        Check(!game.BodyUnlocked && game.ParentOf(Talent.Body) == Talent.Outfit &&
            game.Level(Talent.Body) == 1 && !game.Visible(Talent.Body, 2) && !game.Upgrade(Talent.Body) &&
            !game.BuyCosmetic(body, 1) && !game.ReserveEquipment(true, 0, body, 1) && game.Gold == gold &&
            save.bodies.Length == MineGame.BodyCount && game.WornStyle(body, false, 0) == 0,
            "十四项旧档提前上架、改变穿戴或绕过末套前置");
        Check(game.Upgrade(Talent.Outfit) && game.Visible(Talent.Body, 2) && !game.BodyUnlocked &&
            game.CosmeticCost(body, 1) == 0 && !game.BuyCosmetic(body, 1), "末套解锁后未开放研究或提前出售模型");
        gold = game.Gold;
        long research = game.Cost(Talent.Body);
        Check(research > 0 && game.Upgrade(Talent.Body) && game.BodyUnlocked && !game.Upgrade(Talent.Body) &&
            game.Gold == gold - research && game.MaxLevel(Talent.Body) == 2, "身体替换应仅研究一次，不要求先买齐帽服");
        for (int id = 1; id <= MineGame.BodyCount; ++id)
            Check(game.CosmeticCost(body, id) > 0 && game.OwnedCosmetics(body, id) == 0, $"身体 {id} 未上架或自动赠送");
        Check(!game.BuyCosmetic(body, 0) && !game.BuyCosmetic(body, MineGame.BodyCount + 1) &&
            !game.ReserveEquipment(false, 0, body, 1), "原始身体收费、无效款式上架或凭空领取");
        foreach (var part in new[] { GearSlot.Hat, GearSlot.Suit })
            Check(game.BuyCosmetic(part, 1) && game.ReserveEquipment(false, 0, part, 1) &&
                game.CollectEquipment(false, 0), "准备原始穿戴失败");
        long first = game.CosmeticCost(body, 1), other = game.CosmeticCost(body, 2);
        Check(game.BuyCosmetic(body, 1) && game.CosmeticCost(body, 1) > first && game.CosmeticCost(body, 2) == other &&
            game.ReserveEquipment(false, 0, body, 1) && !game.ReserveEquipment(true, 0, body, 1) &&
            game.WornStyle(body, false, 0) == 0, "同款涨价、跨款隔离、预留或拾取时机错误");
        Check(game.CollectEquipment(false, 0) && !game.ReserveEquipment(false, 0, GearSlot.Hat, 0) &&
            !game.ReserveEquipment(false, 0, GearSlot.Suit, 0) && game.BuyEquipment(false, 2) && game.Equip(false, 0, 2) &&
            game.EquipmentValue(false, 0) == game.Value(Talent.Pick, 2), "AI 身体可更换帽服或无法正常使用矿镐");
        Check(game.BuyCosmetic(body, 2) && game.ReserveEquipment(false, 0, body, 2), "身体二次派送失败");
        var queue = new MineSaveQueue(slot.SaveAtomic);
        queue.Queue(save, null);
        Check(queue.Drain(), "身体替换保存失败");
        var loaded = slot.Open();
        var restored = new MineGame(loaded);
        gold = restored.Gold;
        Check(restored.BodyUnlocked && restored.WornStyle(body, false, 0) == 1 &&
            restored.AvailableCosmetics(body, 1) == 0 && restored.AvailableCosmetics(body, 2) == 1 &&
            restored.CosmeticCost(body, 1) == game.CosmeticCost(body, 1) && restored.Gold == game.Gold &&
            restored.EquipmentLevel(false, 0) == 2, "在途读档丢失原身体、可用库存、工具或报价");
        Check(restored.ReserveEquipment(false, 0, body, 0) && restored.CollectEquipment(false, 0) &&
            restored.WornStyle(body, false, 0) == 0 && restored.WornStyle(GearSlot.Hat, false, 0) == 1 &&
            restored.WornStyle(GearSlot.Suit, false, 0) == 1 && restored.Gold == gold &&
            restored.ReserveEquipment(true, 0, body, 1) && restored.CollectEquipment(true, 0) &&
            restored.BuyEquipment(true, 2) && restored.Equip(true, 0, 2) &&
            restored.EquipmentValue(true, 0) == restored.Value(Talent.Glove, 2), "还原、跨职业转交或 AI 手套换装失败");
        loaded.minerOutfits[0].body = 1;
        loaded.bodies[1] = -2;
        var repaired = new MineGame(loaded);
        Check(repaired.WornStyle(body, true, 0) == 0 && repaired.WornStyle(body, false, 0) == 1 &&
            repaired.OwnedCosmetics(body, 2) == 0, "异常身体库存或重复穿戴未修复");
    }

    /// <summary>覆盖十七套逐级解锁、同款帽服独立计价、跨职业预留、混搭保存、途中退出和旧档继续换装。</summary>
    private static void CheckCosmetics(MineSaveService slot)
    {
        var save = new MineSaveBean { gold = long.MaxValue };
        var game = new MineGame(save);
        var parts = new[] { GearSlot.Hat, GearSlot.Suit };
        foreach (var part in parts)
            Check(game.WornStyle(part, true, 0) == 0 && !game.BuyCosmetic(part, 1) && game.CosmeticCost(part, 1) == 0,
                $"开店前出售或送出了 {part}");
        Check(game.Upgrade(Talent.Speed) && !game.Upgrade(Talent.Outfit) && game.Upgrade(Talent.Shop), "套装早于开店解锁或未能研究商店");
        CheckOutfitResearch(game, parts);
        long total = game.Gold;
        foreach (var part in parts)
        {
            int count = part == GearSlot.Hat ? MineGame.HatCount : MineGame.SuitCount;
            Check(!game.BuyCosmetic(part, 0) && !game.BuyCosmetic(part, count + 1), $"售出了默认或无效的 {part}");
            for (int i = 1; i <= count; ++i)
            {
                total -= game.CosmeticCost(part, i);
                Check(game.BuyCosmetic(part, i) && game.Gold == total && game.AvailableCosmetics(part, i) == 1,
                    $"{part} {i} 购买错误");
            }
            Check(game.ReserveEquipment(false, 0, part, 1) && !game.ReserveEquipment(true, 0, part, 1) &&
                game.CollectEquipment(false, 0) && game.AvailableCosmetics(part, 1) == 0, $"{part} 未按两职共用库存预留");
        }
        long wornPrice = game.CosmeticCost(GearSlot.Hat, 1), reservedPrice = game.CosmeticCost(GearSlot.Suit, 2);
        Check(game.ReserveEquipment(true, 0, GearSlot.Hat, 2) && !game.ReserveEquipment(true, 0, GearSlot.Suit, 2) &&
            game.ReserveEquipment(false, 0, GearSlot.Suit, 2), "同人重复派送或不同部位的同款互相占用");
        var queue = new MineSaveQueue(slot.SaveAtomic);
        queue.Queue(save, null);
        Check(queue.Drain(), "保存帽子与服装失败");
        var loaded = slot.Open();
        var restored = new MineGame(loaded);
        Check(restored.Completed(Talent.Outfit, MineGame.HatCount) && restored.CosmeticCost(GearSlot.Hat, 1) == wornPrice &&
            restored.CosmeticCost(GearSlot.Suit, 2) == reservedPrice && restored.Gold == total, "重开丢失了套装研究、外观报价或余额");
        foreach (var part in parts)
        {
            bool porter = part == GearSlot.Hat;
            Check(restored.WornStyle(part, false, 0) == 1 && restored.AvailableCosmetics(part, 1) == 0 &&
                restored.WornStyle(part, true, 0) == 0 && restored.AvailableCosmetics(part, 2) == 1 &&
                !restored.HasReservation(porter, 0) && game.HasReservation(porter, 0) &&
                game.AvailableCosmetics(part, 2) == 0, $"保存改变了在途任务或读档丢失 {part}");
        }
        loaded.porterOutfits[0].hat = loaded.porterOutfits[0].suit = 1;
        loaded.hats[1] = loaded.suits[1] = int.MaxValue;
        loaded.hats[2] = loaded.suits[2] = -1;
        var repaired = new MineGame(loaded);
        foreach (var part in parts)
            Check(repaired.WornStyle(part, true, 0) == 0 && repaired.AvailableCosmetics(part, 1) == 0 &&
                repaired.OwnedCosmetics(part, 3) == 0 && repaired.OwnedCosmetics(part, 2) == repaired.CosmeticLimit &&
                !repaired.BuyCosmetic(part, 2), $"损坏档允许多穿或超买 {part}");
        Array.Resize(ref loaded.levels, (int)Talent.Outfit);
        loaded.minerOutfits[0].hat = 4;
        loaded.suits = null;
        var legacy = new MineGame(loaded);
        Check(legacy.ShopOpen && legacy.Level(Talent.Outfit) == 1 && legacy.WornStyle(GearSlot.Hat, false, 0) == 4 &&
            legacy.WornStyle(GearSlot.Suit, false, 0) == 0 && legacy.OwnedCosmetics(GearSlot.Suit, 1) == 0 &&
            legacy.BuyCosmetic(GearSlot.Suit, 1), "旧档未保留穿戴或无法购买奶糖兔裙");
        Check(!legacy.BuyCosmetic(GearSlot.Hat, 4) && !legacy.BuyCosmetic(GearSlot.Suit, 5) &&
            legacy.ReserveEquipment(false, 0, GearSlot.Hat, 5) && legacy.CollectEquipment(false, 0) &&
            legacy.AvailableCosmetics(GearSlot.Hat, 4) == 1, "旧档绕过研究复购或已购帽子无法换装");
    }

    /// <summary>十级旧档续研至十七级，分别按成长表核对研究费、帽子和服装首价，逐件领取并保存最后一套。</summary>
    private static void CheckOutfitExpansion(MineSaveService slot)
    {
        var save = new MineSaveBean
        {
            gold = long.MaxValue, hats = new int[10], suits = new int[10],
            minerOutfits = new MineSaveBean.Outfit[] { new() { hat = 10, suit = 10 } }
        };
        save.levels[(int)Talent.Speed] = save.levels[(int)Talent.Shop] = 2;
        save.levels[(int)Talent.Outfit] = 10;
        save.hats[9] = save.suits[9] = 1;
        var game = new MineGame(save);
        var parts = new[] { GearSlot.Hat, GearSlot.Suit };
        Check(game.NextLevel(Talent.Outfit) == 11 && game.MaxLevel(Talent.Outfit) == 17 &&
            save.hats.Length == 17 && save.suits.Length == 17, "十级旧档未正确扩展至十七套");
        for (int style = 11; style <= 17; ++style)
        {
            long research = dicData[2000 + style].cost;
            long balance = game.Gold;
            foreach (var part in parts)
                Check(game.WornStyle(part, false, 0) == style - 1 && game.OwnedCosmetics(part, style) == 0 &&
                    !game.BuyCosmetic(part, style), $"{part} {style} 提前上架或原穿戴丢失");
            Check(game.Cost(Talent.Outfit) == research && game.Upgrade(Talent.Outfit, style) && game.Gold == balance - research,
                $"旧档套装 {style} 研究费或解锁错误");
            foreach (var part in parts)
            {
                long price = dicData[(part == GearSlot.Hat ? 1800 : 1900) + style].cost;
                balance = game.Gold;
                Check(game.CosmeticCost(part, style) == price && game.BuyCosmetic(part, style) &&
                    game.Gold == balance - price && game.ReserveEquipment(false, 0, part, style) &&
                    game.WornStyle(part, false, 0) == style - 1 && game.CollectEquipment(false, 0) &&
                    game.WornStyle(part, false, 0) == style && game.AvailableCosmetics(part, style - 1) == 1,
                    $"{part} {style} 首价、领取或旧件返还错误");
            }
        }
        var queue = new MineSaveQueue(slot.SaveAtomic);
        queue.Queue(save, null);
        Check(queue.Drain(), "保存十七级套装失败");
        var restored = new MineGame(slot.Open());
        Check(restored.Level(Talent.Outfit) == 17 && !restored.Upgrade(Talent.Outfit) && restored.Gold == game.Gold,
            "套装研究回读后丢失进度或满级仍扣费");
        foreach (var part in parts)
            Check(restored.WornStyle(part, false, 0) == 17 && restored.AvailableCosmetics(part, 10) == 1 &&
                restored.CosmeticCost(part, 17) == game.CosmeticCost(part, 17), $"回读后 {part} 穿戴、旧库存或复购价错误");
    }

    /// <summary>带奶牛猫的十四格档和删款后的十三格档都将战衣移至末两款，未标记的十七格档保留动物套装。</summary>
    private static void CheckOutfitMigration(MineSaveService slot)
    {
        foreach (var (version, count) in new[] { (0, 14), (1, 13) })
        {
            int removed = version == 0 ? 11 : 0;
            var save = new MineSaveBean
            {
                outfitVersion = version, miners = 2, hats = new int[count], suits = new int[count],
                minerOutfits = new MineSaveBean.Outfit[] { new() { hat = removed, suit = count }, new() { hat = count - 1, suit = 10 } },
                porterOutfits = new MineSaveBean.Outfit[] { new() { hat = count - 2, suit = removed } }
            };
            save.levels[(int)Talent.Speed] = save.levels[(int)Talent.Shop] = 2;
            save.levels[(int)Talent.Outfit] = count;
            for (int i = 0; i < count; ++i)
            {
                save.hats[i] = i + 1;
                save.suits[i] = count - i;
            }
            Verify(new MineGame(save), count);
            Check(save.outfitVersion == 2 && save.hats.Length == 17 && save.suits.Length == 17, "未记录迁移版本或库存长度错误");
            var queue = new MineSaveQueue(slot.SaveAtomic);
            queue.Queue(save, null);
            Check(queue.Drain(), "套装迁移后保存失败");
            var loaded = slot.Open();
            Check(loaded.outfitVersion == 2, "重开时丢失套装迁移版本");
            Verify(new MineGame(loaded), count);
        }

        foreach (var (version, count, level, expected) in new[]
            { (0, 14, 10, 10), (0, 14, 11, 10), (0, 14, 12, 11), (0, 14, 13, 16), (0, 13, 12, 16), (1, 13, 11, 11), (1, 13, 12, 16) })
        {
            var partial = new MineSaveBean { outfitVersion = version };
            if (level % 2 == 0) partial.hats = new int[count];
            else partial.suits = new int[count];
            partial.levels[(int)Talent.Shop] = 2;
            partial.levels[(int)Talent.Outfit] = level;
            var game = new MineGame(partial);
            Check(game.Level(Talent.Outfit) == expected && game.CosmeticCost(GearSlot.Hat, expected) > 0 &&
                game.CosmeticCost(GearSlot.Hat, expected + 1) == 0, $"单侧 {count} 格旧档的 {level} 级研究或上架范围错误");
        }

        var current = new MineSaveBean
        {
            hats = new int[17], suits = new int[17], minerOutfits = new MineSaveBean.Outfit[] { new() { hat = 12, suit = 13 } }
        };
        current.levels[(int)Talent.Shop] = 2;
        current.levels[(int)Talent.Outfit] = 13;
        current.hats[11] = current.suits[12] = 1;
        var fresh = new MineGame(current);
        Check(fresh.Level(Talent.Outfit) == 13 && fresh.WornStyle(GearSlot.Hat, false, 0) == 12 &&
            fresh.WornStyle(GearSlot.Suit, false, 0) == 13, "未标记的十七格档误将熊猫和小熊猫改为战衣");

        /// <summary>迁移与重开后均保留原有库存和混搭，四套动物服可购买但不会赠送。</summary>
        static void Verify(MineGame game, int count)
        {
            Check(game.Level(Talent.Outfit) == 17 &&
                game.WornStyle(GearSlot.Hat, false, 0) == 0 && game.WornStyle(GearSlot.Suit, false, 0) == 17 &&
                game.WornStyle(GearSlot.Hat, false, 1) == 16 && game.WornStyle(GearSlot.Suit, false, 1) == 10 &&
                game.WornStyle(GearSlot.Hat, true, 0) == 11 && game.WornStyle(GearSlot.Suit, true, 0) == 0,
                $"{count} 格旧档迁移后研究或混搭穿戴错误");
            for (int style = 1; style <= 17; ++style)
            {
                int original = style switch { <= 10 => style, 11 => count - 2, 16 => count - 1, 17 => count, _ => 0 };
                Check(game.CosmeticCost(GearSlot.Hat, style) > 0 && game.CosmeticCost(GearSlot.Suit, style) > 0 &&
                    game.OwnedCosmetics(GearSlot.Hat, style) == original &&
                    game.OwnedCosmetics(GearSlot.Suit, style) == (original == 0 ? 0 : count + 1 - original),
                    $"{count} 格旧档迁移后第 {style} 套库存或报价错误");
            }
        }
    }

    /// <summary>使用生产成长表和隔离档，验证上架、逐件购买、转交后报价、肤色及损坏进度校正。</summary>
    private static void CheckEquipment(MineSaveService slot)
    {
        Color32 white = new(255, 255, 255, 255), black = new(0, 0, 0, 255), custom = new(18, 203, 79, 255);
        var legacy = new MineSaveBean { gold = 100, levels = new[] { 2, 2, 1, 1, 1, 3, 2, 1, 1, 1, 1 } };
        var migrated = new MineGame(legacy);
        Check(!migrated.ShopOpen && !migrated.BuyEquipment(false, 2) && migrated.Gold == 100 &&
            migrated.Level(Talent.Pick) == 3 && migrated.Owned(false, 3) == 0 &&
            migrated.EquipmentLevel(false, 0) == 1 && migrated.SkinColor(true, 0).Equals(white), "旧档补发装备或丢失研究进度");

        var save = new MineSaveBean { gold = 10_000 };
        var game = new MineGame(save);
        Check(!game.Upgrade(Talent.Shop) && game.Upgrade(Talent.Speed) && game.Upgrade(Talent.Shop) && game.ShopOpen &&
            !game.BuyEquipment(true, 2) && !game.BuyEquipment(false, 2), "未满足前置开放商店或空店可以购买");
        Check(game.Upgrade(Talent.Dig) && game.Upgrade(Talent.Pick) && game.Upgrade(Talent.Glove) &&
            game.Owned(false, 2) == 0 && !game.Equip(false, 0, 2) && game.EquipmentValue(true, 0) == 1,
            "研究直接赠送装备或改变了实际能力");
        Check(!game.SkinUnlocked && !game.SetSkin(false, 0, custom) && game.SkinColor(false, 0).Equals(white) &&
            MineGame.StepId(Talent.Skin, 2) == 1702 && game.Upgrade(Talent.Skin) && game.SkinUnlocked,
            "肤色编辑未独立受第 17 组研究控制");
        long price = game.EquipmentCost(false, 2);
        int changed = 0, saved = 0, buys = 0;
        game.Changed += () => ++changed;
        game.Purchased += () => ++saved;
        game.Sound += sound => { if (sound == AudioEnum.MineBuy) ++buys; };
        save.gold = price - 1;
        Check(price > 0 && !game.BuyEquipment(false, 2) && !game.BuyEquipment(false, 3) &&
            !game.BuyEquipment(true, 1) && game.Gold == price - 1 && saved == 0, "余额不足或未上架时仍能购买");
        save.gold = price;
        Check(game.BuyEquipment(false, 2) && !game.BuyEquipment(false, 2) && game.Gold == 0 &&
            game.Available(false, 2) == 1 && game.EquipmentLevel(false, 0) == 1 &&
            !game.Equip(true, 0, 2) && game.Equip(false, 0, 2) && !game.Equip(false, 0, 2) &&
            game.EquipmentValue(false, 0) == game.Value(Talent.Pick, 2) && game.Available(false, 2) == 0,
            "单件扣款、手动穿戴、职业隔离或伤害错误");
        int revision = game.ProgressRevision;
        Check(!game.SetSkin(true, -1, custom) && !game.SetSkin(false, game.Miners, custom) &&
            game.SetSkin(false, 0, new Color32(18, 203, 79, 0)) && !game.SetSkin(false, 0, custom) &&
            game.SkinColor(false, 0).Equals(custom) && game.SkinColor(true, 0).Equals(white) &&
            changed == 3 && saved == 2 && buys == 1 && game.ProgressRevision == revision,
            "调色越界、透明度未固定、重复刷新或滑动触发即时写盘");
        save.gold = 10_000;
        Check(game.Hire(false) && game.EquipmentLevel(false, 1) == 1 && game.SkinColor(false, 1).Equals(white) &&
            !game.Equip(false, 1, 2) && game.Equip(false, 0, 1) && game.Available(false, 2) == 1 &&
            game.Equip(false, 1, 2) && game.Owned(false, 2) == 1, "新员工复制了装备或换下后无法转交");
        Check(game.BuyEquipment(true, 2) && game.Equip(true, 0, 2) && game.SetSkin(true, 0, black) &&
            game.EquipmentValue(true, 0) == game.Value(Talent.Glove, 2), "手套未按穿戴档位生效");

        var queue = new MineSaveQueue(slot.SaveAtomic);
        queue.Queue(save, null);
        Check(queue.Drain(), "保存个人装备失败");
        var loaded = slot.Open();
        var restored = new MineGame(loaded);
        Check(restored.EquipmentCost(false, 2) > price && restored.EquipmentCost(false, 2) == game.EquipmentCost(false, 2) &&
            restored.EquipmentCost(true, 2) == game.EquipmentCost(true, 2), "工具转交或读档重置了复购价");
        Check(restored.ShopOpen && restored.SkinUnlocked && restored.Gold == game.Gold &&
            restored.SkinColor(false, 0).Equals(custom) && restored.SkinColor(false, 1).Equals(white) &&
            restored.EquipmentLevel(false, 0) == 1 && restored.EquipmentLevel(false, 1) == 2 &&
            restored.SkinColor(true, 0).Equals(black) && restored.EquipmentLevel(true, 0) == 2 &&
            restored.Owned(true, 2) == 1 && restored.Available(false, 2) == 0, "重开丢失商店、库存、穿戴或肤色");
        for (int i = 1; i < restored.EquipmentLimit; ++i)
            Check(restored.BuyEquipment(true, 2), "未满编时无法提前备货");
        long balance = restored.Gold;
        Check(!restored.BuyEquipment(true, 2) && restored.Gold == balance, "库存达到上限后仍能扣款");

        loaded.minerOutfits[0].level = 2;
        loaded.minerOutfits[1].skin = int.MaxValue;
        loaded.picks[1] = 1;
        loaded.gloves[0] = int.MaxValue;
        var repaired = new MineGame(loaded);
        Check(repaired.EquipmentLevel(false, 0) == 2 && repaired.EquipmentLevel(false, 1) == 1 &&
            repaired.SkinColor(false, 1).Equals(white) && repaired.Owned(false, 3) == 0 &&
            repaired.Owned(true, 2) == repaired.EquipmentLimit, "损坏档允许多占、越级穿戴或持有越界");
    }
    #endregion

    #region 后台保存
    /// <summary>暂停首笔写入并提交两次变更，验证套装版本及装备快照隔离、串行合并和最新一次成功的结果。</summary>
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
                    snapshot.picks[0] == 1 && snapshot.minerOutfits[0].level == 2 &&
                    snapshot.outfitVersion == 0 && snapshot.hats[0] == 1 && snapshot.minerOutfits[0].hat == 1 &&
                    snapshot.suits[0] == 1 && snapshot.porterOutfits[0].suit == 1 &&
                    snapshot.bodies[0] == 1 && snapshot.minerOutfits[0].body == 1 &&
                    snapshot.gloves[0] == 1 && snapshot.porterOutfits[0].skin == 1 &&
                    snapshot.cartPosition == 0.25f && !snapshot.muted;
                return false;
            }
            return order == 2 && firstVerified && snapshot.gold == 30 &&
                snapshot.levels[0] == 3 && snapshot.oreTiers[0] == 4 &&
                snapshot.picks[0] == 2 && snapshot.minerOutfits[0].level == 1 &&
                snapshot.outfitVersion == 2 && snapshot.hats[0] == 2 && snapshot.minerOutfits[0].hat == 0 &&
                snapshot.suits[0] == 2 && snapshot.porterOutfits[0].suit == 0 &&
                snapshot.bodies[0] == 2 && snapshot.minerOutfits[0].body == 0 &&
                snapshot.gloves[0] == 3 && snapshot.porterOutfits[0].skin == 2 &&
                snapshot.cartPosition == 0.5f && snapshot.muted;
        });
        Check(queue.Drain() && !queue.Failed, "空队列不应报告写入失败");
        var save = new MineSaveBean
        {
            gold = 10, oreTiers = new[] { 2 }, cartPosition = 0.25f, picks = new[] { 1 }, gloves = new[] { 1 },
            hats = new[] { 1 }, suits = new[] { 1 }, bodies = new[] { 1 },
            minerOutfits = new MineSaveBean.Outfit[] { new() { level = 2, hat = 1, body = 1 } },
            porterOutfits = new MineSaveBean.Outfit[] { new() { skin = 1, suit = 1 } }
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
            save.picks[0] = save.porterOutfits[0].skin = 2;
            save.gloves[0] = 3;
            save.outfitVersion = 2;
            save.hats[0] = save.suits[0] = save.bodies[0] = 2;
            save.minerOutfits[0].hat = save.porterOutfits[0].suit = save.minerOutfits[0].body = 0;
            save.minerOutfits[0].level = 1;
            save.cartPosition = 0.5f;
            save.muted = true;
            queue.Queue(save, null);
            save.gold = 40;
            save.outfitVersion = 0;
            save.hats[0] = save.minerOutfits[0].hat = 3;
            save.suits[0] = save.porterOutfits[0].suit = 3;
            save.bodies[0] = save.minerOutfits[0].body = 3;
            save.levels[0] = save.oreTiers[0] = 5;
            save.picks[0] = save.gloves[0] = save.minerOutfits[0].level = save.porterOutfits[0].skin = 4;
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
