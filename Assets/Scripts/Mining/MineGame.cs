using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>研究顺序决定存档下标，后续只在末尾增加。</summary>
public enum Talent { Speed, Dig, Ore, Crew, Veins, Pick, Glove, Drop, Stun, RestChance, RestTime, Shop, Skin, Outfit, Body }

/// <summary>矿场经营规则。所有价格和效果均由 MineStepInfo 的目标等级行提供。</summary>
public sealed partial class MineGame
{
    #region 状态
    public const int UnlockLevel = 2;
    public const float MinSize = 0.5f, MaxSize = 1.5f;
    private readonly MineSaveBean data;
    private readonly int[] maxLevels = new int[(int)Talent.Body + 1];
    public event Action Changed;
    public event Action<AudioEnum> Sound;
    public event Action Purchased;
    public event Action<float> SizeChanged;
    public event Action<int> AchievementUnlocked;
    public event Action ExitRequested;

    /// <summary>按研究和人数恢复矿级、装备及个人外观。独立的规则测试省略布局时使用初始树。</summary>
    public MineGame(MineSaveBean save, MineResearchLayout layout = null)
    {
        data = save;
        Array.Resize(ref data.levels, maxLevels.Length);
        MigrateOutfits();
        for (int i = 0; i < maxLevels.Length; ++i)
        {
            while (Step((Talent)i, maxLevels[i] + 1) != null) maxLevels[i]++;
            if (maxLevels[i] == 0) throw new InvalidOperationException($"矿场缺少成长配置 {(Talent)i}");
            data.levels[i] = Mathf.Clamp(data.levels[i], 1, maxLevels[i]);
        }
        InitializeResearch(layout);
        RestoreOreTiers();
        data.miners = Mathf.Clamp(data.miners, 1, Capacity);
        data.porters = Mathf.Clamp(data.porters, 1, Capacity);
        RestoreEquipment(false, ref data.picks, ref data.minerOutfits);
        RestoreEquipment(true, ref data.gloves, ref data.porterOutfits);
        RestoreCosmetics(GearSlot.Hat, ref data.hats);
        RestoreCosmetics(GearSlot.Suit, ref data.suits);
        RestoreCosmetics(GearSlot.Body, ref data.bodies);
        data.gold = Math.Max(0, data.gold);
        data.volume = float.IsFinite(data.volume) ? Mathf.Clamp01(data.volume) : 0.4f;
        data.sizeMultiplier = ClampSize(data.sizeMultiplier);
    }

    /// <summary>当前可以消费的金币。</summary>
    public long Gold => data.gold;
    /// <summary>交易、换装或零费用预设完成后递增，普通入账、调色和设置不改变经营进度。</summary>
    internal int ProgressRevision { get; private set; }
    /// <summary>在岗矿工人数。</summary>
    public int Miners => data.miners;
    /// <summary>在岗搬运工人数。</summary>
    public int Porters => data.porters;
    /// <summary>每种职业各自的人数上限。</summary>
    public int Capacity => Current(Talent.Crew);
    /// <summary>音效音量，静音时仍保留调节值。</summary>
    public float Volume
    {
        get => data.volume;
        set { data.volume = Mathf.Clamp01(value); Changed?.Invoke(); }
    }
    /// <summary>是否静音。</summary>
    public bool Muted
    {
        get => data.muted;
        set { data.muted = value; Changed?.Invoke(); }
    }
    /// <summary>是否显示粒子、金币飘字和成就烟花。成就提示始终保留。</summary>
    public bool Effects
    {
        get => data.effects;
        set { data.effects = value; Changed?.Invoke(); }
    }

    /// <summary>仅改变矿场员工与矿物的比例，按槽位保存。重复赋值不会重新排列矿场。</summary>
    public float SizeMultiplier
    {
        get => data.sizeMultiplier;
        set
        {
            float size = ClampSize(value);
            if (Mathf.Approximately(size, data.sizeMultiplier)) return;
            data.sizeMultiplier = size;
            SizeChanged?.Invoke(size);
            Changed?.Invoke();
        }
    }

    /// <summary>旧档和无效数值沿用原有大小，其他倍率限制在设置页允许的范围内。</summary>
    internal static float ClampSize(float value) => float.IsFinite(value) ? Mathf.Clamp(value, MinSize, MaxSize) : 1f;
    #endregion

    #region 成长与配置
    /// <summary>研究下标保持连续，成长表跳过招募组 9、10，工具单价组 15、16 和帽服单价组 18、19。</summary>
    internal static int StepId(Talent t, int level)
    {
        int group = (int)t + 1;
        if (t >= Talent.Stun) group += 2;
        if (t >= Talent.Skin) group += 2;
        if (t >= Talent.Outfit) group += 2;
        return group * 100 + level;
    }

    /// <summary>按研究节点对应的成长表行取价格和效果。</summary>
    private static MineStepInfoBean Step(Talent t, int level) => MineStepInfoCfg.GetItemData(StepId(t, level));

    /// <summary>返回研究等级，矿石分支记录已经达到的最高矿级。</summary>
    public int Level(Talent t) => data.levels[(int)t];

    /// <summary>返回研究最高可购买等级。</summary>
    public int MaxLevel(Talent t) => maxLevels[(int)t];

    /// <summary>指定等级的实际效果值。</summary>
    public int Value(Talent t, int level) => Step(t, Mathf.Clamp(level, 1, MaxLevel(t))).amount;

    /// <summary>当前研究等级对应的数值。矿镐和手套只代表可上架的最高档，个人效果取 EquipmentValue。</summary>
    public int Current(Talent t) => Step(t, Level(t)).amount;

    /// <summary>防砸训练与快速恢复使用十分之一秒，界面和矿场共用此换算。</summary>
    public static float Seconds(int tenths) => tenths / 10f;

    /// <summary>搬运工被落矿砸中时的眩晕时间。</summary>
    public float StunSeconds => Seconds(Current(Talent.Stun));

    /// <summary>任一休息研究达到零时两种职业都免休息。</summary>
    public bool NoBreaks => Current(Talent.RestChance) == 0 || Current(Talent.RestTime) == 0;

    /// <summary>免休息后保留另一分支的进度和可见节点，避免购买无效升级。</summary>
    public bool Redundant(Talent t) => t is Talent.RestChance or Talent.RestTime && NoBreaks && Level(t) < MaxLevel(t);

    /// <summary>按当前语言读取界面文案。</summary>
    public string Text(int id, int index = 0) => TextHandler.Instance.MineText(id, index);

    /// <summary>按等级取矿名，一至五级和六至十级使用各自的连续文本编号。</summary>
    public string OreName(int tier) => Text(tier <= 5 ? 1036 + (tier - 1) : 1166 + (tier - 6));

    /// <summary>一处矿点的满耐久。</summary>
    public int OreHp(int tier) => Step(Talent.Ore, tier).hp;

    /// <summary>每块矿石的销售单价。</summary>
    public int OreValue(int tier) => Step(Talent.Ore, tier).coins;

    #endregion

    #region 研究路径
    private readonly Dictionary<int, MineResearchLayout.Node> research = new();
    internal readonly List<Vector2> researchCenters = new();

    /// <summary>研究树开窗和居中的入口。</summary>
    internal MineResearchLayout.Node ResearchStart { get; private set; }

    /// <summary>补齐旧布局的新增分支和等级后再校验，每局复制一次研究图，界面和购买共用同一套关系。</summary>
    private void InitializeResearch(MineResearchLayout layout)
    {
        var graph = layout ? layout.ExtendBranches(maxLevels) : null;
        if (layout && MineResearchLayout.Validate(graph, maxLevels, out _) is string error)
        {
            Debug.LogWarning($"研究树配置无效，使用初始布局。{error}", layout);
            graph = null;
        }
        graph ??= MineResearchLayout.Defaults(maxLevels);
        var start = MineResearchLayout.Start(graph);
        foreach (var entry in graph)
        {
            var node = entry.Copy();
            node.point -= start.point;
            research.Add(node.Id, node);
            researchCenters.Add(node.point);
        }
        ResearchStart = research[start.Id];
    }

    /// <summary>查找本局的目标等级、前置及相对入口的坐标。</summary>
    internal MineResearchLayout.Node ResearchNode(int id) => research[id];

    /// <summary>返回分支入口的跨项前置，入口本身不需要前置时返回空。</summary>
    public Talent? ParentOf(Talent t) => research.TryGetValue(StepId(t, UnlockLevel), out var node) &&
        node.parentId != 0 ? research[node.parentId].talent : null;

    /// <summary>已开启的分支始终保留，未开启的分支检查二级入口的指定前置。</summary>
    public bool Unlocked(Talent t) => Level(t) >= UnlockLevel || Visible(t, UnlockLevel);

    /// <summary>历史研究始终可见。下一步须同时满足逐级进度和跨项前置，矿级作为前置时按最高已达等级判断。</summary>
    public bool Visible(Talent t, int level) =>
        level >= UnlockLevel && level <= MaxLevel(t) &&
        (level <= Level(t) || level == NextLevel(t) && MeetsPrerequisite(research[StepId(t, level)]));

    /// <summary>检查跨项前置。即使自定义布局另接前置，身体替换也须等到商店上架全部帽服。</summary>
    private bool MeetsPrerequisite(MineResearchLayout.Node node)
    {
        if (node.talent == Talent.Body && !AllOutfitsUnlocked) return false;
        if (node.parentId == 0) return true;
        var parent = research[node.parentId];
        return Level(parent.talent) >= parent.level;
    }

    /// <summary>矿级需覆盖所有现有矿点才算完成，其余研究只需达到对应等级。</summary>
    public bool Completed(Talent t, int level) =>
        t == Talent.Ore ? OreCountAtLeast(level) == OreSlots : Level(t) >= level;

    /// <summary>矿石优先补齐最低级矿点，其他研究逐级推进。满级返回上限加一。</summary>
    public int NextLevel(Talent t)
    {
        if (t != Talent.Ore) return Level(t) + 1;
        int slot = OreSlot;
        return slot == 0 ? MaxLevel(t) + 1 : OreTierAt(slot - 1) + 1;
    }

    /// <summary>矿级总价按初始矿点数均摊并向上取整，同一矿级的单点价格不随扩容变化。</summary>
    public long Cost(Talent t)
    {
        if (Redundant(t)) return 0;
        long price = Step(t, NextLevel(t))?.cost ?? 0;
        if (t != Talent.Ore || price <= 0) return price;
        int initial = Value(Talent.Veins, 1);
        return 1 + (price - 1) / initial;
    }

    /// <summary>组 9、10 依次为矿工与搬运工，按招募后的人数查价。</summary>
    public long HireCost(bool porter) =>
        MineStepInfoCfg.GetItemData((porter ? 1000 + Porters : 900 + Miners) + 1)?.cost ?? 0;
    #endregion

    #region 逐点研究
    /// <summary>可独立研究的矿点数量由矿点数量分支决定。</summary>
    public int OreSlots => data.oreTiers.Length;

    /// <summary>从铜矿起，每个新矿种有一项成就。初始煤矿不计入。</summary>
    public int AchievementCount => MaxLevel(Talent.Ore) - 1;

    /// <summary>最高矿级只会递增，作为该档的成就记录，兼容已有研究进度。</summary>
    public int EarnedAchievements => Level(Talent.Ore) - 1;

    /// <summary>按稳定的零起始索引获取矿级，矿点重生保留该等级。</summary>
    public int OreTierAt(int index) => data.oreTiers[index];

    /// <summary>下一处要改造的矿点编号，从一开始，同级按序号优先。全部满级时为零。</summary>
    public int OreSlot
    {
        get
        {
            int slot = 0, lowest = MaxLevel(Talent.Ore);
            for (int i = 0; i < OreSlots; ++i)
            {
                if (OreTierAt(i) >= lowest) continue;
                slot = i + 1;
                lowest = OreTierAt(i);
            }
            return slot;
        }
    }

    /// <summary>统计至少达到指定矿级的点数，用于展示分批研究进度。</summary>
    public int OreCountAtLeast(int tier)
    {
        int count = 0;
        foreach (int current in data.oreTiers)
            if (current >= tier) ++count;
        return count;
    }

    /// <summary>旧档没有逐点进度时继承旧矿级。已有逐点进度时以有效槽位重算最高矿级。</summary>
    private void RestoreOreTiers()
    {
        bool legacy = data.oreTiers == null || data.oreTiers.Length == 0;
        Array.Resize(ref data.oreTiers, Current(Talent.Veins));
        int highest = 1;
        for (int i = 0; i < OreSlots; ++i)
        {
            int tier = legacy ? Level(Talent.Ore) : Mathf.Clamp(OreTierAt(i), 1, MaxLevel(Talent.Ore));
            data.oreTiers[i] = tier;
            highest = Mathf.Max(highest, tier);
        }
        data.levels[(int)Talent.Ore] = highest;
    }
    #endregion

    #region 交易
    /// <summary>检查上限和余额，为新员工准备默认装备后一次性扣款并招募。</summary>
    public bool Hire(bool porter)
    {
        long cost = HireCost(porter);
        if ((porter ? Porters : Miners) >= Capacity || cost <= 0 || Gold < cost) return false;
        if (porter) ResizeOutfits(ref data.porterOutfits, ++data.porters);
        else ResizeOutfits(ref data.minerOutfits, ++data.miners);
        Pay(cost);
        return true;
    }

    /// <summary>购买该分支下一步研究。</summary>
    public bool Upgrade(Talent t) => Upgrade(t, NextLevel(t));

    /// <summary>校验目标节点、前置与余额。矿级每次只改造一处，扩容只添加一级矿点。</summary>
    public bool Upgrade(Talent t, int level)
    {
        if (!Visible(t, level) || level != NextLevel(t)) return false;
        long cost = Cost(t);
        if (cost <= 0 || Gold < cost) return false;
        bool discovery = t == Talent.Ore && level > Level(Talent.Ore);
        if (t == Talent.Ore) data.oreTiers[OreSlot - 1] = level;
        data.levels[(int)t] = Mathf.Max(Level(t), level);
        if (t == Talent.Veins) RestoreOreTiers();
        Pay(cost);
        if (discovery) AchievementUnlocked?.Invoke(level);
        return true;
    }

    /// <summary>先扣除交易金额，再提交进度和购买音效。</summary>
    private void Pay(long cost)
    {
        data.gold -= cost;
        CommitProgress(true);
    }

    /// <summary>同步界面、在场对象与存档。免费换装只更新进度，不播放购买声。</summary>
    private void CommitProgress(bool purchase)
    {
        ++ProgressRevision;
        Changed?.Invoke();
        if (purchase) Sound?.Invoke(AudioEnum.MineBuy);
        Purchased?.Invoke();
    }

    /// <summary>手动回收和搬运投递都在抵达车斗时计价，达到长整型上限时停止增长。</summary>
    internal void Deposit(long coins)
    {
        data.gold += Math.Min(coins, long.MaxValue - data.gold);
        Changed?.Invoke();
        Sound?.Invoke(AudioEnum.MineCoin);
    }

    /// <summary>播放普通按钮反馈。</summary>
    public void Click() => Sound?.Invoke(AudioEnum.MineClick);

    /// <summary>请求存档后退出桌面程序。</summary>
    public void Quit() => ExitRequested?.Invoke();
    #endregion
}
