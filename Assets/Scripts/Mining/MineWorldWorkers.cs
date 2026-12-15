using UnityEngine;

/// <summary>沿矩形边界寻路的矿工和仅在底边工作的搬运工。</summary>
internal sealed partial class MineWorld
{
    #region 工人状态与路径
    private const float ThrowTime = 0.32f;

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
    /// <summary>矿工敲碎矿脉或搬运工实际装入一块时只抽取一次。休息中不占用下一份工作。</summary>
    private bool TryRest(Worker w)
    {
        if (game.NoBreaks || random.Next(100) >= game.Current(Talent.RestChance)) return false;
        w.Pause = PauseKind.Rest;
        w.PauseTime = 0;
        return true;
    }

    /// <summary>使用矿场模拟时间。升级缩短当前倒计时，免休息立即唤醒全员。</summary>
    private float WorkTime(Worker w, float dt)
    {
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
            if (w.Porter) d.x -= PauseInset(w);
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

    /// <summary>搬运工停工时让靠边的手套和标记留在屏幕内，身体命中与骨架使用相同的横向补偿。</summary>
    internal float PauseInset(Worker w)
    {
        if (!w.Resting && !w.Stunned) return 0;
        float margin = WorkerHeight * (w.Stunned ? 0.48f : 0.365f);
        return Mathf.Clamp(w.Position.x, margin, Width - margin) - w.Position.x;
    }

    /// <summary>按当前搬运工身高与矿块半径插值命中位置，避免低帧率穿透。每块矿只在下降穿过时判定一次。</summary>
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
            if (w.Reserved != null)
            {
                w.Reserved.Owner = null;
                w.Reserved = null;
            }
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
    /// <summary>按可达距离预订最近空闲矿点。目标被鼠标提前挖完时重新分配。</summary>
    private void MoveMiner(Worker w, float speed, float cadence, float dt)
    {
        float start = DistanceAt(w.Position);
        if (w.Target == null)
        {
            float best = float.MaxValue;
            foreach (var vein in Veins)
            {
                if (vein.Owner != null) continue;
                float distance = Mathf.Abs(Delta(start, Destination(vein)));
                if (distance >= best) continue;
                best = distance;
                w.Target = vein;
            }
            if (w.Target != null) w.Target.Owner = w;
        }

        float goal = w.Target != null ? Destination(w.Target) : Camp(w) - WallInset;
        float delta = Delta(start, goal);
        if (Mathf.Abs(delta) > 0.01f)
        {
            float move = Mathf.Clamp(delta, -speed * dt, speed * dt);
            Follow(w, start + move, delta);
            float stride = w.Pose == WorkerPose.CeilingClimb ? 1.1f : 1.45f;
            w.Phase = Mathf.Repeat(w.Phase + Mathf.Min(4.2f * dt, Mathf.Abs(move) / (WorkerHeight * stride)), 1f);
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
        float nearest = w.Load == 0 ? float.MaxValue : 42f;
        var visible = Surface();
        for (int i = visible.Count - 1; i >= 0; --i)
        {
            var c = visible[i];
            if (c.Owner != null || w.Load > 0 && c.Tier != w.Cargo) continue;
            float distance = Mathf.Abs(w.Position.x - c.TargetX);
            if (distance >= nearest) continue;
            nearest = distance;
            w.Reserved = c;
        }
        if (w.Reserved != null) w.Reserved.Owner = w;
    }

    /// <summary>进入半块矿的距离时装货，从任意一侧接近矿车。投掷前矿车被拖远则保留货物、重新接近。</summary>
    private void MovePorter(Worker w, float speed, float dt)
    {
        int capacity = game.Current(Talent.Glove);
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
        float dx = Mathf.Clamp(goal - w.Position.x, -speed * dt, speed * dt);
        if (Mathf.Abs(dx) < 0.01f)
        {
            w.Pose = w.Load > 0 ? WorkerPose.Carry : WorkerPose.Idle;
            w.Facing = w.Position.x < CartX ? -1 : 1;
            return;
        }
        w.Position.x += dx;
        w.Facing = dx > 0 ? 1 : -1;
        w.Pose = w.Load > 0 ? WorkerPose.Carry : WorkerPose.Walk;
        w.Phase = Mathf.Repeat(w.Phase + Mathf.Min(dt * 4.2f, Mathf.Abs(dx) / (WorkerHeight * 1.45f)), 1f);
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
