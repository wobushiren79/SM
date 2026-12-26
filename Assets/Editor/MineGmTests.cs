using System;
using UnityEngine;

/// <summary>在规则测试加载的成长表上验证开发指令。只使用内存进度，不接触玩家存档。</summary>
internal static class MineGmTests
{
    #region 开发包指令回归
    /// <summary>检查加钱、满编、成就、全员穿戴以及重开时保留经营进度和外观。</summary>
    internal static void Verify()
    {
        var save = new MineSaveBean
        {
            gold = 8, sizeMultiplier = 1.25f, cartPosition = 0.25f,
            minerOutfits = new MineSaveBean.Outfit[] { new() { level = 1, skin = 2 } }
        };
        Color32 legacy = new(225, 157, 96, 255), white = new(255, 255, 255, 255);
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 47);
        world.PlaceGroundForTest(1, 0.8f * world.Width);
        var first = world.Workers[0];
        var chunk = world.Surface()[0];
        int changes = 0, commits = 0, awards = 0;
        game.Changed += () => changes++;
        game.Purchased += () => { world.Sync(); commits++; };
        game.AchievementUnlocked += tier =>
        {
            awards++;
            Check(tier == awards + 1 && world.Veins.TrueForAll(v => v.Tier >= tier),
                "成就遗漏、重复或在矿场同步前发出");
        };

        game.GmAddGold(-1);
        game.GmAddGold(0);
        game.GmAddGold(1_000);
        Check(game.Gold == 1_008 && changes == 1 && commits == 1 && awards == 0, "金币指令的数值或提交次数异常");
        game.GmAddGold(long.MaxValue);
        game.GmAddGold(1);
        Check(game.Gold == long.MaxValue && commits == 2, "金币超出上限或重复提交");

        game.GmApply(GmPreset.Crew);
        game.GmApply(GmPreset.Crew);
        Check(game.GmCompleted(GmPreset.Crew) && !game.GmCompleted(GmPreset.MaxAll) &&
            game.Miners == game.Value(Talent.Crew, game.MaxLevel(Talent.Crew)) && game.Porters == game.Miners &&
            game.Level(Talent.Speed) == 1 && game.EarnedAchievements == 0 && commits == 3,
            "单独满编重复生效或改变其他进度");
        Check(world.Workers.Count == game.Miners + game.Porters && world.Workers[0] == first,
            "满编重新创建原有员工或员工数量不符");
        Check(!game.ShopOpen && !game.SkinUnlocked && game.SkinColor(false, 0).Equals(legacy) &&
            game.SkinColor(false, 1).Equals(white) &&
            game.EquipmentLevel(true, game.Porters - 1) == 1, "满编改写了原有肤色或给新员工赠送了高级装备");
        game.GmApply(GmPreset.Achievements);
        game.GmApply(GmPreset.Achievements);
        Check(awards == game.AchievementCount && commits == 4 && game.Level(Talent.Veins) == 1 &&
            game.GmCompleted(GmPreset.Achievements), "单独解锁成就改变矿点数量或重复发奖");
        game.GmApply(GmPreset.MaxAll);
        game.GmApply(GmPreset.MaxAll);
        Check(commits == 5 && changes == commits && awards == game.AchievementCount && game.Gold == long.MaxValue &&
            game.GmCompleted(GmPreset.MaxAll), "批量扩容未补满矿级、重复发奖或产生额外交易");
        Check(world.Chunks.Count == 1 && world.Chunks[0] == chunk && chunk.Tier == 1 && world.StockCount == 1 &&
            game.SizeMultiplier == 1.25f && world.CartPosition == 0.25f, "原有库存、大小或车位被重置");
        var restored = new MineGame(save);
        var reopened = new MineWorld(restored, save, 1280, 720, 48);
        Check(restored.GmCompleted(GmPreset.MaxAll) && reopened.StockCount == 0 && restored.Gold == long.MaxValue,
            "重开后开发指令进度丢失或残留局内矿块");
        Check(restored.ShopOpen && restored.SkinUnlocked && restored.BodyUnlocked &&
            restored.CosmeticCost(GearSlot.Body, MineGame.BodyCount) > 0 && restored.OwnedCosmetics(GearSlot.Body, 1) == 0 &&
            restored.SkinColor(false, 0).Equals(legacy) &&
            restored.SetSkin(false, 0, white) && restored.GmCompleted(GmPreset.MaxAll) && reopened.Workers.TrueForAll(w =>
            restored.EquipmentLevel(w.Porter, w.Index) == restored.MaxLevel(w.Porter ? Talent.Glove : Talent.Pick)),
            "一键最强后商店未开放、肤色改变或装备未穿戴");
        Check(restored.Equip(true, 0, 1) && !restored.GmCompleted(GmPreset.MaxAll), "换回基础装备后仍判为最强");
        restored.GmApply(GmPreset.MaxAll);
        Check(restored.GmCompleted(GmPreset.MaxAll) && restored.Owned(true, restored.MaxLevel(Talent.Glove)) == restored.Porters,
            "重新应用最强未补回手套或重复增加库存");

        var fresh = new MineSaveBean();
        var instant = new MineGame(fresh);
        var loaded = new MineWorld(instant, fresh, 760, 560, 52);
        int syncs = 0, launched = 0;
        instant.Purchased += () => { loaded.Sync(); syncs++; };
        loaded.WorkerLaunched += () => launched++;
        instant.GmApply(GmPreset.MaxAll);
        Check(instant.Gold == 0 && syncs == 1 && instant.GmCompleted(GmPreset.MaxAll) && instant.NoBreaks &&
            loaded.Veins.Count == instant.Current(Talent.Veins) && loaded.Veins.TrueForAll(v => v.Tier == instant.MaxLevel(Talent.Ore)),
            "零金币一键最强未在一次同步中填满研究和矿点");
        for (int i = 0; i < 900 && loaded.Workers.Exists(w => w.Entering); i++) loaded.Advance(1f / 60f);
        Check(launched == 2 * instant.Capacity && loaded.Workers.TrueForAll(w => !w.Entering) &&
            loaded.Workers.FindAll(w => w.Porter).Count == instant.Capacity &&
            loaded.Workers.FindAll(w => !w.Porter).Count == instant.Capacity, "两种员工未全部完成出场或重复发射");
    }

    /// <summary>遇到首个异常立刻报告具体行为。</summary>
    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
    }
    #endregion
}
