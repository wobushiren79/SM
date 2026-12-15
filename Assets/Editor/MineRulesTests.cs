using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>编辑态矿场规则回归。只构造内存数据，不读写玩家存档，不创建场景对象。</summary>
public sealed class MineRulesTests : MineStepInfoCfg
{
    #region 运行入口

    /// <summary>显式运行矿场规则、散矿落点及库存迁移回归。临时加载内置成长表，避免创建 Mod 单例。</summary>
    public static string Run()
    {
        Check(!Application.isPlaying, "仅支持在编辑态执行矿场规则测试");
        var original = dicData;
        try
        {
            var table = LoadResourcesUtil.SyncLoadData<TextAsset>($"JsonText/{fileName}");
            Check(table != null, "找不到矿场成长表");
            InitData(JsonUtil.FromJsonByNet<MineStepInfoBean[]>(table.text));
            LaunchCrew();
            RandomVeins();
            OverlapVeins();
            EmergeVeins();
            SizeAndHits();
            ScaleDuringWork();
            ClickAndCollect();
            AssignMiners();
            DescendWalls();
            ScatterSides();
            FreeDropLayout();
            MigrateDrops();
            BounceBeforePickup();
            ClearCounters();
            ResearchProgress();
            MineAchievementTests.Verify();
            MineGmTests.Verify();
            UpgradeAndHire();
            PauseResearch();
            RestAfterWork();
            FallingImpact();
            CarryAndThrow();
            FillGloves();
            MoveBase();
            SwitchDisplays();
            RestoreLegacy();
            CompactStock();
            long produced = IdleHour();
            return $"矿场规则 28 组通过。满级模拟 1 小时，共产出 {produced} 块矿石，销售与库存相符。";
        }
        finally
        {
            dicData = original;
        }
    }

    /// <summary>遇到第一处错误即报告违反的规则。</summary>
    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
    }

    #endregion

    #region 员工出场

    /// <summary>等到全员起身，再留一帧分配任务。设置推进上限，避免出场异常时无限循环。</summary>
    private static void WaitForCrew(MineWorld world)
    {
        for (int frame = 0; frame < 600 && world.Workers.Exists(w => w.Entering); ++frame)
            world.Advance(1f / 60f);
        Check(world.Workers.TrueForAll(w => !w.Entering && !w.Waiting), "员工未在限定时间内完成出场");
        world.Advance(1f / 60f);
    }

    /// <summary>验证开局错峰出场、拖车前后的发射起点、翻滚距离随模型缩放、起身接单和每人一次的通知。</summary>
    private static void LaunchCrew()
    {
        var save = new MineSaveBean();
        save.stock.Add(new MineSaveBean.Stock { tier = 1, count = 1, x = 0.5f });
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 13);
        int launched = 0;
        world.WorkerLaunched += () => ++launched;
        Check(world.Workers.Count == 2 && world.Workers.TrueForAll(w => w.Entering), "开局员工未进入出场队列");
        var miner = world.Workers.Find(w => !w.Porter);
        var porter = world.Workers.Find(w => w.Porter);
        world.Advance(1f / 60f);
        Check(launched == 1 && !miner.Waiting && miner.Pose == WorkerPose.Eject && porter.Waiting, "首帧应只发射第一名员工");
        Check(Mathf.Abs(miner.Position.x - world.CartX) < MineWorld.Body && miner.Position.y > 4f, "首名员工未从车中抛出");
        world.MoveCart(0f);
        bool rose = false, rolled = false, rising = false, second = false;
        float initialY = miner.Position.y, landingX = 0f;
        for (int frame = 0; frame < 300 && (miner.Entering || porter.Entering); ++frame)
        {
            foreach (var w in world.Workers)
            {
                if (!w.Entering) continue;
                Check(w.Target == null && w.Reserved == null && w.Load == 0, "尚未起身的员工提前接单");
                if (w.Waiting) continue;
                Check(w.Phase >= 0f && w.Phase <= 1f, "出场动作相位越界");
                Check(w.Pose == WorkerPose.Eject || w.Position.y == 4f, "翻滚或起身时脚底离开地面");
            }
            if (!second && !porter.Waiting)
            {
                Check(launched == 2 && porter.Pose == WorkerPose.Eject && Mathf.Abs(porter.Position.x - world.CartX) < MineWorld.Body,
                    "等待中的员工未从最新车位抛出");
                second = true;
            }
            if (miner.Entering)
            {
                Check(miner.Position.x > world.Width * 0.5f, "拖车改变了已经离车的出场轨迹");
                if (miner.Pose == WorkerPose.Eject)
                {
                    Check(!rolled, "翻滚后重复抛出");
                    rose |= miner.Position.y > initialY;
                }
                else if (miner.Pose == WorkerPose.Roll)
                {
                    Check(rose && !rising, "翻滚阶段顺序错误");
                    if (!rolled) landingX = miner.Position.x + 84f * miner.Phase;
                    rolled = true;
                }
                else if (miner.Pose == WorkerPose.Rise)
                {
                    Check(rolled && Mathf.Abs(landingX - miner.Position.x - 84f) < 0.01f, "从右侧抛出的员工未向左翻滚 84 像素后起身");
                    rising = true;
                }
            }
            world.Advance(1f / 60f);
        }
        Check(second && rising && !miner.Entering && !porter.Entering, "员工未完整经历出场流程");
        world.Advance(1f / 30f);
        Check(launched == 2 && miner.Target != null && porter.Reserved == world.Chunks[0], "起身后未正常接单或重复发射");
    }

    #endregion

    #region 随机矿点与重叠
    /// <summary>仅为需要指定墙面、路径或命中区的用例布置三边，生成规则由 RandomVeins 独立验证。</summary>
    private static void ArrangeEdges(MineWorld world)
    {
        for (int side = -1; side <= 1; ++side)
        {
            var v = world.Veins[side + 1];
            v.Side = side;
            v.Along = 0.5f;
            v.Position = world.Anchor(side, v.Along);
        }
    }

    /// <summary>用多组固定种子抽样。每个初始序号、扩容和重生均能选中任意边，允许同边、相邻和重叠。</summary>
    private static void RandomVeins()
    {
        var initial = new int[3];
        int added = 0, respawned = 0;
        bool sameEdge = false, initialOverlap = false, addedOverlap = false, respawnOverlap = false;
        for (int seed = 0; seed < 96; ++seed)
        {
            var save = new MineSaveBean { gold = 5000 };
            var game = new MineGame(save);
            var world = new MineWorld(game, save, 760, 560, seed);
            world.Workers.Clear();
            Check(world.Veins.Count == 3 && world.Veins.TrueForAll(v => v.Tier == 1), "初始矿点数量或等级错误");
            sameEdge |= world.Veins.TrueForAll(v => v.Side == world.Veins[0].Side);
            for (int i = 0; i < world.Veins.Count; ++i)
                initialOverlap |= ObserveVein(world.Veins[i], ref initial[i]);
            Check(game.Upgrade(Talent.Speed) && game.Upgrade(Talent.Crew) && game.Upgrade(Talent.Veins), "随机矿点扩容失败");
            world.Sync();
            var front = world.Veins[world.Veins.Count - 1];
            addedOverlap |= ObserveVein(front, ref added);
            world.Advance(MineWorld.EmergeTime);
            Vector2 point = front.Position;
            for (int hp = front.Hp; hp > 0; --hp) world.Pointer(point, true);
            Check(front.Age == 0 && world.Chunks.Count == 1, "最前方矿点未单独重生");
            respawnOverlap |= ObserveVein(front, ref respawned);
        }
        Check(Array.TrueForAll(initial, mask => mask == 7) && added == 7 && respawned == 7 && sameEdge,
            "矿点按序号固定分边或禁止同边");
        Check(initialOverlap && addedOverlap && respawnOverlap, "初始、扩容或重生仍避开其他矿点");
    }

    /// <summary>三位分别记录左、顶、右边。只统计同边且静止矿面相交的矿点。</summary>
    private static bool ObserveVein(MineWorld.Vein v, ref int edges)
    {
        var world = v.World;
        Check(v.Side >= -1 && v.Side <= 1 && v.Along >= 0 && v.Along <= 1 &&
            v.Position == world.Anchor(v.Side, v.Along), "随机矿点越过可用边界");
        edges |= 1 << (v.Side + 1);
        return world.Veins.Exists(other => other != v && other.Side == v.Side &&
            (other.Position - v.Position).sqrMagnitude < world.OreWidth * world.OreWidth);
    }

    /// <summary>在三条边各放两处完全重合的矿脉。核对独占派工、顶层点击、部分冒出、抢收和独立重生。</summary>
    private static void OverlapVeins()
    {
        for (int side = -1; side <= 1; ++side)
        {
            var save = new MineSaveBean { miners = 2, oreTiers = new[] { 1, 2, 1 } };
            var game = new MineGame(save);
            var world = new MineWorld(game, save, 1280, 720, 715);
            world.Workers.RemoveAll(w => w.Porter);
            world.Veins.RemoveAt(2);
            Vector2 point = world.Anchor(side, 0.5f);
            var back = world.Veins[0];
            var front = world.Veins[1];
            foreach (var v in world.Veins)
            {
                v.Side = side;
                v.Along = 0.5f;
                v.Position = point;
                v.Age = MineWorld.EmergeTime;
            }
            foreach (var w in world.Workers)
            {
                w.Waiting = false;
                w.Position = side == 0 ? new Vector2(point.x, world.Height - MineWorld.Ceiling) :
                    new Vector2(side < 0 ? world.WallInset : world.Width - world.WallInset, point.y - 0.66f * world.WorkerHeight);
            }
            world.Advance(0.01f);
            var a = back.Owner;
            var b = front.Owner;
            Check(a != null && b != null && a != b && a.Target == back && b.Target == front, "同位置的两处矿脉未分别派工");
            int hp = back.Hp, topHp = front.Hp;
            Check(world.Pointer(point, false) && front.Hp == topHp && world.Pointer(point, true) &&
                front.Hp == topHp - 1 && back.Hp == hp, "点击重叠矿脉应只伤害最前一块");
            front.Age = MineWorld.EmergeTime * 0.1f;
            Check(world.Pointer(point, true) && back.Hp == hp - 1 && front.Hp == topHp - 1, "未冒出的部分挡住了后方矿脉");
            front.Age = MineWorld.EmergeTime;
            front.Hp = 1;
            Check(world.Pointer(point, true) && b.Target == null && front.Owner == null && front.Age == 0 &&
                front.Hp == game.OreHp(2) && back.Owner == a && a.Target == back && back.Hp == hp - 1 &&
                world.Chunks.Count == 1 && world.Chunks[0].Tier == 2, "前矿重生误伤后矿或丢失预订、等级");
            Check(world.Pointer(point, true) && world.Chunks[0].State == MineWorld.Travel.Flying && back.Hp == hp - 1,
                "前景矿块应优先于重叠矿脉拾取");
            back.Hp = 1;
            Check(world.Pointer(point, true) && a.Target == null && back.Owner == null && back.Age == 0 &&
                back.Hp == game.OreHp(1) && world.Chunks.Count == 2 && world.Chunks[1].Tier == 1, "后矿未独立掉落和重生");
        }
    }
    #endregion

    #region 矿场尺寸
    /// <summary>覆盖两端倍率和往返拖动。检查显示和点击边界、矿面挨打、在途接管、两跳、回抛与读档。</summary>
    private static void SizeAndHits()
    {
        var save = new MineSaveBean { cartPosition = 0.25f, sizeMultiplier = 1.5f };
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 760, 560, 182);
        ArrangeEdges(world);
        world.Workers.Clear();
        game.SizeChanged += world.SetSize;
        world.Advance(MineWorld.EmergeTime);
        var baseline = new MineSaveBean();
        var other = new MineWorld(new MineGame(baseline), baseline, 760, 560, 182);
        var vein = world.Veins[1];
        foreach (float size in new[] { 1.5f, 0.5f, 1.17f, 1f })
        {
            Check(size != 1.5f || world.SizeMultiplier == size, "首次生成没有应用存档倍率");
            game.SizeMultiplier = size;
            Check(world.CartX == 222f && world.Width == 760 && world.Height == 560 && other.SizeMultiplier == 1f &&
                Mathf.Approximately(world.WorkerHeight, 49.6f * size) && Mathf.Approximately(world.ChunkWidth, 19.2f * size),
                "调整倍率改变了基地、屏幕或其他矿场");
            foreach (var v in world.Veins)
            {
                Vector2 across = v.Side == 0 ? Vector2.right : Vector2.up;
                float half = 20.8f * size;
                Check(Mathf.Approximately(v.Depth, 35.2f * size) && world.Pointer(v.Position - v.Inward * world.OreInset, false) &&
                    world.Pointer(v.Position + across * (half - 0.1f), false) && !world.Pointer(v.Position + across * (half + 0.1f), false) &&
                    !world.Pointer(v.Position + v.Inward * (world.OreInset + 0.1f), false), "缩放后三边矿面与命中不符");
            }
        }
        for (int hp = vein.Hp; hp > 0; --hp) world.Pointer(vein.Position, true);
        var rock = world.Chunks[0];
        world.Advance(rock.Duration * 0.45f);
        Vector2 current = rock.Position;
        float age = rock.Time;
        game.SizeMultiplier = 1.5f;
        Check(rock.Position == current && rock.Time == age && rock.Landing.Incoming == 1 && world.Pointer(current, false),
            "缩放重置了下落位置、计时或落点");
        world.Advance(rock.Duration - age + 0.1f);
        game.SizeMultiplier = 0.5f;
        Check(rock.State == MineWorld.Travel.Bouncing && Mathf.Abs(rock.Position.y - world.GroundY - 4.45f) < 0.01f &&
            world.Pointer(rock.Position, true), "缩放时弹跳高度或空中拾取异常");
        current = rock.Position;
        game.SizeMultiplier = 1.5f;
        world.Snapshot(save);
        var restored = new MineWorld(new MineGame(save), save, 1280, 720);
        Check(rock.Position == current && rock.Landing == null && game.Gold == 0 && restored.SizeMultiplier == 1.5f &&
            restored.Chunks.Count == 1 && restored.Chunks[0].Position.y == restored.GroundY, "在途缩放改变余额或恢复库存异常");
        world.Advance(1f);
        Check(game.Gold == game.OreValue(rock.Tier) && world.Chunks.Count == 0, "调整尺寸后回抛未准确入账");
    }

    /// <summary>最窄画布上检查出洞、攀附、预订和睡眠。调整身高不能中断开采、提前提货或改变休息时间。</summary>
    private static void ScaleDuringWork()
    {
        var save = new MineSaveBean { cartPosition = 0.5f };
        save.stock.Add(new MineSaveBean.Stock { x = 0.95f, tier = 2, count = 1 });
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 760, 560, 144);
        ArrangeEdges(world);
        game.SizeChanged += world.SetSize;
        var miner = world.Workers[0];
        var porter = world.Workers[1];
        world.Advance(0.75f);
        float phase = miner.Phase;
        game.SizeMultiplier = 1.5f;
        Check(miner.Pose == WorkerPose.Roll && miner.Phase == phase && miner.Position.x >= world.WallInset,
            "调整滚动行程后出场相位或边界异常");
        WaitForCrew(world);
        var chunk = world.Chunks[0];
        Check(porter.Reserved == chunk && chunk.Owner == porter, "缩放用例没有预订散矿");
        if (miner.Target != null) miner.Target.Owner = null;
        var vein = world.Veins[0];
        miner.Target = vein;
        vein.Owner = miner;
        miner.Position = new Vector2(world.WallInset, vein.Position.y - world.WorkerHeight * 0.66f);
        miner.Pose = WorkerPose.WallMine;
        miner.Swing = 0.4f;
        game.SizeMultiplier = 0.5f;
        Check(miner.Position.x == world.WallInset && Mathf.Abs(miner.Position.y + 0.66f * world.WorkerHeight - vein.Position.y) < 0.01f &&
            miner.Target == vein && vein.Owner == miner && miner.Swing == 0.4f && porter.Reserved == chunk && chunk.Owner == porter,
            "调整尺寸丢失落镐位置、相位或双向预订");
        world.Advance(0.02f);
        Check(miner.Swing > 0.4f && miner.Pose == WorkerPose.WallMine, "调整倍率后原地开采被打断");
        miner.Pause = MineWorld.PauseKind.Rest;
        miner.PauseTime = 0.7f;
        game.SizeMultiplier = 1.5f;
        Vector2 head = miner.Position + Vector2.up * (world.WorkerHeight * 0.95f);
        Check(miner.PauseTime == 0.7f && !world.Pointer(head + Vector2.right * (world.WorkerHeight * 0.37f), false) &&
            world.Pointer(head, true) && !miner.Resting, "员工唤醒点击区或暂停时钟未保持");
    }
    #endregion

    #region 开采与经营

    /// <summary>核对工人和矿物的 4/5 比例、三边冒出、切屏、重生及扩容，检查点击范围跟随可见矿面。</summary>
    private static void EmergeVeins()
    {
        var save = new MineSaveBean { gold = 5000 };
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 109);
        ArrangeEdges(world);
        game.Purchased += world.Sync;
        Check(Mathf.Approximately(MineWorld.Body, 49.6f) && Mathf.Approximately(MineWorld.VeinWidth, 41.6f) &&
            Mathf.Approximately(MineWorld.Inset, 17.6f) && Mathf.Approximately(MineWorld.ChunkSize, 19.2f) &&
            Mathf.Approximately(MineWorld.Ground, 11.6f), "工人、矿脉或散矿尺寸未按原始比例的 4/5 调整");
        foreach (var vein in world.Veins)
            Check(vein.Depth == 0 && !world.Pointer(vein.Position, true), "矿点尚未冒出就可点击");
        world.Advance(MineWorld.EmergeTime * 0.25f);
        foreach (var vein in world.Veins)
        {
            Check(vein.Depth > 0 && vein.Depth < MineWorld.Inset &&
                world.Pointer(vein.VisibleCenter, false) && !world.Pointer(vein.Position, false), "探出中的矿点命中范围错误");
        }
        Vector2 hit = Vector2.zero;
        world.Hit += (position, broken) => hit = position;
        var first = world.Veins[0];
        Vector2 origin = first.VisibleCenter;
        Check(world.Pointer(origin, true) && hit == origin && first.Hp == game.OreHp(1) - 1, "火花未从露出的矿面发出");
        float depth = first.Depth;
        world.Resize(760, 560);
        Check(first.Depth == depth && world.Pointer(first.VisibleCenter, false), "切屏重播了冒出动画");
        world.Advance(MineWorld.EmergeTime * 0.4f);
        Check(world.Veins.TrueForAll(v => v.Depth > 2f * MineWorld.Inset), "矿点缺少冒出后的回落");
        world.Advance(MineWorld.EmergeTime);
        foreach (var vein in world.Veins)
        {
            var across = vein.Side == 0 ? Vector2.right : Vector2.up;
            float halfWidth = MineWorld.VeinWidth * 0.5f;
            Check(vein.VisibleCenter == vein.Position && world.Pointer(vein.Position, false) &&
                world.Pointer(vein.Position + across * (halfWidth - 0.1f), false) &&
                !world.Pointer(vein.Position + across * (halfWidth + 0.1f), false), "静止矿点位置或命中宽度错误");
        }
        Check(game.Upgrade(Talent.Speed) && game.Upgrade(Talent.Crew) && game.Upgrade(Talent.Veins) &&
            world.Veins[3].Depth == 0 && first.Depth == 2f * MineWorld.Inset, "扩容只应播放新增矿点的冒出动作");
        for (int i = first.Hp; i > 0; --i) world.Pointer(first.Position, true);
        Check(first.Depth == 0 && first.Hp == game.OreHp(1) && world.Chunks.Count == 1 &&
            world.Chunks[0].Origin == hit, "破碎后未在原位置掉落或未重播冒出");
        world.Advance(MineWorld.EmergeTime + 0.01f);
        Check(first.VisibleCenter == first.Position && world.Veins[3].VisibleCenter == world.Veins[3].Position,
            "重生或扩容后没有停在最终锚点");
    }

    /// <summary>明确布置三条边，检查最近路径、逐次点击、抢先挖完和空中拾取。</summary>
    private static void ClickAndCollect()
    {
        var save = new MineSaveBean();
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 17);
        ArrangeEdges(world);
        Check(game.Gold == 0 && game.Miners == 1 && game.Porters == 1 && game.Capacity >= 2, "初始资产或人数错误");
        Check(game.Current(Talent.Pick) == 1 && game.Current(Talent.Glove) == 1, "一级装备效果错误");
        Check(world.Veins.Count == 3 && world.Chunks.Count == 0, "初始矿点或库存错误");
        Check(world.Veins.TrueForAll(v => v.Tier == 1), "初始三处矿点都应为一级");

        var miner = world.Workers.Find(w => !w.Porter);
        WaitForCrew(world);
        Vector2 start = miner.Position;
        world.Advance(0.5f);
        Vector2 moved = miner.Position - start;
        float distance = Mathf.Abs(moved.x) + Mathf.Abs(moved.y);
        Check(game.Current(Talent.Speed) == 105 && Mathf.Abs(distance - 52.5f) < 0.1f, "初始移速不符");
        var vein = miner.Target;
        Check(vein != null && vein.Side == 1 && vein.Owner == miner, "本例中右墙矿点路径最短");
        Vector2 point = vein.Position;
        Check(world.Pointer(point, false) && vein.Hp == game.OreHp(1), "命中检测不应扣血");
        for (int remaining = game.OreHp(1) - 1; remaining > 0; --remaining)
            Check(world.Pointer(point, true) && vein.Hp == remaining && world.Chunks.Count == 0, "点击应只扣一点耐久");
        Check(world.Pointer(point, true) && miner.Target == null && vein.Owner == null && !miner.Resting,
            "抢先挖完应释放预订且不触发矿工休息");
        Check(world.Veins.Count == 3 && vein.Hp == game.OreHp(1) && vein.Age == 0 &&
            vein.Position == world.Anchor(vein.Side, vein.Along), "矿点没有恢复耐久或在随机锚点重新冒出");
        Check(world.Chunks.Count == 1 && world.Chunks[0].State == MineWorld.Travel.Falling, "碎矿应先下落");
        VerifySnapshot(world, game, save, 1, 1);
        world.Advance(0.1f);
        Check(world.Chunks[0].Position != point, "空中拾取用例应避开原始破碎点");
        DeliverByClick(world, game, save);
        Check(miner.Target != null, "矿工未重新选矿");
    }

    /// <summary>四名矿工竞争三个矿点，检查独占分配、第一镐伤害和两种开采动作。</summary>
    private static void AssignMiners()
    {
        var save = new MineSaveBean { miners = 4 };
        save.levels[(int)Talent.Crew] = 3;
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 29);
        ArrangeEdges(world);
        WaitForCrew(world);
        Check(world.Workers.FindAll(w => !w.Porter && w.Target == null).Count == 1, "应恰有一名矿工待命");
        Check(world.Veins.TrueForAll(v => v.Owner != null && v.Owner.Target == v), "矿点预订冲突");
        var right = world.Veins.Find(v => v.Side == 1);
        int hp = right.Hp;
        bool wall = false, ceiling = false;
        for (int i = 0; i < 900 && !(wall && ceiling); ++i)
        {
            world.Advance(1f / 30f);
            if (!wall && right.Hp != hp)
            {
                Check(right.Hp == hp - 1 && right.Owner.Pose == WorkerPose.WallMine, "侧墙第一镐应扣一点耐久");
                wall = true;
            }
            ceiling |= world.Workers.Exists(w => w.Pose == WorkerPose.CeilingMine);
        }
        Check(wall && ceiling, "矿工未完成侧墙和顶部开采");
    }

    /// <summary>左右两侧同样面朝墙壁，换到较低和较高的目标时使用不同的攀爬动作。</summary>
    private static void DescendWalls()
    {
        foreach (int side in new[] { -1, 1 })
        {
            var save = new MineSaveBean();
            var world = new MineWorld(new MineGame(save), save, 1280, 720, 79);
            ArrangeEdges(world);
            world.Workers.RemoveAll(w => w.Porter);
            world.Veins.RemoveAll(v => v.Side != side);
            WaitForCrew(world);
            var miner = world.Workers[0];
            var vein = world.Veins[0];
            float x = side < 0 ? MineWorld.Wall : world.Width - MineWorld.Wall;
            miner.Position = new Vector2(x, 350f);
            vein.Position.y = 226f;
            world.Advance(0.25f);
            Check(miner.Pose == WorkerPose.WallDescend && miner.Facing == side && miner.Position.y < 350f &&
                Mathf.Abs(miner.Position.x - x) < 0.01f, $"侧墙 {side} 未朝墙向下攀爬");
            float lower = miner.Position.y, phase = miner.Phase;
            vein.Position.y = 550f;
            world.Advance(0.25f);
            Check(miner.Pose == WorkerPose.WallClimb && miner.Facing == side && miner.Position.y > lower &&
                miner.Phase != phase && miner.Target == vein, $"侧墙 {side} 转为上爬时朝向、步幅或目标异常");
        }
    }

    #endregion

    #region 散矿落点与回收
    /// <summary>弹跳时可抢先回抛，落稳后才能搬运。两种路径都只出售一次。</summary>
    private static void BounceBeforePickup()
    {
        foreach (bool click in new[] { true, false })
        {
            var save = new MineSaveBean();
            var game = new MineGame(save);
            var world = new MineWorld(game, save, 1280, 720, 83);
            ArrangeEdges(world);
            world.Workers.RemoveAll(w => !w.Porter);
            WaitForCrew(world);
            var porter = world.Workers[0];
            var vein = world.Veins.Find(v => v.Side == -1);
            for (int i = vein.Hp; i > 0; --i) world.Pointer(vein.Position, true);
            Check(world.Chunks.Count == 1, "弹跳用例应只挖出一块散矿");
            var chunk = world.Chunks[0];
            world.Advance(chunk.Duration + 0.1f);
            float first = chunk.Position.y;
            Check(chunk.State == MineWorld.Travel.Bouncing && Mathf.Abs(first - MineWorld.Ground - 8.9f) < 0.01f &&
                chunk.Landing.Incoming == 1 && chunk.Owner == null && porter.Reserved == null &&
                world.Surface().Count == 0 && world.Pointer(chunk.Position, false), "首跳高度、落点占用或拾取状态异常");
            VerifySnapshot(world, game, save, chunk.Tier, 1);
            if (click)
            {
                world.Resize(1024, 600);
                Check(chunk.Position.y == first && chunk.Landing.Incoming == 1, "切屏重置弹跳高度或落点");
                DeliverByClick(world, game, save);
                continue;
            }
            world.Advance(0.1f);
            Check(Mathf.Abs(chunk.Position.y - MineWorld.Ground) < 0.01f && porter.Reserved == null, "两跳之间提前搬运");
            world.Advance(0.05f);
            Check(chunk.Position.y > MineWorld.Ground && chunk.Position.y < first && chunk.Owner == null &&
                world.Airborne.Contains(chunk) && world.Surface().Count == 0, "第二跳未衰减或提前落稳");
            world.Advance(0.07f);
            Check(chunk.State == MineWorld.Travel.Resting && chunk.Position.y == MineWorld.Ground &&
                chunk.Landing.Incoming == 0 && world.Airborne.Count == 0 && world.Surface().Contains(chunk) &&
                porter.Reserved == chunk && chunk.Owner == porter, "落稳后未转入地面并开放搬运");
            // 搬运工需从右侧走到左侧取货再返回，另留投掷和飞入车斗的时间。
            world.Advance(2f * world.Width / game.Current(Talent.Speed) + 1f + MineGame.Seconds(game.Current(Talent.RestTime)));
            Check(game.Gold == game.OreValue(chunk.Tier) && world.Chunks.Count == 0 && porter.Load == 0,
                $"弹跳后搬运入账或库存异常，金币 {game.Gold}，散矿 {world.Chunks.Count}，手中 {porter.Load}");
        }
    }

    /// <summary>从每条边的同一位置连续破矿。各序号应有共同的取值范围，同批和跨批都能在空地上自然重叠。</summary>
    private static void ScatterSides()
    {
        for (int side = -1; side <= 1; ++side)
        {
            bool sameBatch = false, nextBatch = false, uneven = false;
            var min = new float[5];
            var max = new float[5];
            Array.Fill(min, float.MaxValue);
            for (int seed = 0; seed < 32; ++seed)
            {
                var save = new MineSaveBean { cartPosition = side == 0 ? 1f : 0.5f };
                save.levels[(int)Talent.Drop] = 5;
                var game = new MineGame(save);
                var world = new MineWorld(game, save, 1280, 720, seed);
                world.Workers.Clear();
                DropFive(world, side);
                uneven |= HasUnevenGaps(world.Chunks);
                DropFive(world, side);
                for (int i = 0; i < world.Chunks.Count; ++i)
                {
                    float x = world.Chunks[i].Position.x;
                    int index = i % 5;
                    min[index] = Mathf.Min(min[index], x);
                    max[index] = Mathf.Max(max[index], x);
                    for (int j = 0; j < i; ++j)
                    {
                        float gap = Mathf.Abs(x - world.Chunks[j].Position.x);
                        // 要求出现非零的小间距，排除完全同位的固定落点和按矿块宽度铺满的网格。
                        if (gap < 0.01f || gap >= world.ChunkWidth * 0.35f) continue;
                        if (i / 5 == j / 5) sameBatch = true;
                        else nextBatch = true;
                    }
                }
                if (seed == 0) DeliverByClick(world, game, save);
            }
            Check(uneven && Mathf.Max(min) < Mathf.Min(max), $"边 {side} 的散矿等距排列或按掉落序号固定分区");
            Check(sameBatch && nextBatch, $"边 {side} 的同批或跨批散矿仍避让其他矿块");
        }
    }

    /// <summary>按实际横坐标排序，排除整批矿块只改变起点、仍以固定间距排列的情况。</summary>
    private static bool HasUnevenGaps(List<MineWorld.Chunk> chunks)
    {
        var sorted = chunks.ConvertAll(c => c.Position.x);
        sorted.Sort();
        for (int i = 2; i < sorted.Count; ++i)
            if (Mathf.Abs((sorted[i] - sorted[i - 1]) - (sorted[1] - sorted[0])) > 0.1f) return true;
        return false;
    }

    /// <summary>从指定矿点掉落五块矿石，检查初始方向、落点预订、触地位置和索引。</summary>
    private static void DropFive(MineWorld world, int side)
    {
        ArrangeEdges(world);
        world.Advance(MineWorld.EmergeTime);
        var vein = world.Veins[side + 1];
        int start = world.Chunks.Count;
        for (int hp = vein.Hp; hp > 0; --hp) world.Pointer(vein.Position, true);
        Check(world.Airborne.Count == 5 && world.Chunks.Count == start + 5, "五级掉落应生成五块独立散矿");
        var targets = world.Airborne.ConvertAll(c => c.TargetX);
        world.Advance(0.08f);
        foreach (var c in world.Airborne)
        {
            int incoming = 0;
            foreach (var other in world.Airborne)
                if (other.Landing == c.Landing) ++incoming;
            Check(c.State == MineWorld.Travel.Falling && c.Landing.Incoming == incoming,
                "同区域正在下落的散矿预订计数错误");
            if (side == 0)
                Check(c.Position.y < c.Origin.y, "顶部散矿应从矿点向下掉落");
            else
                Check((c.Origin.x - c.Position.x) * side > 0 && c.Position.y > c.Origin.y, "侧墙散矿应斜向上抛入屏幕");
        }
        if (side != 0) Check(world.Airborne.Exists(c => c.Arc != world.Airborne[0].Arc), "同批侧墙散矿缺少不同弧度");
        world.Advance(2f);
        Check(world.Airborne.Count == 0 && world.Surface().Count == start + 5, "矿块落地丢失或合堆");
        for (int i = 0; i < 5; ++i)
        {
            var c = world.Chunks[start + i];
            Check(c.Position.y == world.GroundY && Mathf.Abs(c.Position.x - world.CartX) >= 75f &&
                Mathf.Abs(c.Position.x - targets[i]) < 0.01f && c.Landing.Incoming == 0 && c.Landing.Items[c.Slot].Active == c,
                "落地位置被吸附、遮挡或未释放预订");
        }
    }

    /// <summary>同种子下空地和已有散矿时的落点应逐块一致。拖车、缩放和重开不能吸附网格或导致错误遮挡。</summary>
    private static void FreeDropLayout()
    {
        var save = new MineSaveBean();
        save.levels[(int)Talent.Drop] = 5;
        var empty = new MineWorld(new MineGame(save), save, 1280, 720, 93);
        empty.Workers.Clear();
        DropFive(empty, 0);
        var positions = empty.Chunks.ConvertAll(c => c.Position.x / empty.Width);
        empty.Snapshot(save);
        Check(save.freeDropPositions && save.stock.Count == 5, "新库存没有保留独立落点标记");

        var world = new MineWorld(new MineGame(save), save, 1280, 720, 93);
        world.Workers.Clear();
        DropFive(world, 0);
        positions.AddRange(positions.ToArray());
        CheckPositions(world, positions);
        foreach (float size in new[] { 0.5f, 1.5f, 1f })
        {
            world.SetSize(size);
            CheckPositions(world, positions);
            world.MoveCart(0);
            CheckPositions(world, positions, 168f);
            world.MoveCart(1);
            CheckPositions(world, positions);
        }
        world.Resize(760, 560);
        world.Resize(1280, 720);
        CheckPositions(world, positions);
        world.Snapshot(save);
        Check(save.gold == 0 && save.stock.TrueForAll(item => item.count == 1 && item.tier == 1), "重叠散矿提前入账、合并或变级");
        var restored = new MineWorld(new MineGame(save), save, 1920, 1080, 157);
        CheckPositions(restored, positions);
        CheckDropVisibility();
        CheckDropOrder();
    }

    /// <summary>矿车两侧共用分区时各自限制可见数量。相邻矿块的拾取范围相交时，优先取点击中心的矿。</summary>
    private static void CheckDropVisibility()
    {
        var split = new MineSaveBean { cartPosition = 0.5f, freeDropPositions = true };
        split.stock.Add(new MineSaveBean.Stock { tier = 1, count = 1, x = 290f / 760f });
        for (int i = 0; i < 12; ++i)
            split.stock.Add(new MineSaveBean.Stock { tier = 5, count = 1, x = 468f / 760f });
        var world = new MineWorld(new MineGame(split), split, 760, 560, 82);
        Check(world.CartX == 380f && world.Surface().Count == 13 && world.Surface().Contains(world.Chunks[0]) &&
            world.Pointer(new Vector2(290f, world.GroundY), false), "右侧密集散矿遮住了车斗左侧的独立矿块");

        var nearby = new MineSaveBean { freeDropPositions = true };
        nearby.stock.Add(new MineSaveBean.Stock { tier = 1, count = 1, x = 100f / 760f });
        nearby.stock.Add(new MineSaveBean.Stock { tier = 2, count = 1, x = 112f / 760f });
        world = new MineWorld(new MineGame(nearby), nearby, 760, 560, 83);
        Check(world.Pointer(new Vector2(100f, world.GroundY), true) && world.Airborne.Count == 1 &&
            world.Airborne[0] == world.Chunks[0] && world.Chunks[1].State == MineWorld.Travel.Resting,
            "点击矿块正中却取走了相邻矿块");
    }

    /// <summary>取走第一块后，库存尾块补位不应改变其在同位矿块中的层级。缩放和读档都应保持原前景。</summary>
    private static void CheckDropOrder()
    {
        var save = new MineSaveBean { freeDropPositions = true };
        save.stock.Add(new MineSaveBean.Stock { tier = 3, count = 1, x = 0.15f });
        save.stock.Add(new MineSaveBean.Stock { tier = 1, count = 1, x = 0.5f });
        save.stock.Add(new MineSaveBean.Stock { tier = 5, count = 1, x = 0.5f });
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 84);
        world.Workers.Clear();
        game.SizeChanged += world.SetSize;
        var front = world.Chunks[2];
        Check(world.Pointer(world.Chunks[0].Position, true), "层级用例没有取走远处的矿块");
        world.Advance(1f);
        Check(game.Gold == game.OreValue(3) && world.Chunks.Count == 2, "远处矿块结算错误");
        foreach (float size in new[] { 1f, 0.5f, 1.5f, 1f })
        {
            game.SizeMultiplier = size;
            Check(world.Surface().Count == 2 && world.Surface()[1] == front, "库存补位或缩放改变了同位矿块的前后顺序");
            world.Snapshot(save);
            var reopened = new MineWorld(new MineGame(save), save, 1280, 720, 85);
            var point = new Vector2(640f, reopened.GroundY);
            Check(reopened.Surface().Count == 2 && reopened.Surface()[1].Tier == 5 && reopened.Pointer(point, true) &&
                reopened.Airborne.Count == 1 && reopened.Airborne[0].Tier == 5 && reopened.Surface()[0].Tier == 1,
                "读档后同位矿块遮挡或点击顺序颠倒");
        }
    }

    /// <summary>先核对每块的库存及空间索引，再按横坐标排序比较落点，允许快照按前后层级重排。</summary>
    private static void CheckPositions(MineWorld world, List<float> positions, float shift = 0f)
    {
        Check(world.Chunks.Count == positions.Count && world.Airborne.Count == 0, "散矿重排时丢失或重复计数");
        var expected = positions.ConvertAll(x => x * world.Width + shift);
        var actual = world.Chunks.ConvertAll(c => c.Position.x);
        expected.Sort();
        actual.Sort();
        for (int i = 0; i < positions.Count; ++i)
        {
            var c = world.Chunks[i];
            Check(c.State == MineWorld.Travel.Resting && c.Position.y == world.GroundY &&
                c.Index == i && c.Landing.Items[c.Slot].Active == c && c.Landing.Incoming == 0, $"散矿 {i} 的落地状态或索引异常");
            Check(Mathf.Abs(actual[i] - expected[i]) < 0.01f, $"散矿落点异常，预期横坐标 {expected[i]}，实际 {actual[i]}");
        }
    }

    /// <summary>单块旧档保留原位，旧等距散矿及合堆在原处附近打散。保存后换种子重开，不重复迁移。</summary>
    private static void MigrateDrops()
    {
        var single = new MineSaveBean();
        single.stock.Add(new MineSaveBean.Stock { tier = 2, x = 0.321f, count = 1 });
        CheckPositions(new MineWorld(new MineGame(single), single, 1280, 720, 14), new List<float> { 0.321f });
        foreach (bool stacked in new[] { false, true })
        {
            var save = new MineSaveBean();
            for (int i = 0; i < (stacked ? 1 : 12); ++i)
            {
                float x = (MineWorld.Inset + (18 + i) * MineWorld.ChunkSize) / 1280f;
                save.stock.Add(new MineSaveBean.Stock { tier = 5, x = x, count = stacked ? 12 : 1 });
            }
            var world = new MineWorld(new MineGame(save), save, 1280, 720, 141);
            Check(world.Chunks.Count == 12 && world.Chunks.TrueForAll(c => c.Tier == 5), "旧档散矿迁移改变了数量或矿级");
            var positions = world.Chunks.ConvertAll(c => c.Position.x / world.Width);
            Check(HasUnevenGaps(world.Chunks), stacked ? "旧档合堆没有打散" : "旧档仍按固定间距排列");
            world.Snapshot(save);
            Check(save.freeDropPositions && save.stock.Count == 12 && save.stock.TrueForAll(s => s.count == 1 && s.tier == 5),
                "迁移后未按单块保存矿物");
            CheckPositions(new MineWorld(new MineGame(save), save, 1280, 720, 22), positions);
        }
    }

    /// <summary>按最小、默认和最大倍率验证散矿拾取半径，在左右两端按近、中、远距离回抛，确认从计数板下方入车。</summary>
    private static void ClearCounters()
    {
        foreach (float size in new[] { 0.5f, 1f, 1.5f })
        foreach (float side in new[] { 0f, 1f })
        foreach (float offset in new[] { 96f, 346f, 910f, 1700f })
        {
            var save = new MineSaveBean { cartPosition = side, sizeMultiplier = size };
            float x = (64f + offset) / 1920f;
            save.stock.Add(new MineSaveBean.Stock { x = side == 0 ? x : 1f - x, count = 1, tier = 1 });
            var game = new MineGame(save);
            var world = new MineWorld(game, save, 1920, 1080, 71);
            world.Workers.Clear();
            var chunk = world.Chunks[0];
            Check(world.Pointer(chunk.Position + Vector2.up * (13.6f * size - 0.1f), false) &&
                !world.Pointer(chunk.Position + Vector2.up * (13.6f * size + 0.1f), false), "散矿拾取半径未跟随倍率");
            Check(world.Pointer(chunk.Position, true), "未能发起地面回抛");
            float highest = 0f;
            for (int frame = 0; frame < 120 && world.Airborne.Count > 0; ++frame)
            {
                world.Advance(1f / 120f);
                highest = Mathf.Max(highest, chunk.Position.y);
                if (Mathf.Abs(chunk.Position.x - world.CartX) <= 116f + world.ChunkWidth * 0.5f)
                    Check(chunk.Position.y + world.ChunkWidth * 0.5f < 78f, $"回抛矿块被计数器遮挡，距离 {offset}");
            }
            Check(highest > 50f && game.Gold == game.OreValue(1), "回抛缺少弧度或未成功交付");
        }
    }

    /// <summary>跟踪最前一块矿从点击处回抛，拖动车斗后核对轨迹、快照和单次入账。</summary>
    private static void DeliverByClick(MineWorld world, MineGame game, MineSaveBean save)
    {
        int count = world.Chunks.Count;
        var visible = world.Airborne.Count > 0 ? world.Airborne : world.Surface();
        var chunk = visible[visible.Count - 1];
        var column = chunk.Landing;
        Vector2 start = chunk.Position, receipt = default;
        long balance = game.Gold, paid = 0;
        int receipts = 0;
        world.Collected += (position, amount) =>
        {
            receipt = position;
            paid += amount;
            ++receipts;
        };
        Check(world.Pointer(start, false) && chunk.State != MineWorld.Travel.Flying, "仅命中检测就触发了拾取");
        Check(world.Pointer(start, true) && chunk.State == MineWorld.Travel.Flying && chunk.Position == start &&
            chunk.Origin == start && chunk.Time == 0f, "拾取未从矿块的当前位置重新起抛");
        Check(chunk.Duration >= 0.36f && chunk.Duration <= 0.85f, "回抛时长越界");
        Check(chunk.Landing == null && chunk.Owner == null && column.Incoming == 0 &&
            !column.Items.Exists(item => item.Active == chunk) && !world.Surface().Contains(chunk), "回抛未释放地面位置或预订");
        Check(world.Chunks.Count == count && world.Chunks.Contains(chunk) && world.Airborne.Count == 1 &&
            world.Airborne[0] == chunk && (count > 1 || !world.Pointer(start, true)), "回抛丢失原对象或允许重复拾取");
        Check(game.Gold == balance && receipts == 0, "点击时提前结算");
        world.Advance(chunk.Duration * 0.25f);
        world.MoveCart(0.15f);
        world.Advance(chunk.Duration * 0.25f);
        Vector2 basket = new Vector2(world.CartX, 36f);
        Vector2 middle = (start + basket) * 0.5f;
        Check(Mathf.Abs(chunk.Position.x - middle.x) < 0.1f && chunk.Position.y > middle.y, "回抛未沿弧线追踪当前车斗");
        VerifySnapshot(world, game, save, chunk.Tier, count);
        world.Advance(chunk.Duration * 0.45f);
        Check(game.Gold == balance && receipts == 0 && world.Chunks.Contains(chunk), "抵达前提前出售矿石");
        world.Advance(0.2f);
        Check(receipts == 1 && receipt == basket && paid == game.OreValue(chunk.Tier) && game.Gold == balance + paid,
            "手动投递的收款次数、位置或金额错误");
        Check(world.Airborne.Count == 0 && world.Chunks.Count == count - 1 && !world.Chunks.Contains(chunk),
            "单击一块矿应只扣除该块库存");
    }

    #endregion

    #region 经营与扩容
    /// <summary>只有前沿节点可以购买。单点升级在重生、扩容和读档后均保留。</summary>
    private static void ResearchProgress()
    {
        var save = new MineSaveBean { gold = 50000 };
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 97);
        ArrangeEdges(world);
        world.Advance(MineWorld.EmergeTime);
        game.Purchased += world.Sync;
        foreach (Talent t in Enum.GetValues(typeof(Talent)))
            Check(game.Visible(t, 2) == (t == Talent.Speed) && !game.Visible(t, 3), "开局只应看见中心研究");
        Check(!game.Upgrade(Talent.Ore) && !game.Upgrade(Talent.Speed, 3) && game.Gold == 50000, "越级扣款");
        Check(game.Upgrade(Talent.Speed) && game.Visible(Talent.Speed, 3) && game.Visible(Talent.Dig, 2) &&
            !game.Visible(Talent.Pick, 2) && !game.Visible(Talent.Veins, 2) && game.Visible(Talent.Ore, 2), "中心研究未正确展开");
        var first = world.Veins[0];
        var next = world.Veins[1];
        world.Pointer(next.Position, true);
        int hp = next.Hp;
        Check(game.OreSlots == 3 && game.OreSlot == 1 && game.Cost(Talent.Ore) == 30 && game.Upgrade(Talent.Ore, 2) &&
            first.Tier == 2 && next.Tier == 1 && next.Hp == hp && game.OreSlot == 2, "研究应只升级一处矿点");
        Check(!game.Completed(Talent.Ore, 2) && !game.Visible(Talent.Ore, 3) && game.Visible(Talent.Drop, 2) &&
            !game.Upgrade(Talent.Ore, 3), "矿点未全部覆盖时越级升级");
        for (int i = 0; i < game.OreHp(2); ++i) world.Pointer(first.Position, true);
        Check(first.Tier == 2 && first.Hp == game.OreHp(2) && world.Chunks[0].Tier == 2, "矿点重生或掉落丢失等级");
        Check(game.Upgrade(Talent.Ore) && game.Upgrade(Talent.Ore) && game.Completed(Talent.Ore, 2) &&
            game.Visible(Talent.Ore, 3) && game.Upgrade(Talent.Ore, 3), "全覆盖后未解锁下一矿级");
        Check(game.Upgrade(Talent.Crew) && game.Upgrade(Talent.Veins) && game.OreSlots > 3 &&
            game.OreSlot == 4 && world.Veins[3].Tier == 1 && first.Tier == 3 && next.Tier == 2, "扩容改动了已有矿点");
        var restored = new MineGame(save);
        Check(restored.NextLevel(Talent.Ore) == 2 && restored.Visible(Talent.Ore, 3) && restored.Visible(Talent.Drop, 2) &&
            restored.Upgrade(Talent.Ore) && restored.OreTierAt(3) == 2 && restored.OreTierAt(0) == 3, "混合矿级恢复或补升错误");
        var legacy = new MineSaveBean();
        legacy.levels[(int)Talent.Ore] = 4;
        legacy.levels[(int)Talent.Pick] = 3;
        var migrated = new MineGame(legacy);
        Check(migrated.OreCountAtLeast(4) == migrated.OreSlots && migrated.Visible(Talent.Pick, 4) &&
            migrated.NextLevel(Talent.Ore) == 5, "旧存档已有研究丢失");
    }

    /// <summary>余额不足、分支受限、招募封顶、升级保持原员工任务和新员工出场。</summary>
    private static void UpgradeAndHire()
    {
        var save = new MineSaveBean();
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 31);
        ArrangeEdges(world);
        game.Purchased += world.Sync;
        int launched = 0;
        world.WorkerLaunched += () => ++launched;
        WaitForCrew(world);
        var originals = world.Workers.ToArray();
        var miner = world.Workers.Find(w => !w.Porter);
        var target = miner.Target;
        Check(!game.Hire(false) && !game.Hire(true) && !game.Upgrade(Talent.Speed) && game.Gold == 0, "余额不足仍可购买");
        save.gold = 100000000;
        Check(!game.Upgrade(Talent.Pick) && game.Gold == 100000000, "前置未满足仍可购买");
        Check(game.MaxLevel(Talent.Ore) == 5 && game.MaxLevel(Talent.Pick) == 5 && game.MaxLevel(Talent.Glove) == 5,
            "矿物及两种装备应各有五级");
        foreach (bool porter in new[] { false, true })
        {
            for (int i = 1; i < game.Capacity; ++i)
            {
                long cost = game.HireCost(porter), gold = game.Gold;
                Check(cost > 0 && game.Hire(porter) && game.Gold == gold - cost, "招募扣费错误");
            }
            long balance = game.Gold;
            Check(!game.Hire(porter) && game.Gold == balance, "超过人数上限仍能招募");
        }
        Check(world.Workers.Count == game.Miners + game.Porters, "招募未同步到矿场");
        Check(world.Workers.FindAll(w => w.Entering).Count == world.Workers.Count - originals.Length &&
            launched == originals.Length, "招募后应只有新员工排队等待出场");
        var vein = world.Veins[0];
        world.Pointer(vein.Position, true);
        foreach (Talent t in Enum.GetValues(typeof(Talent)))
        {
            if (game.Redundant(t))
            {
                Check(t == Talent.RestTime && game.NoBreaks && !game.Upgrade(t), "免休息后仍花钱升级恢复");
                continue;
            }
            for (int level = 2; level <= game.MaxLevel(t); ++level)
            {
                int count = t == Talent.Ore ? game.OreSlots : 1;
                for (int step = 1; step <= count; ++step)
                {
                    long cost = game.Cost(t), gold = game.Gold;
                    int hp = vein.Hp, previousMax = game.OreHp(vein.Tier);
                    Check(cost > 0 && game.Upgrade(t) && game.Level(t) == level && game.Gold == gold - cost, $"{t} 升至 {level} 级失败");
                    if (t == Talent.Ore)
                        Check(game.OreCountAtLeast(level) == step && vein.Tier == level &&
                            vein.Hp == (hp * game.OreHp(level) + previousMax - 1) / previousMax, "升矿数量或耐久比例错误");
                }
            }
            long balance = game.Gold;
            Check(!game.Upgrade(t) && game.Gold == balance, $"{t} 满级后仍扣费");
        }
        int before = vein.Hp;
        Check(world.Pointer(vein.Position, true) && vein.Hp == before - 1, "矿镐升级错误地增强了手动点击");
        Check(world.Veins.Count == game.Current(Talent.Veins), "矿点扩容未生效");
        foreach (var w in originals)
            Check(world.Workers.Contains(w) && !w.Entering, "招募或升级令原员工重新出场");
        Check(target != null && miner.Target == target && target.Owner == miner, "购买后原矿工丢失工作目标");
        WaitForCrew(world);
        Check(launched == world.Workers.Count, "招募或升级漏发、重复发射员工");
    }

    #endregion

    #region 员工休息与落矿冲击
    /// <summary>从旧档展开三条新分支，核对前置、时间单位、招募价格与两个免休息终点。</summary>
    private static void PauseResearch()
    {
        foreach (var branch in new[] { Talent.RestChance, Talent.RestTime })
        {
            var save = new MineSaveBean { gold = 9000000, levels = new[] { 2, 2, 1, 2, 1, 1, 1, 2 } };
            var game = new MineGame(save);
            Check(save.levels.Length == 11 && game.Level(Talent.Drop) == 2 && game.StunSeconds == 5 &&
                game.Current(Talent.RestChance) == 50 && game.Current(Talent.RestTime) == 50 &&
                game.HireCost(false) == 25 && game.HireCost(true) == 20, "旧档迁移或成长分组错误");
            Check(!game.Upgrade(Talent.Stun) && !game.Upgrade(branch) && game.Gold == 9000000 &&
                game.Upgrade(Talent.Glove) && game.Upgrade(Talent.Pick) && game.Upgrade(Talent.Veins), "员工研究前置异常");
            Check(game.Visible(Talent.Stun, 2) && game.Visible(Talent.RestChance, 2) &&
                game.Visible(Talent.RestTime, 2) && !game.Upgrade(branch, 3), "员工研究节点未揭示或允许越级");
            var other = branch == Talent.RestChance ? Talent.RestTime : Talent.RestChance;
            Check(game.Upgrade(other), "两项休息研究在满级前应可同时生效");
            var world = new MineWorld(game, save, 1024, 600, 207);
            game.Purchased += world.Sync;
            WaitForCrew(world);
            for (int level = 2; level <= 6; level++)
            {
                float stun = game.StunSeconds;
                int value = game.Current(branch);
                if (level == 6)
                {
                    var miner = world.Workers[0];
                    miner.Pause = MineWorld.PauseKind.Rest;
                    var porter = world.Workers[1];
                    porter.Pause = MineWorld.PauseKind.Stun;
                    porter.PauseTime = 0.6f;
                }
                Check(game.Upgrade(Talent.Stun) && game.StunSeconds < stun && game.Upgrade(branch) &&
                    game.Current(branch) < value && game.NoBreaks == (level == 6), "员工研究数值或生效等级异常");
            }
            Check(world.Workers.TrueForAll(w => w.Pause == MineWorld.PauseKind.None), "升级没有立即唤醒或缩短当前眩晕");
            long gold = game.Gold;
            Check(game.StunSeconds == 0.5f && game.Current(branch) == 0 && game.Redundant(other) &&
                game.Cost(other) == 0 && !game.Upgrade(other) && game.Gold == gold &&
                new MineGame(save).NoBreaks, "满级减免或无效扣款检查失败");
        }
    }

    /// <summary>让两职分别完成一次真实开采或装货。固定种子覆盖休息、继续工作、唤醒和自然结束。</summary>
    private static void RestAfterWork()
    {
        foreach (bool porter in new[] { false, true })
        {
            int rested = 0;
            for (int seed = 0; seed < 64; ++seed)
            {
                var save = new MineSaveBean();
                if (porter) save.stock.Add(new MineSaveBean.Stock { x = 0.3f, count = 1, tier = 2 });
                var game = new MineGame(save);
                var world = new MineWorld(game, save, 1024, 600, seed);
                ArrangeEdges(world);
                world.Workers.RemoveAll(w => w.Porter != porter);
                var w = world.Workers[0];
                w.Waiting = false;
                if (porter) w.Position = new Vector2(world.Chunks[0].Position.x, 4);
                else
                {
                    int side = seed % 3 - 1;
                    var v = world.Veins.Find(vein => vein.Side == side);
                    v.Hp = 2;
                    v.Age = MineWorld.EmergeTime;
                    w.Position = side == 0 ? new Vector2(v.Position.x, world.Height - MineWorld.Ceiling) :
                        new Vector2(side < 0 ? MineWorld.Wall : world.Width - MineWorld.Wall, v.Position.y - 0.66f * MineWorld.Body);
                    w.Swing = 0.99f;
                    world.Advance(0.02f);
                    Check(!w.Resting && v.Hp == 1 && v.Owner == w, "未破矿就休息或释放目标");
                    w.Swing = 0.99f;
                }
                world.Advance(0.02f);
                Check(w.Reserved == null && w.Target == null && (porter ? w.Load == 1 && w.Cargo == 2 :
                    world.Chunks.Count == 1 && world.Veins.TrueForAll(v => v.Owner == null)), "完成工作后丢货或仍占用目标");
                if (!w.Resting) continue;
                ++rested;
                Vector2 p = w.Position;
                var click = p + Vector2.up * MineWorld.Body * 0.5f;
                world.Advance(4.95f);
                Check(w.Resting && w.Position == p && w.Load == (porter ? 1 : 0) && world.Pointer(click, false) &&
                    w.Resting && game.Gold == 0, "休息期间移位、丢货或悬停唤醒");
                if (rested % 2 == 0)
                    Check(world.Pointer(click, true) && !w.Resting && !world.Pointer(click, false), "点击未唤醒或命中未释放");
                else
                    world.Advance(0.06f);
                world.Advance(0.05f);
                Check(!w.Resting && (porter ? w.Load == 1 && w.Position != p : w.Target != null), "休息结束未复工");
            }
            Check(rested > 16 && rested < 48, $"固定样本的休息次数异常 {rested}");
        }
    }

    /// <summary>按三种倍率和真实抛物线跨越帽顶。检查邻近未命中、预订释放、抱矿停工、不可点醒、自动恢复与弹跳免疫。</summary>
    private static void FallingImpact()
    {
        foreach (float size in new[] { 0.5f, 1f, 1.5f })
        foreach (bool fast in new[] { false, true })
        {
            var save = new MineSaveBean { porters = 2, sizeMultiplier = size };
            if (fast)
            {
                save.levels[(int)Talent.Stun] = 6;
                save.levels[(int)Talent.RestTime] = 6;
                save.stock.Add(new MineSaveBean.Stock { tier = 1, x = 0.05f, count = 1 });
            }
            var game = new MineGame(save);
            var world = new MineWorld(game, save, 1280, 720, 211);
            ArrangeEdges(world);
            world.Workers.RemoveAll(w => !w.Porter);
            WaitForCrew(world);
            var hit = world.Workers[0];
            var miss = world.Workers[1];
            var vein = world.Veins.Find(v => v.Side == 0);
            for (int i = vein.Hp; i > 0; --i) world.Pointer(vein.Position, true);
            var rock = world.Airborne[0];
            world.Advance(rock.Duration - 0.073f);
            var reserved = hit.Reserved;
            if (fast) Check(reserved != null && reserved.Owner == hit, "砸中前缺少接单预订");
            hit.Position = new Vector2(rock.TargetX, 4f);
            miss.Position = hit.Position + Vector2.right * 62;
            if (!fast)
            {
                hit.Load = 1;
                hit.Cargo = 2;
                hit.Pause = MineWorld.PauseKind.Rest;
            }
            for (int n = 0; n < 4 && !hit.Stunned; ++n) world.Advance(1f / 30f);
            Vector2 at = hit.Position;
            Check(hit.Stunned && !hit.Resting && !miss.Stunned && hit.Reserved == null &&
                (reserved == null || reserved.Owner != hit) &&
                !world.Pointer(at + Vector2.up * 32, true) && hit.Stunned, "砸中判定、眩晕优先级或禁止点醒异常");
            world.Advance(game.StunSeconds - hit.PauseTime - 0.05f);
            Check(hit.Stunned && hit.Position == at && hit.Load == (fast ? 0 : 1) && hit.Cargo == (fast ? 0 : 2) && hit.Throw == 0 &&
                world.Airborne.Count == 0 && !miss.Stunned, "眩晕中移动、丢货、投掷或重复命中");
            world.Advance(0.1f);
            Check(!hit.Stunned && (hit.Position != at || hit.Throw > 0), "眩晕时间错误或未复工");
        }
    }
    #endregion

    #region 搬运、存档与挂机

    /// <summary>分别用分散和完全重叠的异级矿块，检查两名搬运工独立预订、玩家抢收与剩余货物的投递。</summary>
    private static void CarryAndThrow()
    {
        VerifyCargo(false);
        VerifyCargo(true);
    }

    /// <summary>从前景只点走一块，另一块仍由原搬运工投递。按实际矿级验证库存、单次入账和底边约束。</summary>
    private static void VerifyCargo(bool overlap)
    {
        var save = new MineSaveBean { porters = 2, freeDropPositions = true };
        save.stock.Add(new MineSaveBean.Stock { tier = 1, count = 1, x = overlap ? 0.45f : 0.15f });
        save.stock.Add(new MineSaveBean.Stock { tier = 2, count = 1, x = 0.45f });
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1024, 600, 41);
        world.Workers.RemoveAll(w => !w.Porter);
        var surface = world.Surface();
        Check(surface.Count == 2 && (surface[0].Position == surface[1].Position) == overlap, "预设的散矿位置或可见数量异常");
        var single = overlap ? surface[1] : world.Chunks[0];
        var cargo = world.Chunks.Find(c => c != single);
        WaitForCrew(world);
        var carrier = cargo.Owner;
        var other = single.Owner;
        Check(carrier != null && other != null && carrier != other && carrier.Reserved == cargo && other.Reserved == single,
            "搬运工未独占不同矿块");
        Check(world.Pointer(single.Position, true) && single.State == MineWorld.Travel.Flying &&
            single.Owner == null && other.Reserved == null, "抢先拾取已预订散矿未释放双方关联");
        long picked = game.OreValue(single.Tier);
        Check(game.Gold == 0 && world.Airborne.Count == 1 && world.Surface().Count == 1 &&
            world.Surface()[0] == cargo && cargo.Landing.Items[cargo.Slot].Active == cargo && carrier.Reserved == cargo &&
            cargo.Owner == carrier, "手动拾取提前入账或影响另一份预订");
        bool carried = false, thrown = false;
        for (int frame = 0; frame < 600 && game.Gold <= picked; ++frame)
        {
            world.Advance(1f / 30f);
            Check(carrier.Position.y == 4f && other.Position.y == 4f, "搬运工起身后离开底边");
            if (!carried && carrier.Load > 0)
            {
                Check(carrier.Load == 1 && carrier.Cargo == cargo.Tier && carrier.Pose == WorkerPose.Carry &&
                    game.Gold == picked, "手动入账或搬运状态异常");
                world.Resize(1366, 768);
                VerifySnapshot(world, game, save, cargo.Tier, 1);
                carried = true;
            }
            var flight = world.Airborne.Find(c => c.Tier == cargo.Tier && c.State == MineWorld.Travel.Flying);
            if (thrown || flight == null) continue;
            Check(carrier.Load == 0 && game.Gold == picked && !world.Pointer(flight.Position, true), "投掷中重复拾取或提前结算");
            VerifySnapshot(world, game, save, cargo.Tier, 1);
            thrown = true;
        }
        Check(carried && thrown && game.Gold == picked + game.OreValue(cargo.Tier), "抛入矿车后金额不符");
        world.Snapshot(save);
        Check(save.stock.Count == 0, "入账后库存未清空");
    }

    /// <summary>最高级手套可以一次装入相邻和同位的五份散矿，途中不提前入账。</summary>
    private static void FillGloves()
    {
        var save = new MineSaveBean { freeDropPositions = true };
        save.levels[(int)Talent.RestChance] = 6;
        save.levels[(int)Talent.Glove] = 5;
        foreach (float x in new[] { 410f, 412.4f, 433f, 433f, 455.6f })
            save.stock.Add(new MineSaveBean.Stock { tier = 3, count = 1, x = x / 1024f });
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1024, 600, 23);
        world.Workers.RemoveAll(w => !w.Porter);
        var carrier = world.Workers.Find(w => w.Porter);
        WaitForCrew(world);
        for (int i = 0; i < 240 && carrier.Load < 5; ++i) world.Advance(1f / 30f);
        Check(carrier.Load == 5 && world.Chunks.Count == 0 && game.Gold == 0, "五级手套应能一趟收完五块散矿");
        VerifySnapshot(world, game, save, 3, 5);
    }

    /// <summary>取走两块互相遮叠的矿后再移车，检查追车和货物离手后的入账位置。</summary>
    private static void MoveBase()
    {
        var save = new MineSaveBean { cartPosition = 0f, freeDropPositions = true };
        save.levels[(int)Talent.RestTime] = 6;
        save.stock.Add(new MineSaveBean.Stock { tier = 2, count = 1, x = 0.35f });
        save.stock.Add(new MineSaveBean.Stock { tier = 2, count = 1, x = 0.36f });
        save.levels[(int)Talent.Glove] = 2;
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1024, 600, 47);
        world.Workers.RemoveAll(w => !w.Porter);
        var porter = world.Workers[0];
        WaitForCrew(world);
        Check(world.CartX == 64f && porter.Position.x > world.CartX, "左侧基地未生效");
        Check(world.Chunks.Count == 2 && Mathf.Abs(world.Chunks[0].Position.x - world.Chunks[1].Position.x) < world.ChunkWidth,
            "搬运前相邻矿块发生避让");
        for (int i = 0; i < 240 && porter.Throw <= 0f; ++i) world.Advance(1f / 30f);
        Check(porter.Throw > 0f && porter.Load == 2 && porter.Facing == -1, "搬运工没有面朝左侧车斗");
        world.MoveCart(2f);
        world.Advance(0.1f);
        Check(world.CartX == 960f && porter.Throw == 0 && porter.Facing == 1 && porter.Load == 2, "矿车移远后未中止前摇并追车");
        for (int i = 0; i < 300 && world.Airborne.Count == 0; ++i) world.Advance(1f / 30f);
        Check(world.Airborne.Count == 2 && game.Gold == 0, "手中两块矿应分开投掷");
        world.MoveCart(0.25f);
        VerifySnapshot(world, game, save, 2, 2);
        float soldAt = -1;
        world.Collected += (position, _) => soldAt = position.x;
        world.Advance(1f);
        Check(soldAt == world.CartX && game.Gold == 2 * game.OreValue(2), "车斗移动后入账位置或金额不符");
        world.Resize(1280, 720);
        Check(world.CartX == 352f && save.cartPosition == 0.25f, "基地位置未正确归一化");
    }

    /// <summary>用虚拟显示器验证选屏、热拔插、出场相位与在途库存，不移动编辑器窗口。</summary>
    private static void SwitchDisplays()
    {
        var main = new DesktopDisplay(new IntPtr(1), @"\\.\DISPLAY2", true,
            new RectInt(0, 0, 1920, 1080), new RectInt(0, 0, 1920, 1040));
        var left = new DesktopDisplay(new IntPtr(2), @"\\.\DISPLAY1", false,
            new RectInt(-1080, -200, 1080, 1920), new RectInt(-1040, -200, 1040, 1920));
        var top = new DesktopDisplay(new IntPtr(3), @"\\.\DISPLAY10", false,
            new RectInt(0, -1080, 1920, 1080), new RectInt(0, -1040, 1920, 1040));
        var screens = new List<DesktopDisplay> { top, main, left };
        screens.Sort(DesktopDisplays.Compare);
        Check(screens[0].Number == 1 && screens[1].Number == 2 && screens[2].Number == 10, "屏幕编号排序错误");
        Check(DesktopDisplays.Select(screens, "", top.Handle, false) == 2, "首次打开未沿用窗口所在屏");
        Check(DesktopDisplays.Select(screens, left.Device, main.Handle, false) == 0, "未恢复本机偏好");
        Check(DesktopDisplays.Select(screens, main.Device, main.Handle, true) == 2, "下一屏选择错误");
        Check(DesktopDisplays.Select(screens, top.Device, top.Handle, true) == 0, "最后一屏未循环到第一屏");
        Check(left.Work.xMax == 0 && top.Work.yMax == 0 && top.Work.height < top.Bounds.height, "工作区坐标错误");

        var save = new MineSaveBean { cartPosition = 0.25f };
        var game = new MineGame(save);
        var world = new MineWorld(game, save, main.Work.width, main.Work.height, 61);
        ArrangeEdges(world);
        int launches = 0;
        world.WorkerLaunched += () => ++launches;
        world.Advance(MineWorld.EmergeTime);
        var origin = world.Veins[0].Position;
        for (int i = 0; i < game.OreHp(1); ++i) world.Pointer(origin, true);
        world.Advance(0.1f);
        var miner = world.Workers.Find(w => !w.Porter);
        float phase = miner.Phase;
        int launchedBeforeResize = launches;
        Check(miner.Pose == WorkerPose.Eject && phase > 0f, "应在首名员工离车后切屏");
        var chunk = world.Airborne[0];
        world.Resize(left.Work.width, left.Work.height);
        Check(miner.Pose == WorkerPose.Eject && Mathf.Approximately(miner.Phase, phase) && launches == launchedBeforeResize,
            "切入竖屏时重置了出场动作或重复发射");
        Check(world.CartX == 292f && world.Airborne[0] == chunk && game.Gold == 0, "切屏重置了基地或库存");
        Check(world.Pointer(chunk.Position, true) && chunk.State == MineWorld.Travel.Flying && game.Gold == 0, "切屏后拾取未转入回抛");
        world.Resize(top.Work.width, top.Work.height);
        Check(miner.Pose == WorkerPose.Eject && Mathf.Approximately(miner.Phase, phase) && launches == launchedBeforeResize,
            "返回横屏时重置了出场动作或重复发射");
        Check(world.CartX == 512f && world.Airborne.Count == 1 && world.Airborne[0] == chunk && game.Gold == 0, "换屏后回抛库存或车位异常");
        world.Advance(chunk.Duration + 0.1f);
        Check(world.Chunks.Count == 0 && game.Gold == game.OreValue(1), "换屏后的矿石未准确入账");
        WaitForCrew(world);
        Check(launches == world.Workers.Count, "切屏后员工出场次数与人数不符");
        Check(world.Workers.TrueForAll(w => w.Position.x >= 0f && w.Position.x <= world.Width && w.Position.y == 4f),
            "换屏后员工未在屏幕内着地");

        screens.RemoveAt(2);
        Check(DesktopDisplays.Select(screens, top.Device, left.Handle, false) == 1, "拔掉所在屏未回到主屏");
        screens.RemoveAt(0);
        Check(DesktopDisplays.Select(screens, main.Device, main.Handle, true) == 0, "单屏切换越界");
        screens.Clear();
        Check(DesktopDisplays.Select(screens, "", IntPtr.Zero, false) == -1, "暂时没有屏幕应跳过切换");
    }

    /// <summary>超大旧档分批恢复，反复缩放和重开不重复展开，只有抵达时才减少一块。</summary>
    private static void RestoreLegacy()
    {
        var save = new MineSaveBean();
        save.stock.Add(new MineSaveBean.Stock { tier = 1, count = int.MaxValue, x = 0.3f });
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1024, 600, 49);
        world.Workers.Clear();
        Check(world.Surface().Count < 1024 && world.Pointer(world.Surface()[0].Position, true), "密集散矿的显示或点击错误");
        var first = world.Surface()[0];
        var spot = first.Position;
        for (int n = 0; n < 2; ++n)
        {
            world.SetSize(0.5f);
            world.SetSize(1.5f);
            world.SetSize(1f);
        }
        Check(first.Landing.Items[first.Slot].Active == first && first.Position == spot &&
            world.Chunks.TrueForAll(c => c.Landing == null || c.Landing.Items[c.Slot].Active == c && c.Landing.Incoming == 0),
            "往返缩放导致散矿位置或列内索引异常");
        world.Snapshot(save);
        long left = 0;
        foreach (var item in save.stock) left += item.count;
        Check(left == int.MaxValue && game.Gold == 0 && world.Airborne.Count == 1, "大额库存回抛期间矿块总量不符");
        world.Advance(1f);
        world.Snapshot(save);
        left = 0;
        foreach (var item in save.stock) left += item.count;
        Check(left == int.MaxValue - 1L && game.Gold == game.OreValue(1), "大额库存入账后矿块总量不符");
        int entries = save.stock.Count;
        var reopened = new MineWorld(new MineGame(save), save, 1024, 600, 50);
        reopened.Snapshot(save);
        Check(reopened.StockCount == left && entries == 8193 && save.stock.Count == entries, "反复读档重复展开旧矿堆");
    }

    /// <summary>长档完整恢复同位异级矿。移车后保留被盖住的预订，缩放、重开与逐块拾取保持原层级。</summary>
    private static void CompactStock()
    {
        const int left = 9000, total = left + 20;
        var save = new MineSaveBean { cartPosition = 0.5f, freeDropPositions = true };
        for (int i = 0; i < total; ++i)
            save.stock.Add(new MineSaveBean.Stock { tier = i % 5 + 1, x = (i < left ? 290f : 468f) / 760f, count = 1 });
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 760, 560, 50);
        var visible = world.Surface();
        Check(visible.Count == 24 && world.Chunks.Count == 24 && world.StockCount == total, "长档前景截断或隐藏库存仍占用完整对象");
        var front = visible[11];
        var porter = world.Workers.Find(w => w.Porter);
        porter.Reserved = front;
        front.Owner = porter;
        world.MoveCart(1f);
        Check(world.Surface().Count == 12 && world.Chunks.Count == 13 && !world.Surface().Contains(front) &&
            world.Chunks.Contains(front) && front.Owner == porter && porter.Reserved == front, "移车隐藏矿块时丢失了预订");
        world.SetSize(0.5f);
        world.Resize(1024, 600);
        world.SetSize(1.5f);
        world.Resize(760, 560);
        world.SetSize(1f);
        world.MoveCart(0.5f);
        world.Snapshot(save);
        Check(save.stock.Count == total && world.Surface().Count == 24 && world.Surface()[11] == front &&
            front.Landing.Items[front.Slot].Active == front && front.Owner == porter, "改变尺寸后前景或预订错位");
        for (int i = 0; i < total; ++i)
        {
            var item = save.stock[i];
            Check(item.count == 1 && item.tier == i % 5 + 1 && Mathf.Abs(item.x * 760f - (i < left ? 290f : 468f)) < 0.01f,
                $"长档第 {i} 块矿的层级、数量、等级或位置发生变化");
        }
        var restored = new MineWorld(new MineGame(save), save, 760, 560, 51);
        Check(restored.StockCount == total && restored.Chunks.Count == 24 && restored.Surface()[11].Tier == 5,
            "重开长档没有恢复完整库存和原前景");
        restored.Workers.RemoveAll(w => !w.Porter);
        WaitForCrew(restored);
        var carrier = restored.Workers[0];
        var target = restored.Surface()[11];
        restored.MoveCart(1f);
        Check(carrier.Reserved == target && !restored.Surface().Contains(target) && target.Owner == carrier,
            "接单后拖车隐藏目标时丢失预订");
        for (int frame = 0; frame < 180 && carrier.Load == 0; ++frame) restored.Advance(1f / 60f);
        Check(carrier.Load == 1 && carrier.Cargo == target.Tier && carrier.Reserved == null && target.Owner == null &&
            !restored.Chunks.Contains(target) && restored.StockCount == total, "搬运工未能取走被盖住的原预订矿");

        Check(world.Pointer(front.Position, true) && world.Airborne[0] == front && porter.Reserved == null &&
            front.Owner == null && world.StockCount == total && world.Surface()[11].Tier == 4 &&
            world.Surface()[0].Tier == (left - 13) % 5 + 1, "取走预订矿块后背层没有按原顺序补位");
        world.Workers.Clear();
        world.Advance(1f);
        world.Snapshot(save);
        Check(world.StockCount == total - 1 && save.stock.Count == total - 1 && game.Gold == game.OreValue(5),
            "紧凑库存回抛结算未准确减少一块");
    }

    /// <summary>连续拍摄两次快照，在另一分辨率恢复，确认员工重新排队且在途库存只恢复一次。</summary>
    private static void VerifySnapshot(MineWorld world, MineGame game, MineSaveBean save, int tier, int count)
    {
        long balance = game.Gold;
        world.Snapshot(save);
        world.Snapshot(save);
        var restored = new MineWorld(new MineGame(save), save, 960, 540, 43);
        Check(restored.Chunks.Count == count && game.Gold == balance, "恢复时库存数量或余额发生变化");
        Check(restored.CartPosition == world.CartPosition, "读档后基地位置偏移");
        Check(restored.Workers.Count == game.Miners + game.Porters && restored.Workers.TrueForAll(w => w.Entering),
            "读档后员工未全部重新排队");
        Check(restored.Airborne.Count == 0 && restored.Chunks.TrueForAll(c =>
            c.State == MineWorld.Travel.Resting && c.Tier == tier && c.Owner == null), "恢复后散矿状态错误");
    }

    /// <summary>固定种子模拟满级挂机，交替缩放，每分钟独立核对挖出量、库存和已售金额。</summary>
    private static long IdleHour()
    {
        var save = new MineSaveBean { miners = 10, porters = 10 };
        Array.Fill(save.levels, 99);
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1920, 1080, 53);
        long produced = 0, collected = 0;
        int tier = game.Current(Talent.Ore), drops = game.Current(Talent.Drop);
        world.Hit += (_, broken) => { if (broken) produced += drops; };
        world.Collected += (_, amount) => collected += amount;
        for (int minute = 1; minute <= 60; ++minute)
        {
            if (minute % 5 == 0)
            {
                bool large = minute % 10 == 0;
                world.Resize(large ? 1920 : 1024, large ? 1080 : 600);
                world.MoveCart((minute % 15) * 0.1f);
            }
            long previous = collected;
            world.Advance(60f);
            Check(collected > previous && collected == game.Gold, $"挂机第 {minute} 分钟未正常结算");
            world.Snapshot(save);
            long unsold = 0;
            foreach (var item in save.stock)
            {
                Check(item.tier == tier && item.count > 0 && item.x >= 0 && item.x <= 1, "库存等级、数量或位置异常");
                unsold += item.count;
            }
            Check(world.StockCount == unsold && (produced - unsold) * game.OreValue(tier) == collected,
                $"挂机第 {minute} 分钟矿块总量不守恒");
        }
        return produced;
    }

    #endregion
}
