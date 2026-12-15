using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>角色动作。出洞、翻滚、起身分段，侧墙区分上爬与下爬，开采相位到达 1 时镐喙击中矿脉。</summary>
public enum WorkerPose
{
    Idle, Walk, WallClimb, CeilingClimb, WallMine, CeilingMine, Carry, Throw, Eject, Roll, Rise, WallDescend, WallReturn
}

/// <summary>以原 Worker 的 Idle / Move 为底层，按实际移动或工作进度覆盖骨骼。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public sealed partial class WorkerRig : MonoBehaviour
{
    #region 绑定与生命周期
    public const float Height = 1.88f;
    // 正交相机朝 +Z。每人前后各留一个最大身高，容纳转身、装备、描边和停工标记。
    internal const float DepthStep = 2f * MineWorld.Body * MineGame.MaxSize * 0.01f;
    // 侧墙和顶边到脚底的距离与身高同倍率变化，局部握点只取不随设置改变的比例。
    private const float ClimbOffset = Height * (MineWorld.Wall / MineWorld.Body - MineWorld.WallReach);
    // 侧挖时靠矿沿借力，保持寻路根节点和矿点坐标不动。
    internal const float MineOffset = Height * 0.24f;
    private const float TetherHeight = Height * MineWorld.Ceiling / MineWorld.Body - 0.035f;
    private static readonly int Moving = Animator.StringToHash("IsMoving");
    private static readonly int Expression = Shader.PropertyToID("_Expression");

    private const float PoseInterval = 1f / 30f;
    private PlayableGraph graph;
    private AnimatorControllerPlayable controller;
    private AnimationPlayableOutput output;
    private Animator animator;
    private AnimationGroup group;
    private bool sampling, pending;
    private float pendingDelta;
    private float sampleClock, sampleDelta;
    private bool positioned;
    private Vector3 lastPosition;
    private float lastYaw = float.NaN;
    private Quaternion rootRotation;
    private Transform rig, hips, spine, head, hat, pick, ore, nearRope, farRope;
    private Limb left, right;
    private SkinnedMeshRenderer body;
    private MaterialPropertyBlock face;

    private WorkerPose pose;
    private int facing = 1, level, cargo, oreTier;
    private float phase, poseOffset;
    private WallFrame wallFrame, startFrame;
    private float transfer = 1f;

    /// <summary>第一次设置动作时绑定原骨架及握点，兼容编辑器临时预览实例。</summary>
    private void Bind()
    {
        rig = transform.Find("Rig");
        hips = rig.Find("Hips");
        spine = hips.Find("Spine");
        head = spine.Find("Head");
        left = new Limb(hips, spine, 1);
        right = new Limb(hips, spine, -1);
        body = GetComponentInChildren<SkinnedMeshRenderer>(true);
        BindMeshes();
        face = new MaterialPropertyBlock();
        body.GetPropertyBlock(face);
        WorkerGear.Retain(body.sharedMaterial);
        if (group != null || Application.isPlaying) BindController();
    }

    /// <summary>只给矿场实例换用烘焙网格，沿用原四权重蒙皮。缺资源或自定义发型时保留原模型。</summary>
    private void BindMeshes()
    {
        var skin = LoadResourcesUtil.SyncLoadData<Mesh>("MineWorkerBody");
        if (skin && body.sharedMesh && body.sharedMesh.name == "Skin" &&
            skin.bindposeCount == body.sharedMesh.bindposeCount)
            body.sharedMesh = skin;

        var part = head.Find("Hair/SidePart");
        if (!part || !part.TryGetComponent<MeshFilter>(out var filter) ||
            !filter.sharedMesh || filter.sharedMesh.name != "SidePart") return;
        var hair = LoadResourcesUtil.SyncLoadData<Mesh>("MineWorkerHair");
        if (hair) filter.sharedMesh = hair;
    }

    /// <summary>创建矿场模型时指定采样组，绑定时再创建动画图。独立预览不需要加入组。</summary>
    internal void Join(AnimationGroup animationGroup) => group = animationGroup;

    /// <summary>每人保留独立控制器和输出，同组共用手动动画图，单独预览仍可独立推进。</summary>
    private void BindController()
    {
        animator = GetComponent<Animator>();
        var source = animator.runtimeAnimatorController;
        if (!source) return;
        animator.runtimeAnimatorController = null;
        if (group != null)
        {
            animator.keepAnimatorStateOnDisable = true;
            graph = group.Attach(this);
        }
        else
        {
            graph = PlayableGraph.Create("WorkerRig");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        }
        controller = AnimatorControllerPlayable.Create(graph, source);
        output = AnimationPlayableOutput.Create(graph, "Worker", animator);
        output.SetSourcePlayable(controller);
        sampling = true;
        if (!graph.IsPlaying()) graph.Play();
    }

    /// <summary>只移除自己的控制器和输出，归还共享装备和状态图集。</summary>
    private void OnDestroy()
    {
        if (graph.IsValid())
        {
            if (group == null) graph.Destroy();
            else group.Detach(this);
            graph = default;
        }
        if (face == null) return;
        face = null;
        WorkerGear.Release();
        ReleasePauseArt();
    }
    #endregion

    #region 分组动画
    /// <summary>同一矿场、同一奇偶序号的工人共用一次求值。采样时钟和关键帧仍由各人决定。</summary>
    internal sealed class AnimationGroup
    {
        private readonly List<WorkerRig> members = new();
        private PlayableGraph graph;
        private bool scheduled;

        /// <summary>首位工人出现时才分配手动图。</summary>
        internal PlayableGraph Attach(WorkerRig worker)
        {
            if (!graph.IsValid())
            {
                graph = PlayableGraph.Create("WorkerGroup");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            }
            members.Add(worker);
            return graph;
        }

        /// <summary>保留仍有成员的图，最后一位工人卸载时释放整张图。</summary>
        internal void Detach(WorkerRig worker)
        {
            members.Remove(worker);
            if (members.Count == 0)
            {
                scheduled = false;
                graph.Destroy();
                return;
            }
            graph.DestroyOutput(worker.output);
            graph.DestroyPlayable(worker.controller);
        }

        /// <summary>用各自的播放速率还原原本应推进的动画时间，关节覆盖仍使用实际采样间隔。</summary>
        internal void Schedule(WorkerRig worker, float advance, float dt)
        {
            scheduled = worker.pending = true;
            worker.pendingDelta = dt;
            worker.controller.SetSpeed(advance / PoseInterval);
        }

        /// <summary>跳帧者冻结控制器并暂停骨骼写入，保留输出连接。只停时间仍会覆盖程序控制的关节。</summary>
        internal void Flush()
        {
            if (!scheduled) return;
            scheduled = false;
            foreach (var worker in members)
            {
                if (worker.sampling == worker.pending) continue;
                worker.sampling = worker.pending;
                if (!worker.sampling) worker.controller.SetSpeed(0);
                worker.animator.enabled = worker.sampling;
            }
            graph.Evaluate(PoseInterval);
            foreach (var worker in members)
            {
                if (!worker.pending) continue;
                worker.pending = false;
                worker.ApplyJoints(worker.pendingDelta);
            }
        }
    }
    #endregion

    #region 动作采样
    /// <summary>根位移与侧墙攀爬逐帧跟随世界，按全员工序号由前向后分层。其余动作按 30 Hz 采样，关键帧立即显示。</summary>
    internal void Present(MineWorld.Worker worker, int index, int equipmentLevel, float dt, bool resized)
    {
        bool first = !positioned;
        Vector3 position = new(worker.Position.x * 0.01f, worker.Position.y * 0.01f, index * DepthStep);
        bool climbing = SideClimb(worker.Pose) && !worker.Resting;
        // 高速时一帧可能跨过整轮换手，收镐按实际路程推进，缩放重排不计入行程。
        float climbCycles = climbing && (pose == WorkerPose.WallMine || transfer < 1f) && !resized
            ? Mathf.Abs(position.y - lastPosition.y) / (Height * transform.localScale.y * MineWorld.WallStride)
            : 0f;
        if (first || !lastPosition.Equals(position))
        {
            transform.localPosition = position;
            lastPosition = position;
            positioned = true;
        }
        // 相邻工人的常规采样错开半个周期。慢帧直接取当前姿态，不补算中间画面。
        if (first) sampleClock = (index & 1) == 0 ? PoseInterval * 0.25f : PoseInterval * 0.75f;
        sampleClock += dt;
        sampleDelta += dt;
        bool due = sampleClock >= PoseInterval;
        if (due) sampleClock %= PoseInterval;
        if (!first && !due && !resized && !climbing && graph.IsValid() && !NeedsPose(worker, equipmentLevel)) return;

        ApplyPose(worker.Pose, worker.Facing, worker.Phase, equipmentLevel, worker.Cargo,
            worker.Resting, worker.Stunned, worker.PauseTime, sampleDelta, climbCycles);
        sampleDelta = 0f;
    }

    /// <summary>动作或朝向切换、换装、货物离手、停工变化、再次受击和落镐帧都不能等到下一次采样。</summary>
    private bool NeedsPose(MineWorld.Worker worker, int equipmentLevel) =>
        pose != worker.Pose || facing != worker.Facing || cargo != worker.Cargo || level != equipmentLevel ||
        paused != (worker.Resting || worker.Stunned) || dizzy != worker.Stunned || worker.PauseTime < elapsed ||
        phase < 1f && (worker.Phase >= 1f ||
            (pose is WorkerPose.WallMine or WorkerPose.CeilingMine) && worker.Phase < phase);

    /// <summary>立即显示给定姿势，编辑态预览每次调用都完整更新。正等级为镐，负等级为手套。</summary>
    public void Pose(WorkerPose pose, int facing, float phase, int equipmentLevel, int cargoTier,
        bool resting = false, bool stunned = false, float pauseTime = 0)
    {
        ApplyPose(pose, facing, phase, equipmentLevel, cargoTier, resting, stunned, pauseTime,
            Application.isPlaying ? Time.deltaTime : 0f);
        if (pending) group.Flush();
    }

    /// <summary>按采样间隔推进控制器，侧攀由实际行程驱动全身关节，装备与标记同步更新。</summary>
    private void ApplyPose(WorkerPose pose, int facing, float phase, int equipmentLevel, int cargoTier,
        bool resting, bool stunned, float pauseTime, float dt, float climbCycles = -1f)
    {
        if (face == null) Bind();
        bool arriving = Arriving(pose);
        if (arriving) cargoTier = 0;
        bool changed = SetPause(resting, stunned, pauseTime);
        bool moving = !paused && (pose == WorkerPose.Walk || pose == WorkerPose.Carry);
        bool transition = this.pose != pose || changed;
        if (graph.IsValid() && (transition || !SideClimb(pose)))
        {
            float advance = dt;
            if (transition) controller.SetBool(Moving, moving);
            else if (moving)
            {
                // 原 Move 一周期 0.8 秒，按两次采样间走过的步幅换算动画时间。
                float delta = phase - this.phase;
                if (delta < -0.5f) delta += 1;
                advance = Mathf.Clamp(delta * 0.8f, dt * 0.55f, dt * 3.3f);
            }
            if (group == null) graph.Evaluate(advance);
            else group.Schedule(this, advance, dt);
        }
        if (transition)
        {
            face.SetFloat(Expression, pose switch
            {
                WorkerPose.Idle or WorkerPose.Walk => 0,
                WorkerPose.Throw or WorkerPose.Rise => 1,
                WorkerPose.Eject or WorkerPose.Roll => 3,
                _ => 2
            });
            if (!paused) body.SetPropertyBlock(face);
        }
        if (level != equipmentLevel || arriving != Arriving(this.pose))
            ChangeTools(equipmentLevel, arriving);
        if (this.pose != pose)
        {
            SetRope(ref nearRope, pose == WorkerPose.CeilingClimb);
            SetRope(ref farRope, pose is WorkerPose.CeilingClimb or WorkerPose.CeilingMine);
        }
        UpdateTransfer(pose, facing, phase, climbCycles);
        this.pose = pose;
        this.facing = facing < 0 ? -1 : 1;
        this.phase = Mathf.Clamp01(phase);
        if (cargo != cargoTier)
        {
            cargo = cargoTier;
            if (cargo > 0 && cargo != oreTier)
            {
                ore = WorkerGear.Equip(transform, ore, WorkerGear.Kind.Ore, cargo);
                oreTier = cargo;
            }
            if (ore) ore.gameObject.SetActive(cargo > 0);
        }
        if (!pending) ApplyJoints(dt);
    }

    /// <summary>在头骨上固定职业帽，入场完成时再按最新等级穿戴工具。</summary>
    private void ChangeTools(int value, bool arriving)
    {
        if (level == 0 || (level > 0) != (value > 0))
            hat = WorkerGear.Equip(head, hat, value > 0 ? WorkerGear.Kind.Helmet : WorkerGear.Kind.Cap);
        level = value;
        bool hasPick = !arriving && level > 0;
        if (hasPick) pick = WorkerGear.Equip(transform, pick, WorkerGear.Kind.Pick, level);
        if (pick) pick.gameObject.SetActive(hasPick);
        left.Glove(arriving ? 0 : -level);
        right.Glove(arriving ? 0 : -level);
    }

    /// <summary>侧墙的位移与关节共用动作相位，回墙后才叠加休息。地面待机和步行保留原动画。</summary>
    private void ApplyJoints(float dt)
    {
        if (level == 0) return;
        if (Arriving(pose))
        {
            Arrival();
            return;
        }
        bool onWall = SideClimb(pose) || pose is WorkerPose.WallMine or WorkerPose.WallReturn;
        bool ceiling = pose == WorkerPose.CeilingClimb || pose == WorkerPose.CeilingMine;
        if (onWall)
        {
            wallFrame = pose == WorkerPose.WallMine ? WallMine() : WallClimb();
            if (transfer < 1f) wallFrame = ShiftWall(wallFrame);
            if (paused) wallFrame = RestWall(wallFrame);
        }
        float yaw = -facing * (onWall ? wallFrame.Look.x : ceiling ? 57 : paused ? 25 : pose == WorkerPose.Idle ? 32 : 62);
        if (lastYaw != yaw)
        {
            lastYaw = yaw;
            rootRotation = Quaternion.Euler(0, yaw, 0);
            transform.localRotation = rootRotation;
        }
        // 转角、地面眩晕恢复时沿屏幕横轴收回，侧攀与侧挖之间的蹬踏由 ShiftWall 直接控制。
        float target = onWall ? facing * wallFrame.Offset : paused && level < 0 ? pauseInset : 0;
        poseOffset = Application.isPlaying && transfer >= 1f && !(paused && onWall)
            ? Mathf.MoveTowards(poseOffset, target, ClimbOffset * dt / 0.14f)
            : target;
        Vector3 offset = poseOffset == 0f ? Vector3.zero : Quaternion.Inverse(rootRotation) * (Vector3.right * poseOffset);
        if (!rig.localPosition.Equals(offset)) rig.localPosition = offset;
        Limb near = facing > 0 ? right : left;
        Limb far = facing > 0 ? left : right;
        if (paused && !onWall && !ceiling)
            PauseGround();
        else switch (pose)
        {
            case WorkerPose.WallClimb:
            case WorkerPose.WallDescend:
            case WorkerPose.WallReturn:
            case WorkerPose.WallMine:
                wallFrame.Offset = facing * poseOffset;
                ApplyWall(near, far);
                break;
            case WorkerPose.CeilingClimb:
                CeilingClimb(near, far);
                break;
            case WorkerPose.CeilingMine:
                if (paused) RestCeiling(near, far);
                else CeilingMine(near, far);
                break;
            case WorkerPose.Carry:
            case WorkerPose.Throw:
                Carry(pose == WorkerPose.Throw);
                break;
            default:
                if (level > 0) HoldPick(near.grip.position, 38);
                break;
        }
        if (paused) UpdatePauseMarks();
        if (!ceiling) return;
        float scale = transform.lossyScale.y;
        if (scale <= Mathf.Epsilon) return;
        bool climbing = pose == WorkerPose.CeilingClimb;
        Vector3 anchor = transform.position + Vector3.up * (TetherHeight * scale);
        float reach = climbing ? 0.48f + Mathf.Sin(phase * Mathf.PI * 2) * 0.29f : 1.24f;
        Vector3 gripOffset = Vector3.right * (facing * reach * scale);
        if (climbing) Tether(nearRope, near.grip.position, anchor - gripOffset, scale);
        Tether(farRope, far.grip.position, anchor + gripOffset, scale);
    }
    #endregion

    #region 出洞与翻滚
    /// <summary>判断当前动作是否处于无工具的出洞阶段。</summary>
    private static bool Arriving(WorkerPose state) => state is WorkerPose.Eject or WorkerPose.Roll or WorkerPose.Rise;

    /// <summary>围绕团身中心前翻，落地后按滚动路程继续旋转，随后先抬头再伸腿站稳。</summary>
    private void Arrival()
    {
        bool rising = pose == WorkerPose.Rise;
        float stand = rising ? Ease(0.08f, 0.89f) : 0;
        float reach = rising ? Mathf.Sin(Mathf.PI * Ease(0, 0.8f)) : 0;
        float tuck = 1 - stand;
        // 滚动距离随身高变化，翻转角度固定。跨阶段保持同向连续旋转，最后留十度重心后倾。
        const float landing = 472f;
        const float crouch = 710f;
        float angle = pose switch
        {
            WorkerPose.Eject => Mathf.Lerp(-18, landing, phase * (0.8f + 0.2f * phase)),
            WorkerPose.Roll => Mathf.Lerp(landing, crouch, phase),
            _ => Mathf.Lerp(crouch, 720, stand)
        };
        lastYaw = float.NaN;
        transform.localRotation = Quaternion.AngleAxis(-facing * angle, Vector3.forward)
                                  * Quaternion.Euler(0, -facing * (66 - 26 * stand), 0);
        poseOffset = 0;
        rig.localPosition = Vector3.zero;
        float bend = -46 * tuck + 3 * reach;
        float chin = -26 * tuck + 32 * reach;
        Body(-0.412f * tuck, -0.4f * tuck, bend, chin, 0);
        head.localRotation = Quaternion.Euler(chin, facing * 9 * tuck, 0);
        left.Fold(tuck, reach);
        right.Fold(tuck, reach);
        PlaceOnGround(pose == WorkerPose.Eject ? Ease(0.8f, 1) : 1);
    }

    /// <summary>空中固定团身重心，落地后以当前朝下的帽沿、背部、手脚托住身体。只偏移骨架，保留世界层脚底坐标。</summary>
    private void PlaceOnGround(float contact)
    {
        if (contact <= 0f)
        {
            rig.localPosition = Quaternion.Inverse(transform.localRotation) * (Vector3.up * 0.73f);
            return;
        }
        float scale = transform.lossyScale.y;
        if (scale <= Mathf.Epsilon) return;
        float low = Mathf.Min(left.LowestPoint(scale), right.LowestPoint(scale));
        low = Mathf.Min(low, hips.TransformPoint(0, 0.115f, 0).y - 0.329f * scale);
        low = Mathf.Min(low, spine.TransformPoint(0, 0.175f, 0).y - 0.34f * scale);
        low = Mathf.Min(low, head.TransformPoint(0, 0.31f, -0.024f).y - 0.47f * scale);
        // 帽壳按上半椭球估计投影，正立时仅取帽圈，倒立时加入帽顶的高度。
        float up = head.up.y;
        float width = level > 0 ? 0.54f : 0.51f;
        float crown = up < 0 ? up * (level > 0 ? 0.445f : 0.437f) : 0;
        float depth = Mathf.Sqrt(width * width * Mathf.Max(0, 1 - up * up) + crown * crown);
        low = Mathf.Min(low, head.TransformPoint(0, 0.405f, -0.015f).y - depth * scale);
        float brim = level > 0
            ? head.TransformPoint(0, 0.56f, -0.48f).y - 0.14f * scale
            : head.TransformPoint(0, 0.36f, -0.65f).y - 0.09f * scale;
        float support = (transform.position.y - Mathf.Min(low, brim)) / scale;
        float height = Mathf.Lerp(0.73f, support, contact);
        rig.localPosition = Quaternion.Inverse(transform.localRotation) * (Vector3.up * height);
    }
    #endregion

    #region 动作
    /// <summary>仅在动作切换时调整挂绳数量，离开顶边后保留模型供下一次复用。</summary>
    private void SetRope(ref Transform rope, bool visible)
    {
        if (visible && !rope) rope = WorkerGear.Equip(transform, null, WorkerGear.Kind.Rope, 1);
        else if (rope && rope.gameObject.activeSelf != visible) rope.gameObject.SetActive(visible);
    }

    /// <summary>用本次骨骼采样后的实际握点与顶部锚点对齐挂绳，跳过采样时两端随模型根平移。</summary>
    private static void Tether(Transform rope, Vector3 grip, Vector3 anchor, float scale)
    {
        Vector3 delta = anchor - grip;
        rope.SetPositionAndRotation(grip, Quaternion.FromToRotation(Vector3.up, delta));
        rope.localScale = new Vector3(1, delta.magnitude / scale, 1);
    }

    /// <summary>按脚底为原点、面朝负 Z 的坐标设置躯干和头部转角，抵消 Rig 已有的 X 轴 90 度旋转。</summary>
    private void Body(float height, float forward, float lean, float lookUp, float roll, float turn = 17)
    {
        hips.localPosition = new Vector3(0, -forward, -height);
        hips.localRotation = Quaternion.Euler(-90, 0, 0);
        spine.localRotation = Quaternion.Euler(lean, 0, facing * roll);
        head.localRotation = Quaternion.Euler(lookUp, facing * turn, -facing * roll * 0.55f);
    }

    #endregion

    #region 侧墙攀附与换手
    /// <summary>同一侧墙上的关节姿势，近侧始终为握镐手，镜像留到应用时处理。</summary>
    private struct WallFrame
    {
        internal float Offset;
        internal Vector4 Torso; // 髋高、前移、俯仰、侧倾
        internal Vector3 Look; // 身体朝向、抬头、偏头
        internal Vector4 NearArm, FarArm;
        internal Vector3 NearLeg, FarLeg;
        internal Vector2 Tool; // 背部到手掌的权重、镐柄角度

        /// <summary>在相邻关键姿势之间平滑插值，保留每个关节独立的弯曲角。</summary>
        internal static WallFrame Blend(in WallFrame a, in WallFrame b, float t)
        {
            float amount = Mathf.SmoothStep(0, 1, t);
            return new WallFrame
            {
                Offset = Mathf.Lerp(a.Offset, b.Offset, amount),
                Torso = Vector4.Lerp(a.Torso, b.Torso, amount),
                Look = Vector3.Lerp(a.Look, b.Look, amount),
                NearArm = Vector4.Lerp(a.NearArm, b.NearArm, amount),
                FarArm = Vector4.Lerp(a.FarArm, b.FarArm, amount),
                NearLeg = Vector3.Lerp(a.NearLeg, b.NearLeg, amount),
                FarLeg = Vector3.Lerp(a.FarLeg, b.FarLeg, amount),
                Tool = Vector2.Lerp(a.Tool, b.Tool, amount)
            };
        }
    }

    /// <summary>识别徒手攀爬侧墙的两个移动方向。</summary>
    private static bool SideClimb(WorkerPose state) => state is WorkerPose.WallClimb or WorkerPose.WallDescend;

    /// <summary>首镐蓄力时蹬上矿沿，换点按路程收镐，休息前从最后一镐的接触姿势按时间攀回。</summary>
    private void UpdateTransfer(WorkerPose next, int side, float progress, float climbCycles)
    {
        if (next == WorkerPose.WallReturn)
        {
            if (pose != next) startFrame = PickFrame(1f, 0f);
            transfer = progress;
            return;
        }
        // 慢帧可能跨过整段首镐末尾，下一镐已经开始时不能重新取镐。
        if (pose == WorkerPose.WallMine && next == pose && progress < phase) transfer = 1f;
        bool reversing = SideClimb(pose) && SideClimb(next);
        if (facing != side || pose != next && !reversing)
        {
            bool enter = SideClimb(pose) && next == WorkerPose.WallMine;
            bool leave = pose == WorkerPose.WallMine && SideClimb(next);
            transfer = 1f;
            if (side != facing || !(enter || leave)) return;
            startFrame = wallFrame;
            transfer = 0;
            if (leave && climbCycles < 0f) return;
        }
        if (transfer >= 1f) return;
        if (next == WorkerPose.WallMine)
        {
            transfer = Mathf.Clamp01(progress / 0.66f);
            return;
        }
        // 独立姿势预览没有寻路位移，按升降方向还原相位增量。
        if (climbCycles < 0f)
            climbCycles = Mathf.Repeat(next == WorkerPose.WallDescend ? phase - progress : progress - phase, 1f);
        transfer = Mathf.Min(1f, transfer + climbCycles / 0.6f);
        // 慢帧会跳过蹬踏末段，收镐完成时直接贴墙，避免又启动一次转角横移。
        if (transfer >= 1f) poseOffset = side * ClimbOffset;
    }

    /// <summary>先在侧壁屈膝抓牢，再蹬离墙面反手取镐，最后借矿沿落脚蓄力。离开时反向攀回。</summary>
    private WallFrame ShiftWall(in WallFrame goal)
    {
        // 玩家抢先挖完时可能尚未蹬离墙面，此时直接接回攀爬，避免原地再跳一次。
        if (Mathf.Abs(startFrame.Offset - goal.Offset) < ClimbOffset * 0.25f)
            return WallFrame.Blend(startFrame, goal, transfer);
        bool entering = pose == WorkerPose.WallMine;
        float t = entering ? transfer : 1 - transfer;
        var climb = entering ? startFrame : goal;
        var mine = entering ? goal : startFrame;
        var brace = new WallFrame
        {
            Torso = new(0.42f, 0.105f, -3, 6), Look = new(85, 20, 33),
            NearArm = new(19, 84, 30, -18), FarArm = new(78, 126, 11, -12),
            NearLeg = new(119, 26, 65), FarLeg = new(96, 46, 54), Tool = new(0, 48)
        };
        var reach = new WallFrame
        {
            Torso = new(0.69f, 0.08f, 6, 2), Look = new(81, 12, 25),
            NearArm = new(-74, -33, -23, -58), FarArm = new(92, 103, 8, -7),
            NearLeg = new(89, -20, 32), FarLeg = new(84, 61, 46), Tool = new(0, 59)
        };
        var land = new WallFrame
        {
            Torso = new(0.43f, 0.08f, -9, -5), Look = new(73, 13, 30),
            NearArm = new(-54, 17, 25, -28), FarArm = new(92, 104, 6, -7),
            NearLeg = new(91, 24, 46), FarLeg = new(124, 58, 51), Tool = new(1, 81)
        };
        WallFrame frame = t < 0.22f ? WallFrame.Blend(climb, brace, t / 0.22f)
            : t < 0.5f ? WallFrame.Blend(brace, reach, (t - 0.22f) / 0.28f)
            : t < 0.78f ? WallFrame.Blend(reach, land, (t - 0.5f) / 0.28f)
            : WallFrame.Blend(land, mine, (t - 0.78f) / 0.22f);
        frame.Offset = Mathf.SmoothStep(climb.Offset, mine.Offset, Mathf.InverseLerp(0.18f, 0.82f, t));
        // 反手够到背带时才交接，避免工具脱手穿过身体。
        frame.Tool.x = Mathf.SmoothStep(climb.Tool.x, mine.Tool.x, Mathf.InverseLerp(0.46f, 0.54f, t));
        return frame;
    }

    /// <summary>支撑半周匀速抵消身体升降，腾空半周收肘屈膝。下爬相位反走，回墙固定在上爬起始姿势。</summary>
    private WallFrame WallClimb()
    {
        float cycle = pose == WorkerPose.WallReturn ? 0f : phase;
        float stride = 1f - Mathf.Abs(Mathf.Repeat(cycle + 0.25f, 1f) * 4f - 2f);
        float shift = Mathf.Cos(cycle * Mathf.PI * 2f);
        var frame = new WallFrame { Offset = ClimbOffset };
        if (pose == WorkerPose.WallDescend)
        {
            frame.Torso = new(0.54f, 0.18f, 17, -8 * stride);
            frame.Look = new(87, -30 - 3 * stride, 51);
            frame.Tool = new(0, 55 + shift * 6);
            Limb.DescendSide(stride, -shift, out frame.NearArm, out frame.NearLeg);
            Limb.DescendSide(-stride, shift, out frame.FarArm, out frame.FarLeg);
        }
        else
        {
            frame.Torso = new(0.565f, 0.065f, -10.5f, -7 * stride);
            frame.Look = new(82, 35 + 4 * stride, 17);
            frame.Tool = new(0, 51 + stride * 6);
            Limb.ClimbSide(stride, shift, out frame.NearArm, out frame.NearLeg);
            Limb.ClimbSide(-stride, -shift, out frame.FarArm, out frame.FarLeg);
        }
        return frame;
    }

    /// <summary>首镐从取镐动作接到蓄力末端，后续每镐从上次击中处回收。</summary>
    private WallFrame WallMine()
    {
        float strike = transfer < 1f ? 0 : 1 - Ease(0.035f, 0.66f) + Ease(0.73f, 0.975f);
        float recoil = transfer < 1f ? 0 : Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase / 0.19f));
        return PickFrame(strike, recoil);
    }

    /// <summary>在矿沿支撑位置按挥镐幅度和回弹量构造侧挖姿势，破矿与回墙共用击中帧。</summary>
    private static WallFrame PickFrame(float strike, float recoil)
    {
        return new WallFrame
        {
            Offset = MineOffset,
            Torso = new(0.54f + 0.045f * strike, 0.058f, 14 - 27 * strike, 4 - 6 * strike),
            Look = new(76, 10 + 6 * strike, 17),
            NearArm = new(10 + 67 * strike, 139 - 36 * strike, 30 - 19 * strike, 12),
            FarArm = new(66, 119, 11, -12),
            NearLeg = new(60 + 17 * strike, 17, 36), FarLeg = new(118 - 10 * strike, 32, 47),
            Tool = new(1, 56 - 98 * strike + 7 * recoil)
        };
    }

    /// <summary>关节更新后用实际背挂点和近侧手掌确定工具位置。</summary>
    private void ApplyWall(Limb near, Limb far)
    {
        Vector4 torso = wallFrame.Torso;
        Body(torso.x, torso.y, torso.z, wallFrame.Look.y, torso.w, wallFrame.Look.z);
        near.Support(wallFrame.NearArm, wallFrame.NearLeg);
        far.Support(wallFrame.FarArm, wallFrame.FarLeg);
        Vector3 back = spine.TransformPoint(0, 0.055f, 0.32f);
        HoldPick(Vector3.Lerp(back, near.grip.position, wallFrame.Tool.x), wallFrame.Tool.y);
    }
    #endregion

    #region 顶部与搬运
    /// <summary>顶边后仰悬挂，左右摆荡换手，矿镐保持背负。</summary>
    private void CeilingClimb(Limb near, Limb far)
    {
        float stride = Mathf.Sin(phase * Mathf.PI * 2);
        Body(0.81f + 0.065f * stride * stride, 0.11f * stride, 39 + stride * 7, 17, 10 * stride);
        near.Arm(157 + stride * 39, 188 + stride * 22, 30, 4);
        far.Arm(157 - stride * 39, 188 - stride * 22, 30, 4);
        near.Leg(42 - stride * 33, -44 - stride * 28, -20);
        far.Leg(42 + stride * 33, -44 + stride * 28, -20);
        HoldPick(spine.TransformPoint(0, 0.055f, 0.32f), 51 + stride * 6);
    }

    /// <summary>顶边保留单绳，支撑手固定，另一侧先缓慢蓄力再加速挥向上方。</summary>
    private void CeilingMine(Limb near, Limb far)
    {
        float strike = 1 - Ease(0.035f, 0.66f) + Ease(0.73f, 0.975f);
        float recoil = Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase / 0.19f));
        Body(0.68f + 0.085f * strike, 0.034f, 33 - 15 * strike, 25 + 12 * strike, 5 - 7 * strike);
        far.Arm(154, 187, 31, 9);
        near.Arm(8 + 108 * strike, 72 + 91 * strike, 24, 15);
        near.Leg(29 + 31 * strike, -47 + 24 * strike, -9);
        far.Leg(89 - 20 * strike, -7 - 30 * strike, -14);
        HoldPick(near.grip.position, -81 + 116 * strike - 8 * recoil);
    }

    /// <summary>把重心放到双手之间。投掷前下蹲，伸腿、挺胸再送出矿石。</summary>
    private void Carry(bool throwing)
    {
        float squat = throwing ? Mathf.Sin(phase * Mathf.PI) : 0;
        float release = throwing ? Ease(0.4f, 1) : 0;
        if (throwing)
        {
            Body(0.478f - squat * 0.104f, 0.018f * release, 5 - 20 * squat - 12 * release, 4 + 17 * release, 0);
            left.Leg(13 + 33 * squat, -15 - 29 * squat, 0);
            right.Leg(13 + 33 * squat, -15 - 29 * squat, 0);
        }
        else
        {
            // 抱矿行走时沿用 Move 的脚步与髋部起伏。
            spine.localRotation = Quaternion.Euler(7, 0, 0);
            head.localRotation = Quaternion.Euler(-12, facing * 15, 0);
        }
        float upper = 39 - 29 * squat + 52 * release;
        float elbow = 116 - 19 * squat + 12 * release;
        HoldOre(upper, elbow, 9 + squat * 18 - release * 25, release);
    }

    /// <summary>抱矿、休息和眩晕均用两手握点的中点托矿，离手帧对齐世界层的投掷起点。</summary>
    private void HoldOre(float upper, float elbow, float tilt, float release = 0)
    {
        left.Arm(upper, elbow, 9, -30);
        right.Arm(upper, elbow, 9, -30);
        if (cargo <= 0) return;
        Vector3 offset = transform.TransformVector(0, 0.097f - 0.04f * release, -0.132f - 0.082f * release);
        ore.position = (left.grip.position + right.grip.position) * 0.5f + offset;
        ore.localRotation = Quaternion.Euler(9, 19, tilt);
    }

    /// <summary>用屏幕平面内的弧线控制镐喙，镜像朝向时保持近侧手可见。</summary>
    private void HoldPick(Vector3 position, float angle)
    {
        if (!pick) return;
        pick.SetPositionAndRotation(position, Quaternion.Euler(0, facing > 0 ? 0 : 180, angle));
    }

    /// <summary>截取动作窗口并用平滑曲线插值。</summary>
    private float Ease(float start, float end)
    {
        return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, phase));
    }
    #endregion

    #region 左右肢体
    /// <summary>保存同侧手足的关节和穿戴点，避免每帧查找节点。</summary>
    private sealed class Limb
    {
        internal readonly Transform grip;
        private readonly Transform hips, arm, forearm, thigh, shin, foot;
        private readonly int side;
        private Transform glove;

        /// <summary>按 Worker.fbx 的骨骼命名绑定，左手在角色坐标正 X。</summary>
        internal Limb(Transform hips, Transform spine, int side)
        {
            this.hips = hips;
            this.side = side;
            string id = side == 1 ? "L" : "R";
            arm = spine.Find($"UpperArm.{id}");
            forearm = arm.Find($"Forearm.{id}");
            grip = forearm.Find($"Grip.{id}");
            thigh = hips.Find($"Thigh.{id}");
            shin = thigh.Find($"Shin.{id}");
            foot = shin.Find($"Foot.{id}");
        }

        /// <summary>手套套住手掌和腕部，按左右手镜像拇指和手背。</summary>
        internal void Glove(int tier)
        {
            if (tier > 0)
            {
                glove = WorkerGear.Equip(forearm, glove, WorkerGear.Kind.Glove, tier);
                glove.localPosition = new Vector3(0.013f * side, 0.217f, 0);
                glove.localScale = new Vector3(side, 1, 1);
            }
            if (glove) glove.gameObject.SetActive(tier > 0);
        }

        /// <summary>团身时屈膝收脚并用前臂抱住小腿，起身时向前探手借力，再放下双臂。</summary>
        internal void Fold(float tuck, float reach)
        {
            Arm(-5 + 13 * tuck + 49 * reach, 18 - 9 * tuck + 86 * reach, 33 - 15 * tuck, 7 - 44 * tuck);
            Leg(13 + 97 * tuck - 10 * reach, -15 - 13 * tuck - 19 * reach, 22 * tuck - 15 * reach);
        }

        /// <summary>估算脚尖、脚跟、膝、肘和手掌的最低点，避免在翻滚时逐帧烘焙蒙皮网格。</summary>
        internal float LowestPoint(float scale)
        {
            float sole = Mathf.Min(foot.TransformPoint(0, 0.1f, 0).y, foot.TransformPoint(0, -0.04f, 0).y);
            float low = Mathf.Min(sole - 0.105f * scale, shin.position.y - 0.156f * scale);
            return Mathf.Min(low, Mathf.Min(forearm.position.y, grip.position.y) - 0.121f * scale);
        }

        /// <summary>按腿骨长度补偿膝部弧线，支撑脚随身体反向移动半个步幅，换脚时收回脚尖。</summary>
        private static Vector3 ClimbLeg(float stride, float lift)
        {
            float bend = 1f - stride * stride;
            return new Vector3(96 - 56 * stride + 12 * bend + 13 * lift,
                51 - 21 * stride - 27 * bend - 36 * lift, 49 - 12 * lift);
        }

        /// <summary>上爬时手臂支撑行程与对侧脚尖一致，抬手时先收肘再向上够。</summary>
        internal static void ClimbSide(float stride, float swing, out Vector4 arm, out Vector3 leg)
        {
            float liftHand = Mathf.Max(0, swing);
            arm = new(74 + 30 * stride - 53 * liftHand, 109 + 16 * stride + 36 * liftHand,
                6 + 17 * liftHand, -6 + 9 * liftHand);
            leg = ClimbLeg(stride, Mathf.Max(0, -swing));
        }

        /// <summary>计算下爬的手脚角度，上手承重时屈膝探脚，脚尖抵墙后收肘下移抓点。</summary>
        internal static void DescendSide(float stride, float shift, out Vector4 arm, out Vector3 leg)
        {
            float release = Mathf.Max(0, -shift);
            arm = new(82 + 24 * stride - 47 * release, 104 + 21 * stride + 32 * release,
                5 + 23 * release, -10 + 8 * release);
            leg = ClimbLeg(stride, Mathf.Max(0, shift));
        }

        /// <summary>将侧墙关键帧的同侧手脚角度写入骨骼。</summary>
        internal void Support(Vector4 upper, Vector3 lower)
        {
            Arm(upper.x, upper.y, upper.z, upper.w);
            Leg(lower.x, lower.y, lower.z);
        }

        /// <summary>以双臂下垂为零度，分别给出上臂和前臂相对身体的前举、外展角度。</summary>
        internal void Arm(float upper, float lower, float spread, float wrist)
        {
            Quaternion frame = hips.rotation;
            arm.rotation = frame * Quaternion.Euler(180 + upper, 0, -side * spread);
            forearm.rotation = frame * Quaternion.Euler(180 + lower, 0, -side * wrist);
        }

        /// <summary>分别控制抬膝、小腿前伸以及足尖相对地面的蹬踏角。</summary>
        internal void Leg(float upper, float lower, float toe)
        {
            thigh.localRotation = Quaternion.Euler(180 + upper, 0, 0);
            shin.localRotation = Quaternion.Euler(lower - upper, 0, 0);
            foot.localRotation = Quaternion.Euler(76 + toe - lower, 0, 0);
        }
    }
    #endregion
}
