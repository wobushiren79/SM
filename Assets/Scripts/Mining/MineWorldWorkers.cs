using System.Collections.Generic;
using UnityEngine;

/// <summary>沿矩形边界寻路的矿工和仅在底边工作的搬运工。</summary>
internal sealed partial class MineWorld
{
    #region 工人状态与路径
    private const float ThrowTime = 0.32f;
    internal const float ReturnToWallTime = 0.36f;
    // 贴墙时身体中心距边框的距离，以身高为单位。骨架和点击判定共用。
    internal const float WallReach = 0.37f;
    // 侧挖时相对寻路位置向矿面靠近的距离，以身高为单位。
    internal const float MineReach = 0.24f;
    // Move 两步共 0.708 个模型单位，转向 62° 后投影到屏幕约为身高的三分之一。
    private const float WalkStride = 0.333f;
    // 侧墙每次换手，支撑手和对侧脚尖相对躯干移动 0.45 个模型单位。
    internal const float WallStride = 0.48f;

    internal enum PauseKind { None, Rest, Stun, FallStun }

    internal sealed class Worker
    {
        internal bool Porter;
        internal int Index, Facing = -1;
        // 按拾取顺序保存每块矿的等级，投递和被抓起时逐块取出。
        internal readonly List<int> CargoTiers = new();
        internal float Swing, Phase, Throw;
        internal bool Waiting = true;
        internal float LaunchPosition, EntryTime;
        internal Vector2 Position;
        internal WorkerPose Pose;
        internal Vein Target;
        internal Chunk Reserved;
        internal EquipmentDrop Delivery;
        internal PauseKind Pause;
        internal float PauseTime;
        // 仅短按点醒时递增，显示层据此区分手动唤醒和自然复工。
        internal int WakeRevision;

        /// <summary>手套已装的矿块数，包含本趟拾取的所有等级。</summary>
        internal int Load => CargoTiers.Count;

        /// <summary>手持模型显示最后拾取的矿石等级，空手时隐藏。</summary>
        internal int Cargo => Load == 0 ? 0 : CargoTiers[Load - 1];

        /// <summary>休息允许鼠标催工，眩晕只能等恢复。</summary>
        internal bool Resting => Pause == PauseKind.Rest;

        /// <summary>落矿砸中和高处摔落使用同一眩晕时限。</summary>
        internal bool Stunned => Pause is PauseKind.Stun or PauseKind.FallStun;

        /// <summary>摔落后播放单独的着地和眩晕动作。</summary>
        internal bool FallStunned => Pause == PauseKind.FallStun;

        /// <summary>被提起或下落中脱离工作路径，不接单也不参与地面落矿碰撞。</summary>
        internal bool InAir => Pose is WorkerPose.Drag or WorkerPose.Fall;

        /// <summary>包括排队、空中团身、着地翻滚和起身，期间不接矿场任务。</summary>
        internal bool Entering => Waiting || Pose is WorkerPose.Eject or WorkerPose.Roll or WorkerPose.Rise;

        /// <summary>入场、眩晕和下落时仍可查看装备，但不能抓起。</summary>
        internal bool CanDrag => !Entering && !Stunned && !InAir;
    }

    /// <summary>顶部悬挂时脚底高度，距顶边的距离随工人等比变化。</summary>
    private float Top => Height - Ceiling * SizeMultiplier;
    /// <summary>当前倍率下可行走的水平边长。</summary>
    private float Span => Width - 2f * WallInset;
    /// <summary>可攀爬的垂直边长。</summary>
    private float Rise => Top - Floor;
    /// <summary>整条边缘路径长度。</summary>
    private float Loop => 2f * (Span + Rise);

    /// <summary>先在矿车较宽的一侧列队，放不下时接着排到另一侧。</summary>
    private float Camp(Worker w)
    {
        float direction = CartX < Width * 0.5f ? 1f : -1f;
        float room = Mathf.Max(CartX, Width - CartX) - WallInset;
        float gap = Mathf.Clamp((Span - 250f) / Mathf.Max(1, game.Capacity - 1), 30f, 60f);
        int capacity = Mathf.Max(1, (int)((room - 125f) / gap) + 1);
        int index = w.Index;
        if (index >= capacity)
        {
            index -= capacity;
            direction = -direction;
        }
        float offset = 92f + (w.Porter ? 0 : gap * 0.55f) + gap * index;
        return Mathf.Clamp(CartX + direction * offset, WallInset, Width - WallInset);
    }

    /// <summary>从左下角出发，依次经过底、右、顶、左，转为单轴路程。</summary>
    private float DistanceAt(Vector2 p)
    {
        if (p.y == Floor) return p.x - WallInset;
        if (p.y == Top) return Span + Rise + (Width - WallInset - p.x);
        return p.x > Width * 0.5f ? Span + p.y - Floor : Loop - (p.y - Floor);
    }

    /// <summary>按当前身高将矿面换算为能击中它的脚底位置。</summary>
    private float Destination(Vein v)
    {
        if (v.Side == 0) return DistanceAt(new Vector2(v.Position.x, Top));
        float y = v.Position.y - 0.66f * WorkerHeight;
        return DistanceAt(new Vector2(v.Side < 0 ? WallInset : Width - WallInset, y));
    }

    /// <summary>按环形路径的两个方向选较短者，允许经过底边绕行。</summary>
    private float Delta(float start, float end)
    {
        float d = end - start;
        if (d > Loop * 0.5f) return d - Loop;
        return d < -Loop * 0.5f ? d + Loop : d;
    }

    /// <summary>按环路解算位置。左右墙上升的环路方向相反，上爬和下爬都面向所在侧。</summary>
    private void Follow(Worker w, float distance, float direction)
    {
        float d = Mathf.Repeat(distance, Loop);
        if (d <= Span)
        {
            w.Position = new Vector2(WallInset + d, Floor);
            w.Pose = WorkerPose.Walk;
            w.Facing = direction > 0 ? 1 : -1;
        }
        else if (d < Span + Rise)
        {
            w.Position = new Vector2(Width - WallInset, Floor + (d - Span));
            w.Pose = direction > 0 ? WorkerPose.WallClimb : WorkerPose.WallDescend;
            w.Facing = 1;
        }
        else if (d <= 2f * Span + Rise)
        {
            w.Position = new Vector2(Width - WallInset - (d - Span - Rise), Top);
            w.Pose = WorkerPose.CeilingClimb;
            w.Facing = direction > 0 ? -1 : 1;
        }
        else
        {
            w.Position = new Vector2(WallInset, Floor + (Loop - d));
            w.Pose = direction < 0 ? WorkerPose.WallClimb : WorkerPose.WallDescend;
            w.Facing = -1;
        }
    }
    #endregion

    #region 基地抛出与个人换装
    private const float EquipmentFlightTime = 0.5f;
    private const float PickupTime = 0.32f;
    // 俯身到最低点时手才接触装备，模型和图标共享同一时刻。
    internal const float PickupGrasp = 0.36f;
    private const float PickupSpeed = 135f;

    /// <summary>空中和地面装备图标共用的边长，跟随工人倍率。</summary>
    internal float EquipmentSize => 32f * SizeMultiplier;

    /// <summary>专属于一名员工的待取装备。锁定发射点，车身压住落点时让到车旁，切屏按新画布重算。</summary>
    internal sealed class EquipmentDrop
    {
        private readonly MineWorld world;
        private readonly float launch, offset;
        internal readonly GearSlot Slot;
        internal readonly int Id;
        internal float Flight, Pickup;

        /// <summary>记录装备部位、发射时的相对车位和带方向的距离，飞行和拾取进度均从零开始。</summary>
        internal EquipmentDrop(MineWorld world, GearSlot slot, int id, float offset)
        {
            this.world = world;
            launch = world.CartPosition;
            this.offset = offset;
            Slot = slot;
            Id = id;
        }

        /// <summary>飞行方向供显示层控制图标旋转。</summary>
        internal int Direction => offset > 0 ? 1 : -1;

        /// <summary>触地之后抬手的归一化进度。</summary>
        internal float Lift => Mathf.InverseLerp(PickupGrasp, 1f, Pickup);

        /// <summary>避开墙角和车身。拖动车斗覆盖原落点时暂移到较近且可达的车道边界。</summary>
        internal float TargetX
        {
            get
            {
                float min = world.WallInset + 1f;
                float max = world.Width - min;
                float x = Mathf.Clamp(world.CartAt(launch) + offset, min, max);
                float dx = x - world.CartX;
                if (Mathf.Abs(dx) >= CartGap) return x;
                float shift = dx < 0 ? -CartGap : CartGap;
                float near = world.CartX + shift;
                return near >= min && near <= max ? near : world.CartX - shift;
            }
        }

        /// <summary>装备从车斗抛向地面，员工到达后将工具、帽子、服装分别提至手边、头顶和胸前。</summary>
        internal Vector2 Position
        {
            get
            {
                float radius = world.EquipmentSize * 0.5f;
                float ground = 2f + radius;
                if (Flight < 1f)
                {
                    float start = world.Basket.y;
                    float arc = 4f * (74f - radius - (start + ground) * 0.5f);
                    return new Vector2(Mathf.Lerp(world.CartAt(launch), TargetX, Flight),
                        Mathf.Lerp(start, ground, Flight) + arc * Flight * (1f - Flight));
                }
                float height = Floor + world.WorkerHeight * (Slot switch
                {
                    GearSlot.Hat => 1f,
                    GearSlot.Suit => 0.43f,
                    _ => 0.56f
                });
                return new Vector2(TargetX, Mathf.SmoothStep(ground, height, Lift));
            }
        }
    }

    /// <summary>按装备部位预占成功后才中断采集或投掷。保留旧穿戴、已装货物、出洞动作与停工时钟。</summary>
    internal bool RequestEquipment(Worker w, GearSlot slot, int id)
    {
        if (w == null || !Workers.Contains(w) || w.Delivery != null ||
            !game.ReserveEquipment(w.Porter, w.Index, slot, id)) return false;

        w.Delivery = new EquipmentDrop(this, slot, id, EquipmentOffset(w));
        ReleaseVein(w);
        ReleaseReservation(w);
        w.Throw = 0;
        if (w.Pose is WorkerPose.Walk or WorkerPose.Throw)
            w.Pose = w.Load > 0 ? WorkerPose.Carry : WorkerPose.Idle;
        else if (w.Pose == WorkerPose.CeilingMine && !w.Resting)
            w.Pose = WorkerPose.CeilingClimb;
        return true;
    }

    /// <summary>优先往员工所在一侧抛，落点避开车身和其他在途装备。两侧都拥挤时仍允许独立领取。</summary>
    private float EquipmentOffset(Worker w)
    {
        int side = w.Position.x < CartX ? -1 : 1;
        float spacing = EquipmentSize + 6f;
        for (int i = 0; i < 2; ++i, side = -side)
        {
            float room = (side < 0 ? CartX : Width - CartX) - WallInset;
            for (float reach = 166f; reach <= Mathf.Min(room, 340f); reach += spacing)
            {
                float x = CartX + side * reach;
                if (Mathf.Abs(x - w.Position.x) < spacing) continue;
                bool occupied = false;
                foreach (var other in Workers)
                    if (other.Delivery != null && Mathf.Abs(x - other.Delivery.TargetX) < spacing - 0.01f)
                    {
                        occupied = true;
                        break;
                    }
                if (!occupied) return side * reach;
            }
        }
        return CartX < Width * 0.5f ? 166f : -166f;
    }

    /// <summary>飞行时侧挖矿工收镐回墙。返回落地后的可用时长，预设取消库存占用时同步撤回。</summary>
    private float AdvanceEquipment(Worker w, float dt)
    {
        var drop = w.Delivery;
        if (!game.HasReservation(w.Porter, w.Index))
        {
            w.Delivery = null;
            return dt;
        }
        float left = (1f - drop.Flight) * EquipmentFlightTime;
        if (dt > 0 && left > 0 && w.Pose is WorkerPose.WallMine or WorkerPose.WallDescend)
        {
            // 骨架用 0.6 个换手周期收镐。缓慢降回墙面后再按取货速度赶路。
            float speed = 0.6f * WallStride * WorkerHeight / EquipmentFlightTime;
            MoveOnLoop(w, DistanceAt(w.Position), drop.TargetX - WallInset, speed, Mathf.Min(dt, left));
        }
        drop.Flight = Mathf.Min(1f, drop.Flight + dt / EquipmentFlightTime);
        return Mathf.Max(0, dt - left);
    }

    /// <summary>落地后沿原路径专程取货，到场才抬起装备。先结束模拟再提交，避免同步回调重复领取。</summary>
    private void FetchEquipment(Worker w, float speed, float dt)
    {
        var drop = w.Delivery;
        speed = Mathf.Max(speed, PickupSpeed);
        if (w.Position.y != Floor)
        {
            MoveOnLoop(w, DistanceAt(w.Position), drop.TargetX - WallInset, speed, dt);
            return;
        }
        if (WalkGround(w, drop.TargetX, speed, dt))
        {
            drop.Pickup = 0;
            return;
        }
        w.Pose = w.Load > 0 ? WorkerPose.Carry : WorkerPose.Idle;
        drop.Pickup += dt / PickupTime;
        if (drop.Pickup < 1f) return;
        w.Delivery = null;
        game.CollectEquipment(w.Porter, w.Index);
    }
    #endregion

    #region 左键点击与长按拖放
    internal const float DragHoldTime = 0.3f;
    internal event System.Action<Worker, Vector2> WorkerInspected;
    internal event System.Action<Vector2> WorkerDragged;
    private Worker pressedWorker;
    private bool canDragAtPress;
    private (Worker sleeper, Chunk chunk, Vein vein) pendingTap;
    private Vector2 pressPoint, grabOffset;

    /// <summary>按下已锁定员工，包含等待长按和正在拖动两种阶段。</summary>
    internal bool HasPress => pressedWorker != null;

    /// <summary>可见工人和可点击的矿物均需拦截桌面穿透。</summary>
    internal bool HitTest(Vector2 point) => WorkerAt(point) != null || PickMineral(point) != default;

    /// <summary>左键按下时锁定工人、抓取资格和短按目标，未按到人时立即采矿或拾取。</summary>
    internal void Press(Vector2 point)
    {
        if (HasPress) return;
        pressedWorker = WorkerAt(point);
        if (pressedWorker == null)
        {
            Pointer(point, true);
            return;
        }
        pressPoint = point;
        pendingTap = TapAt(point);
        canDragAtPress = pressedWorker.CanDrag;
        grabOffset = (point - BodyOrigin(pressedWorker)) / WorkerHeight;
    }

    /// <summary>按下和长按成立时均可抓取才中断工作并打开一次装备页。后续只更新位置。</summary>
    internal void Hold(Vector2 point, float elapsed)
    {
        var w = pressedWorker;
        if (w == null) return;
        bool started = w.Pose != WorkerPose.Drag;
        if (started)
        {
            if (elapsed < DragHoldTime) return;
            if (!canDragAtPress || !w.CanDrag)
            {
                CancelPress();
                return;
            }
            ReleaseVein(w);
            ReleaseReservation(w);
            if (w.Delivery != null) w.Delivery.Pickup = 0;
            if (w.Load > 0) DropCargo(w);
            Resume(w);
            w.Throw = w.Phase = 0;
            w.Pose = WorkerPose.Drag;
        }
        w.Position = ClampAirPosition(point - grabOffset * WorkerHeight);
        var center = w.Position + Vector2.up * (WorkerHeight * 0.5f);
        if (started) WorkerInspected?.Invoke(w, center);
        else WorkerDragged?.Invoke(center);
    }

    /// <summary>松手帧补采拖动，只有短按才处理原目标的唤醒、拾取或查看装备。</summary>
    internal void Release(Vector2 point, float elapsed)
    {
        Hold(point, elapsed);
        if (!HasPress) return;
        var worker = pressedWorker;
        bool dragged = worker.Pose == WorkerPose.Drag;
        var tap = pendingTap;
        CancelPress();
        if (!dragged) Tap(tap, pressPoint, worker);
    }

    /// <summary>失焦时丢弃待判定的短按，已拖起的员工与正常松手一样从最后位置落地。</summary>
    internal void CancelPress()
    {
        var w = pressedWorker;
        pressedWorker = null;
        pendingTap = default;
        if (w == null || w.Pose != WorkerPose.Drag) return;
        w.Phase = 0;
        if (w.Position.y > Floor + 2f * WorkerHeight)
            w.Pose = WorkerPose.Fall;
        else
        {
            w.Position.y = Floor;
            w.Pose = WorkerPose.Idle;
        }
    }

    /// <summary>按可见身体就近命中，查找唤醒目标时只考虑打盹的工人。</summary>
    private Worker WorkerAt(Vector2 point, bool restingOnly = false)
    {
        Worker nearest = null;
        float best = float.PositiveInfinity;
        foreach (var w in Workers)
        {
            if (w.Waiting || restingOnly && !w.Resting) continue;
            Vector2 d = point - BodyOrigin(w);
            float half = w.Pose is WorkerPose.CeilingMine or WorkerPose.CeilingClimb ? 0.41f : 0.36f;
            if (Mathf.Abs(d.x) > WorkerHeight * half || d.y < 0 || d.y > WorkerHeight * 1.04f) continue;
            d.y -= WorkerHeight * 0.52f;
            if (d.sqrMagnitude >= best) continue;
            nearest = w;
            best = d.sqrMagnitude;
        }
        return nearest;
    }

    /// <summary>把贴墙、侧挖、回墙与靠边打盹的骨架横移计入抓取位置。</summary>
    private Vector2 BodyOrigin(Worker w)
    {
        float climb = WallInset - WorkerHeight * WallReach;
        float offset = w.Pose switch
        {
            WorkerPose.WallClimb or WorkerPose.WallDescend => climb * w.Facing,
            WorkerPose.WallMine => WorkerHeight * MineReach * w.Facing,
            WorkerPose.WallReturn => Mathf.SmoothStep(WorkerHeight * MineReach, climb, w.Phase) * w.Facing,
            _ => PauseInset(w)
        };
        return w.Position + Vector2.right * offset;
    }

    /// <summary>拖到视口外时保留身体和落地点，横向边距也能容纳着地后的眩晕标记。</summary>
    private Vector2 ClampAirPosition(Vector2 p)
    {
        float margin = WorkerHeight * 0.48f;
        return new Vector2(Mathf.Clamp(p.x, margin, Width - margin), Mathf.Clamp(p.y, Floor, Height - WorkerHeight * 1.04f));
    }

    /// <summary>从静止自由落下，按触地时刻分割本步，只有触地后的时间计入眩晕。</summary>
    private void Fall(Worker w, float dt)
    {
        float height = w.Position.y - Floor;
        float distance = Gravity * (w.Phase + 0.5f * dt) * dt;
        if (distance < height)
        {
            w.Position.y -= distance;
            w.Phase += dt;
            return;
        }
        float contact = Mathf.Sqrt(w.Phase * w.Phase + 2f * height / Gravity) - w.Phase;
        w.Position.y = Floor;
        Stun(w, PauseKind.FallStun, Mathf.Clamp(contact, 0, dt));
    }
    #endregion

    #region 休息和眩晕
    /// <summary>每次破矿或装货只抽取一次。侧挖先收镐回到墙面，顶边已有吊索，搬运工已有地面支撑。</summary>
    private bool TryRest(Worker w)
    {
        if (game.NoBreaks || random.Next(100) >= game.Current(Talent.RestChance)) return false;
        w.PauseTime = 0;
        if (w.Pose == WorkerPose.WallMine)
        {
            w.Pose = WorkerPose.WallReturn;
            w.Phase = 0;
        }
        else w.Pause = PauseKind.Rest;
        return true;
    }

    /// <summary>拖放、回墙和停工期间不接单。跨过动作边界的时间计入下一阶段，研究效果立即生效。</summary>
    private float WorkTime(Worker w, float dt)
    {
        if (w.Pose == WorkerPose.Drag)
        {
            w.Phase += dt;
            return 0;
        }
        if (w.Pose == WorkerPose.Fall)
        {
            Fall(w, dt);
            if (w.Pose == WorkerPose.Fall) return 0;
        }
        if (w.Pose == WorkerPose.WallReturn)
        {
            float left = (1f - w.Phase) * ReturnToWallTime;
            if (!game.NoBreaks && dt < left - 0.00001f)
            {
                w.Phase += dt / ReturnToWallTime;
                return 0;
            }
            w.Pose = WorkerPose.WallClimb;
            w.Phase = 0;
            if (game.NoBreaks) return dt;
            w.Pause = PauseKind.Rest;
            dt = Mathf.Max(0, dt - left);
        }
        if (w.Pause == PauseKind.None) return dt;
        w.PauseTime += dt;
        float limit = w.Stunned ? game.StunSeconds :
            game.NoBreaks ? 0 : MineGame.Seconds(game.Current(Talent.RestTime));
        float remaining = w.PauseTime - limit;
        if (remaining < -0.00001f) return 0;
        Resume(w);
        return Mathf.Clamp(remaining, 0, dt);
    }

    /// <summary>保留脚底坐标和已装货物，下一步按实际车位与空闲目标继续工作。</summary>
    private static void Resume(Worker w)
    {
        w.Pause = PauseKind.None;
        w.PauseTime = 0;
    }

    /// <summary>侧墙唤醒点跟随贴墙后的身体。搬运工的手套和标记靠边时向屏幕内侧补偿。</summary>
    internal float PauseInset(Worker w)
    {
        if (!w.Resting && !w.Stunned) return 0;
        if (!w.Porter) return w.Pose == WorkerPose.WallClimb ? w.Facing * (WallInset - WorkerHeight * WallReach) : 0;
        float margin = WorkerHeight * (w.Stunned ? 0.48f : 0.365f);
        return Mathf.Clamp(w.Position.x, margin, Width - margin) - w.Position.x;
    }

    /// <summary>落矿只砸地面搬运工，下降穿过帽顶时插值判定命中。</summary>
    private void CheckImpact(Vector2 from, Vector2 to, float dt)
    {
        float contact = Floor + WorkerHeight + ChunkWidth * 0.4f;
        if (from.y <= contact || to.y > contact) return;
        float fraction = (from.y - contact) / (from.y - to.y);
        float x = Mathf.Lerp(from.x, to.x, fraction);
        float reach = WorkerHeight * 0.26f + ChunkWidth * 0.4f;
        foreach (var w in Workers)
        {
            if (!w.Porter || w.Entering || w.InAir || Mathf.Abs(w.Position.x + PauseInset(w) - x) > reach) continue;
            Stun(w, PauseKind.Stun, fraction * dt);
        }
    }

    /// <summary>受击或摔落释放散矿预订，待取装备留在地面。重置停工时钟并扣除本步碰撞前的时间。</summary>
    private void Stun(Worker w, PauseKind cause, float beforeImpact)
    {
        ReleaseReservation(w);
        if (w.Delivery != null) w.Delivery.Pickup = 0;
        w.Pause = cause;
        w.PauseTime = -beforeImpact;
        w.Throw = w.Phase = 0;
        w.Pose = w.Load > 0 ? WorkerPose.Carry : WorkerPose.Idle;
    }
    #endregion

    #region 出洞与翻滚
    private const float LaunchGap = 0.16f;
    private const float FlightTime = 0.54f;
    private const float RollTime = 0.42f;
    private const float RiseTime = 0.26f;
    /// <summary>滚动相位与团身半径共用同一尺寸。</summary>
    private float RollDistance => 105f * Scale;
    private float launchCooldown;

    /// <summary>新档、读档和招募都从等待出洞开始，按加入顺序逐个弹出。</summary>
    private Worker NewWorker(bool porter, int index) => new Worker
    {
        Porter = porter, Index = index, Position = new Vector2(CartX, 16f)
    };

    /// <summary>轮到当前工人时锁定发射点和方向。离洞后移车不会把工人带走。</summary>
    private void EnterMine(Worker w, float dt)
    {
        if (w.Waiting)
        {
            if (launchCooldown > 0) return;
            launchCooldown = LaunchGap;
            w.Waiting = false;
            w.LaunchPosition = CartPosition;
            w.Facing = CartPosition < 0.5f ? 1 : -1;
            PositionEntrance(w);
            WorkerLaunched?.Invoke();
            return;
        }
        w.EntryTime += dt;
        PositionEntrance(w);
    }

    /// <summary>按团身周长滚动。窄屏放大时先缩短腾空距离，确保滚完仍在两侧墙之间。</summary>
    private void PositionEntrance(Worker w)
    {
        float start = CartAt(w.LaunchPosition);
        float reach = (w.Porter ? 164f : 206f) - w.Index % 3 * 9f;
        float room = w.Facing < 0 ? start : Width - start;
        reach = Mathf.Min(reach, room - WallInset - RollDistance);
        float t = w.EntryTime;
        if (t < FlightTime)
        {
            w.Pose = WorkerPose.Eject;
            w.Phase = t / FlightTime;
            float arc = w.Porter ? 246f : 294f;
            float y = Mathf.Lerp(16f, Floor, w.Phase) + arc * w.Phase * (1f - w.Phase);
            w.Position = new Vector2(start + w.Facing * reach * w.Phase, y);
            return;
        }
        t -= FlightTime;
        float roll = Mathf.Clamp01(t / RollTime);
        float progress = roll * (2f - roll);
        w.Position = new Vector2(start + w.Facing * (reach + RollDistance * progress), Floor);
        if (t < RollTime)
        {
            w.Pose = WorkerPose.Roll;
            w.Phase = progress;
            return;
        }
        t -= RollTime;
        w.Pose = t < RiseTime ? WorkerPose.Rise : WorkerPose.Idle;
        w.Phase = t < RiseTime ? t / RiseTime : 0f;
    }
    #endregion

    #region 矿工
    /// <summary>矿点破碎、换装或抓起时清除双方关联，未完成的挥镐不带到下一个目标。</summary>
    private static void ReleaseVein(Worker w)
    {
        if (w.Target != null) w.Target.Owner = null;
        w.Target = null;
        w.Swing = 0;
    }

    /// <summary>地面与抱矿共用 Move 步幅，顶边独立换手。侧墙由实际升降距离驱动。</summary>
    private void AdvanceStride(Worker w, float distance, float dt)
    {
        float stride = w.Pose == WorkerPose.CeilingClimb ? 1.1f : WalkStride;
        w.Phase = Mathf.Repeat(w.Phase + Mathf.Min(4.2f * dt, Mathf.Abs(distance) / (WorkerHeight * stride)), 1f);
    }

    /// <summary>寻矿和取装备共用环路。仍在路上时按真实升降距离换手，转向保留抓点。</summary>
    private bool MoveOnLoop(Worker w, float start, float goal, float speed, float dt)
    {
        float delta = Delta(start, goal);
        if (Mathf.Abs(delta) <= 0.01f) return false;
        float move = Mathf.Clamp(delta, -speed * dt, speed * dt);
        float previousY = w.Position.y;
        Follow(w, start + move, delta);
        if (w.Pose is WorkerPose.WallClimb or WorkerPose.WallDescend)
        {
            float travel = w.Position.y - previousY;
            w.Phase = Mathf.Repeat(w.Phase + travel / (WorkerHeight * WallStride), 1f);
        }
        else AdvanceStride(w, move, dt);
        return true;
    }

    /// <summary>从墙脚回到路径，按最短路寻矿，落镐时读取本人的装备伤害，破矿后判定休息。</summary>
    private void MoveMiner(Worker w, float speed, float cadence, float dt)
    {
        if (w.Position.y == Floor && (w.Position.x < WallInset || w.Position.x > Width - WallInset))
        {
            float edge = Mathf.Clamp(w.Position.x, WallInset, Width - WallInset);
            float x = Mathf.MoveTowards(w.Position.x, edge, speed * dt);
            w.Pose = WorkerPose.Walk;
            w.Facing = edge > w.Position.x ? 1 : -1;
            AdvanceStride(w, x - w.Position.x, dt);
            w.Position.x = x;
            return;
        }
        float start = DistanceAt(w.Position);
        float goal = 0f;
        if (w.Target == null)
        {
            float best = float.MaxValue;
            foreach (var vein in Veins)
            {
                if (vein.Owner != null) continue;
                float candidate = Destination(vein);
                float distance = Mathf.Abs(Delta(start, candidate));
                if (distance >= best) continue;
                best = distance;
                goal = candidate;
                w.Target = vein;
            }
            if (w.Target != null) w.Target.Owner = w;
            else goal = Camp(w) - WallInset;
        }
        else goal = Destination(w.Target);

        if (MoveOnLoop(w, start, goal, speed, dt)) return;
        if (w.Target == null)
        {
            w.Pose = WorkerPose.Idle;
            w.Facing = w.Position.x < CartX ? -1 : 1;
            return;
        }

        int side = w.Target.Side;
        w.Pose = side == 0 ? WorkerPose.CeilingMine : WorkerPose.WallMine;
        if (side != 0) w.Facing = side;
        w.Swing += dt * cadence;
        w.Phase = Mathf.Min(w.Swing, 1f);
        if (w.Swing < 1f) return;
        w.Swing -= 1f;
        if (Strike(w.Target, game.EquipmentValue(false, w.Index))) TryRest(w);
    }
    #endregion

    #region 搬运
    /// <summary>预订最近的可用散矿，重叠时先取前景。</summary>
    private void Reserve(Worker w)
    {
        w.Reserved = FindAvailable(w);
        if (w.Reserved != null) w.Reserved.Owner = w;
    }

    /// <summary>从脚下向两侧查找，空手全场寻矿，带货只取比当前矿车更近的矿，不限矿级。</summary>
    internal Chunk FindAvailable(Worker w)
    {
        if (placedCount == Airborne.Count) return null;
        float nearest = w.Load == 0 ? float.MaxValue : Mathf.Abs(CartX - w.Position.x);
        if (surfaceRevision == GroundRevision && surface.Count <= VisibleDepth)
            return ClosestIn(surface, w, ref nearest, false);

        float width = ChunkWidth;
        int center = Mathf.Clamp((int)(CompactX(w.Position.x) / width), 0, columns.Count - 1);
        var result = ClosestIn(FrontAt(center), w, ref nearest, false);
        for (int radius = 1; center + radius < columns.Count || center - radius >= 0; ++radius)
        {
            // 压掉车道只会缩短距离。两列之间完整列的总宽度是下界，留出浮点舍入余量。
            if ((radius - 1) * width > nearest + 0.01f) break;
            // 绘制时右列在后，因此距离相等时只有新访问的右列可以替换现有目标。
            if (center + radius < columns.Count)
                result = ClosestIn(FrontAt(center + radius), w, ref nearest, result != null) ?? result;
            if (center - radius >= 0)
                result = ClosestIn(FrontAt(center - radius), w, ref nearest, false) ?? result;
        }
        return result;
    }

    /// <summary>倒序查找未预订且未淡出的同列候选，按实际横坐标保留最前面的等距目标。</summary>
    private static Chunk ClosestIn(List<Chunk> visible, Worker w, ref float nearest, bool preferEqual)
    {
        Chunk result = null;
        for (int i = visible.Count - 1; i >= 0; --i)
        {
            var c = visible[i];
            if (c.Owner != null || c.Fading) continue;
            float distance = Mathf.Abs(w.Position.x - c.TargetX);
            if (distance > nearest || distance == nearest && !preferEqual) continue;
            nearest = distance;
            result = c;
            preferEqual = false;
        }
        return result;
    }

    /// <summary>逐块装货，满载或没有比车更近的矿时返程。换手套和移车后复核预订，保留已装货物。</summary>
    private void MovePorter(Worker w, float speed, float dt)
    {
        int capacity = game.EquipmentValue(true, w.Index);
        float distance = CartX - w.Position.x;
        if (w.Reserved != null && (w.Load >= capacity ||
            w.Load > 0 && Mathf.Abs(w.Reserved.TargetX - w.Position.x) >= Mathf.Abs(distance)))
            ReleaseReservation(w);
        if (w.Reserved == null && w.Load < capacity && w.Throw <= 0) Reserve(w);
        if (w.Reserved != null && Mathf.Abs(w.Position.x - w.Reserved.TargetX) <= ChunkWidth * 0.5f)
        {
            w.CargoTiers.Add(w.Reserved.Tier);
            RemoveChunk(w.Reserved);
            w.Pose = WorkerPose.Carry;
            if (TryRest(w)) return;
            if (w.Load < capacity) Reserve(w);
        }

        if (w.Load > 0 && w.Reserved == null && Mathf.Abs(distance) <= 110f)
        {
            w.Facing = distance >= 0f ? 1 : -1;
            Throw(w, dt);
            return;
        }
        w.Throw = 0f;
        float goal = w.Reserved?.TargetX ?? (w.Load > 0 ? CartX : Camp(w));
        if (WalkGround(w, goal, speed, dt)) return;
        w.Pose = w.Load > 0 ? WorkerPose.Carry : WorkerPose.Idle;
        w.Facing = w.Position.x < CartX ? -1 : 1;
    }

    /// <summary>搬运和取装备共用的底边行走。按剩余距离判定到达，避免帧尾极短子步导致突然转身。</summary>
    private bool WalkGround(Worker w, float goal, float speed, float dt)
    {
        float remaining = goal - w.Position.x;
        if (Mathf.Abs(remaining) < 0.01f) return false;
        float dx = Mathf.Clamp(remaining, -speed * dt, speed * dt);
        w.Position.x += dx;
        w.Facing = remaining > 0 ? 1 : -1;
        w.Pose = w.Load > 0 ? WorkerPose.Carry : WorkerPose.Walk;
        AdvanceStride(w, dx, dt);
        return true;
    }

    /// <summary>抛投和被拖起时都从当前手持位置离手，靠边打盹时跟随身体补偿。</summary>
    private Vector2 CargoOrigin(Worker w) =>
        BodyOrigin(w) + new Vector2(w.Facing * WorkerHeight * 0.32f, WorkerHeight * 0.65f);

    /// <summary>在抓起前的位置按各自矿级放下全部货物，落点在手边散开并避开矿车通道。</summary>
    private void DropCargo(Worker w)
    {
        var from = CargoOrigin(w);
        for (int i = 0; i < w.Load; ++i)
        {
            float x = from.x + (i - (w.Load - 1) * 0.5f) * ChunkWidth * 0.6f;
            // 车道两侧压缩到同一条分界线，稍微向外留量，避免还原横坐标时跳到车的另一侧。
            if (Mathf.Abs(x - CartX) <= CartGap)
                x = x < CartX ? CartX - CartGap - 0.01f : CartX + CartGap + 0.01f;
            float offset = Mathf.Clamp(CompactX(x), ChunkMargin, FreeWidth - ChunkMargin);
            DropChunk(from, w.CargoTiers[i], offset, 0);
        }
        w.CargoTiers.Clear();
    }

    /// <summary>按拾取顺序和原矿级向矿车逐块抛出，给同一趟货物不同的弧高。</summary>
    private void Throw(Worker w, float dt)
    {
        w.Pose = WorkerPose.Throw;
        w.Throw += dt;
        w.Phase = Mathf.Min(1f, w.Throw / ThrowTime);
        if (w.Throw < ThrowTime) return;
        var from = CargoOrigin(w);
        for (int i = 0; i < w.Load; ++i)
            Launch(from, w.CargoTiers[i], Travel.Flying, TossDuration, 4f * (40f + i * 12f));
        w.CargoTiers.Clear();
        w.Throw = 0;
    }
    #endregion
}
