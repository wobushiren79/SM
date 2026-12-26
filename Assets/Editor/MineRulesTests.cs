using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>编辑态矿场规则回归。只构造内存数据，不读写玩家存档，不创建场景对象。</summary>
public sealed class MineRulesTests : MineStepInfoCfg
{
    #region 运行入口

    /// <summary>显式运行矿场规则、员工拖拽、局内库存与重开回归。临时加载内置成长表，避免创建 Mod 单例。</summary>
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
            GroundStride();
            ClickAndCollect();
            AssignMiners();
            DescendWalls();
            ScatterSides();
            FreeDropLayout();
            RestartEmpty();
            BounceBeforePickup();
            GroundExpiry();
            ReservedExpiry();
            HiddenExpiry();
            ClearCounters();
            ResearchProgress();
            MineAchievementTests.Verify();
            MineGmTests.Verify();
            UpgradeAndHire();
            PersonalTools();
            EquipmentPickup();
            PauseResearch();
            RestAfterWork();
            FallingImpact();
            DragMiner();
            DragPorter();
            ReleaseWorker();
            CarryAndThrow();
            FillGloves();
            MoveBase();
            SwitchDisplays();
            DenseStock();
            CompactStock();
            var (produced, expired) = IdleHour();
            return $"矿场规则 37 组通过。满级模拟 1 小时，产出 {produced} 块矿石，过期 {expired} 块，销售、过期与库存总量相符。";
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
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 13);
        world.PlaceGroundForTest(1, 0.5f * world.Width);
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
        Check(rock.Position == current && rock.Landing == null && game.Gold == 0, "在途缩放改变位置、落点或余额");
        VerifyRestart(world, game, save, rock.Tier, 1);
        world.Advance(1f);
        Check(game.Gold == game.OreValue(rock.Tier) && world.Chunks.Count == 0, "调整尺寸后回抛未准确入账");
    }

    /// <summary>最窄画布上检查出洞、攀附、预订和睡眠。调整身高不能中断开采、提前提货或改变休息时间。</summary>
    private static void ScaleDuringWork()
    {
        var save = new MineSaveBean { cartPosition = 0.5f };
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 760, 560, 144);
        world.PlaceGroundForTest(2, 0.95f * world.Width);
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
        miner.Pose = WorkerPose.WallClimb;
        miner.Pause = MineWorld.PauseKind.Rest;
        miner.PauseTime = 0.7f;
        game.SizeMultiplier = 1.5f;
        Vector2 head = miner.Position + new Vector2(world.PauseInset(miner), world.WorkerHeight * 0.95f);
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
        foreach (var vein in world.Veins)
        {
            var tip = vein.Position + vein.Inward * (vein.Depth - world.OreInset);
            Check(world.Pointer(tip - vein.Inward * 0.01f, false) && !world.Pointer(tip + vein.Inward * 0.01f, false),
                "三边矿面预筛遗漏冒出峰值或拦截了外侧空白");
        }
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

    /// <summary>核对变帧时的搬运朝向、不同身高下两职的初始位移和空手、抱矿时的脚掌接地距离。</summary>
    private static void GroundStride()
    {
        CheckPorterHeading();
        foreach (float size in new[] { 0.5f, 1f, 1.5f })
        foreach (bool carrying in new[] { false, true })
        {
            var save = new MineSaveBean { sizeMultiplier = size };
            var game = new MineGame(save);
            var world = new MineWorld(game, save, 1280, 720, 17);
            ArrangeEdges(world);
            foreach (var w in world.Workers)
            {
                w.Waiting = false;
                w.Position = new Vector2(800, 4);
                if (w.Porter && carrying) w.CargoTiers.Add(1);
            }
            world.Advance(0.1f);
            float step = 0.354f * Mathf.Sin(62f * Mathf.Deg2Rad) * world.WorkerHeight / WorkerRig.Height;
            foreach (var w in world.Workers)
            {
                float distance = Mathf.Abs(w.Position.x - 800);
                Check(w.Pose == (w.Porter && carrying ? WorkerPose.Carry : WorkerPose.Walk) &&
                    Mathf.Abs(distance - 3.4f) < 0.01f && Mathf.Abs(distance - w.Phase * 2f * step) < 0.02f,
                    $"倍率 {size} 下 {w.Pose} 的初始移速或步幅不匹配");
            }
        }
    }

    /// <summary>在模拟子步边界两侧交替改变帧时长，回待命点、取矿和抱矿返程均须保持行进朝向。</summary>
    private static void CheckPorterHeading()
    {
        foreach (int direction in new[] { -1, 1 })
        foreach (int fps in new[] { 30, 15, 60 })
        foreach (var (task, pickup, carrying) in new[] { ("待命", false, false), ("取矿", true, false), ("返程", false, true) })
        {
            var save = new MineSaveBean { cartPosition = direction > 0 ? 1f : 0f };
            var game = new MineGame(save);
            var world = new MineWorld(game, save, 1280, 720, 17);
            var porter = world.Workers.Find(w => w.Porter);
            porter.Waiting = false;
            porter.Position = new Vector2(640, 4);
            if (pickup)
            {
                world.PlaceGroundForTest(1, 640 + direction * 260);
                world.Surface();
            }
            if (carrying) porter.CargoTiers.Add(1);
            var pose = carrying ? WorkerPose.Carry : WorkerPose.Walk;
            for (int frame = 0; frame < 30; ++frame)
            {
                float before = porter.Position.x;
                world.Advance(1f / fps + (frame % 2 == 0 ? -0.00015f : 0.00015f));
                Check((porter.Reserved != null) == pickup && porter.Load == (carrying ? 1 : 0), $"搬运工{task}途中目标或负载变化");
                Check((porter.Position.x - before) * direction > 0 && porter.Pose == pose && porter.Facing == direction,
                    $"搬运工{task}途中转向异常，{fps} FPS 第 {frame + 1} 帧，位置 {before} → {porter.Position.x}，动作 {porter.Pose}，朝向 {porter.Facing}");
            }
        }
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
        Check(Mathf.Abs(distance - game.Current(Talent.Speed) * 0.5f) < 0.1f, "实际移速与成长表不符");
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
        VerifyRestart(world, game, save, 1, 1);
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
        float timeout = (world.Width + world.Height) / game.Current(Talent.Speed) + 2f;
        for (int i = 0; i < 30 * timeout && !(wall && ceiling); ++i)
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

    /// <summary>双墙升降按真实行程换手，变速、缩放和跨周期后原路返回同一抓点。</summary>
    private static void DescendWalls()
    {
        foreach (int side in new[] { -1, 1 })
        foreach (float size in new[] { MineGame.MinSize, 1f, MineGame.MaxSize })
        foreach (bool fastest in new[] { false, true })
        {
            var save = new MineSaveBean { sizeMultiplier = size };
            var game = new MineGame(save);
            if (fastest) save.levels[(int)Talent.Speed] = game.MaxLevel(Talent.Speed);
            var world = new MineWorld(game, save, 1280, 720, 79);
            ArrangeEdges(world);
            world.Workers.RemoveAll(w => w.Porter);
            world.Veins.RemoveAll(v => v.Side != side);
            WaitForCrew(world);
            var miner = world.Workers[0];
            var vein = world.Veins[0];
            float x = side < 0 ? world.WallInset : world.Width - world.WallInset;
            miner.Position = new Vector2(x, 350f);
            const float startPhase = 0.17f;
            miner.Phase = startPhase;
            vein.Position.y = 226f;
            world.Advance(0.25f);
            Check(miner.Pose == WorkerPose.WallDescend && miner.Facing == side && miner.Position.y < 350f &&
                Mathf.Abs(miner.Position.x - x) < 0.01f, $"侧墙 {side} 未朝墙向下攀爬");
            float distance = 350f - miner.Position.y;
            float expected = startPhase - distance / (world.WorkerHeight * MineWorld.WallStride);
            Check(Mathf.Abs(distance - game.Current(Talent.Speed) * 0.25f) < 0.02f &&
                Mathf.Abs(Mathf.DeltaAngle(miner.Phase * 360f, expected * 360f)) < 0.1f,
                $"侧墙 {side} 倍率 {size} 下爬速度或换手距离不符");
            vein.Position.y = 550f;
            world.Advance(0.25f);
            Check(miner.Pose == WorkerPose.WallClimb && miner.Facing == side && miner.Target == vein &&
                Mathf.Abs(miner.Position.y - 350f) < 0.02f && Mathf.Abs(miner.Phase - startPhase) < 0.001f,
                $"侧墙 {side} 倍率 {size} 转为上爬后未回到原抓点");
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
            VerifyRestart(world, game, save, chunk.Tier, 1);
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

    /// <summary>同种子下空地和已有散矿时的落点应逐块一致。拖车、缩放和切屏不能吸附网格或导致错误遮挡。</summary>
    private static void FreeDropLayout()
    {
        var save = new MineSaveBean();
        save.levels[(int)Talent.Drop] = 5;
        var empty = new MineWorld(new MineGame(save), save, 1280, 720, 93);
        empty.Workers.Clear();
        DropFive(empty, 0);
        var positions = empty.Chunks.ConvertAll(c => c.Position.x / empty.Width);
        Check(empty.StockCount == 5, "首批库存数量错误");

        var world = new MineWorld(new MineGame(save), save, 1280, 720, 93);
        world.Workers.Clear();
        foreach (float x in positions) world.PlaceGroundForTest(1, x * world.Width);
        world.Surface();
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
        Check(save.gold == 0 && world.StockCount == 10 && world.Chunks.TrueForAll(c => c.Tier == 1),
            "重叠散矿提前入账、合并或变级");
        CheckDropVisibility();
        CheckDropOrder();
        CheckGroundSearch();
    }

    /// <summary>矿车分界列两侧各有前景，解锁时回收新遮挡的对象。相邻图元重叠时优先精确命中。</summary>
    private static void CheckDropVisibility()
    {
        var split = new MineSaveBean { cartPosition = 0.5f };
        var world = new MineWorld(new MineGame(split), split, 760, 560, 82);
        world.PlaceGroundForTest(1, 290f);
        for (int i = 0; i < 12; ++i) world.PlaceGroundForTest(5, 468f);
        Check(world.CartX == 380f && world.Surface().Count == 13 && world.Surface().Contains(world.Chunks[0]) &&
            world.Pointer(new Vector2(290f, world.GroundY), false), "右侧密集散矿遮住了车斗左侧的独立矿块");

        var reserved = world.Surface()[1];
        var porter = new MineWorld.Worker { Porter = true, Reserved = reserved };
        reserved.Owner = porter;
        world.PlaceGroundForTest(3, 468f);
        world.ReleaseReservation(porter);
        // 解锁和寻矿均发生在合并之前，同长度的前景也必须写回。
        porter.Position = new Vector2(468f, 4f);
        var target = world.FindAvailable(porter);
        Check(target != null && target.Tier == 3 && world.Surface()[12] == target && world.Chunks.Count == 13 &&
            !world.Chunks.Contains(reserved) && world.StockCount == 14, "子步刷新后未回收已解锁的背层或前景没有原位更新");

        var nearby = new MineSaveBean();
        world = new MineWorld(new MineGame(nearby), nearby, 760, 560, 83);
        world.PlaceGroundForTest(1, 100f);
        world.PlaceGroundForTest(2, 112f);
        Check(world.Pointer(new Vector2(100f, world.GroundY), true) && world.Airborne.Count == 1 &&
            world.Airborne[0] == world.Chunks[0] && world.Chunks[1].State == MineWorld.Travel.Resting,
            "点击矿块正中却取走了相邻矿块");
    }

    /// <summary>取走远处矿后，尾块补位和连续缩放不应颠倒同位矿块的层级和点击顺序。</summary>
    private static void CheckDropOrder()
    {
        var save = new MineSaveBean();
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 84);
        world.PlaceGroundForTest(3, 192f);
        world.PlaceGroundForTest(1, 640f);
        world.PlaceGroundForTest(5, 640f);
        world.Surface();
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
        }
        Check(world.Pointer(front.Position, true) && world.Airborne.Count == 1 && world.Airborne[0] == front &&
            front.Tier == 5 && world.Surface()[0].Tier == 1, "缩放后同位矿块遮挡或点击顺序颠倒");
    }

    /// <summary>对照全前景倒序拾取。悬停先按列刷新，再合并前景，实际点击应取走同一个对象。</summary>
    private static void CheckGroundSearch()
    {
        var save = new MineSaveBean { cartPosition = 0.5f };
        var world = new MineWorld(new MineGame(save), save, 760, 560, 85);
        world.Workers.Clear();
        var random = new System.Random(85);
        for (int i = 0; i < 600; ++i) world.PlaceGroundForTest(i % 5 + 1, random.Next(20, 740));
        foreach (float size in new[] { 1f, 0.5f, 1.5f })
        {
            int beforeSize = world.GroundLayoutRevision;
            bool resized = world.SizeMultiplier != size;
            world.SetSize(size);
            Check((world.GroundLayoutRevision != beforeSize) == resized, "尺寸变化未正确更新地面布局版本");
            int beforeResize = world.GroundLayoutRevision;
            float width = size == 0.5f ? 1280 : 760;
            bool switched = world.Width != width;
            world.Resize(width, 560);
            Check((world.GroundLayoutRevision != beforeResize) == switched, "切屏未正确更新地面布局版本");
            foreach (float cart in new[] { 0f, 0.5f, 1f })
            {
                int layout = world.GroundLayoutRevision;
                world.MoveCart(cart);
                Check(world.GroundLayoutRevision != layout, "移车没有通知地面几何失效");
                layout = world.GroundLayoutRevision;
                for (int i = 0; i < 48; ++i)
                {
                    float x = i < 3 ? world.CartX + (i - 1) * 84f : (float)random.NextDouble() * world.Width;
                    var point = new Vector2(x, world.GroundY + (i % 5 - 2) * 0.31f * world.ChunkWidth);
                    int before = world.Airborne.Count;
                    bool hover = world.Pointer(point, false);
                    var expected = FullGroundHit(world, point);
                    Check(hover == (expected != null) && world.Airborne.Count == before &&
                        world.Pointer(point, true) == hover && world.Airborne.Count == before + (hover ? 1 : 0) &&
                        (!hover || world.Airborne[before] == expected), $"分区拾取与全扫不符，倍率 {size}，车位 {cart}，样本 {i}");
                }
                world.Advance(1f);
                Check(world.GroundLayoutRevision == layout && world.Chunks.Count == world.Surface().Count &&
                    world.Chunks.TrueForAll(c => c.Landing.Items[c.Slot].Active == c && world.Chunks[c.Index] == c),
                    "局部取矿误改布局版本、残留遮挡对象或破坏分区索引");
            }
        }
    }

    /// <summary>保留原全量拾取规则作为对照。逆序遍历所有可见矿，图元命中优先于半径容错。</summary>
    private static MineWorld.Chunk FullGroundHit(MineWorld world, Vector2 point)
    {
        var visible = world.Surface();
        float radius = 17f * world.Scale;
        MineWorld.Chunk hit = null;
        for (int i = visible.Count - 1; i >= 0; --i)
        {
            var c = visible[i];
            if (c.Fading) continue;
            var delta = point - c.Position;
            if (delta.sqrMagnitude > radius * radius) continue;
            hit ??= c;
            if (Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) <= world.ChunkWidth * 0.5f) return c;
        }
        return hit;
    }

    /// <summary>先核对每块的库存及空间索引，再按横坐标排序比较落点。</summary>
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

    /// <summary>重开保留经营进度和车位，不带入地面、背层、已预订和回抛矿，也不折算金币。</summary>
    private static void RestartEmpty()
    {
        var save = new MineSaveBean { gold = 137, cartPosition = 0.25f };
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 141);
        for (int i = 0; i < 30; ++i) world.PlaceGroundForTest(2, 820f);
        var visible = world.Surface();
        var porter = world.Workers.Find(w => w.Porter);
        var reserved = visible[0];
        porter.Reserved = reserved;
        reserved.Owner = porter;
        Check(visible.Count == 12 && world.Pointer(visible[11].Position, true) && world.Airborne.Count == 1,
            "重开用例没有同时保留在途、前景和背层库存");
        VerifyRestart(world, game, save, 2, 30);
        Check(game.Gold == 137 && porter.Reserved == reserved && reserved.Owner == porter && world.Airborne.Count == 1,
            "新矿场影响了原矿场的预订、在途矿或余额");
    }

    /// <summary>按最小、默认和最大倍率验证散矿拾取半径，在左右两端按近、中、远距离回抛，确认从计数板下方入车。</summary>
    private static void ClearCounters()
    {
        foreach (float size in new[] { 0.5f, 1f, 1.5f })
        foreach (float side in new[] { 0f, 1f })
        foreach (float offset in new[] { 96f, 346f, 910f, 1700f })
        {
            var save = new MineSaveBean { cartPosition = side, sizeMultiplier = size };
            var game = new MineGame(save);
            var world = new MineWorld(game, save, 1920, 1080, 71);
            world.Workers.Clear();
            float x = 64f + offset;
            world.PlaceGroundForTest(1, side == 0 ? x : world.Width - x);
            var chunk = world.Surface()[0];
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

    /// <summary>跟踪最前一块矿从点击处回抛，拖动车斗后核对轨迹、重开和单次入账。</summary>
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
        VerifyRestart(world, game, save, chunk.Tier, count);
        world.Advance(chunk.Duration * 0.45f);
        Check(game.Gold == balance && receipts == 0 && world.Chunks.Contains(chunk), "抵达前提前出售矿石");
        world.Advance(0.2f);
        Check(receipts == 1 && receipt == basket && paid == game.OreValue(chunk.Tier) && game.Gold == balance + paid,
            "手动投递的收款次数、位置或金额错误");
        Check(world.Airborne.Count == 0 && world.Chunks.Count == count - 1 && !world.Chunks.Contains(chunk),
            "单击一块矿应只扣除该块库存");
    }

    #endregion

    #region 地面寿命与淡出

    /// <summary>精确跨过可拾取与淡出的边界，再以真实落矿验证两跳不计时、已拾取的在途矿照常出售。</summary>
    private static void GroundExpiry()
    {
        Check(MineWorld.GroundLifetime == 60f && MineWorld.FadeDuration == 1f, "地面寿命应为落稳 60 秒后淡出 1 秒");
        var save = new MineSaveBean();
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 151);
        world.Workers.Clear();
        int receipts = 0;
        world.Collected += (_, _) => ++receipts;
        world.PlaceGroundForTest(1, 200f);
        var chunk = world.Surface()[0];
        var column = chunk.Landing;
        var porter = new MineWorld.Worker { Porter = true, Position = chunk.Position };
        int before = world.GroundRevision;
        // 1/32 秒能用二进制精确表示，避免把帧时长的累计舍入误差当成到期时差。
        for (int i = 0; i < 60 * 32 - 1; ++i) world.Advance(1f / 32f);
        Check(!chunk.Fading && chunk.Opacity == 1f && world.GroundRevision == before &&
            world.Pointer(chunk.Position, false) && world.FindAvailable(porter) == chunk, "60 秒前提前淡出或无法拾取");
        world.Advance(1f / 32f);
        int fading = world.GroundRevision;
        Check(fading != before && world.HasFadingGround && chunk.Fading && chunk.Opacity == 1f &&
            !world.Pointer(chunk.Position, false) && !world.Pointer(chunk.Position, true) && world.FindAvailable(porter) == null,
            "淡出首帧应仍完全可见，但禁止悬停、点击和预订");
        for (int i = 1; i <= 3; ++i)
        {
            world.Advance(0.25f);
            Check(world.GroundRevision == fading && world.Surface().Count == 1 && world.Surface()[0] == chunk &&
                world.StockCount == 1 && world.ExpiredCount == 0 && Mathf.Abs(chunk.Opacity - (1f - i * 0.25f)) < 0.001f &&
                !world.Pointer(chunk.Position, true) && world.FindAvailable(porter) == null, $"淡出第 {i} 个四分之一秒状态异常");
        }
        world.Advance(0.25f);
        Check(world.GroundRevision != fading && !world.HasFadingGround && world.Surface().Count == 0 &&
            world.StockCount == 0 && world.ExpiredCount == 1 && world.Chunks.Count == 0 && column.Items.Count == 0 &&
            receipts == 0 && game.Gold == 0, "第 61 秒未清空地面记录，或错误触发收货");

        ArrangeEdges(world);
        var vein = world.Veins[1];
        for (int hp = vein.Hp; hp > 0; --hp) world.Pointer(vein.Position, true);
        var drop = world.Airborne[0];
        world.Advance(drop.Duration + 0.2f);
        Check(drop.State == MineWorld.Travel.Bouncing, "未进入落稳前的弹跳阶段");
        world.Advance(0.15f);
        world.Advance(59.8f);
        Check(drop.State == MineWorld.Travel.Resting && !drop.Fading && world.Pointer(drop.Position, true),
            "把下落或弹跳时间计入了地面寿命");
        world.Advance(0.25f);
        Check(drop.State == MineWorld.Travel.Flying && drop.Opacity == 1f && receipts == 0, "临近到期拾取导致回抛中途淡出或提前入账");
        world.Advance(1f);
        Check(receipts == 1 && game.Gold == game.OreValue(drop.Tier) && world.ExpiredCount == 1 && world.StockCount == 0,
            "已拾取的矿块未按原价出售一次");
    }

    /// <summary>真实搬运路程超过地面寿命。超时仍保护预订，分别验证正常取走、人工抢收和被迫解锁。</summary>
    private static void ReservedExpiry()
    {
        foreach (var action in new[] { "搬运", "抢收", "解锁" })
        {
            var save = new MineSaveBean();
            save.levels[(int)Talent.RestTime] = 6;
            var game = new MineGame(save);
            float speed = game.Current(Talent.Speed);
            var world = new MineWorld(game, save, speed * 65f + 700f, 720, 152);
            world.Workers.RemoveAll(w => !w.Porter);
            WaitForCrew(world);
            var porter = world.Workers[0];
            world.PlaceGroundForTest(3, 100f);
            var target = world.Surface()[0];
            world.Advance(0.25f);
            // 让另一块同位矿盖住已锁定的目标。点击时应跳过正在淡出的上层。
            bool overlap = action == "抢收";
            if (overlap) world.PlaceGroundForTest(2, 100f);
            world.Advance(overlap ? 60.5f : 64.75f);
            Check(porter.Reserved == target && target.Owner == porter && !target.Fading && target.Opacity == 1f &&
                world.StockCount == (overlap ? 2 : 1) && world.ExpiredCount == 0 && world.Pointer(target.Position, false),
                "预订超时后矿块提前失效");
            if (action == "解锁")
            {
                world.ReleaseReservation(porter);
                Check(porter.Reserved == null && target.Owner == null && target.Fading && target.Opacity == 1f &&
                    !world.Pointer(target.Position, true) && world.FindAvailable(porter) == null, "超时解锁后未立即进入淡出");
                world.Advance(0.5f);
                Check(porter.Reserved == null && world.StockCount == 1 && Mathf.Abs(target.Opacity - 0.5f) < 0.001f,
                    "超时解锁后未从头淡出，或被搬运工再次预订");
                world.Advance(0.5f);
                Check(world.StockCount == 0 && world.ExpiredCount == 1 && game.Gold == 0, "超时解锁后未按期清除或产生收益");
                continue;
            }
            if (overlap)
            {
                Check(world.Surface()[1].Fading && world.Pointer(target.Position, true) &&
                    target.State == MineWorld.Travel.Flying && !target.Fading && !world.Pointer(target.Position, true),
                    "同位淡出矿拦截了抢收或仍可拾取");
            }
            else
            {
                world.Advance(Mathf.Abs(porter.Position.x - target.TargetX) / speed + 0.2f);
                Check(porter.Load == 1 && porter.Cargo == target.Tier, "搬运工未能取走超时预订矿");
            }
            Check(porter.Reserved == null && target.Owner == null && world.StockCount == (overlap ? 2 : 1) && game.Gold == 0,
                $"{action}后未解除双向预订，或提前结算");
            world.Advance(world.Width / speed + 1f);
            Check(world.StockCount == 0 && world.ExpiredCount == (overlap ? 1 : 0) && game.Gold == game.OreValue(target.Tier),
                $"{action}后超时预订矿未正确结算");
        }
    }

    /// <summary>遮挡与重排不能重置落稳时间。背层在淡出中露出时沿用剩余时间，清理后保持新矿层级和索引。</summary>
    private static void HiddenExpiry()
    {
        var save = new MineSaveBean();
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1280, 720, 153);
        world.Workers.Clear();
        for (int i = 0; i < 16; ++i) world.PlaceGroundForTest(1, 180f);
        var reserved = world.Surface()[10];
        var porter = new MineWorld.Worker { Porter = true, Reserved = reserved };
        reserved.Owner = porter;
        world.Advance(40f);
        for (int i = 0; i < 12; ++i) world.PlaceGroundForTest(2, 180f);
        world.MoveCart(0f);
        world.Resize(960, 600);
        world.SetSize(1.5f);
        world.Advance(20.5f);
        var visible = world.Surface();
        Check(visible.Count == 12 && !world.HasFadingGround && visible.TrueForAll(c => c.Tier == 2 && !c.Fading) &&
            world.StockCount == 28 && world.Chunks.Count == 13 && reserved.Owner == porter, "隐藏矿块干扰新矿显示或丢失预订");
        world.ReleaseReservation(porter);
        Check(world.Pointer(visible[11].Position, true), "背层淡出时无法拾取前景新矿");
        var exposed = world.Surface()[0];
        Check(world.HasFadingGround && exposed.Fading && Mathf.Abs(exposed.Opacity - 0.5f) < 0.001f,
            "背层露出时重新计时或丢失淡出进度");
        world.SetSize(0.5f);
        world.Resize(1280, 720);
        world.Advance(0.5f);
        var last = world.Surface()[0];
        Check(world.ExpiredCount == 15 && last.Tier == 1 && last.Fading && Mathf.Abs(last.Opacity - 0.5f) < 0.001f,
            "隐藏预订矿解锁后未独立计算淡出时间，或过期背层未清除");
        world.Advance(0.5f);
        Check(world.ExpiredCount == 16 && world.StockCount == 11 && CountStock(world, 2) == 11 &&
            world.Surface().Count == 11 && world.Chunks.TrueForAll(c => c.Landing.Items[c.Slot].Active == c && world.Chunks[c.Index] == c) &&
            !world.HasFadingGround && game.Gold == game.OreValue(2), "同列过期后新矿数量、活跃索引或收入不符");
    }
    #endregion

    #region 经营与扩容
    /// <summary>核对八块煤的首研门槛、前置与单点改造扣费，验证重生、扩容和读档后的进度。</summary>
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
        long coal = game.OreValue(1);
        save.gold = 7 * coal;
        Check(game.Cost(Talent.Speed) == 40 && !game.Upgrade(Talent.Speed) && game.Gold == 7 * coal &&
            game.Level(Talent.Speed) == 1, "首研应花费 40 金币，七块煤时不能扣款或升级");
        game.Deposit(coal);
        Check(game.Gold == 40 && game.Upgrade(Talent.Speed) && game.Gold == 0, "第八块煤入账后应恰好买下移速研究");
        Check(game.Visible(Talent.Speed, 3) && game.Visible(Talent.Dig, 2) &&
            !game.Visible(Talent.Pick, 2) && !game.Visible(Talent.Veins, 2) && game.Visible(Talent.Ore, 2), "中心研究未正确展开");
        var first = world.Veins[0];
        var next = world.Veins[1];
        world.Pointer(next.Position, true);
        int hp = next.Hp;
        game.Deposit(85);
        Check(game.OreSlots == 3 && game.OreSlot == 1 && game.Cost(Talent.Ore) == 85 && game.Upgrade(Talent.Ore, 2) &&
            game.Gold == 0 && first.Tier == 2 && next.Tier == 1 && next.Hp == hp && game.OreSlot == 2,
            "研究铜矿应扣除 85 金币且只升级一处矿点");
        game.Deposit(50000);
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

    /// <summary>两名矿工按各自矿镐落镐。搬运工降档保留已装矿，释放超量预订。</summary>
    private static void PersonalTools()
    {
        var save = new MineSaveBean { miners = 2, gold = 1000 };
        save.levels[(int)Talent.RestChance] = 6;
        var game = new MineGame(save);
        Check(game.Upgrade(Talent.Speed) && game.Upgrade(Talent.Dig) && game.Upgrade(Talent.Pick) &&
            game.Upgrade(Talent.Glove) && !game.BuyEquipment(false, 2) && game.Upgrade(Talent.Shop) &&
            game.BuyEquipment(false, 2) && game.Equip(false, 1, 2) &&
            game.BuyEquipment(true, 2) && game.Equip(true, 0, 2), "装备研究、上架或换装失败");
        var world = new MineWorld(game, save, 1024, 600, 21);
        ArrangeEdges(world);
        game.Purchased += world.Sync;
        foreach (var w in world.Workers)
        {
            w.Waiting = false;
            if (w.Porter) continue;
            var vein = world.Veins[2 * w.Index];
            vein.Age = MineWorld.EmergeTime;
            w.Position = new Vector2(w.Index == 0 ? world.WallInset : world.Width - world.WallInset,
                vein.Position.y - 0.66f * world.WorkerHeight);
            w.Swing = 0.999f;
        }
        var porter = world.Workers.Find(w => w.Porter);
        porter.Position = new Vector2(350, 4);
        world.PlaceGroundForTest(1, 350);
        world.PlaceGroundForTest(1, 380);
        world.Advance(0.025f);
        Check(world.Veins[0].Hp == game.OreHp(1) - game.Value(Talent.Pick, 1) &&
            world.Veins[2].Hp == game.OreHp(1) - game.Value(Talent.Pick, 2), "未按个人矿镐扣耐久");
        var reserved = porter.Reserved;
        Check(porter.Load == 1 && reserved?.Owner == porter && game.Equip(true, 0, 1), "未按双份运量预订");
        world.Advance(0.025f);
        Check(porter.Load == 1 && porter.Reserved == null && reserved.Owner == null && world.StockCount == 2,
            "降档后预订未释放或在手货物丢失");
    }

    /// <summary>同时给墙上矿工和带货搬运工发货，检查抛物线、车位锁定、缩放、到达提交和复工。</summary>
    private static void EquipmentPickup()
    {
        var save = new MineSaveBean { gold = 1000 };
        save.levels[(int)Talent.Pick] = 2;
        save.levels[(int)Talent.RestChance] = 6;
        var game = WithGloves(save, 2);
        Check(game.BuyEquipment(false, 2), "未购买测试矿镐");
        var world = new MineWorld(game, save, 1024, 600, 71);
        ArrangeEdges(world);
        game.Purchased += world.Sync;
        int commits = 0;
        game.Purchased += () => ++commits;
        long balance = game.Gold;
        var miner = world.Workers.Find(w => !w.Porter);
        var porter = world.Workers.Find(w => w.Porter);
        miner.Waiting = porter.Waiting = false;
        var vein = world.Veins[0];
        miner.Position = new Vector2(world.WallInset, vein.Position.y - 0.66f * world.WorkerHeight);
        porter.Position = new Vector2(320f, 4f);
        world.PlaceGroundForTest(1, 320f);
        world.PlaceGroundForTest(1, 350f);
        world.Advance(0.025f);
        var reserved = porter.Reserved;
        Check(vein.Owner == miner && miner.Swing > 0 && reserved?.Owner == porter && porter.Load == 1,
            "取装备前没有正在开采或带货补矿");
        Check(!world.RequestEquipment(new MineWorld.Worker(), GearSlot.Tool, 2) &&
            !world.RequestEquipment(miner, GearSlot.Tool, 3) && vein.Owner == miner &&
            world.RequestEquipment(miner, GearSlot.Tool, 2) && !world.RequestEquipment(miner, GearSlot.Tool, 2) &&
            world.RequestEquipment(porter, GearSlot.Tool, 1), "非法换装打断工作、重复发货或无法派送");
        var pick = miner.Delivery;
        var gloves = porter.Delivery;
        Check(pick.Position == new Vector2(world.CartX, 36f) && pick.Position == gloves.Position &&
            pick.TargetX != gloves.TargetX && pick.Slot == GearSlot.Tool && pick.Id == 2 && gloves.Id == 1 &&
            game.Available(false, 2) == 0 && game.Available(true, 2) == 0 && commits == 0,
            "发货未从当前车斗抛出、库存未预占或提前提交");
        Check(miner.Target == null && vein.Owner == null && miner.Swing == 0 && reserved.Owner == null &&
            porter.Reserved == null && porter.Load == 1 && world.StockCount == 2, "换装未释放原目标或丢失手持矿");
        float startY = miner.Position.y;
        world.Advance(0.25f);
        Vector2 mid = pick.Position;
        Check(miner.Pose == WorkerPose.WallDescend && miner.Position.y < startY &&
            startY - miner.Position.y < world.WorkerHeight * MineWorld.WallStride && vein.Hp == game.OreHp(1),
            "发货后侧挖矿工未收镐回墙或继续扣血");
        world.MoveCart(0f);
        Check(pick.Position == mid && mid.y > 36f && mid.x > pick.TargetX && !world.Pointer(mid, true),
            "空中装备跟车移动、没有弧顶或可当散矿回收");
        world.Resize(760, 560);
        world.SetSize(MineGame.MaxSize);
        world.Advance(0.35f);
        Check(pick.Flight == 1f && pick.Position.y == 2f + world.EquipmentSize * 0.5f &&
            miner.Pose == WorkerPose.WallDescend && porter.Pose == WorkerPose.Carry &&
            game.EquipmentLevel(false, 0) == 1 && game.EquipmentLevel(true, 0) == 2 && commits == 0,
            "落地后未沿原路线取装备、图标离地或提前换装");
        float landing = pick.TargetX;
        world.MoveCart((landing - 64f) / (world.Width - 128f));
        Check(Mathf.Abs(pick.Position.x - world.CartX) >= 84f && pick.Position.x <= world.Width - world.WallInset,
            "移车压住装备或避让后落点超出寻路范围");
        world.MoveCart(0f);
        Check(pick.TargetX == landing, "车身移开后未恢复装备落点");
        bool lifted = false;
        for (int frame = 0; frame < 600 && miner.Delivery != null; ++frame)
        {
            if (pick.Pickup > 0)
            {
                lifted = true;
                float floor = 2f + world.EquipmentSize * 0.5f;
                Check(pick.Pickup <= MineWorld.PickupGrasp ? pick.Position.y == floor : pick.Position.y > floor,
                    "装备抬升与俯身拾取动作不同步");
                Check(Mathf.Abs(miner.Position.x - pick.TargetX) < 0.01f && miner.Position.y == 4f &&
                    game.EquipmentLevel(false, 0) == 1, "未抵达装备就拾取或抬起途中已切换");
            }
            world.Advance(1f / 60f);
        }
        Check(lifted && miner.Delivery == null && porter.Delivery == null && commits == 2 && game.Gold == balance &&
            game.EquipmentLevel(false, 0) == 2 && game.EquipmentLevel(true, 0) == 1 && game.Available(true, 2) == 1 &&
            porter.Load == 1 && world.StockCount == 2, "装备未交接一次、未退还旧件或换装错误结算了矿石");
        world.Advance(0.05f);
        Check(miner.Target?.Owner == miner && porter.Pose == WorkerPose.Carry && porter.Facing == -1,
            "换装后未重新寻矿或按新车位返程");
        CheckCosmeticPickup(GearSlot.Hat);
        CheckCosmeticPickup(GearSlot.Suit);
    }

    /// <summary>打盹时预留唯一外观。长按、高处摔落和眩晕不丢装备，最强预设仅撤回工具。</summary>
    private static void CheckCosmeticPickup(GearSlot slot)
    {
        var save = new MineSaveBean { gold = 1000000 };
        save.levels[(int)Talent.Shop] = save.levels[(int)Talent.Pick] = 2;
        var game = new MineGame(save);
        Check(game.BuyCosmetic(slot, 1) && game.BuyEquipment(false, 2), "未购买测试外观和矿镐");
        var world = new MineWorld(game, save, 760, 560, 52);
        game.Purchased += world.Sync;
        var miner = world.Workers.Find(w => !w.Porter);
        var porter = world.Workers.Find(w => w.Porter);
        porter.Waiting = false;
        porter.Position = new Vector2(300f, 4f);
        porter.Pause = MineWorld.PauseKind.Rest;
        Check(world.RequestEquipment(porter, slot, 1) && !world.RequestEquipment(miner, slot, 1) &&
            game.AvailableCosmetics(slot, 1) == 0 && world.RequestEquipment(miner, GearSlot.Tool, 2), "跨职业重复预订外观或误锁工具");
        world.Advance(0.7f);
        Check(porter.Resting && porter.Delivery is { Flight: 1f } && porter.Delivery.Slot == slot &&
            game.WornStyle(slot, true, 0) == 0 &&
            miner.Entering && miner.Delivery != null, "换装打断出场或休息");
        var center = porter.Position + Vector2.up * (world.WorkerHeight * 0.5f);
        world.Press(center);
        world.Hold(center, MineWorld.DragHoldTime);
        world.Release(new Vector2(250f, 300f), 0.4f);
        world.Advance(0.9f);
        Check(porter.FallStunned && porter.Delivery != null && game.WornStyle(slot, true, 0) == 0,
            "摔晕提前装备或丢失地面外观");
        game.GmApply(GmPreset.MaxAll);
        Check(miner.Delivery == null && !game.HasReservation(false, 0) && game.Available(false, 2) == 1 &&
            porter.Delivery != null && game.HasReservation(true, 0), "预设未撤回工具或误撤外观");
        int capacity = game.EquipmentValue(true, 0);
        world.Advance(2f);
        Check(porter.Delivery == null && game.WornStyle(slot, true, 0) == 1 && game.WornStyle(slot, false, 0) == 0 &&
            game.EquipmentValue(true, 0) == capacity && !game.HasReservation(true, 0), "复工未取件、外观串人或影响运量");
        Check(world.RequestEquipment(porter, slot, 0) && game.AvailableCosmetics(slot, 1) == 0, "换回初始外观提前返还旧件");
        world.Advance(2f);
        Check(game.WornStyle(slot, true, 0) == 0 && game.AvailableCosmetics(slot, 1) == 1, "换回初始外观后未返还旧件");
    }

    /// <summary>给首名搬运工购买并穿戴手套，保留运输测试的初始余额。</summary>
    private static MineGame WithGloves(MineSaveBean save, int level)
    {
        save.levels[(int)Talent.Shop] = 2;
        save.levels[(int)Talent.Glove] = level;
        var game = new MineGame(save);
        save.gold += game.EquipmentCost(true, level);
        Check(game.BuyEquipment(true, level) && game.Equip(true, 0, level), "无法穿戴运输测试所需的手套");
        return game;
    }

    /// <summary>检查招募和分支限制、十级矿石与工具的成长、升级后的原员工任务和新员工出场。</summary>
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
        save.gold = long.MaxValue;
        Check(!game.Upgrade(Talent.Pick) && game.Gold == long.MaxValue, "前置未满足仍可购买");
        Check(game.MaxLevel(Talent.Ore) == 10 && game.MaxLevel(Talent.Pick) == 10 && game.MaxLevel(Talent.Glove) == 10,
            "矿石、矿镐和手套应各有十级");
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
                if (t == Talent.Ore)
                    Check(game.Value(t, level) == level && game.OreHp(level) > game.OreHp(level - 1) &&
                        game.OreValue(level) > game.OreValue(level - 1), $"{level} 级矿石的编号、耐久或售价异常");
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
    /// <summary>从旧档补齐各项研究，核对默认外观、员工研究前置、时间单位、招募价格与两个免休息终点。</summary>
    private static void PauseResearch()
    {
        foreach (var branch in new[] { Talent.RestChance, Talent.RestTime })
        {
            var save = new MineSaveBean { gold = 9000000, levels = new[] { 2, 2, 1, 2, 1, 1, 1, 2 } };
            var game = new MineGame(save);
            Check(save.levels.Length == Enum.GetValues(typeof(Talent)).Length && !game.ShopOpen && !game.SkinUnlocked &&
                game.Level(Talent.Outfit) == 1 && !game.Visible(Talent.Outfit, 2) &&
                game.Level(Talent.Drop) == 2 && game.StunSeconds == 5 &&
                game.Current(Talent.RestChance) == 50 && game.Current(Talent.RestTime) == 50 &&
                game.HireCost(false) == 70 && game.HireCost(true) == 60, "旧档迁移或成长分组错误");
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
                    if (branch == Talent.RestTime) miner.Pose = WorkerPose.WallReturn;
                    else miner.Pause = MineWorld.PauseKind.Rest;
                    var porter = world.Workers[1];
                    porter.Pause = MineWorld.PauseKind.Stun;
                    porter.PauseTime = 0.6f;
                }
                Check(game.Upgrade(Talent.Stun) && game.StunSeconds < stun && game.Upgrade(branch) &&
                    game.Current(branch) < value && game.NoBreaks == (level == 6), "员工研究数值或生效等级异常");
            }
            Check(world.Workers.TrueForAll(w => w.Pause == MineWorld.PauseKind.None && w.Pose != WorkerPose.WallReturn),
                "升级没有立即解除回墙、休息或眩晕");
            long gold = game.Gold;
            Check(game.StunSeconds == 0.5f && game.Current(branch) == 0 && game.Redundant(other) &&
                game.Cost(other) == 0 && !game.Upgrade(other) && game.Gold == gold &&
                new MineGame(save).NoBreaks, "满级减免或无效扣款检查失败");
        }
    }

    /// <summary>固定种子验证回墙、顶边悬挂与装货休息，核对休息时长和身体命中，只有点醒才触发感叹号。</summary>
    private static void RestAfterWork()
    {
        foreach (bool porter in new[] { false, true })
        {
            int rested = 0;
            for (int seed = 0; seed < 64; ++seed)
            {
                var save = new MineSaveBean();
                var game = new MineGame(save);
                var world = new MineWorld(game, save, 1024, 600, seed);
                if (porter) world.PlaceGroundForTest(2, 0.3f * world.Width);
                ArrangeEdges(world);
                world.Workers.RemoveAll(w => w.Porter != porter);
                var w = world.Workers[0];
                w.Waiting = false;
                if (porter) w.Position = new Vector2(world.Surface()[0].Position.x, 4);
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
                    Check(!w.Resting && w.Pose != WorkerPose.WallReturn && v.Hp == 1 && v.Owner == w, "未破矿就休息或释放目标");
                    w.Swing = 0.99f;
                }
                world.Advance(0.02f);
                Check(w.Reserved == null && w.Target == null && (porter ? w.Load == 1 && w.Cargo == 2 :
                    world.Chunks.Count == 1 && world.Veins.TrueForAll(v => v.Owner == null)), "完成工作后丢货或仍占用目标");
                bool wall = !porter && seed % 3 != 1;
                if (w.Pose == WorkerPose.WallReturn)
                {
                    Check(wall && !w.Resting && w.Phase == 0, "只有侧墙矿工休息前应收镐回墙");
                    world.Advance(MineWorld.ReturnToWallTime * 0.5f);
                    Check(!w.Resting && w.Target == null && Mathf.Abs(w.Phase - 0.5f) < 0.001f,
                        "回墙中提前打盹或接单");
                    world.Advance(MineWorld.ReturnToWallTime * 0.5f);
                    Check(w.Resting && w.Pose == WorkerPose.WallClimb && w.PauseTime < 0.001f,
                        "没有在贴墙后才开始休息");
                }
                if (!w.Resting) continue;
                ++rested;
                Vector2 p = w.Position;
                var click = p + Vector2.up * MineWorld.Body * 0.5f;
                // 等掉落物离开旧矿面再检查旧位置，避免命中空中矿块。
                world.Advance(4.95f);
                if (wall)
                {
                    Check(w.Pose == WorkerPose.WallClimb && w.Facing == seed % 3 - 1 && !world.Pointer(click, false),
                        $"种子 {seed} 休息者仍在原矿点或朝向错误，姿势 {w.Pose}，朝向 {w.Facing}");
                    click.x = w.Facing < 0 ? world.WorkerHeight * MineWorld.WallReach : world.Width - world.WorkerHeight * MineWorld.WallReach;
                }
                Check(w.Resting && w.Position == p && w.Load == (porter ? 1 : 0) && world.Pointer(click, false) &&
                    w.Resting && game.Gold == 0, "休息期间移位、丢货或悬停唤醒");
                bool tapped = rested % 2 == 0;
                if (tapped)
                {
                    var behind = world.Veins.Find(v => v.Contains(click));
                    int hp = behind?.Hp ?? 0;
                    Check(world.Pointer(click, true) && !w.Resting && world.Pointer(click, false) == (behind != null) &&
                        (behind?.Hp ?? 0) == hp, "点击未唤醒、命中未释放或同时敲到了身后矿脉");
                }
                else
                    world.Advance(0.06f);
                world.Advance(0.05f);
                Check(!w.Resting && (porter ? w.Load == 1 && w.Position != p : w.Target != null), "休息结束未复工");
                Check(w.WakeRevision == (tapped ? 1 : 0), tapped ? "点击唤醒应触发一次感叹号" : "休息到期误触发感叹号");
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
            }
            var game = new MineGame(save);
            var world = new MineWorld(game, save, 1280, 720, 211);
            if (fast) world.PlaceGroundForTest(1, 0.05f * world.Width);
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
                hit.CargoTiers.Add(2);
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

    #region 长按拖拽
    /// <summary>短按矿工只查看装备，点击旁边露出的矿面只敲一镐。长按打断蓄力，其他矿工可立即接手。</summary>
    private static void DragMiner()
    {
        var save = new MineSaveBean();
        var world = new MineWorld(new MineGame(save), save, 1024, 600, 212);
        ArrangeEdges(world);
        world.Workers.RemoveAll(w => w.Porter);
        var miner = world.Workers[0];
        var vein = world.Veins[0];
        vein.Age = MineWorld.EmergeTime;
        miner.Waiting = false;
        miner.Position = new Vector2(world.WallInset, vein.Position.y - 0.66f * world.WorkerHeight);
        miner.Swing = 0.75f;
        world.Advance(0.02f);
        var point = miner.Position + new Vector2(-0.36f, 0.52f) * world.WorkerHeight;
        int hp = vein.Hp;
        Check(miner.Pose == WorkerPose.WallMine && vein.Contains(point), "未对准矿面和侧挖矿工的重叠区");
        int opened = 0;
        world.WorkerInspected += (_, _) => ++opened;
        world.Press(point);
        world.Release(point, 0.1f);
        Check(!world.HasPress && opened == 1 && vein.Hp == hp && miner.Target == vein && vein.Owner == miner,
            "单击侧挖矿工未打开装备页、打断工作或敲到了身后矿脉");
        world.Press(vein.Position - Vector2.right * (world.OreInset * 0.5f));
        Check(!world.HasPress && opened == 1 && vein.Hp == hp - 1, "单击露出的矿面未只敲一镐");
        world.Press(point);
        world.Hold(point, MineWorld.DragHoldTime - 0.01f);
        Check(world.HasPress && vein.Owner == miner && miner.Swing > 0 && vein.Hp == hp - 1, "未达长按时间就打断或敲矿");
        world.Hold(point, MineWorld.DragHoldTime);
        world.Advance(0.5f);
        Check(miner.Pose == WorkerPose.Drag && miner.Target == null && miner.Swing == 0 &&
            vein.Owner == null && vein.Hp == hp - 1, "拖起后仍占矿、蓄力或造成伤害");
        var next = new MineWorld.Worker { Waiting = false, Position = new Vector2(world.WallInset, 4f) };
        world.Workers.Add(next);
        world.Advance(0.02f);
        Check(vein.Owner == next && next.Target == vein, "另一矿工无法接手已释放的矿脉");
        world.CancelPress();
        Check(!world.HasPress && miner.Pose == WorkerPose.Fall, "高处拖拽中断后仍悬空");
    }

    /// <summary>拖起时逐块保留原矿级，只有重新落稳的矿重计寿命。另在投掷前摇抓起，短按拾取工人身前的移动矿块。</summary>
    private static void DragPorter()
    {
        var save = new MineSaveBean();
        save.levels[(int)Talent.RestChance] = 6;
        var game = WithGloves(save, 5);
        var world = new MineWorld(game, save, 1024, 600, 213);
        world.Workers.Clear();
        world.PlaceGroundForTest(3, 390f);
        world.PlaceGroundForTest(8, 390f);
        world.PlaceGroundForTest(2, 420f);
        world.Advance(MineWorld.GroundLifetime - 5f);
        var porter = new MineWorld.Worker { Porter = true, Waiting = false, Position = new Vector2(390, 4) };
        world.Workers.Add(porter);
        world.Advance(0.05f);
        var reserved = porter.Reserved;
        Check(porter.Load == 2 && porter.CargoTiers[0] == 8 && porter.Cargo == 3 && reserved?.Owner == porter,
            "未按前景顺序拾取异级矿并预订第三块");
        Vector2 point = porter.Position + Vector2.up * (0.5f * world.WorkerHeight);
        world.Press(point);
        world.Hold(point + new Vector2(200, 50), MineWorld.DragHoldTime);
        Check(porter.Load == 0 && porter.Cargo == 0 && porter.Reserved == null && reserved.Owner == null &&
            world.StockCount == 3 && world.Airborne.Count == 2 && world.Airborne.Exists(c => c.Tier == 3) &&
            world.Airborne.Exists(c => c.Tier == 8) && world.Airborne.TrueForAll(c =>
                c.State == MineWorld.Travel.Falling && Mathf.Abs(c.Origin.x - point.x) < world.WorkerHeight),
            "拖起时货物未从原处掉落、库存变化或补货预订未解除");
        for (int i = 0; i < 60 && world.Airborne.Count > 0; ++i) world.Advance(1f / 30f);
        var next = new MineWorld.Worker { Porter = true, Waiting = false, Position = new Vector2(point.x, 4) };
        var available = world.FindAvailable(next);
        Check(world.Surface().Count == 3 && available != null && available != reserved, "其他搬运工无法领取掉落的矿");
        world.Advance(MineWorld.GroundLifetime - 0.15f);
        Check(porter.Pose == WorkerPose.Drag && world.ExpiredCount == 1 && world.Surface().Count == 2 &&
            world.Surface().Exists(c => c.Tier == 3) && world.Surface().Exists(c => c.Tier == 8) &&
            world.Surface().TrueForAll(c => !c.Fading && c.Owner == null && c != reserved),
            "预订矿寿命被重置、手持矿提前过期或拖拽中重新接单");
        world.Advance(MineWorld.FadeDuration + 0.2f);
        Check(world.ExpiredCount == 3 && world.StockCount == 0 && game.Gold == 0, "重新落稳的矿未按期消失或错误结算");

        world.MoveCart(0.5f);
        world.PlaceGroundForTest(2, world.CartX - 100f);
        point.x = world.Surface()[0].TargetX;
        world.Release(point, 70f);
        world.Advance(0.02f);
        Check(porter.Pose == WorkerPose.Throw && porter.Load == 1, "未进入投掷前摇");
        world.Press(point);
        world.Hold(point, MineWorld.DragHoldTime);
        Check(porter.Throw == 0 && porter.Load == 0 && world.Airborne.Count == 1, "拖起未打断投掷");
        var drop = world.Airborne[0];
        world.Release(new Vector2(drop.Origin.x, point.y), 0.4f);
        bool opened = false;
        world.WorkerInspected += (_, _) => opened = true;
        world.Press(drop.Origin);
        world.Advance(0.14f);
        Check(world.HasPress && drop.State == MineWorld.Travel.Falling &&
            !world.Pointer(drop.Origin, false), "短按待定时矿块未离开原命中区");
        world.Release(drop.Origin, 0.14f);
        Check(!opened && drop.State == MineWorld.Travel.Flying && game.Gold == 0, "短按移动矿块漏拾取或误打开工人装备页");
        world.Advance(1f);
        Check(world.StockCount == 0 && game.Gold == game.OreValue(2), "中断投掷后重复结算或漏收");
    }

    /// <summary>核对左键唤醒与查看装备互斥、长按拖起、两倍身高边界、摔晕恢复及矿工从墙脚归队。</summary>
    private static void ReleaseWorker()
    {
        foreach (float size in new[] { MineGame.MinSize, 1f, MineGame.MaxSize })
        foreach (bool porter in new[] { false, true })
        {
            var save = new MineSaveBean { sizeMultiplier = size };
            if (porter) save.levels[(int)Talent.Stun] = 6;
            var game = new MineGame(save);
            var world = new MineWorld(game, save, 1024, 600, 214);
            world.Workers.RemoveAll(w => w.Porter != porter);
            var w = world.Workers[0];
            w.Waiting = false;
            w.Position = new Vector2(300, 4);
            Vector2 point = w.Position + Vector2.up * (0.5f * world.WorkerHeight);
            Check(world.HitTest(point) && !world.HasPress, "悬停未命中工人或提前开始长按");
            w.Pause = MineWorld.PauseKind.Rest;
            int opened = 0;
            world.WorkerInspected += (worker, center) =>
            {
                Check(worker == w && Mathf.Abs(center.y - worker.Position.y - 0.5f * world.WorkerHeight) < 0.01f,
                    "查看了错误的员工或装备窗口未按身高定位");
                ++opened;
            };
            world.Press(point);
            world.CancelPress();
            Check(!world.HasPress && opened == 0 && w.Resting && w.WakeRevision == 0, "取消按压误唤醒或打开装备页");
            world.Press(point);
            w.Pause = MineWorld.PauseKind.None;
            world.Release(point, 0.1f);
            Check(opened == 0 && w.WakeRevision == 0, "按下后自然醒误开装备页或触发感叹号");
            w.Pause = MineWorld.PauseKind.Rest;
            world.Press(point);
            world.Release(point, 0.1f);
            Check(opened == 0 && !w.Resting && w.WakeRevision == 1, "短按应仅唤醒并触发一次感叹号");
            world.Press(point);
            Check(opened == 0, "按下时尚未判定短按就打开了装备页");
            world.Release(point, 0.1f);
            Check(opened == 1 && !world.HasPress && w.WakeRevision == 1, "再次单击未只打开一次本人装备页");
            world.Press(point);
            w.Pause = MineWorld.PauseKind.Rest;
            world.Release(point, 0.1f);
            Check(opened == 1 && !w.Resting && w.WakeRevision == 2, "短按期间开始打盹的工人应只被唤醒");
            Vector2 limit = Vector2.up * (2f * world.WorkerHeight);
            w.Pause = MineWorld.PauseKind.Rest;
            world.Press(point);
            world.Hold(point + limit + Vector2.up, MineWorld.DragHoldTime);
            Check(opened == 2, "开始拖动没有打开装备页");
            world.Release(point + limit, 0.5f);
            Check(opened == 2 && !w.Resting && w.WakeRevision == 2, "重复打开装备页或拖起触发感叹号");
            Check(!world.HasPress && !w.Stunned && w.Position == new Vector2(300, 4) && w.Pose == WorkerPose.Idle,
                $"倍率 {size} 松手时恰好两倍身高未直接落地");
            world.Press(point);
            world.Release(point + limit + new Vector2(80, 0.1f), MineWorld.DragHoldTime);
            Check(opened == 3, "同帧长按松开时未打开装备页");
            float start = w.Position.y;
            world.Advance(0.05f);
            Check(w.Pose == WorkerPose.Fall && w.Position.y < start && !w.Stunned && w.Target == null,
                "高处松手未下落、提前眩晕或接单");
            for (int i = 0; i < 120 && !w.Stunned; ++i) world.Advance(1f / 60f);
            var landed = new Vector2(380, 4);
            Check(w.FallStunned && w.Stunned && w.Position == landed && w.PauseTime < 0.02f, "触地位置或眩晕起点错误");
            var stunnedPoint = landed + Vector2.up * (0.5f * world.WorkerHeight);
            world.Press(stunnedPoint);
            world.Release(stunnedPoint, 0.1f);
            Check(opened == 4 && w.Stunned && w.WakeRevision == 2, "查看眩晕工人失败或提前唤醒");
            world.Press(stunnedPoint);
            world.Hold(stunnedPoint, MineWorld.DragHoldTime);
            world.Advance(game.StunSeconds - w.PauseTime - 0.05f);
            Check(!world.HasPress && opened == 4 && w.Stunned && w.Position == landed && w.Target == null,
                "眩晕时可拖拽、长按误开装备页或提前复工");
            world.Advance(0.1f);
            Check(!w.Stunned && w.Position != landed, "落地眩晕没有按防砸研究时长恢复");
            if (porter) continue;
            foreach (int side in new[] { -1, 1 })
            {
                world.Press(w.Position + Vector2.up * (0.5f * world.WorkerHeight));
                world.Release(new Vector2(side < 0 ? 0 : world.Width, point.y), MineWorld.DragHoldTime);
                float x = w.Position.x;
                world.Advance(0.02f);
                Check(w.Position.y == 4f && Mathf.Abs((x - w.Position.x) * side - game.Current(Talent.Speed) * 0.02f) < 0.001f,
                    $"倍率 {size} 在 {side} 侧贴边放下矿工后未按移速沿地面走回");
            }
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
        var save = new MineSaveBean { porters = 2 };
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1024, 600, 41);
        world.PlaceGroundForTest(1, (overlap ? 0.45f : 0.15f) * world.Width);
        world.PlaceGroundForTest(2, 0.45f * world.Width);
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
        float timeout = (world.Width + 1366f) / game.Current(Talent.Speed) + MineGame.Seconds(game.Current(Talent.RestTime)) + 1f;
        for (int frame = 0; frame < 30 * timeout && game.Gold <= picked; ++frame)
        {
            world.Advance(1f / 30f);
            Check(carrier.Position.y == 4f && other.Position.y == 4f, "搬运工起身后离开底边");
            if (!carried && carrier.Load > 0)
            {
                Check(carrier.Load == 1 && carrier.Cargo == cargo.Tier && carrier.Pose == WorkerPose.Carry &&
                    game.Gold == picked, "手动入账或搬运状态异常");
                world.Resize(1366, 768);
                VerifyRestart(world, game, save, cargo.Tier, 1);
                carried = true;
            }
            var flight = world.Airborne.Find(c => c.Tier == cargo.Tier && c.State == MineWorld.Travel.Flying);
            if (thrown || flight == null) continue;
            Check(carrier.Load == 0 && game.Gold == picked && !world.Pointer(flight.Position, true), "投掷中重复拾取或提前结算");
            VerifyRestart(world, game, save, cargo.Tier, 1);
            thrown = true;
        }
        Check(carried && thrown && game.Gold == picked + game.OreValue(cargo.Tier), "抛入矿车后金额不符");
        Check(world.StockCount == 0, "入账后库存未清空");
    }

    /// <summary>核对按车距补货、混级运输和同批入账，车斗不足七块时填空，满载后原位替换最早的矿块。</summary>
    private static void FillGloves()
    {
        var save = new MineSaveBean();
        save.levels[(int)Talent.RestChance] = 6;
        var game = WithGloves(save, 5);
        var world = new MineWorld(game, save, 1024, 600, 23);
        foreach (float x in new[] { 410f, 412.4f, 433f, 433f, 455.6f }) world.PlaceGroundForTest(3, x);
        world.Workers.RemoveAll(w => !w.Porter);
        var carrier = world.Workers.Find(w => w.Porter);
        WaitForCrew(world);
        float timeout = world.Width / game.Current(Talent.Speed) + 1f;
        for (int i = 0; i < 30 * timeout && carrier.Load < 5; ++i) world.Advance(1f / 30f);
        Check(carrier.Load == 5 && world.Chunks.Count == 0 && game.Gold == 0, "五级手套应能一趟收完五块散矿");
        VerifyRestart(world, game, save, 3, 5);
        world.PlaceGroundForTest(1, 200f);
        Check(world.Pointer(world.Surface()[0].Position, true), "未拾取手动回抛的矿块");
        world.Advance(world.Airborne[0].Duration * 0.9f);
        Check(world.CartTiers.SequenceEqual(new int[7]), "手持或回抛途中的矿块提前出现在车斗");
        world.Advance(0.1f);
        Check(world.CartTiers.SequenceEqual(new[] { 1, 0, 0, 0, 0, 0, 0 }), "手动抵达的矿块未单独显示");

        int receipts = 0;
        world.Collected += (_, _) => ++receipts;
        world.Advance(timeout);
        Check(receipts == 1 && game.Gold == game.OreValue(1) + 5 * game.OreValue(3) &&
            world.CartTiers.SequenceEqual(new[] { 1, 3, 3, 3, 3, 3, 0 }), "同批五块应合并入账一次并填入空位，保留首块位置");

        // 五级矿先抵达并填满末位，四级和二级同时抵达，依次替换第一、二块。
        foreach (var (tier, x) in new[] { (4, 200f), (5, 204f), (2, 200f) })
        {
            world.PlaceGroundForTest(tier, x);
            Check(world.Pointer(world.Surface()[0].Position, true), $"未拾取 {tier} 级矿");
        }
        world.Advance(world.Airborne[1].Duration - 0.01f);
        world.Advance(1f / 30f);
        Check(receipts == 2 && world.CartTiers.SequenceEqual(new[] { 4, 2, 3, 3, 3, 3, 5 }),
            "同批抵达应先填空位，再按先入先出原位替换");
        VerifyRestart(world, game, save, 3, 0);
        CheckFullGloves();
        CheckMixedCargo();
        CheckCartDistance();
        CheckPorterSearch();
    }

    /// <summary>一趟运十块同级矿，超过七个展示位的货物仍应全额且仅结算一次。</summary>
    private static void CheckFullGloves()
    {
        var save = new MineSaveBean();
        save.levels[(int)Talent.RestChance] = 6;
        var game = WithGloves(save, 10);
        var world = new MineWorld(game, save, 1024, 600, 25);
        world.Workers.RemoveAll(w => !w.Porter);
        var carrier = world.Workers[0];
        carrier.Waiting = false;
        carrier.Position = new Vector2(400f, 4f);
        for (int i = 0; i < 10; ++i) world.PlaceGroundForTest(10, 400f);
        world.Advance(0.5f);
        Check(carrier.Load == 10 && carrier.Cargo == 10 && world.Chunks.Count == 0 && game.Gold == 0,
            "十级手套未能一趟装满十块同级矿或提前结算");
        int receipts = 0;
        world.Collected += (_, _) => ++receipts;
        world.Advance(world.Width / game.Current(Talent.Speed) + 1f);
        Check(receipts == 1 && world.StockCount == 0 && game.Gold == 10L * game.OreValue(10) &&
            world.CartTiers.SequenceEqual(new[] { 10, 10, 10, 10, 10, 10, 10 }), "十块矿同时入车时金额或车斗显示错误");
    }

    /// <summary>连续补取较远的异级矿，达到手套上限后不再预订，按每块原矿级入车结算。</summary>
    private static void CheckMixedCargo()
    {
        var save = new MineSaveBean();
        save.levels[(int)Talent.RestChance] = 6;
        var game = WithGloves(save, 3);
        var world = new MineWorld(game, save, 1024, 600, 26);
        world.Workers.RemoveAll(w => !w.Porter);
        var porter = world.Workers[0];
        porter.Waiting = false;
        porter.Position = new Vector2(400f, 4f);
        world.PlaceGroundForTest(2, 400f);
        world.PlaceGroundForTest(9, 300f);
        world.PlaceGroundForTest(4, 225f);
        world.PlaceGroundForTest(2, 185f);
        world.Advance(0.02f);
        Check(porter.Cargo == 2 && porter.Reserved?.Tier == 9 && porter.Reserved.Owner == porter,
            "未优先预订比车更近、相距百像素的异级矿");
        float timeout = world.Width / game.Current(Talent.Speed) + 1f;
        for (int i = 0; i < 30 * timeout && porter.Load < 3; ++i) world.Advance(1f / 30f);
        Check(porter.Load == 3 && porter.CargoTiers[0] == 2 && porter.CargoTiers[1] == 9 && porter.Cargo == 4 &&
            porter.Reserved == null && world.Surface().Count == 1 && world.Surface()[0].Owner == null,
            "未连续拾取异级矿、显示的矿级不符或满载后仍预订第四块");
        int receipts = 0;
        world.Collected += (_, _) => ++receipts;
        for (int i = 0; i < 30 * timeout && world.Airborne.Count == 0; ++i) world.Advance(1f / 30f);
        Check(porter.Load == 0 && porter.Cargo == 0 && world.Airborne.Count == 3 && world.StockCount == 4 &&
            game.Gold == 0, "异级矿未同批离手、提前入账或超出手套容量");
        world.Advance(1f);
        Check(receipts == 1 && world.StockCount == 1 && game.Gold == game.OreValue(2) + game.OreValue(9) + game.OreValue(4) &&
            world.CartTiers.SequenceEqual(new[] { 2, 9, 4, 0, 0, 0, 0 }), "混级矿入车顺序或逐块计价错误");
    }

    /// <summary>空手可以跨车距取矿，带货时只补离自己比车更近的矿，移车后应释放不再合格的预订。</summary>
    private static void CheckCartDistance()
    {
        var save = new MineSaveBean();
        var game = WithGloves(save, 2);
        var world = new MineWorld(game, save, 1024, 600, 27);
        world.Workers.RemoveAll(w => !w.Porter);
        var porter = world.Workers[0];
        porter.Waiting = false;
        world.PlaceGroundForTest(1, 428f);
        var target = world.Surface()[0];
        float middle = (target.TargetX + world.CartX) * 0.5f;
        porter.Position = new Vector2(middle + 0.25f, 4f);
        Check(world.FindAvailable(porter) == target, "空手寻矿被车距限制");
        porter.CargoTiers.Add(1);
        Check(world.FindAvailable(porter) == null, "带货时不应预订比车更远的矿");
        porter.Position.x = middle;
        Check(world.FindAvailable(porter) == null, "矿和车等距时应返程");
        porter.Position.x -= 0.25f;
        world.Advance(0.02f);
        Check(porter.Reserved == target && target.Owner == porter && porter.Facing == -1, "矿比车略近时未补货");
        world.MoveCart(0.875f);
        world.Advance(0.02f);
        Check(porter.Reserved == null && target.Owner == null && porter.Load == 1 && porter.Facing == 1,
            "移车后未解除超出车距的补货预订并带货返程");
    }

    /// <summary>分区寻矿必须和全前景倒序扫描选中同一个对象，包括同位、跨列等距与手捡释放。</summary>
    private static void CheckPorterSearch()
    {
        var save = new MineSaveBean();
        var world = new MineWorld(WithGloves(save, 2), save, 1024, 600, 74);
        var random = new System.Random(74);
        for (int i = 0; i < 600; ++i) world.PlaceGroundForTest(random.Next(1, 6), random.Next(30, 401));
        foreach (float x in new[] { 470f, 554f, 554f }) world.PlaceGroundForTest(2, x);
        var porter = new MineWorld.Worker { Porter = true, Position = new Vector2(512f, 4f) };
        var visible = world.Surface();
        var front = visible[visible.Count - 1];
        Check(world.FindAvailable(porter) == front, "跨列等距时未优先取右列最前的矿块");
        porter.CargoTiers.Add(1);
        Check(world.FindAvailable(porter) == front, "异级补货未沿用跨列等距的前景顺序");
        porter.Position.x += 0.25f;
        var other = new MineWorld.Worker { Porter = true, Reserved = front };
        front.Owner = other;
        Check(world.FindAvailable(porter) == visible[visible.Count - 2], "预订后未改取同位的下一块");
        front.Owner = null;
        other.Reserved = null;
        Check(world.FindAvailable(porter) == front, "释放预订后未立即恢复可选状态");
        Check(world.Pointer(front.Position, true) && world.FindAvailable(porter) != front, "手动拾取后仍选中了回抛中的矿块");

        foreach (float size in new[] { 0.5f, 1.5f, 1f })
        {
            world.SetSize(size);
            world.Resize(size == 1.5f ? 1920 : 1024, 600);
            foreach (float cart in new[] { 0.2f, 0.201f, 0f, 1f, 0.5f })
            {
                world.MoveCart(cart);
                for (int i = 0; i < 128; ++i)
                {
                    porter.Position.x = i == 0 ? world.CartX : (float)random.NextDouble() * world.Width;
                    porter.CargoTiers.Clear();
                    if (i % 2 == 1) porter.CargoTiers.Add(random.Next(1, 11));
                    var actual = world.FindAvailable(porter);
                    MineWorld.Chunk expected = null;
                    float nearest = porter.Load == 0 ? float.MaxValue : Mathf.Abs(porter.Position.x - world.CartX);
                    visible = world.Surface();
                    for (int j = visible.Count - 1; j >= 0; --j)
                    {
                        var c = visible[j];
                        if (c.Fading || c.Owner != null) continue;
                        float distance = Mathf.Abs(porter.Position.x - c.TargetX);
                        if (distance >= nearest) continue;
                        nearest = distance;
                        expected = c;
                    }
                    Check(actual == expected, $"分区寻矿与全量扫描不符，倍率 {size}，车位 {cart}，样本 {i}");
                }
            }
        }
    }

    /// <summary>取走两块互相遮叠的矿后再移车，检查追车和货物离手后的入账位置。</summary>
    private static void MoveBase()
    {
        var save = new MineSaveBean { cartPosition = 0f };
        save.levels[(int)Talent.RestTime] = 6;
        var game = WithGloves(save, 2);
        var world = new MineWorld(game, save, 1024, 600, 47);
        world.PlaceGroundForTest(2, 0.35f * world.Width);
        world.PlaceGroundForTest(2, 0.36f * world.Width);
        world.Workers.RemoveAll(w => !w.Porter);
        var porter = world.Workers[0];
        WaitForCrew(world);
        Check(world.CartX == 64f && porter.Position.x > world.CartX, "左侧基地未生效");
        Check(world.Chunks.Count == 2 && Mathf.Abs(world.Chunks[0].Position.x - world.Chunks[1].Position.x) < world.ChunkWidth,
            "搬运前相邻矿块发生避让");
        float timeout = world.Width / game.Current(Talent.Speed) + 1f;
        for (int i = 0; i < 30 * timeout && porter.Throw <= 0f; ++i) world.Advance(1f / 30f);
        Check(porter.Throw > 0f && porter.Load == 2 && porter.Facing == -1, "搬运工没有面朝左侧车斗");
        world.MoveCart(2f);
        world.Advance(0.1f);
        Check(world.CartX == 960f && porter.Throw == 0 && porter.Facing == 1 && porter.Load == 2, "矿车移远后未中止前摇并追车");
        for (int i = 0; i < 30 * timeout && world.Airborne.Count == 0; ++i) world.Advance(1f / 30f);
        Check(world.Airborne.Count == 2 && game.Gold == 0, "手中两块矿应分开投掷");
        world.MoveCart(0.25f);
        VerifyRestart(world, game, save, 2, 2);
        float soldAt = -1;
        world.Collected += (position, _) => soldAt = position.x;
        world.Advance(1f);
        Check(soldAt == world.CartX && game.Gold == 2 * game.OreValue(2), "车斗移动后入账位置或金额不符");
        world.Resize(1280, 720);
        Check(world.CartX == 352f && world.CartPosition == 0.25f, "基地位置未正确归一化");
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

    /// <summary>反复缩放密集库存，只有回抛抵达产生收益。整批过期时只能预订新矿，并保留它的真实位置。</summary>
    private static void DenseStock()
    {
        var save = new MineSaveBean();
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1024, 600, 49);
        const int total = 12000;
        for (int i = 0; i < total; ++i) world.PlaceGroundForTest(1, 40f + i * 17 % 720);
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
        VerifyRestart(world, game, save, 1, total);
        Check(game.Gold == 0 && world.Airborne.Count == 1, "密集库存回抛提前入账");
        world.Advance(1f);
        Check(world.StockCount == total - 1 && CountStock(world, 1) == total - 1 && game.Gold == game.OreValue(1),
            "密集库存入账后矿块总量不符");
        world.Advance(59.5f);
        world.PlaceGroundForTest(2, 820f);
        var porter = new MineWorld.Worker { Porter = true, Position = spot };
        Check(world.Surface().Count > 12 && world.HasFadingGround && world.StockCount == total &&
            world.FindAvailable(porter)?.Tier == 2, "密集分区寻矿未跳过脚下淡出块");
        world.Advance(0.5f);
        Check(world.StockCount == 1 && world.ExpiredCount == total - 1 && CountStock(world, 2) == 1 &&
            world.Chunks.Count == 1 && Mathf.Abs(world.Chunks[0].Position.x - 820f) < 0.01f &&
            game.Gold == game.OreValue(1), "批量过期误删新矿、遗漏背层或多次发钱");
    }

    /// <summary>同位异级矿按层级堆放。移车后保留被盖住的预订，缩放与逐块拾取保持原层级。</summary>
    private static void CompactStock()
    {
        const int left = 9000, total = left + 20;
        var save = new MineSaveBean { cartPosition = 0.5f };
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 760, 560, 50);
        for (int i = 0; i < total; ++i) world.PlaceGroundForTest(i % 5 + 1, i < left ? 290f : 468f);
        var visible = world.Surface();
        Check(visible.Count == 24 && world.Chunks.Count == 24 && world.StockCount == total, "前景截断或隐藏库存仍占用完整对象");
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
        Check(front.Landing.Items.Count == total && world.Surface().Count == 24 && world.Surface()[11] == front &&
            front.Landing.Items[front.Slot].Active == front && front.Owner == porter, "改变尺寸后前景或预订错位");
        for (int i = 0; i < total; ++i)
        {
            var item = front.Landing.Items[i];
            float lane = (i < left ? 290f : 468f - 168f) / (world.Width - 168f);
            Check(item.Tier == i % 5 + 1 && Mathf.Approximately(item.Lane, lane),
                $"第 {i} 块矿的层级、矿级或位置发生变化");
        }

        var other = new MineWorld(new MineGame(save), save, 760, 560, 51);
        for (int i = 0; i < total; ++i) other.PlaceGroundForTest(i % 5 + 1, i < left ? 290f : 468f);
        other.Workers.RemoveAll(w => !w.Porter);
        WaitForCrew(other);
        var carrier = other.Workers[0];
        var target = other.Surface()[11];
        other.MoveCart(1f);
        Check(carrier.Reserved == target && !other.Surface().Contains(target) && target.Owner == carrier,
            "接单后拖车隐藏目标时丢失预订");
        float timeout = other.Width / game.Current(Talent.Speed) + 1f;
        for (int frame = 0; frame < 60 * timeout && carrier.Load == 0; ++frame) other.Advance(1f / 60f);
        Check(carrier.Load == 1 && carrier.Cargo == target.Tier && carrier.Reserved == null && target.Owner == null &&
            !other.Chunks.Contains(target) && other.StockCount == total, "搬运工未能取走被盖住的原预订矿");

        Check(world.Pointer(front.Position, true) && world.Airborne[0] == front && porter.Reserved == null &&
            front.Owner == null && world.StockCount == total && world.Surface()[11].Tier == 4 &&
            world.Surface()[0].Tier == (left - 13) % 5 + 1, "取走预订矿块后背层没有按原顺序补位");
        world.Workers.Clear();
        world.Advance(1f);
        Check(world.StockCount == total - 1 && world.Surface()[0].Landing.Items.Count == total - 1 && game.Gold == game.OreValue(5),
            "紧凑库存回抛结算未准确减少一块");
    }

    /// <summary>独立清点局内地面、在途和手持矿，覆盖每个非空分区中的全部背层记录。</summary>
    private static long CountStock(MineWorld world, int tier)
    {
        long count = 0;
        var seen = new HashSet<MineWorld.Column>();
        foreach (var c in world.Surface())
        {
            if (!seen.Add(c.Landing)) continue;
            foreach (var item in c.Landing.Items)
            {
                Check(item.Tier == tier && item.Lane >= 0f && item.Lane <= 1f, "地面库存等级或落点异常");
                ++count;
            }
        }
        foreach (var c in world.Airborne)
        {
            Check(c.Tier == tier && c.TargetX >= 0f && c.TargetX <= world.Width, "空中库存等级或位置异常");
            ++count;
        }
        foreach (var w in world.Workers)
        {
            if (w.Load == 0) continue;
            Check(w.Position.x >= 0f && w.Position.x <= world.Width, "搬运工位置越界");
            foreach (int cargoTier in w.CargoTiers)
            {
                Check(cargoTier == tier, "手持库存矿级异常");
                ++count;
            }
        }
        return count;
    }

    /// <summary>同一进度重新进场，车斗和未售库存清空，不补钱，原局仍可正常结算。</summary>
    private static void VerifyRestart(MineWorld world, MineGame game, MineSaveBean save, int tier, int count)
    {
        long balance = game.Gold;
        Check(world.StockCount == count && CountStock(world, tier) == count, "重开前局内库存异常");
        var next = new MineGame(save);
        var reopened = new MineWorld(next, save, 960, 540, 43);
        Check(reopened.CartTiers.SequenceEqual(new int[7]), "重开后车斗残留上一局的矿石");
        Check(reopened.StockCount == 0 && reopened.Chunks.Count == 0 && reopened.Surface().Count == 0 &&
            reopened.Airborne.Count == 0 && next.Gold == balance, "重开后残留未售矿或补发金币");
        Check(reopened.CartPosition == save.cartPosition && reopened.SizeMultiplier == game.SizeMultiplier,
            "读档后基地位置或矿场倍率偏移");
        Check(reopened.Workers.Count == game.Miners + game.Porters &&
            reopened.Workers.TrueForAll(w => w.Waiting && w.Load == 0 && w.Cargo == 0 && w.Reserved == null),
            "读档后员工未全部空手重新排队");
        Check(world.StockCount == count && game.Gold == balance, "另一矿场影响了原局库存或余额");
    }

    /// <summary>固定种子模拟满级挂机，交替缩放，每分钟独立核对挖出量、库存、过期清除和已售金额。</summary>
    private static (long produced, long expired) IdleHour()
    {
        var save = new MineSaveBean { miners = 10, porters = 10 };
        Array.Fill(save.levels, 99);
        var game = new MineGame(save);
        game.GmApply(GmPreset.MaxAll);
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
            long unsold = CountStock(world, tier);
            long price = game.OreValue(tier);
            Check(world.StockCount == unsold && collected % price == 0 &&
                produced == unsold + world.ExpiredCount + collected / price,
                $"挂机第 {minute} 分钟产出 {produced}，库存 {unsold}，过期 {world.ExpiredCount}，入账 {collected}，单价 {price}，总量不守恒");
        }
        return (produced, world.ExpiredCount);
    }

    #endregion
}
