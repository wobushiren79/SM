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
    // Move 两步共 0.708 个模型单位，转向 62° 后投影到屏幕约为身高的三分之一。
    private const float WalkStride = 0.333f;
    // 侧墙每次换手，支撑手和对侧脚尖相对躯干移动 0.45 个模型单位。
    internal const float WallStride = 0.48f;

    internal enum PauseKind { None, Rest, Stun }

    internal sealed class Worker
    {
        internal bool Porter;
        internal int Index, Facing = -1, Cargo, Load;
        internal float Swing, Phase, Throw;
        internal bool Waiting = true;
        internal float LaunchPosition, EntryTime;
        internal Vector2 Position;
        internal WorkerPose Pose;
        internal Vein Target;
        internal Chunk Reserved;
        internal PauseKind Pause;
        internal float PauseTime;

        /// <summary>休息允许鼠标催工，眩晕只能等恢复。</summary>
        internal bool Resting => Pause == PauseKind.Rest;

        /// <summary>落矿冲击会中断休息，两种状态互斥。</summary>
        internal bool Stunned => Pause == PauseKind.Stun;

        /// <summary>包括排队、空中团身、着地翻滚和起身，期间不接矿场任务。</summary>
        internal bool Entering => Waiting || Pose is WorkerPose.Eject or WorkerPose.Roll or WorkerPose.Rise;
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

    /// <summary>回墙途中不接单，到墙后才开始休息。跨过动作边界的时间计入下一阶段，免休息立即生效。</summary>
    private float WorkTime(Worker w, float dt)
    {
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

    /// <summary>按当前身高和靠边补偿判断睡着的员工，重叠时选择距点击最近的一名。</summary>
    private bool WakeAt(Vector2 point, bool press)
    {
        Worker nearest = null;
        float best = float.PositiveInfinity;
        foreach (var w in Workers)
        {
            if (!w.Resting) continue;
            Vector2 d = point - w.Position;
            d.x -= PauseInset(w);
            float half = w.Pose == WorkerPose.CeilingMine ? 0.41f : 0.36f;
            if (Mathf.Abs(d.x) > WorkerHeight * half || d.y < 0 || d.y > WorkerHeight * 1.04f) continue;
            d.y -= WorkerHeight * 0.52f;
            if (d.sqrMagnitude >= best) continue;
            nearest = w;
            best = d.sqrMagnitude;
        }
        if (nearest == null) return false;
        if (press) Resume(nearest);
        return true;
    }

    /// <summary>侧墙唤醒点跟随贴墙后的身体。搬运工的手套和标记靠边时向屏幕内侧补偿。</summary>
    internal float PauseInset(Worker w)
    {
        if (!w.Resting && !w.Stunned) return 0;
        if (!w.Porter) return w.Pose == WorkerPose.WallClimb ? w.Facing * (WallInset - WorkerHeight * WallReach) : 0;
        float margin = WorkerHeight * (w.Stunned ? 0.48f : 0.365f);
        return Mathf.Clamp(w.Position.x, margin, Width - margin) - w.Position.x;
    }

    /// <summary>下降穿过帽顶时插值判定命中，解除搬运预订并让超时目标立即开始淡出。</summary>
    private void CheckImpact(Vector2 from, Vector2 to, float dt)
    {
        float contact = Floor + WorkerHeight + ChunkWidth * 0.4f;
        if (from.y <= contact || to.y > contact) return;
        float fraction = (from.y - contact) / (from.y - to.y);
        float x = Mathf.Lerp(from.x, to.x, fraction);
        float reach = WorkerHeight * 0.26f + ChunkWidth * 0.4f;
        foreach (var w in Workers)
        {
            if (!w.Porter || w.Entering || Mathf.Abs(w.Position.x + PauseInset(w) - x) > reach) continue;
            ReleaseReservation(w);
            w.Pause = PauseKind.Stun;
            // 本步工人尚未推进，扣除碰撞前的时间。后续落矿命中只重置眩晕时间。
            w.PauseTime = -fraction * dt;
            w.Throw = w.Phase = 0;
            w.Pose = w.Load > 0 ? WorkerPose.Carry : WorkerPose.Idle;
        }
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
    /// <summary>地面与抱矿共用 Move 步幅，顶边独立换手。侧墙由实际升降距离驱动。</summary>
    private void AdvanceStride(Worker w, float distance, float dt)
    {
        float stride = w.Pose == WorkerPose.CeilingClimb ? 1.1f : WalkStride;
        w.Phase = Mathf.Repeat(w.Phase + Mathf.Min(4.2f * dt, Mathf.Abs(distance) / (WorkerHeight * stride)), 1f);
    }

    /// <summary>按最短路径预订和移动，侧墙按实际高度差换手。破矿后判定休息，目标被抢先挖完时重新分配。</summary>
    private void MoveMiner(Worker w, float speed, float cadence, float dt)
    {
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

        float delta = Delta(start, goal);
        if (Mathf.Abs(delta) > 0.01f)
        {
            float move = Mathf.Clamp(delta, -speed * dt, speed * dt);
            float previousY = w.Position.y;
            Follow(w, start + move, delta);
            if (w.Pose is WorkerPose.WallClimb or WorkerPose.WallDescend)
            {
                // 下爬沿同一条手脚轨迹反向走，换向保留抓点。限频会让高速移动时的支撑手滑走。
                float travel = w.Position.y - previousY;
                w.Phase = Mathf.Repeat(w.Phase + travel / (WorkerHeight * WallStride), 1f);
            }
            else AdvanceStride(w, move, dt);
            return;
        }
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
        if (Strike(w.Target, game.Current(Talent.Pick))) TryRest(w);
    }
    #endregion

    #region 搬运
    /// <summary>按可见散矿的实际距离预订，重叠时先取前景，有货时只在附近补同级矿。</summary>
    private void Reserve(Worker w)
    {
        w.Reserved = FindAvailable(w);
        if (w.Reserved != null) w.Reserved.Owner = w;
    }

    /// <summary>从脚下分区向两边扩展，空手全局寻矿，带货仅补严格小于 42 像素的同级矿。</summary>
    internal Chunk FindAvailable(Worker w)
    {
        if (placedCount == Airborne.Count) return null;
        float nearest = w.Load == 0 ? float.MaxValue : 42f;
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
            if (c.Owner != null || c.Fading || w.Load > 0 && c.Tier != w.Cargo) continue;
            float distance = Mathf.Abs(w.Position.x - c.TargetX);
            if (distance > nearest || distance == nearest && !preferEqual) continue;
            nearest = distance;
            result = c;
            preferEqual = false;
        }
        return result;
    }

    /// <summary>按目标剩余距离判断到达，空手和抱矿共用步幅。投掷前矿车被拖远则保留货物、重新接近。</summary>
    private void MovePorter(Worker w, float speed, float dt, int capacity)
    {
        if (w.Reserved == null && w.Load < capacity && w.Throw <= 0) Reserve(w);
        if (w.Reserved != null && Mathf.Abs(w.Position.x - w.Reserved.Position.x) <= ChunkWidth * 0.5f)
        {
            ++w.Load;
            w.Cargo = w.Reserved.Tier;
            RemoveChunk(w.Reserved);
            w.Pose = WorkerPose.Carry;
            if (TryRest(w)) return;
            if (w.Load < capacity) Reserve(w);
        }

        float distance = CartX - w.Position.x;
        if (w.Load > 0 && w.Reserved == null && Mathf.Abs(distance) <= 110f)
        {
            w.Facing = distance >= 0f ? 1 : -1;
            Throw(w, dt);
            return;
        }
        w.Throw = 0f;
        float goal = w.Reserved?.TargetX ?? (w.Load > 0 ? CartX : Camp(w));
        // 帧尾子步可能极短，不能用限速后的位移判断到达，否则会在赶路中切回待命朝向。
        float remaining = goal - w.Position.x;
        if (Mathf.Abs(remaining) < 0.01f)
        {
            w.Pose = w.Load > 0 ? WorkerPose.Carry : WorkerPose.Idle;
            w.Facing = w.Position.x < CartX ? -1 : 1;
            return;
        }
        float dx = Mathf.Clamp(remaining, -speed * dt, speed * dt);
        w.Position.x += dx;
        w.Facing = remaining > 0 ? 1 : -1;
        w.Pose = w.Load > 0 ? WorkerPose.Carry : WorkerPose.Walk;
        AdvanceStride(w, dx, dt);
    }

    /// <summary>从面向矿车的一侧抛出手中各块矿石，给同一趟货物不同的弧高。</summary>
    private void Throw(Worker w, float dt)
    {
        w.Pose = WorkerPose.Throw;
        w.Throw += dt;
        w.Phase = Mathf.Min(1f, w.Throw / ThrowTime);
        if (w.Throw < ThrowTime) return;
        var from = w.Position + new Vector2(w.Facing * WorkerHeight * 0.32f, WorkerHeight * 0.65f);
        for (int i = 0; i < w.Load; ++i)
            Launch(from, w.Cargo, Travel.Flying, TossDuration, 4f * (40f + i * 12f));
        w.Load = 0;
        w.Cargo = 0;
        w.Throw = 0;
    }
    #endregion
}
