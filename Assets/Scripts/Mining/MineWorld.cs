using System;
using System.Buffers;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]
#endif

/// <summary>以屏幕左下角为原点的矿场模拟。场景对象只负责显示，点击和自动作业共用结算规则。</summary>
internal sealed partial class MineWorld
{
    #region 矿点与掉落物
    // 设置的 100% 保留原始美术尺寸的 4/5。倍率归各个矿场，矿车、菜单和每秒行进距离保持原单位。
    internal const float ArtScale = 4f / 5f;
    internal const float Body = 62f * ArtScale;
    internal const float VeinWidth = 52f * ArtScale;
    internal const float Inset = 22f * ArtScale;
    internal const float ChunkSize = 24f * ArtScale;
    internal const float EmergeTime = 0.30f;
    private const float EmergePeak = 1.12f;
    internal const float Wall = Inset + Body * 0.62f;
    internal const float Ceiling = Inset + Body * 1.33f;
    private const float Floor = 4f;
    private const float Gravity = 1780f;
    internal const float Ground = 2f + ChunkSize * 0.5f;
    private const float TossDuration = 0.42f;
    private const float FirstBounce = 0.2f;
    internal const float SettleTime = FirstBounce * 1.5f;
    internal const float GroundLifetime = 60f;
    internal const float FadeDuration = 1f;
    private const float CartGap = 84f;
    private const int VisibleDepth = 12;
    private readonly List<Column> columns = new();
    private readonly Stack<Column> spareColumns = new();
    private readonly List<Chunk> surface = new();
    private List<Chunk> spareFront = new();
    private int surfaceRevision = -1;
    private double groundTime;
    private double nextGroundChange = double.PositiveInfinity;
    private int placedCount;
    private readonly MineGame game;
    private readonly System.Random random;
    private readonly List<Vein> animatedVeins = new();
    internal readonly List<Vein> Veins = new List<Vein>();
    // 只为前景、已预订和在途矿块保留完整对象。库存总数见 StockCount。
    internal readonly List<Chunk> Chunks = new List<Chunk>();
    internal readonly List<Chunk> Airborne = new();
    internal readonly List<Worker> Workers = new List<Worker>();
    internal event Action<Vector2, bool> Hit;
    internal event Action<Vector2, long> Collected;
    internal event Action WorkerLaunched;
    internal float Width, Height;

    /// <summary>当前矿场的尺寸倍率，切屏时保留。</summary>
    internal float SizeMultiplier { get; private set; }
    /// <summary>把原始美术单位换算为当前逻辑像素。</summary>
    internal float Scale => ArtScale * SizeMultiplier;
    /// <summary>工人脚底到头顶的基准高度，装备按模型根节点同步缩放。</summary>
    internal float WorkerHeight => Body * SizeMultiplier;
    /// <summary>贴边矿脉的中心距边缘的距离。</summary>
    internal float OreInset => Inset * SizeMultiplier;
    /// <summary>矿脉的横向显示和点击宽度。</summary>
    internal float OreWidth => VeinWidth * SizeMultiplier;
    /// <summary>单块矿的边长，也用作地面可见性分区的宽度。</summary>
    internal float ChunkWidth => ChunkSize * SizeMultiplier;
    /// <summary>地面矿块距屏幕边缘保留两像素空隙。</summary>
    private float ChunkMargin => 2f + ChunkWidth * 0.5f;
    /// <summary>落稳时的矿块中心高度。</summary>
    internal float GroundY => ChunkMargin;
    /// <summary>侧攀脚底基准到墙面的距离。</summary>
    internal float WallInset => Wall * SizeMultiplier;
    /// <summary>矿块点击半径覆盖旋转时的外轮廓。</summary>
    private float PickupRadius => 17f * Scale;
    /// <summary>扣除矿车通道后的连续地面长度，拖车不改变此长度。</summary>
    private float FreeWidth => Width - 2f * CartGap;

    /// <summary>把屏幕横坐标投影到连续地面，车位内的点投影到通道分界处。</summary>
    private float CompactX(float x) => x - Mathf.Clamp(x - (CartX - CartGap), 0f, 2f * CartGap);

    /// <summary>按当前车位展开通道，矿块只有在车位跨过自身时才会移动。</summary>
    private float GroundX(float x) => x > CartX - CartGap ? x + 2f * CartGap : x;

    /// <summary>矿车在可拖动区间内的相对位置，0 靠左，1 靠右。</summary>
    internal float CartPosition { get; private set; }

    /// <summary>画布坐标系中的矿车中心，仅拖车和切屏时重新换算。</summary>
    internal float CartX { get; private set; } = 64f;

    /// <summary>将当前车位或员工离车时的车位换算到当前画布。</summary>
    private float CartAt(float normalized) => Mathf.Lerp(64f, Width - 64f, normalized);

    /// <summary>手动回收与搬运投递共用的入账位置。</summary>
    private Vector2 Basket => new Vector2(CartX, 36f);

    private const int CartCapacity = 7;
    private readonly int[] cartTiers = new int[CartCapacity];
    private readonly List<(float arrival, int airborneIndex, int tier)> cartArrivals = new(CartCapacity);
    private int nextCartSlot;

    /// <summary>按车斗固定位置展示本局最近入车的七块矿，空位为零。已结算的矿不再计入库存。</summary>
    internal ReadOnlySpan<int> CartTiers => cartTiers;

    /// <summary>前景结构变化或可见矿块开始淡出时通知显示层重新采样。</summary>
    internal int GroundRevision { get; private set; }

    /// <summary>车位、画布或倍率变化时，使显示层缓存的地面几何失效。</summary>
    internal int GroundLayoutRevision { get; private set; }

    /// <summary>最近一次合并的地面前景是否有需要更新透明度的矿块。</summary>
    internal bool HasFadingGround { get; private set; }

    /// <summary>贴边矿点的外观或位置变化时才通知显示层，包含动画结束时的复位。</summary>
    internal int VeinRevision { get; private set; }

    /// <summary>仅统计本局的地面、空中和手持矿块，包含被遮住的地面记录。</summary>
    internal long StockCount
    {
        get
        {
            long total = placedCount;
            foreach (var worker in Workers) total += worker.Load;
            return total;
        }
    }

    internal sealed class Vein
    {
        internal readonly MineWorld World;
        internal int Side, Tier, Hp;
        internal float Along, Flash, Age;
        internal bool Animating;
        internal Vector2 Position;
        internal Worker Owner;

        /// <summary>随所属矿场读取尺寸，保留矿级、耐久与冒出进度。</summary>
        internal Vein(MineWorld world) => World = world;

        /// <summary>从所属边界指向屏幕内部的方向。</summary>
        internal Vector2 Inward => Side == 0 ? Vector2.down : Vector2.left * Side;

        /// <summary>从边缘探出，略微伸长再回落。受击时沿原方向缩回少许。</summary>
        internal float Depth
        {
            get
            {
                float depth = 2f * World.OreInset - Flash * 24f * World.Scale;
                if (Age >= EmergeTime) return depth;
                float t = Age / EmergeTime;
                float rise = t < 0.65f
                    ? Mathf.SmoothStep(0, EmergePeak, t / 0.65f)
                    : Mathf.SmoothStep(EmergePeak, 1, (t - 0.65f) / 0.35f);
                return depth * rise;
            }
        }

        /// <summary>可见部分的中心，供火花和掉落使用。寻路始终使用最终锚点。</summary>
        internal Vector2 VisibleCenter => Position + Inward * (Depth * 0.5f - World.OreInset);

        /// <summary>先排除超出横向宽度的点，再按实际探出长度判定桌面穿透。</summary>
        internal bool Contains(Vector2 point)
        {
            if (Age <= 0) return false;
            var offset = point - Position;
            float lateral = Side == 0 ? offset.x : offset.y;
            if (Mathf.Abs(lateral) > World.OreWidth * 0.5f) return false;
            float distance = World.OreInset + Vector2.Dot(offset, Inward);
            return distance >= -0.0001f && distance <= Depth + 0.0001f;
        }
    }

    internal enum Travel { Falling, Resting, Flying, Bouncing }

    /// <summary>地面矿独立保留落点、矿级和淡出起点，隐藏且无人预订时释放运动和交互对象。</summary>
    internal struct GroundItem
    {
        internal float Lane;
        internal int Tier;
        internal double FadeAt;
        internal Chunk Active;
    }

    /// <summary>按地面区间保存由后至前的散矿记录和下落计数，区间不决定实际落点。</summary>
    internal sealed class Column
    {
        internal readonly MineWorld World;
        internal readonly List<GroundItem> Items = new();
        internal List<Chunk> Front = new();
        internal double NextChange = double.PositiveInfinity;
        // 寻矿可先刷新列，待 Surface 合并后才清除待写标记。
        internal bool Dirty = true;
        internal bool FrontChanged, HasFading;
        internal int PublishedCount;
        internal int Incoming;

        /// <summary>所有落点共享本局的地面高度和尺寸倍率。</summary>
        internal Column(MineWorld world) => World = world;
    }

    internal sealed class Chunk
    {
        internal Travel State;
        internal Vector2 Current, Origin;
        internal float Time, Duration, Arc;
        internal float Lane, GroundOffset;
        internal int Tier, Index, Slot;
        internal bool InFront;
        internal Column Landing;
        internal Worker Owner;
        internal double FadeUntil;

        /// <summary>淡出首帧即禁止拾取，不能用尚为 1 的透明度判断。</summary>
        internal bool Fading => FadeUntil > 0;

        /// <summary>从当前模拟时间求线性透明度，空中和受预订保护的矿块始终不透明。</summary>
        internal float Opacity => Fading ? Mathf.Clamp01((float)((FadeUntil - Landing.World.groundTime) / FadeDuration)) : 1f;

        /// <summary>按实时车位展开落点。已离开分区的回抛矿块沿用起抛横坐标。</summary>
        internal float TargetX => Landing == null ? Origin.x : Landing.World.GroundX(GroundOffset);

        /// <summary>在原落点弹跳，两跳的时长固定，高度与矿块同步缩放。</summary>
        internal Vector2 Position => State switch
        {
            Travel.Resting => new Vector2(TargetX, Landing.World.GroundY),
            Travel.Bouncing => new Vector2(TargetX, Landing.World.GroundY +
                Landing.World.SizeMultiplier * BounceHeight(Time - Duration)),
            _ => Current
        };

        /// <summary>第二跳速度减半，默认倍率下两次峰高约为 8.9 和 2.2 像素。</summary>
        private static float BounceHeight(float elapsed)
        {
            float span = FirstBounce;
            if (elapsed >= span)
            {
                elapsed -= span;
                span *= 0.5f;
            }
            return 890f * elapsed * (span - elapsed);
        }
    }

    /// <summary>按进度创建矿点和员工并恢复车位，每次进入矿场都从空库存开始。</summary>
    internal MineWorld(MineGame game, MineSaveBean save, float width, float height, int? seed = null)
    {
        this.game = game;
        random = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        Width = width;
        Height = height;
        SizeMultiplier = MineGame.ClampSize(game.SizeMultiplier);
        ResizeColumns();
        MoveCart(save.cartPosition);
        Sync();
    }

#if UNITY_EDITOR
    /// <summary>编辑器回归核对未入账便消失的矿块数。</summary>
    internal long ExpiredCount { get; private set; }

    /// <summary>在指定画布横坐标布置一块刚落稳的矿，沿用正常寿命。批量布置后由测试调用 Surface。</summary>
    internal void PlaceGroundForTest(int tier, float x)
    {
        float lane = CompactX(x) / FreeWidth;
        AddGround(ColumnAt(Offset(lane)), lane, tier, null);
        ++placedCount;
    }
#endif

    /// <summary>拖车只改变通道分界处，保留每块矿的落点和搬运预订。</summary>
    internal void MoveCart(float normalized)
    {
        float next = float.IsFinite(normalized) ? Mathf.Clamp01(normalized) : 1f;
        if (CartPosition == next) return;
        // 只有新旧车位跨过的两列可能改变分层，其他列的横坐标由 TargetX 实时展开。
        ColumnAt(CartX - CartGap).Dirty = true;
        CartPosition = next;
        CartX = CartAt(next);
        ColumnAt(CartX - CartGap).Dirty = true;
        ++GroundLayoutRevision;
        ++GroundRevision;
    }

    /// <summary>按当前尺寸复用地面分区，供前景裁剪和搬运工寻矿共用。</summary>
    private void ResizeColumns()
    {
        int count = Mathf.Max(1, Mathf.CeilToInt(FreeWidth / ChunkWidth));
        while (columns.Count > count)
        {
            spareColumns.Push(columns[columns.Count - 1]);
            columns.RemoveAt(columns.Count - 1);
        }
        while (columns.Count < count)
            columns.Add(spareColumns.Count > 0 ? spareColumns.Pop() : new Column(this));
    }

    /// <summary>同步矿级与员工，立即应用停工研究并撤回已取消预订的装备。</summary>
    internal void Sync()
    {
        for (int i = 0; i < Veins.Count; ++i)
        {
            var vein = Veins[i];
            int tier = game.OreTierAt(i);
            if (vein.Tier == tier) continue;
            vein.Hp = Mathf.CeilToInt(vein.Hp * (float)game.OreHp(tier) / game.OreHp(vein.Tier));
            vein.Tier = tier;
            ++VeinRevision;
        }
        while (Veins.Count < game.OreSlots)
        {
            var vein = new Vein(this) { Tier = game.OreTierAt(Veins.Count) };
            Place(vein);
            Veins.Add(vein);
        }
        int miners = 0, porters = 0;
        foreach (var worker in Workers)
        {
            if (worker.Delivery != null) AdvanceEquipment(worker, 0);
            WorkTime(worker, 0);
            if (worker.Porter) porters++;
            else miners++;
        }
        while (miners < game.Miners || porters < game.Porters)
        {
            if (miners < game.Miners) Workers.Add(NewWorker(false, miners++));
            if (porters < game.Porters) Workers.Add(NewWorker(true, porters++));
        }
    }

    /// <summary>只调整本局的工人、装备和矿物。保留屏幕、车位、任务及运动进度。</summary>
    internal void SetSize(float multiplier)
    {
        float next = MineGame.ClampSize(multiplier);
        if (next != SizeMultiplier) Layout(Width, Height, next);
    }

    /// <summary>切屏时沿用设置的尺寸倍率。</summary>
    internal void Resize(float width, float height)
    {
        if (Width != width || Height != height) Layout(width, height, SizeMultiplier);
    }

    /// <summary>保持攀附边、工作点和动作相位。拖放中的工人保留离地高度比例，不吸附到墙面或地面。</summary>
    private void Layout(float width, float height, float multiplier)
    {
        float oldTop = Top, oldBody = WorkerHeight;
        float sx = width / Width, sy = height / Height;
        Width = width;
        Height = height;
        CartX = CartAt(CartPosition);
        SizeMultiplier = multiplier;
        foreach (var vein in Veins) vein.Position = Anchor(vein.Side, vein.Along);
        ++VeinRevision;
        foreach (var w in Workers)
        {
            if (w.Entering)
            {
                if (!w.Waiting) PositionEntrance(w);
                continue;
            }
            Vector2 p = Vector2.Scale(w.Position, new Vector2(sx, sy));
            if (w.InAir || w.FallStunned)
            {
                p.y = Floor + (w.Position.y - Floor) * sy;
                w.Position = ClampAirPosition(p);
                continue;
            }
            if (w.Porter || w.Position.y == Floor) p.y = Floor;
            else if (w.Position.y >= oldTop)
            {
                p.y = Top;
                if (w.Pose == WorkerPose.CeilingMine && w.Target != null) p.x = w.Target.Position.x;
            }
            else
            {
                p.x = p.x < Width * 0.5f ? WallInset : Width - WallInset;
                if (w.Pose == WorkerPose.WallMine)
                    p.y = (w.Target?.Position.y ?? (w.Position.y + 0.66f * oldBody) * sy) - 0.66f * WorkerHeight;
            }
            float margin = w.Porter ? 20f * Scale : WallInset;
            w.Position = new Vector2(Mathf.Clamp(p.x, margin, width - margin), Mathf.Clamp(p.y, Floor, Top));
        }
        LayoutChunks(sx, sy);
    }

    /// <summary>按原层级重排紧凑记录并重建分区期限，保留预订、淡出和空中进度。</summary>
    private void LayoutChunks(float sx, float sy)
    {
        var buffer = ArrayPool<GroundItem>.Shared.Rent(placedCount - Airborne.Count);
        try
        {
            int count = 0;
            surface.Clear();
            nextGroundChange = double.PositiveInfinity;
            foreach (var column in columns)
            {
                column.Items.CopyTo(buffer, count);
                count += column.Items.Count;
                column.Items.Clear();
                column.Front.Clear();
                column.PublishedCount = 0;
                column.NextChange = double.PositiveInfinity;
                column.Dirty = true;
                column.Incoming = 0;
            }
            ResizeColumns();
            for (int i = 0; i < count; ++i)
            {
                var item = buffer[i];
                float offset = Offset(item.Lane);
                var column = ColumnAt(offset);
                if (item.Active != null)
                {
                    item.Active.GroundOffset = offset;
                    item.Active.Landing = column;
                    item.Active.Slot = column.Items.Count;
                    column.Front.Add(item.Active);
                }
                column.Items.Add(item);
                ScheduleGround(column, item.FadeAt);
            }
        }
        finally
        {
            ArrayPool<GroundItem>.Shared.Return(buffer, true);
        }
        ++GroundLayoutRevision;
        ++GroundRevision;
        Vector2 ratio = new(sx, sy);
        foreach (var c in Airborne)
        {
            if (c.State != Travel.Flying) Claim(c);
            c.Current = Vector2.Scale(c.Current, ratio);
            c.Origin = Vector2.Scale(c.Origin, ratio);
            c.Arc *= sy;
        }
    }

    /// <summary>按不超过 1/30 秒的子步推进矿场和装备飞行，在派工前处理散矿到期并优先完成换装。</summary>
    internal void Advance(float seconds)
    {
        float speed = game.Current(Talent.Speed);
        float cadence = game.Current(Talent.Dig) / 60f;
        double end = groundTime + seconds;
        while (seconds > 0)
        {
            float step = Mathf.Min(seconds, 1f / 30f);
            seconds -= step;
            groundTime = end - seconds;
            if (groundTime >= nextGroundChange) UpdateGround();
            AdvanceVeins(step);
            MoveChunks(step);
            launchCooldown = Mathf.Max(0, launchCooldown - step);
            foreach (var w in Workers)
            {
                float landed = w.Delivery == null ? step : AdvanceEquipment(w, step);
                if (w.Entering)
                {
                    EnterMine(w, step);
                    continue;
                }
                float work = Mathf.Min(landed, WorkTime(w, step));
                if (work <= 0) continue;
                if (w.Delivery != null) FetchEquipment(w, speed, work);
                else if (w.Porter) MovePorter(w, speed, work);
                else MoveMiner(w, speed, cadence, work);
            }
        }
        // 子步内可先刷新寻矿用到的分区，整步结束再合并本帧改变的前景。
        if (surfaceRevision != GroundRevision) Surface();
    }
    #endregion

    #region 点击与开采
    /// <summary>连续敲击或冒出期间再次受击也只登记一次，同帧点击立即标记外观变化。</summary>
    private void AnimateVein(Vein vein)
    {
        ++VeinRevision;
        if (vein.Animating) return;
        vein.Animating = true;
        animatedVeins.Add(vein);
    }

    /// <summary>只推进冒出和受击中的矿点。动画列表的移除顺序不影响绘制与点击层级。</summary>
    private void AdvanceVeins(float step)
    {
        if (animatedVeins.Count == 0) return;
        ++VeinRevision;
        for (int i = animatedVeins.Count - 1; i >= 0; --i)
        {
            var v = animatedVeins[i];
            v.Age = Mathf.Min(EmergeTime, v.Age + step);
            v.Flash = Mathf.Max(0, v.Flash - step);
            if (v.Age < EmergeTime || v.Flash > 0) continue;
            v.Animating = false;
            int last = animatedVeins.Count - 1;
            animatedVeins[i] = animatedVeins[last];
            animatedVeins.RemoveAt(last);
        }
    }

    /// <summary>即时点击和延后确认的短按共用同一套目标优先级。</summary>
    internal bool Pointer(Vector2 point, bool press)
    {
        var target = TapAt(point);
        if (press) Tap(target, point);
        return target != default;
    }

    /// <summary>按下时先锁定打盹的工人，否则记录命中的矿块或矿脉。</summary>
    private (Worker sleeper, Chunk chunk, Vein vein) TapAt(Vector2 point)
    {
        var sleeper = WorkerAt(point, true);
        if (sleeper != null) return (sleeper, null, null);
        var (chunk, vein) = PickMineral(point);
        return (null, chunk, vein);
    }

    /// <summary>短按打盹的工人只唤醒。其余按前景散矿、工人装备、背景矿脉的顺序响应一次。</summary>
    private void Tap((Worker sleeper, Chunk chunk, Vein vein) target, Vector2 point, Worker worker = null)
    {
        if (target.sleeper != null || worker is { Resting: true })
        {
            var sleeper = target.sleeper ?? worker;
            if (!sleeper.Resting) return;
            Resume(sleeper);
            ++sleeper.WakeRevision;
        }
        else if (target.chunk != null)
        {
            if (target.chunk is { Index: >= 0, Fading: false, State: not Travel.Flying }) Collect(target.chunk);
        }
        else if (worker != null)
            WorkerInspected?.Invoke(worker, BodyOrigin(worker) + Vector2.up * (WorkerHeight * 0.5f));
        else if (target.vein != null && target.vein.Contains(point)) Strike(target.vein, 1);
    }

    /// <summary>按空中矿、附近地面矿和贴边矿脉的顺序返回悬停或按下时的目标。</summary>
    private (Chunk chunk, Vein vein) PickMineral(Vector2 point)
    {
        float radius = PickupRadius;
        for (int i = Airborne.Count - 1; i >= 0; --i)
        {
            var c = Airborne[i];
            if (c.State == Travel.Flying || (point - c.Position).sqrMagnitude > radius * radius) continue;
            return (c, null);
        }
        if (placedCount > Airborne.Count && Mathf.Abs(point.y - GroundY) <= radius)
        {
            var hit = GroundHit(point, radius);
            if (hit != null) return (hit, null);
        }
        // 覆盖冒出峰值及像素坐标舍入，三边附近仍以每块矿脉实际的 Contains 为准。
        float reach = 2f * OreInset * EmergePeak + 0.01f;
        if (point.x > reach && point.x < Width - reach && point.y < Height - reach) return default;
        for (int i = Veins.Count - 1; i >= 0; --i)
        {
            var vein = Veins[i];
            if (vein.Contains(point)) return (null, vein);
        }
        return default;
    }

    /// <summary>倒序命中可拾取前景。精确图元优先，半径容错取最前一块，已预订矿仍可手捡。</summary>
    private Chunk GroundHit(Vector2 point, float radius)
    {
        // 压缩车道只会缩短距离，拾取半径小于列宽，因此至多检查脚下列和左右各一列。
        int center = ColumnIndex(CompactX(point.x));
        int first = Mathf.Max(0, center - 1);
        Chunk fallback = null;
        for (int index = Mathf.Min(center + 1, columns.Count - 1); index >= first; --index)
        {
            var front = FrontAt(index);
            for (int i = front.Count - 1; i >= 0; --i)
            {
                var c = front[i];
                if (c.Fading) continue;
                var delta = point - c.Position;
                if (delta.sqrMagnitude > radius * radius) continue;
                if (Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) <= ChunkWidth * 0.5f) return c;
                fallback ??= c;
            }
        }
        return fallback;
    }

    /// <summary>顶边与侧边保留转角、操作入口和计数区的安全间距。</summary>
    internal Vector2 Anchor(int side, float along)
    {
        if (side == 0) return new Vector2(Mathf.Lerp(94f, Width - 94f, along), Height - OreInset);
        return new Vector2(side < 0 ? OreInset : Width - OreInset,
            Mathf.Lerp(226f, Height - 130f, along));
    }

    /// <summary>每次独立等概率抽取一条边及其安全范围内的位置，允许矿点重叠。重生只重置本矿点的耐久与冒出状态。</summary>
    private void Place(Vein vein)
    {
        vein.Side = random.Next(-1, 2);
        vein.Along = (float)random.NextDouble();
        vein.Position = Anchor(vein.Side, vein.Along);
        vein.Hp = game.OreHp(vein.Tier);
        vein.Age = 0;
        vein.Flash = 0;
        AnimateVein(vein);
    }

    /// <summary>鼠标与矿工共用破碎流程，返回是否挖完，仅自动开采的最后一镐触发休息判定。</summary>
    private bool Strike(Vein vein, int damage)
    {
        Vector2 origin = vein.VisibleCenter;
        vein.Hp -= damage;
        vein.Flash = 0.14f;
        Hit?.Invoke(origin, vein.Hp <= 0);
        if (vein.Hp > 0)
        {
            AnimateVein(vein);
            return false;
        }
        if (vein.Owner != null) ReleaseVein(vein.Owner);
        int drops = game.Current(Talent.Drop);
        for (int i = 0; i < drops; ++i)
        {
            float x;
            float speedY = 35f;
            if (vein.Side == 0)
            {
                // 顶部矿在正下方附近散落。各块独立抽取，允许同批重叠。
                x = RandomNear(CompactX(origin.x), Mathf.Max(40f, 0.75f * drops * ChunkWidth));
            }
            else
            {
                // 侧墙保留向内上抛的轨迹，不按掉落序号分配远近区间。
                float distance = Mathf.Lerp(64f, Mathf.Min(FreeWidth * 0.55f, 504f), (float)random.NextDouble());
                x = vein.Side < 0 ? distance : FreeWidth - distance;
                speedY = 110f + 215f * (float)random.NextDouble();
            }
            DropChunk(origin, vein.Tier, x, speedY);
        }
        Place(vein);
        return true;
    }
    #endregion

    #region 散矿布局与运动

    /// <summary>破矿或手持矿脱手时逐块登记落点，沿重力轨迹下落，弹跳结束后统一开始新的地面寿命。</summary>
    private void DropChunk(Vector2 origin, int tier, float offset, float speedY)
    {
        float fall = origin.y - GroundY;
        float time = (speedY + Mathf.Sqrt(speedY * speedY + 2f * Gravity * fall)) / Gravity;
        var chunk = Launch(origin, tier, Travel.Falling, time, 0.5f * Gravity * time * time);
        chunk.Lane = offset / FreeWidth;
        Claim(chunk);
    }

    /// <summary>先裁剪可落地区间再随机抽取，防止越界样本集中吸附在边缘。</summary>
    private float RandomNear(float center, float radius)
    {
        float margin = ChunkMargin;
        center = Mathf.Clamp(center, margin, FreeWidth - margin);
        return Mathf.Lerp(Mathf.Max(margin, center - radius), Mathf.Min(FreeWidth - margin, center + radius),
            (float)random.NextDouble());
    }

    /// <summary>按当前画布和矿块尺寸将相对落点还原到扣除车道的连续地面。</summary>
    private float Offset(float lane) => Mathf.Clamp(lane * FreeWidth, ChunkMargin, FreeWidth - ChunkMargin);

    /// <summary>将连续地面坐标夹在首末分区内，车道边界和点击位置共用。</summary>
    private int ColumnIndex(float offset) => Mathf.Clamp((int)(offset / ChunkWidth), 0, columns.Count - 1);

    /// <summary>按连续地面坐标定位可见性分区。</summary>
    private Column ColumnAt(float offset) => columns[ColumnIndex(offset)];

    /// <summary>登记仍在下落或弹跳的矿块，已有库存不影响落点。</summary>
    private void Claim(Chunk chunk)
    {
        chunk.GroundOffset = Offset(chunk.Lane);
        chunk.Landing = ColumnAt(chunk.GroundOffset);
        ++chunk.Landing.Incoming;
    }

    /// <summary>背层露出时沿用原期限和淡出进度，已在前景或被预订的矿块继续使用原对象。</summary>
    private void ShowChunk(Column column, int slot)
    {
        var item = column.Items[slot];
        if (item.Active == null)
        {
            item.Active = new Chunk
            {
                State = Travel.Resting, Tier = item.Tier, Lane = item.Lane, GroundOffset = Offset(item.Lane),
                FadeUntil = item.FadeAt <= groundTime ? item.FadeAt + FadeDuration : 0,
                Landing = column, Slot = slot, Index = Chunks.Count
            };
            Chunks.Add(item.Active);
            column.Items[slot] = item;
        }
        item.Active.InFront = true;
        column.HasFading |= item.Active.Fading;
        column.Front.Add(item.Active);
    }

    /// <summary>刷新单列前景并只回收本列新遮住的对象。已预订矿即便不可见也保留原对象。</summary>
    private List<Chunk> FrontAt(int index)
    {
        var column = columns[index];
        if (!column.Dirty) return column.Front;
        // 旧列表还包含刚落稳或重排进来的活跃矿。交换缓冲，避免遍历所有分区的活跃对象。
        var previous = column.Front;
        foreach (var c in previous) c.InFront = false;
        column.Front = spareFront;
        column.HasFading = false;
        var items = column.Items;
        float split = CartX - CartGap;
        if (items.Count <= VisibleDepth || index != Mathf.FloorToInt(split / ChunkWidth))
        {
            for (int i = Mathf.Max(0, items.Count - VisibleDepth); i < items.Count; ++i)
                ShowChunk(column, i);
        }
        else
        {
            // 只有横跨车位的那个分区会被通道切开，车身两侧各自保留前景。
            int left = 0, right = 0;
            for (int i = items.Count - 1; i >= 0 && (left < VisibleDepth || right < VisibleDepth); --i)
            {
                int depth = Offset(items[i].Lane) > split ? right++ : left++;
                if (depth < VisibleDepth) ShowChunk(column, i);
            }
            column.Front.Reverse();
        }
        foreach (var c in previous)
        {
            if (!c.InFront && c.Owner == null && c.State == Travel.Resting && c.Index >= 0) HideChunk(c);
        }
        previous.Clear();
        spareFront = previous;
        column.Dirty = false;
        column.FrontChanged = true;
        return column.Front;
    }

    /// <summary>按原层级合并待写的列；子步已刷新过的列也需同步。前景数量不变时直接原位覆盖。</summary>
    internal List<Chunk> Surface()
    {
        if (surfaceRevision == GroundRevision) return surface;
        HasFadingGround = false;
        int start = 0;
        for (int index = 0; index < columns.Count; ++index)
        {
            var column = columns[index];
            if (column.Dirty) FrontAt(index);
            HasFadingGround |= column.HasFading;
            if (column.FrontChanged)
            {
                var front = column.Front;
                if (column.PublishedCount == front.Count)
                {
                    for (int i = 0; i < front.Count; ++i) surface[start + i] = front[i];
                }
                else
                {
                    if (column.PublishedCount > 0) surface.RemoveRange(start, column.PublishedCount);
                    if (front.Count > 0) surface.InsertRange(start, front);
                    column.PublishedCount = front.Count;
                }
                column.FrontChanged = false;
            }
            start += column.PublishedCount;
        }
        surfaceRevision = GroundRevision;
        return surface;
    }

    /// <summary>释放被盖住的对象，保留原记录中的淡出起点。</summary>
    private void HideChunk(Chunk c)
    {
        var items = c.Landing.Items;
        var item = items[c.Slot];
        item.Active = null;
        items[c.Slot] = item;
        RemoveActive(c);
    }

    /// <summary>建立独立的空中轨迹。起点、终点间的线性插值叠加重力抛物线。</summary>
    private Chunk Launch(Vector2 origin, int tier, Travel state, float duration, float arc)
    {
        var c = new Chunk
        {
            State = state, Current = origin, Origin = origin, Duration = duration, Arc = arc,
            Tier = tier, Index = Chunks.Count
        };
        Airborne.Add(c);
        Chunks.Add(c);
        ++placedCount;
        return c;
    }

    /// <summary>只按抵达时间排列本步新矿，同时抵达时沿用空中列表顺序。依次填空，满载后循环覆盖最老的位置。</summary>
    private void RecordDeliveries()
    {
        if (cartArrivals.Count > 1) cartArrivals.Sort();
        foreach (var arrival in cartArrivals)
        {
            cartTiers[nextCartSlot] = arrival.tier;
            nextCartSlot = (nextCartSlot + 1) % CartCapacity;
        }
        cartArrivals.Clear();
    }

    /// <summary>下落时追踪落点并检查撞击，回抛时追踪车斗。本步抵达的矿块依次入位，合并入账一次。</summary>
    private void MoveChunks(float dt)
    {
        long delivery = 0;
        for (int i = Airborne.Count - 1; i >= 0; --i)
        {
            var c = Airborne[i];
            float previousTime = c.Time;
            c.Time += dt;
            bool thrown = c.State == Travel.Flying;
            if (c.State != Travel.Bouncing)
            {
                Vector2 previous = c.Current;
                float t = Mathf.Min(1f, c.Time / c.Duration);
                if (thrown)
                {
                    c.Current = Vector2.Lerp(c.Origin, Basket, t);
                    c.Current.y += c.Arc * t * (1f - t);
                }
                else
                {
                    // 从上一帧的抛物线上截取剩余一段，二次项按剩余时间的平方变化。
                    float remaining = c.Duration - previousTime;
                    float u = Mathf.Min(1f, dt / remaining);
                    c.Current = Vector2.Lerp(previous, new Vector2(c.TargetX, GroundY), u);
                    c.Current.y += c.Arc * remaining * remaining / (c.Duration * c.Duration) * u * (1f - u);
                    CheckImpact(previous, c.Current, dt);
                }
                if (c.Time < c.Duration) continue;
            }
            if (!thrown && c.Time < c.Duration + SettleTime)
            {
                // 保留落点和空中点击权，跨过触地帧的时间仍计入弹跳。
                c.State = Travel.Bouncing;
                continue;
            }
            Airborne.RemoveAt(i);
            if (thrown)
            {
                c.Current = Basket;
                // 相对本步结束的抵达时刻越小，越早入车。
                cartArrivals.Add((c.Duration - c.Time, i, c.Tier));
                delivery += game.OreValue(c.Tier);
                RemoveChunk(c);
            }
            else Land(c);
        }
        if (cartArrivals.Count > 0) RecordDeliveries();
        if (delivery > 0)
        {
            game.Deposit(delivery);
            Collected?.Invoke(Basket, delivery);
        }
    }

    /// <summary>弹跳结束才开始计算地面寿命，沿用原对象供前景和预订使用。</summary>
    private void Land(Chunk c)
    {
        c.State = Travel.Resting;
        --c.Landing.Incoming;
        c.Slot = c.Landing.Items.Count;
        AddGround(c.Landing, c.Lane, c.Tier, c);
    }

    /// <summary>取走一条独立散矿记录，释放预订并修正同列后续活跃对象的索引。</summary>
    private void Lift(Chunk c)
    {
        if (c.Owner != null) c.Owner.Reserved = null;
        c.Owner = null;
        c.Landing.Dirty = true;
        var items = c.Landing.Items;
        // 通常只移动末尾几个可见项。跨过矿车或装走较早的预订时也保持其余层级。
        items.RemoveAt(c.Slot);
        for (int i = c.Slot; i < items.Count; ++i)
        {
            var active = items[i].Active;
            if (active != null) active.Slot = i;
        }
        ++GroundRevision;
    }

    /// <summary>按尾元素补位并标记已移除，防止刷新旧前景时二次回收。</summary>
    private void RemoveActive(Chunk c)
    {
        Chunks[c.Index] = Chunks[Chunks.Count - 1];
        Chunks[c.Index].Index = c.Index;
        Chunks.RemoveAt(Chunks.Count - 1);
        c.Index = -1;
    }

    /// <summary>搬运工装货或矿车入账时才从地面及空中库存移除一块矿。</summary>
    private void RemoveChunk(Chunk c)
    {
        if (c.State == Travel.Resting) Lift(c);
        RemoveActive(c);
        --placedCount;
    }

    /// <summary>原地接管下落、弹跳或静止矿块，按距离和顶边余量计算回抛轨迹，到车斗再结算。</summary>
    private void Collect(Chunk c)
    {
        Vector2 from = c.Position;
        if (c.State == Travel.Resting)
        {
            Lift(c);
            Airborne.Add(c);
        }
        else --c.Landing.Incoming;
        c.State = Travel.Flying;
        c.Landing = null;
        c.Current = c.Origin = from;
        c.Time = 0;
        Vector2 to = Basket;
        float distance = Vector2.Distance(from, to);
        c.Duration = Mathf.Clamp(0.36f + distance * 0.00028f, 0.36f, 0.85f);
        // 人数栏底边固定在 78。放大矿物后降低地面回抛的弧顶，留出矿块半径。
        float lift = Mathf.Clamp(distance * 0.056f, 28f, 155f);
        if (from.y <= to.y) lift *= Mathf.Min(1f, (76f - to.y - ChunkWidth * 0.5f) / 28f);
        float peak = Mathf.Min(Height - PickupRadius, Mathf.Max(from.y, to.y) + lift);
        float span = Mathf.Sqrt(Mathf.Max(0, peak - from.y)) + Mathf.Sqrt(peak - to.y);
        c.Arc = span * span;
    }
    #endregion

    #region 地面寿命与淡出
    /// <summary>登记独立落稳期限。测试布矿和真实落矿共用同一个时钟。</summary>
    private void AddGround(Column column, float lane, int tier, Chunk active)
    {
        double fadeAt = groundTime + GroundLifetime;
        column.Items.Add(new GroundItem { Lane = lane, Tier = tier, Active = active, FadeAt = fadeAt });
        if (active != null) column.Front.Add(active);
        ScheduleGround(column, fadeAt);
        column.Dirty = true;
        ++GroundRevision;
    }

    /// <summary>维护全场和单列最近期限。提前拾取只会让下次检查提前，不必立即重扫整列。</summary>
    private void ScheduleGround(Column column, double time)
    {
        column.NextChange = Math.Min(column.NextChange, time);
        nextGroundChange = Math.Min(nextGroundChange, time);
    }

    /// <summary>只在达到最近期限时检查各列，不逐帧遍历库存。</summary>
    private void UpdateGround()
    {
        nextGroundChange = double.PositiveInfinity;
        foreach (var column in columns)
        {
            if (column.NextChange <= groundTime) UpdateColumn(column);
            nextGroundChange = Math.Min(nextGroundChange, column.NextChange);
        }
    }

    /// <summary>批量移除淡完的散矿，按原层级压紧并修正索引。到期仍被预订的矿由解锁方重新登记。</summary>
    private void UpdateColumn(Column column)
    {
        var items = column.Items;
        double next = double.PositiveInfinity;
        int kept = 0;
        bool changed = false;
        // 缩放、切屏合列后，堆叠顺序不一定与落稳时间一致。
        for (int i = 0; i < items.Count; ++i)
        {
            var item = items[i];
            var active = item.Active;
            if (item.FadeAt > groundTime) next = Math.Min(next, item.FadeAt);
            else if (active?.Owner == null)
            {
                double until = item.FadeAt + FadeDuration;
                if (until <= groundTime)
                {
                    if (active != null)
                    {
                        RemoveActive(active);
                        column.Dirty = true;
                        changed = true;
                    }
                    continue;
                }
                if (active != null && !active.Fading)
                {
                    active.FadeUntil = until;
                    column.HasFading = true;
                    changed = true;
                }
                next = Math.Min(next, until);
            }
            if (kept != i)
            {
                items[kept] = item;
                if (active != null) active.Slot = kept;
            }
            ++kept;
        }
        column.NextChange = next;
        if (changed) ++GroundRevision;
        int expired = items.Count - kept;
        if (expired == 0) return;
        items.RemoveRange(kept, expired);
        placedCount -= expired;
#if UNITY_EDITOR
        ExpiredCount += expired;
#endif
    }

    /// <summary>解除未取走的预订。若已过期，从解锁时开始完整淡出，不能再被抢先拾取或接单。</summary>
    internal void ReleaseReservation(Worker worker)
    {
        var c = worker.Reserved;
        if (c == null) return;
        // 子步内可能刚落矿或移动过矿车，先在预订保护下确认目标是否仍在前景。
        if (c.Landing.Dirty) FrontAt(ColumnIndex(c.GroundOffset));
        worker.Reserved = null;
        c.Owner = null;
        var items = c.Landing.Items;
        var item = items[c.Slot];
        if (item.FadeAt <= groundTime)
        {
            item.FadeAt = groundTime;
            items[c.Slot] = item;
            c.FadeUntil = groundTime + FadeDuration;
            ScheduleGround(c.Landing, c.FadeUntil);
            if (c.InFront)
            {
                c.Landing.HasFading = true;
                ++GroundRevision;
            }
        }
        if (!c.InFront) HideChunk(c);
    }
    #endregion
}
