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
    internal const float Wall = Inset + Body * 0.62f;
    internal const float Ceiling = Inset + Body * 1.33f;
    private const float Floor = 4f;
    internal const float Ground = 2f + ChunkSize * 0.5f;
    private const float TossDuration = 0.42f;
    private const float FirstBounce = 0.2f;
    internal const float SettleTime = FirstBounce * 1.5f;
    private const float CartGap = 84f;
    private const int VisibleDepth = 12;
    private const int RestoreBatch = 8192;
    private readonly List<Column> columns = new();
    private readonly Stack<Column> spareColumns = new();
    private readonly List<Chunk> surface = new();
    private readonly List<MineSaveBean.Stock> pending = new();
    private int surfaceRevision = -1;
    private int placedCount;
    private readonly MineGame game;
    private readonly System.Random random;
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

    /// <summary>画布坐标系中的矿车中心。</summary>
    internal float CartX => CartAt(CartPosition);

    /// <summary>将当前车位或员工离车时的车位换算到当前画布。</summary>
    private float CartAt(float normalized) => Mathf.Lerp(64f, Width - 64f, normalized);

    /// <summary>手动回收与搬运投递共用的入账位置。</summary>
    private Vector2 Basket => new Vector2(CartX, 36f);

    /// <summary>落地矿物发生变化时通知显示层刷新。</summary>
    internal int GroundRevision { get; private set; }

    /// <summary>全部未售库存，包括隐藏、在途、待展开的矿块和员工手中货物。</summary>
    internal long StockCount
    {
        get
        {
            long total = placedCount;
            foreach (var stock in pending) total += stock.count;
            foreach (var worker in Workers) total += worker.Load;
            return total;
        }
    }

    internal sealed class Vein
    {
        internal readonly MineWorld World;
        internal int Side, Tier, Hp;
        internal float Along, Flash, Age;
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
                    ? Mathf.SmoothStep(0, 1.12f, t / 0.65f)
                    : Mathf.SmoothStep(1.12f, 1, (t - 0.65f) / 0.35f);
                return depth * rise;
            }
        }

        /// <summary>可见部分的中心，供火花和掉落使用。寻路始终使用最终锚点。</summary>
        internal Vector2 VisibleCenter => Position + Inward * (Depth * 0.5f - World.OreInset);

        /// <summary>按当前探出长度和矿脉宽度判断点击，未出现的部分允许桌面穿透。</summary>
        internal bool Contains(Vector2 point)
        {
            if (Age <= 0) return false;
            var offset = point - Position;
            float distance = World.OreInset + Vector2.Dot(offset, Inward);
            float lateral = Side == 0 ? offset.x : offset.y;
            return distance >= -0.0001f && distance <= Depth + 0.0001f && Mathf.Abs(lateral) <= World.OreWidth * 0.5f;
        }
    }

    internal enum Travel { Falling, Resting, Flying, Bouncing }

    /// <summary>每块落地矿独立保留落点和矿级，隐藏且无人预订时释放运动和交互对象。</summary>
    internal struct GroundItem
    {
        internal float Lane;
        internal int Tier;
        internal Chunk Active;
    }

    /// <summary>按地面区间保存由后至前的散矿记录和下落计数，区间不决定实际落点。</summary>
    internal sealed class Column
    {
        internal readonly MineWorld World;
        internal readonly List<GroundItem> Items = new();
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
        internal int Tier, Index, Slot, VisibleAt;
        internal Column Landing;
        internal Worker Owner;

        /// <summary>库存恢复时，已抛出的矿块从起抛处落地。</summary>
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

    /// <summary>按原顺序恢复全部独立落点，旧档合堆只填满首批剩余容量，最后仅激活地面前景。</summary>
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
        if (save.stock == null) return;
        bool oldGrid = !save.freeDropPositions && save.stock.Count > 1;
        foreach (var stock in save.stock)
        {
            if (stock.tier < 1 || stock.tier > game.MaxLevel(Talent.Ore) ||
                stock.count < 1 || !float.IsFinite(stock.x)) continue;
            // 每个独立落点都必须进入原分区，不能截断长档中最新的前景。
            int amount = stock.count == 1 ? 1 : Mathf.Min(stock.count, Mathf.Max(0, RestoreBatch - placedCount));
            float x = CompactX(Mathf.Clamp01(stock.x) * Width);
            for (int i = 0; i < amount; ++i)
            {
                float at = oldGrid || stock.count > 1 ? ScatterStock(x, stock.count) : x;
                Restore(stock.tier, at);
            }
            if (amount < stock.count)
            {
                var remaining = stock;
                remaining.count -= amount;
                if (remaining.count == 1 && (oldGrid || stock.count > 1))
                    remaining.x = GroundX(ScatterStock(x, stock.count)) / Width;
                pending.Add(remaining);
            }
        }
        Surface();
    }

    /// <summary>旧版等距散矿在原位附近打散，合堆记录按数量展开，限制大堆的扩散半径。</summary>
    private float ScatterStock(float x, int count)
    {
        float radius = count == 1 ? 2.5f * ChunkWidth : Mathf.Min(200f, (count - 1) * 0.7f * ChunkWidth);
        return RandomNear(x, radius);
    }

    /// <summary>从存档直接写入一条地面记录，待前景刷新时再创建需要交互的对象。</summary>
    private void Restore(int tier, float x)
    {
        float lane = x / FreeWidth;
        ColumnAt(Offset(lane)).Items.Add(new GroundItem { Lane = lane, Tier = tier });
        ++placedCount;
        ++GroundRevision;
    }

    /// <summary>拖车只改变通道分界处，保留每块矿的落点和搬运预订。</summary>
    internal void MoveCart(float normalized)
    {
        float next = float.IsFinite(normalized) ? Mathf.Clamp01(normalized) : 1f;
        if (CartPosition == next) return;
        CartPosition = next;
        ++GroundRevision;
    }

    /// <summary>按当前尺寸复用地面分区，仅用于限制密集重叠时的绘制量。</summary>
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

    /// <summary>按序号同步矿级，初始和扩容矿点使用相同的随机规则。研究缩短停工时间时立即检查是否可复工。</summary>
    internal void Sync()
    {
        for (int i = 0; i < Veins.Count; ++i)
        {
            var vein = Veins[i];
            int tier = game.OreTierAt(i);
            if (vein.Tier == tier) continue;
            vein.Hp = Mathf.CeilToInt(vein.Hp * (float)game.OreHp(tier) / game.OreHp(vein.Tier));
            vein.Tier = tier;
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

    /// <summary>按分区层级直接写出全部地面记录，再保存空中、待展开和手持库存，不提前计价。</summary>
    internal void Snapshot(MineSaveBean save)
    {
        save.cartPosition = CartPosition;
        save.freeDropPositions = true;
        save.stock ??= new List<MineSaveBean.Stock>();
        save.stock.Clear();
        // 旧档未展开的矿堆只写一条记录，避免把异常数量当成列表容量。
        int entries = placedCount + pending.Count;
        foreach (var w in Workers) entries += w.Load;
        if (entries > save.stock.Capacity)
            save.stock.Capacity = Math.Max(entries, save.stock.Capacity + save.stock.Capacity / 2);
        foreach (var column in columns)
        {
            foreach (var item in column.Items)
                save.stock.Add(new MineSaveBean.Stock { x = GroundX(Offset(item.Lane)) / Width, tier = item.Tier, count = 1 });
        }
        foreach (var c in Airborne)
            save.stock.Add(new MineSaveBean.Stock { x = c.TargetX / Width, tier = c.Tier, count = 1 });
        save.stock.AddRange(pending);
        foreach (var w in Workers)
        {
            for (int i = 0; i < w.Load; ++i)
                save.stock.Add(new MineSaveBean.Stock { x = w.Position.x / Width, tier = w.Cargo, count = 1 });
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

    /// <summary>保持攀附边、工作点和动作相位，按新尺寸定位。地面搬运工不随倍率水平平移。</summary>
    private void Layout(float width, float height, float multiplier)
    {
        float oldTop = Top, oldBody = WorkerHeight;
        float sx = width / Width, sy = height / Height;
        Width = width;
        Height = height;
        SizeMultiplier = multiplier;
        foreach (var vein in Veins) vein.Position = Anchor(vein.Side, vein.Along);
        foreach (var w in Workers)
        {
            if (w.Entering)
            {
                if (!w.Waiting) PositionEntrance(w);
                continue;
            }
            Vector2 p = Vector2.Scale(w.Position, new Vector2(sx, sy));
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

    /// <summary>按原层级重排紧凑记录，只更新活跃对象的分区索引，保留预订和空中进度。</summary>
    private void LayoutChunks(float sx, float sy)
    {
        var buffer = ArrayPool<GroundItem>.Shared.Rent(placedCount - Airborne.Count);
        try
        {
            int count = 0;
            foreach (var column in columns)
            {
                column.Items.CopyTo(buffer, count);
                count += column.Items.Count;
                column.Items.Clear();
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
                }
                column.Items.Add(item);
            }
        }
        finally
        {
            ArrayPool<GroundItem>.Shared.Return(buffer, true);
        }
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

    /// <summary>以不超过 1/30 秒的子步推进矿点冒出、受击和运动，工人完成出洞后再接单。</summary>
    internal void Advance(float seconds)
    {
        float speed = game.Current(Talent.Speed);
        float cadence = game.Current(Talent.Dig) / 60f;
        while (seconds > 0)
        {
            float step = Mathf.Min(seconds, 1f / 30f);
            seconds -= step;
            foreach (var vein in Veins)
            {
                if (vein.Age < EmergeTime) vein.Age = Mathf.Min(EmergeTime, vein.Age + step);
                vein.Flash = Mathf.Max(0, vein.Flash - step);
            }
            MoveChunks(step);
            launchCooldown = Mathf.Max(0, launchCooldown - step);
            foreach (var w in Workers)
            {
                if (w.Entering)
                {
                    EnterMine(w, step);
                    continue;
                }
                float work = WorkTime(w, step);
                if (work <= 0) continue;
                if (w.Porter) MovePorter(w, speed, work);
                else MoveMiner(w, speed, cadence, work);
            }
        }
    }
    #endregion

    #region 点击与开采
    /// <summary>依次检查休息工人、散矿和矿脉。重叠矿脉按绘制顺序从前往后只命中一个，悬停不修改状态。</summary>
    internal bool Pointer(Vector2 point, bool press)
    {
        if (WakeAt(point, press)) return true;
        for (int i = Airborne.Count - 1; i >= 0; --i)
        {
            var c = Airborne[i];
            if (c.State == Travel.Flying || (point - c.Position).sqrMagnitude > PickupRadius * PickupRadius) continue;
            if (press) Collect(c);
            return true;
        }
        if (Mathf.Abs(point.y - GroundY) <= PickupRadius)
        {
            // 先命中图元本身，只有点在空隙时才使用较宽的容错半径。
            var visible = Surface();
            Chunk hit = null;
            for (int i = visible.Count - 1; i >= 0; --i)
            {
                var delta = point - visible[i].Position;
                if (delta.sqrMagnitude > PickupRadius * PickupRadius) continue;
                hit ??= visible[i];
                if (Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) > ChunkWidth * 0.5f) continue;
                hit = visible[i];
                break;
            }
            if (hit != null)
            {
                if (press) Collect(hit);
                return true;
            }
        }
        for (int i = Veins.Count - 1; i >= 0; --i)
        {
            var vein = Veins[i];
            if (!vein.Contains(point)) continue;
            if (press) Strike(vein, 1);
            return true;
        }
        return false;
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
    }

    /// <summary>鼠标与矿工共用破碎流程，返回是否挖完，仅自动开采的最后一镐触发休息判定。</summary>
    private bool Strike(Vein vein, int damage)
    {
        Vector2 origin = vein.VisibleCenter;
        vein.Hp -= damage;
        vein.Flash = 0.14f;
        Hit?.Invoke(origin, vein.Hp <= 0);
        if (vein.Hp > 0) return false;
        if (vein.Owner != null)
        {
            vein.Owner.Target = null;
            vein.Owner.Swing = 0;
            vein.Owner = null;
        }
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
            float fall = origin.y - GroundY;
            float time = (speedY + Mathf.Sqrt(speedY * speedY + 3560f * fall)) / 1780f;
            var chunk = Launch(origin, vein.Tier, Travel.Falling, time, 890f * time * time);
            chunk.Lane = x / FreeWidth;
            Claim(chunk);
        }
        Place(vein);
        return true;
    }
    #endregion

    #region 散矿布局与运动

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

    /// <summary>按连续地面坐标定位可见性分区。</summary>
    private Column ColumnAt(float offset) => columns[Mathf.Min((int)(offset / ChunkWidth), columns.Count - 1)];

    /// <summary>登记仍在下落或弹跳的矿块，已有库存不影响落点。</summary>
    private void Claim(Chunk chunk)
    {
        chunk.GroundOffset = Offset(chunk.Lane);
        chunk.Landing = ColumnAt(chunk.GroundOffset);
        ++chunk.Landing.Incoming;
    }

    /// <summary>只在矿块露出时创建对象，已在前景或被预订的矿块继续使用原对象。</summary>
    private void ShowChunk(Column column, int slot)
    {
        var item = column.Items[slot];
        if (item.Active == null)
        {
            item.Active = new Chunk
            {
                State = Travel.Resting, Tier = item.Tier, Lane = item.Lane, GroundOffset = Offset(item.Lane),
                Landing = column, Slot = slot, Index = Chunks.Count
            };
            Chunks.Add(item.Active);
            column.Items[slot] = item;
        }
        item.Active.VisibleAt = GroundRevision;
        surface.Add(item.Active);
    }

    /// <summary>地面变化时刷新各分区前景，绘制、点击和搬运共用可见对象，未预订的背层只留紧凑记录。</summary>
    internal List<Chunk> Surface()
    {
        if (surfaceRevision == GroundRevision) return surface;
        surface.Clear();
        float split = CartX - CartGap;
        int splitIndex = Mathf.FloorToInt(split / ChunkWidth);
        for (int index = 0; index < columns.Count; ++index)
        {
            var column = columns[index];
            var items = column.Items;
            if (index != splitIndex || items.Count <= VisibleDepth)
            {
                for (int i = Mathf.Max(0, items.Count - VisibleDepth); i < items.Count; ++i)
                    ShowChunk(column, i);
                continue;
            }
            // 只有横跨车位的那个分区会被通道切开，车身两侧各自保留前景。
            int start = surface.Count, left = 0, right = 0;
            for (int i = items.Count - 1; i >= 0 && (left < VisibleDepth || right < VisibleDepth); --i)
            {
                int depth = Offset(items[i].Lane) > split ? right++ : left++;
                if (depth < VisibleDepth) ShowChunk(column, i);
            }
            surface.Reverse(start, surface.Count - start);
        }
        // 只遍历现有对象。即使新矿盖住已预订的目标，搬运工仍须能取走原块。
        for (int i = Chunks.Count - 1; i >= 0; --i)
        {
            var c = Chunks[i];
            if (c.State != Travel.Resting || c.VisibleAt == GroundRevision || c.Owner != null) continue;
            c.Landing.Items[c.Slot] = new GroundItem { Lane = c.Lane, Tier = c.Tier };
            RemoveActive(c);
        }
        surfaceRevision = GroundRevision;
        return surface;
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

    /// <summary>下落途中改变尺寸时由当前位置继续飞向新落点。仅下降穿过帽顶时判定命中，回抛追踪车斗。</summary>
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
                delivery += game.OreValue(c.Tier);
                RemoveChunk(c);
            }
            else Land(c);
        }
        if (delivery > 0)
        {
            game.Deposit(delivery);
            Collected?.Invoke(Basket, delivery);
        }
    }

    /// <summary>将落稳矿块接入地面记录，沿用其下落对象供前景和预订使用。</summary>
    private void Land(Chunk c)
    {
        c.State = Travel.Resting;
        --c.Landing.Incoming;
        c.Slot = c.Landing.Items.Count;
        c.Landing.Items.Add(new GroundItem { Lane = c.Lane, Tier = c.Tier, Active = c });
        ++GroundRevision;
    }

    /// <summary>取走一条独立散矿记录，释放预订并修正同列后续活跃对象的索引。</summary>
    private void Lift(Chunk c)
    {
        if (c.Owner != null) c.Owner.Reserved = null;
        c.Owner = null;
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

    /// <summary>按尾元素补位移出活跃列表，不改变真实库存和同列矿块前后顺序。</summary>
    private void RemoveActive(Chunk c)
    {
        Chunks[c.Index] = Chunks[Chunks.Count - 1];
        Chunks[c.Index].Index = c.Index;
        Chunks.RemoveAt(Chunks.Count - 1);
    }

    /// <summary>装货或入账才移出地面与空中库存，低于首批容量时才补充旧堆。</summary>
    private void RemoveChunk(Chunk c)
    {
        if (c.State == Travel.Resting) Lift(c);
        RemoveActive(c);
        --placedCount;
        if (pending.Count == 0 || placedCount >= RestoreBatch) return;
        int last = pending.Count - 1;
        var item = pending[last];
        float x = CompactX(Mathf.Clamp01(item.x) * Width);
        Restore(item.tier, item.count > 1 ? ScatterStock(x, item.count) : x);
        if (--item.count == 0) pending.RemoveAt(last);
        else pending[last] = item;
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
}
