#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;

/// <summary>编辑器与开发包可批量应用的测试进度。</summary>
internal enum GmPreset { MaxAll, Achievements, Crew }

/// <summary>开发版矿场指令。复用本档数据、成长配置和现有交易后的同步及保存流程。</summary>
public sealed partial class MineGame
{
    #region 开发版测试指令
    /// <summary>直接增加测试金币，沿用入账上限和音效，不从库存取货。</summary>
    internal void GmAddGold(long amount)
    {
        if (amount <= 0 || Gold == long.MaxValue) return;
        Deposit(amount);
        Purchased?.Invoke();
    }

    /// <summary>判断预设是否已经满足。一键最强还要求全员实际穿戴最高档工具。</summary>
    internal bool GmCompleted(GmPreset preset)
    {
        bool fullCrew = Level(Talent.Crew) == MaxLevel(Talent.Crew) && Miners == Capacity && Porters == Capacity;
        if (preset == GmPreset.Crew) return fullCrew;
        bool fullOre = Completed(Talent.Ore, MaxLevel(Talent.Ore));
        if (preset == GmPreset.Achievements) return fullOre;
        if (!fullCrew || !fullOre) return false;
        for (int i = 0; i < maxLevels.Length; i++)
            if (data.levels[i] != maxLevels[i]) return false;
        return WearingBest(false) && WearingBest(true);
    }

    /// <summary>检查该职业每名员工的工具档位，换回低档后可以再次使用一键最强。</summary>
    private bool WearingBest(bool porter)
    {
        int best = MaxLevel(EquipmentTalent(porter));
        foreach (var outfit in Outfits(porter))
            if (outfit.level != best) return false;
        return true;
    }

    /// <summary>补齐本职业的最高档装备并全员穿戴，保留肤色和其他档位库存。</summary>
    private void EquipBest(bool porter)
    {
        int best = MaxLevel(EquipmentTalent(porter));
        var outfits = Outfits(porter);
        if (best >= UnlockLevel) Stock(porter)[best - UnlockLevel] = outfits.Length;
        for (int i = 0; i < outfits.Length; ++i)
        {
            // 预设覆盖工具任务，帽子派送照常进行。
            if (reservations.TryGetValue((porter, i), out var item) && !item.hat)
                reservations.Remove((porter, i));
            outfits[i].level = best;
        }
    }

    /// <summary>批量补齐员工、装备或矿级，仅同步并保存一次。未获得的成就按矿级依次通知。</summary>
    internal void GmApply(GmPreset preset)
    {
        if (GmCompleted(preset)) return;
        int previousTier = Level(Talent.Ore);
        if (preset == GmPreset.MaxAll)
            Array.Copy(maxLevels, data.levels, maxLevels.Length);
        if (preset is GmPreset.MaxAll or GmPreset.Crew)
        {
            data.levels[(int)Talent.Crew] = MaxLevel(Talent.Crew);
            data.miners = data.porters = Capacity;
            ResizeOutfits(ref data.minerOutfits, Miners);
            ResizeOutfits(ref data.porterOutfits, Porters);
        }
        if (preset == GmPreset.MaxAll)
        {
            EquipBest(false);
            EquipBest(true);
        }
        if (preset is GmPreset.MaxAll or GmPreset.Achievements)
        {
            int tier = MaxLevel(Talent.Ore);
            data.levels[(int)Talent.Ore] = tier;
            Array.Resize(ref data.oreTiers, Current(Talent.Veins));
            Array.Fill(data.oreTiers, tier);
        }
        Pay(0);
        for (int tier = previousTier + 1; tier <= Level(Talent.Ore); tier++)
            AchievementUnlocked?.Invoke(tier);
    }
    #endregion
}
#endif
