using System;
using UnityEngine;

/// <summary>装备按职业分库存，按员工序号穿戴。研究只决定上架范围，购买和穿戴分别生效。</summary>
public sealed partial class MineGame
{
    #region 装备与员工
    /// <summary>矿工使用矿镐，搬运工使用手套。</summary>
    private static Talent EquipmentTalent(bool porter) => porter ? Talent.Glove : Talent.Pick;

    /// <summary>各等级的持有总数，从二级开始，包含已穿戴部分。</summary>
    private int[] Stock(bool porter) => porter ? data.gloves : data.picks;

    /// <summary>按职业内的零起始序号查找个人穿戴记录。</summary>
    private MineSaveBean.Outfit[] Outfits(bool porter) => porter ? data.porterOutfits : data.minerOutfits;

    /// <summary>工人实际穿戴的档位。缺少记录时沿用一级工具。</summary>
    public int EquipmentLevel(bool porter, int index)
    {
        var outfits = Outfits(porter);
        return (uint)index < outfits.Length ? outfits[index].level : 1;
    }

    /// <summary>从成长表读取实际穿戴矿镐的伤害或手套的载量。</summary>
    public int EquipmentValue(bool porter, int index) => Value(EquipmentTalent(porter), EquipmentLevel(porter, index));

    /// <summary>占用一件闲置装备，换下的工具自动回到可用数量中。</summary>
    public bool Equip(bool porter, int index, int level)
    {
        var outfits = Outfits(porter);
        if ((uint)index >= outfits.Length || outfits[index].level == level || Available(porter, level) <= 0)
            return false;
        outfits[index].level = level;
        CommitProgress(false);
        return true;
    }
    #endregion

    #region 个人肤色
    private const int Opaque = 255 << 24, White = Opaque | 0xFFFFFF;
    private static readonly int[] LegacySkinRgb =
    {
        0xFFFFFF, 0xFFD9B6, 0xE19D60, 0x9C5E43, 0xFF8A9D, 0x7EE0AF, 0x68C4FC, 0xBB9BF8
    };

    /// <summary>肤色研究只控制编辑权限，未研究时仍显示旧档已有颜色。</summary>
    public bool SkinUnlocked => Current(Talent.Skin) > 0;

    /// <summary>读取个人 RGB 色值，缺少记录时使用不透明白色。</summary>
    public Color32 SkinColor(bool porter, int index)
    {
        var outfits = Outfits(porter);
        int skin = (uint)index < outfits.Length ? outfits[index].skin : White;
        return new Color32((byte)(skin >> 16), (byte)(skin >> 8), (byte)skin, 255);
    }

    /// <summary>研究完成后实时调色，忽略输入透明度。仅标记进度变更，避免滑动时逐帧提交存档。</summary>
    public bool SetSkin(bool porter, int index, Color32 color)
    {
        var outfits = Outfits(porter);
        int skin = Opaque | (color.r << 16) | (color.g << 8) | color.b;
        if (!SkinUnlocked || (uint)index >= outfits.Length || outfits[index].skin == skin) return false;
        outfits[index].skin = skin;
        Changed?.Invoke();
        return true;
    }
    #endregion

    #region 商店
    /// <summary>商店研究完成后才开放购买入口。</summary>
    public bool ShopOpen => Current(Talent.Shop) > 0;

    /// <summary>同一职业、同一档最多购买全员满编所需的件数。</summary>
    public int EquipmentLimit => Value(Talent.Crew, MaxLevel(Talent.Crew));

    /// <summary>一级工具每人一件，其他档位返回已买总数。</summary>
    public int Owned(bool porter, int level)
    {
        if (level == 1) return Outfits(porter).Length;
        var stock = Stock(porter);
        return level >= UnlockLevel && level - UnlockLevel < stock.Length ? stock[level - UnlockLevel] : 0;
    }

    /// <summary>从持有总数扣掉本职业已经穿戴的数量，不额外存储闲置件数。</summary>
    public int Available(bool porter, int level)
    {
        int count = Owned(porter, level);
        foreach (var outfit in Outfits(porter))
            if (outfit.level == level) --count;
        return count;
    }

    /// <summary>矿镐和手套的单件价格分别取第 15、16 组。商店关闭或未上架时返回零。</summary>
    public long EquipmentCost(bool porter, int level)
    {
        if (!ShopOpen || level < UnlockLevel || level > Level(EquipmentTalent(porter))) return 0;
        return MineStepInfoCfg.GetItemData((porter ? 1600 : 1500) + level)?.cost ?? 0;
    }

    /// <summary>按成交时的上架资格、库存和余额校验，增加一件库存并只扣一次款。</summary>
    public bool BuyEquipment(bool porter, int level)
    {
        long cost = EquipmentCost(porter, level);
        if (cost <= 0 || Gold < cost || Owned(porter, level) >= EquipmentLimit) return false;
        ++Stock(porter)[level - UnlockLevel];
        Pay(cost);
        return true;
    }
    #endregion

    #region 读档与招募
    /// <summary>保留在岗员工的记录，新增员工自带一级工具和模型默认肤色。</summary>
    private static void ResizeOutfits(ref MineSaveBean.Outfit[] outfits, int count)
    {
        int previous = outfits?.Length ?? 0;
        Array.Resize(ref outfits, count);
        for (int i = previous; i < count; ++i)
            outfits[i] = new MineSaveBean.Outfit { level = 1, skin = White };
    }

    /// <summary>迁移旧色板编号。异常穿戴记录按员工序号先后分配已有装备，多占者退回一级。</summary>
    private void RestoreEquipment(bool porter, ref int[] stock, ref MineSaveBean.Outfit[] outfits)
    {
        var talent = EquipmentTalent(porter);
        Array.Resize(ref stock, MaxLevel(talent) - UnlockLevel + 1);
        int highest = ShopOpen ? Level(talent) : 1;
        for (int i = 0; i < stock.Length; ++i)
            stock[i] = i + UnlockLevel <= highest ? Math.Clamp(stock[i], 0, EquipmentLimit) : 0;

        ResizeOutfits(ref outfits, porter ? Porters : Miners);
        var remaining = (int[])stock.Clone();
        for (int i = 0; i < outfits.Length; ++i)
        {
            ref var outfit = ref outfits[i];
            if ((outfit.skin & Opaque) != Opaque)
                outfit.skin = (uint)outfit.skin < LegacySkinRgb.Length ? Opaque | LegacySkinRgb[outfit.skin] : White;
            int level = outfit.level;
            if (level >= UnlockLevel && level <= highest && remaining[level - UnlockLevel] > 0)
                --remaining[level - UnlockLevel];
            else outfit.level = 1;
        }
    }
    #endregion
}
