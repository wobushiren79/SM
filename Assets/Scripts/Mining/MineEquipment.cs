using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>工具按职业区分，帽子共用。商店购买后入库，按员工序号预留，拾取时才更新穿戴。</summary>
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

    /// <summary>个人帽款只用于模型与图标，零为该职业的自带帽。</summary>
    internal int HatStyle(bool porter, int index)
    {
        var outfits = Outfits(porter);
        return (uint)index < outfits.Length ? outfits[index].hat : 0;
    }
    #endregion

    #region 在途换装
    // 和地面物件一样只在本局有效。途中保存仍保留旧穿戴及所有已购库存。
    private readonly Dictionary<(bool porter, int index), (bool hat, int id)> reservations = new();

    /// <summary>每人同一时间只接收一件，避免重复派送。</summary>
    internal bool HasReservation(bool porter, int index) => reservations.ContainsKey((porter, index));

    /// <summary>发货前校验本人、库存和当前穿戴。自带职业帽始终可以换回。</summary>
    internal bool ReserveEquipment(bool porter, int index, bool hat, int id)
    {
        var outfits = Outfits(porter);
        if ((uint)index >= outfits.Length || HasReservation(porter, index)) return false;
        var outfit = outfits[index];
        if (hat ? outfit.hat == id || (id != 0 && AvailableHats(id) <= 0) :
            outfit.level == id || Available(porter, id) <= 0) return false;
        reservations.Add((porter, index), (hat, id));
        return true;
    }

    /// <summary>仅领取本人预留的物件。替换时一并释放旧件，触发界面刷新和即时保存。</summary>
    internal bool CollectEquipment(bool porter, int index)
    {
        if (!reservations.Remove((porter, index), out var item)) return false;
        ref var outfit = ref Outfits(porter)[index];
        if (item.hat) outfit.hat = item.id;
        else outfit.level = item.id;
        CommitProgress(false);
        return true;
    }

#if UNITY_EDITOR
    /// <summary>供编辑态规则测试直接建立已穿戴的初始条件，游戏内由矿场在到达后提交。</summary>
    internal bool Equip(bool porter, int index, int level) =>
        ReserveEquipment(porter, index, false, level) && CollectEquipment(porter, index);
#endif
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

    /// <summary>已穿戴和在途的工具均不可再派给别人。</summary>
    public int Available(bool porter, int level)
    {
        int count = Owned(porter, level);
        foreach (var outfit in Outfits(porter))
            if (outfit.level == level) --count;
        foreach (var pair in reservations)
            if (pair.Key.porter == porter && !pair.Value.hat && pair.Value.id == level) --count;
        return count;
    }

    /// <summary>按同款持有总数和首价的加价百分比计算下一件价格。只对最终金额向上取整，购满后保留末件价。</summary>
    private static long ShopCost(int id, int owned, int limit)
    {
        var item = MineStepInfoCfg.GetItemData(id);
        if (item == null || item.cost <= 0 || limit <= 0) return 0;
        int repeats = Math.Min(owned, limit - 1);
        decimal rate = Math.Max(0, item.amount) / 100m;
        decimal price = item.cost * (1m + repeats * rate);
        return (long)Math.Min(long.MaxValue, Math.Ceiling(price));
    }

    /// <summary>矿镐、手套分职业和档位累加价格。商店关闭或未上架时返回零。</summary>
    public long EquipmentCost(bool porter, int level)
    {
        if (!ShopOpen || level < UnlockLevel || level > Level(EquipmentTalent(porter))) return 0;
        return ShopCost((porter ? 1600 : 1500) + level, Owned(porter, level), EquipmentLimit);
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

    internal const int HatCount = 10;

    /// <summary>每种外观最多供两个职业全部满编时各戴一顶。</summary>
    internal int HatLimit => EquipmentLimit * 2;

    /// <summary>两种职业共享同款帽子的复购价，各款独立计价。营业后十款一起上架，默认帽不出售。</summary>
    internal long HatCost(int style) => ShopOpen && style is >= 1 and <= HatCount
        ? ShopCost(1800 + style, OwnedHats(style), HatLimit) : 0;

    /// <summary>指定款式的持有总量，不含自带帽。</summary>
    internal int OwnedHats(int style) => style is >= 1 and <= HatCount ? data.hats[style - 1] : 0;

    /// <summary>两种职业从同一批帽子中领取，已戴和已发出的都要扣除。</summary>
    internal int AvailableHats(int style)
    {
        int count = OwnedHats(style);
        if (count == 0) return 0;
        foreach (var outfit in data.minerOutfits)
            if (outfit.hat == style) --count;
        foreach (var outfit in data.porterOutfits)
            if (outfit.hat == style) --count;
        foreach (var item in reservations.Values)
            if (item.hat && item.id == style) --count;
        return count;
    }

    /// <summary>逐顶购买，沿用工具的扣款与存档路径，不改变任何员工能力。</summary>
    internal bool BuyHat(int style)
    {
        long cost = HatCost(style);
        if (cost <= 0 || Gold < cost || OwnedHats(style) >= HatLimit) return false;
        ++data.hats[style - 1];
        Pay(cost);
        return true;
    }
    #endregion

    #region 读档与招募
    /// <summary>旧档不补发帽子。跨职业共用一份余量，清除损坏记录中的无效款式和重复占用。</summary>
    private void RestoreHats()
    {
        Array.Resize(ref data.hats, HatCount);
        for (int i = 0; i < HatCount; ++i)
            data.hats[i] = ShopOpen ? Math.Clamp(data.hats[i], 0, HatLimit) : 0;
        var remaining = (int[])data.hats.Clone();
        RestoreHatStyles(data.minerOutfits, remaining);
        RestoreHatStyles(data.porterOutfits, remaining);
    }

    /// <summary>按员工序号依次分配已有帽子，其余员工恢复职业帽。</summary>
    private static void RestoreHatStyles(MineSaveBean.Outfit[] outfits, int[] remaining)
    {
        for (int i = 0; i < outfits.Length; ++i)
        {
            int style = outfits[i].hat;
            if (style is >= 1 and <= HatCount && remaining[style - 1] > 0) --remaining[style - 1];
            else outfits[i].hat = 0;
        }
    }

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
