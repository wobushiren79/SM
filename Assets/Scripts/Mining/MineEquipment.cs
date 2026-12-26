using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>派送和穿戴的独立部位。同一编号的工具、帽子、服装、身体互不占用。</summary>
internal enum GearSlot { Tool, Hat, Suit, Body }

/// <summary>工具按职业区分，外观跨职业共用。购买入库，按员工预留，拾取时才更新穿戴。</summary>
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

    /// <summary>读取个人外观。替换身体期间仍保留原始身体的帽服，缺少记录时返回初始款。</summary>
    internal int WornStyle(GearSlot slot, bool porter, int index)
    {
        var outfits = Outfits(porter);
        return (uint)index < outfits.Length ? Style(ref outfits[index], slot) : 0;
    }

    /// <summary>定位一个外观字段，换装和读档校正都只改对应部位。</summary>
    private static ref int Style(ref MineSaveBean.Outfit outfit, GearSlot slot)
    {
        if (slot == GearSlot.Hat) return ref outfit.hat;
        if (slot == GearSlot.Suit) return ref outfit.suit;
        if (slot == GearSlot.Body) return ref outfit.body;
        throw new ArgumentOutOfRangeException(nameof(slot));
    }
    #endregion

    #region 在途换装
    // 和地面物件一样只在本局有效。途中保存仍保留旧穿戴及所有已购库存。
    private readonly Dictionary<(bool porter, int index), (GearSlot slot, int id)> reservations = new();

    /// <summary>每人同一时间只接收一件，避免重复派送。</summary>
    internal bool HasReservation(bool porter, int index) => reservations.ContainsKey((porter, index));

    /// <summary>发货前校验员工、研究、部位和库存。AI 身体可换工具和身体，换回原始身体免费。</summary>
    internal bool ReserveEquipment(bool porter, int index, GearSlot slot, int id)
    {
        var outfits = Outfits(porter);
        if ((uint)index >= outfits.Length || HasReservation(porter, index)) return false;
        if (slot == GearSlot.Tool)
        {
            if (outfits[index].level == id || Available(porter, id) <= 0) return false;
        }
        else
        {
            if (slot == GearSlot.Body)
            {
                if (!BodyUnlocked) return false;
            }
            else if (slot is not (GearSlot.Hat or GearSlot.Suit) || outfits[index].body != 0) return false;
            if (Style(ref outfits[index], slot) == id || id != 0 && AvailableCosmetics(slot, id) <= 0) return false;
        }
        reservations.Add((porter, index), (slot, id));
        return true;
    }

    /// <summary>仅领取本人预留的物件。替换时一并释放旧件，触发界面刷新和即时保存。</summary>
    internal bool CollectEquipment(bool porter, int index)
    {
        if (!reservations.Remove((porter, index), out var item)) return false;
        ref var outfit = ref Outfits(porter)[index];
        if (item.slot == GearSlot.Tool) outfit.level = item.id;
        else Style(ref outfit, item.slot) = item.id;
        CommitProgress(false);
        return true;
    }

#if UNITY_EDITOR
    /// <summary>供编辑态规则测试直接建立已穿戴的初始条件，游戏内由矿场在到达后提交。</summary>
    internal bool Equip(bool porter, int index, int level) =>
        ReserveEquipment(porter, index, GearSlot.Tool, level) && CollectEquipment(porter, index);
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
            if (pair.Key.porter == porter && pair.Value.slot == GearSlot.Tool && pair.Value.id == level) --count;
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

    internal const int HatCount = 17, SuitCount = HatCount, BodyCount = 8;

    /// <summary>全部帽服上架即可研究身体替换，无须实际购入帽服。</summary>
    private bool AllOutfitsUnlocked => ShopOpen && Current(Talent.Outfit) >= HatCount;

    /// <summary>完成身体替换研究后才开放商店页签和个人身体栏。</summary>
    internal bool BodyUnlocked => Current(Talent.Body) > 0 && AllOutfitsUnlocked;

    /// <summary>每款外观最多供两种职业满编时每人穿戴一件。</summary>
    internal int CosmeticLimit => EquipmentLimit * 2;

    /// <summary>各类外观独立记录持有量，跨职业共用。</summary>
    private int[] CosmeticStock(GearSlot slot) => slot switch
    {
        GearSlot.Hat => data.hats,
        GearSlot.Suit => data.suits,
        GearSlot.Body => data.bodies,
        _ => Array.Empty<int>()
    };

    /// <summary>帽服随套装研究逐款开放，身体替换一次上架全部模型。三个部位各自按同款持有量报价。</summary>
    internal long CosmeticCost(GearSlot slot, int style)
    {
        var stock = CosmeticStock(slot);
        if (!ShopOpen || style < 1 || style > stock.Length) return 0;
        if (slot == GearSlot.Body ? !BodyUnlocked : style > Current(Talent.Outfit)) return 0;
        int group = slot switch { GearSlot.Hat => 18, GearSlot.Suit => 19, GearSlot.Body => 22,
            _ => throw new ArgumentOutOfRangeException(nameof(slot)) };
        return ShopCost(group * 100 + style, stock[style - 1], CosmeticLimit);
    }

    /// <summary>指定部位、款式的持有总量，不含初始外观。</summary>
    internal int OwnedCosmetics(GearSlot slot, int style)
    {
        var stock = CosmeticStock(slot);
        return style >= 1 && style <= stock.Length ? stock[style - 1] : 0;
    }

    /// <summary>同部位、同款式已穿戴和已发出的都从两职共用库存中扣除。</summary>
    internal int AvailableCosmetics(GearSlot slot, int style)
    {
        int count = OwnedCosmetics(slot, style);
        if (count == 0) return 0;
        for (int i = 0; i < Miners; ++i)
            if (WornStyle(slot, false, i) == style) --count;
        for (int i = 0; i < Porters; ++i)
            if (WornStyle(slot, true, i) == style) --count;
        foreach (var item in reservations.Values)
            if (item.slot == slot && item.id == style) --count;
        return count;
    }

    /// <summary>按件购买外观，沿用工具的扣款与存档路径，不改变个人穿戴和能力。</summary>
    internal bool BuyCosmetic(GearSlot slot, int style)
    {
        long cost = CosmeticCost(slot, style);
        if (cost <= 0 || Gold < cost || OwnedCosmetics(slot, style) >= CosmeticLimit) return false;
        ++CosmeticStock(slot)[style - 1];
        Pay(cost);
        return true;
    }
    #endregion

    #region 读档与招募
    /// <summary>旧档先识别已下架的奶牛猫，再把两套英雄的研究、库存及穿戴一起迁到第十六、十七款。</summary>
    private void MigrateOutfits()
    {
        const int version = 2;
        if (data.outfitVersion >= version) return;
        bool hasCat = data.outfitVersion == 0 && (data.hats?.Length == 14 || data.suits?.Length == 14);
        bool hasHeroes = data.outfitVersion == 1 || hasCat ||
            data.hats?.Length is 12 or 13 || data.suits?.Length is 12 or 13;
        data.outfitVersion = version;
        if (!hasHeroes) return;

        // 删款时研究退回前一档。已经解锁英雄的玩家保留购买资格，新增四款只开放购买，不发放库存。
        ref int level = ref data.levels[(int)Talent.Outfit];
        level = hasCat && level == 11 ? 10 : UpdatedStyle(level);
        MoveStock(ref data.hats);
        MoveStock(ref data.suits);
        Remap(data.minerOutfits);
        Remap(data.porterOutfits);

        /// <summary>用同一份款号映射处理旧库存，缺失的款式保持零件。</summary>
        void MoveStock(ref int[] stock)
        {
            if (stock == null) return;
            var moved = new int[HatCount];
            int count = Math.Min(stock.Length, hasCat ? 14 : 13);
            for (int i = 0; i < count; ++i)
            {
                int target = UpdatedStyle(i + 1);
                if (target > 0) moved[target - 1] = stock[i];
            }
            stock = moved;
        }

        /// <summary>只将被移除的部位换回默认款，另一部位仍可独立穿戴。</summary>
        void Remap(MineSaveBean.Outfit[] outfits)
        {
            if (outfits == null) return;
            for (int i = 0; i < outfits.Length; ++i)
            {
                outfits[i].hat = UpdatedStyle(outfits[i].hat);
                outfits[i].suit = UpdatedStyle(outfits[i].suit);
            }
        }

        /// <summary>先统一为十三款的旧编号，再为熊猫、小熊猫、企鹅和海豹留出四个位置。</summary>
        int UpdatedStyle(int style)
        {
            if (hasCat && style >= 11)
            {
                if (style == 11) return 0;
                --style;
            }
            return style is 12 or 13 ? style + 4 : style;
        }
    }

    /// <summary>按部位修复库存和重复占用。旧档保留已购帽服，未解锁身体替换的员工沿用原始模型。</summary>
    private void RestoreCosmetics(GearSlot slot, ref int[] stock)
    {
        int count = slot switch
        {
            GearSlot.Hat => HatCount,
            GearSlot.Suit => SuitCount,
            GearSlot.Body => BodyCount,
            _ => throw new ArgumentOutOfRangeException(nameof(slot))
        };
        Array.Resize(ref stock, count);
        int limit = ShopOpen && (slot != GearSlot.Body || BodyUnlocked) ? CosmeticLimit : 0;
        for (int i = 0; i < stock.Length; ++i) stock[i] = Math.Clamp(stock[i], 0, limit);
        var remaining = (int[])stock.Clone();
        RestoreStyles(slot, data.minerOutfits, remaining);
        RestoreStyles(slot, data.porterOutfits, remaining);
    }

    /// <summary>按员工序号消耗同款余量，超过持有量或款式无效时恢复该部位的初始外观。</summary>
    private static void RestoreStyles(GearSlot slot, MineSaveBean.Outfit[] outfits, int[] remaining)
    {
        for (int i = 0; i < outfits.Length; ++i)
        {
            ref int style = ref Style(ref outfits[i], slot);
            if (style >= 1 && style <= remaining.Length && remaining[style - 1] > 0) --remaining[style - 1];
            else style = 0;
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
