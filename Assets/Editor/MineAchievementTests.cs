using System;

/// <summary>由矿场规则测试临时加载成长表，验证首次发现与每档大小设置。</summary>
internal static class MineAchievementTests
{
    #region 研究与设置
    /// <summary>验证失败、逐点、扩容及重新载入均不会重复颁发同一矿种的成就。</summary>
    internal static void Verify()
    {
        var save = new MineSaveBean { gold = 100000000 };
        var game = new MineGame(save);
        Check(game.AchievementCount == 4 && game.EarnedAchievements == 0, "初始煤矿不产生新矿成就");
        int awarded = 0;
        game.AchievementUnlocked += tier =>
        {
            awarded++;
            Check(tier == awarded + 1 && game.EarnedAchievements == awarded, "新矿成就顺序或数量错误");
        };
        Check(!game.Upgrade(Talent.Ore) && game.Upgrade(Talent.Speed), "前置研究校验异常");
        save.gold = 0;
        Check(!game.Upgrade(Talent.Ore) && awarded == 0, "研究失败时发放了成就");
        save.gold = 100000000;
        for (int tier = 2; tier <= 5; tier++)
        {
            for (int i = 0; i < game.OreSlots; i++)
            {
                Check(game.Upgrade(Talent.Ore, tier), "矿级研究未逐点完成");
                Check(awarded == tier - 1, "每种矿应仅在首个矿点升级时解锁");
            }
        }
        Check(game.Upgrade(Talent.Crew) && game.Upgrade(Talent.Veins), "矿点扩容失败");
        var resumed = new MineGame(save);
        resumed.AchievementUnlocked += _ => throw new InvalidOperationException("扩容后补齐矿级重复触发成就");
        Check(resumed.EarnedAchievements == 4 && awarded == 4, "读档或扩容丢失了已获成就");
        for (int tier = 2; tier <= 5; tier++) Check(resumed.Upgrade(Talent.Ore, tier), "新增矿点无法升级");
        Check(!resumed.Upgrade(Talent.Ore), "达到上限后仍能继续升级");

        var legacy = new MineSaveBean { sizeMultiplier = float.NaN };
        legacy.levels[(int)Talent.Ore] = 3;
        var other = new MineGame(legacy);
        Check(other.EarnedAchievements == 2 && other.SizeMultiplier == 1f, "旧档成就或默认大小异常");
        int resized = 0, changed = 0;
        other.SizeChanged += size => { Check(size == legacy.sizeMultiplier, "大小通知早于存档赋值"); resized++; };
        other.Changed += () => changed++;
        other.SizeMultiplier = 0.1f;
        other.SizeMultiplier = 0.5f;
        Check(other.SizeMultiplier == 0.5f && resized == 1, "最小值或重复设置检测异常");
        other.SizeMultiplier = 2f;
        Check(other.SizeMultiplier == 1.5f && resized == 2 && changed == 2 && resumed.SizeMultiplier == 1f,
            "大小上限、变更通知或档位隔离错误");
    }

    /// <summary>报告第一项不符合预期的行为。</summary>
    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
    }
    #endregion
}
