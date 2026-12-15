using UnityEngine;

/// <summary>角色动作。出洞、翻滚、起身分段，侧墙区分上爬与下爬，开采相位到达 1 时镐喙击中矿脉。</summary>
public enum WorkerPose
{
    Idle, Walk, WallClimb, CeilingClimb, WallMine, CeilingMine, Carry, Throw, Eject, Roll, Rise, WallDescend
}

/// <summary>以原 Worker 的 Idle / Move 为底层，按实际移动或工作进度覆盖骨骼。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public sealed partial class WorkerRig : MonoBehaviour
{
    #region 绑定与生命周期
    public const float Height = 1.88f;
    // 侧墙和顶边到脚底的距离与身高同倍率变化，局部握点只取不随设置改变的比例。
    private const float ClimbOffset = Height * MineWorld.Wall / MineWorld.Body - 0.7f;
    private const float TetherHeight = Height * MineWorld.Ceiling / MineWorld.Body - 0.035f;
    private static readonly int Moving = Animator.StringToHash("IsMoving");
    private static readonly int Expression = Shader.PropertyToID("_Expression");

    private Animator animator;
    private Transform rig, hips, spine, head, hat, pick, ore, nearRope, farRope;
    private Limb left, right;
    private SkinnedMeshRenderer body;
    private MaterialPropertyBlock face;

    private WorkerPose pose;
    private int facing = 1, level, cargo;
    private float phase, poseOffset;
    private WallFrame wallFrame, startFrame;
    private float transfer = 1f;

    /// <summary>第一次设置动作时绑定原骨架及握点，兼容编辑器临时预览实例。</summary>
    private void Bind()
    {
        animator = GetComponent<Animator>();
        rig = transform.Find("Rig");
        hips = rig.Find("Hips");
        spine = hips.Find("Spine");
        head = spine.Find("Head");
        left = new Limb(hips, spine, 1);
        right = new Limb(hips, spine, -1);
        body = GetComponentInChildren<SkinnedMeshRenderer>(true);
        face = new MaterialPropertyBlock();
        body.GetPropertyBlock(face);
        WorkerGear.Retain(body.sharedMaterial);
    }

    /// <summary>随工人对象归还共享装备和状态图集。</summary>
    private void OnDestroy()
    {
        if (face != null) WorkerGear.Release();
        ReleasePauseArt();
    }

    /// <summary>同步动作与装备。正等级为镐，负等级为手套。休息、眩晕按世界传入的已过秒数覆盖当前动作。</summary>
    public void Pose(WorkerPose pose, int facing, float phase, int equipmentLevel, int cargoTier,
        bool resting = false, bool stunned = false, float pauseTime = 0)
    {
        if (face == null) Bind();
        bool arriving = Arriving(pose);
        if (arriving) cargoTier = 0;
        bool changed = SetPause(resting, stunned, pauseTime);
        bool moving = !paused && (pose == WorkerPose.Walk || pose == WorkerPose.Carry);
        if (this.pose != pose || changed)
        {
            if (Application.isPlaying)
            {
                animator.SetBool(Moving, moving);
                animator.speed = 1f;
            }
            face.SetFloat(Expression, pose switch
            {
                WorkerPose.Idle or WorkerPose.Walk => 0,
                WorkerPose.Throw or WorkerPose.Rise => 1,
                WorkerPose.Eject or WorkerPose.Roll => 3,
                _ => 2
            });
            if (!paused) body.SetPropertyBlock(face);
        }
        else if (moving && Application.isPlaying && Time.deltaTime > 0)
        {
            // 原 Move 一周期 24 帧。按实际位移调节节奏，越过循环边界时延续上一帧。
            float delta = phase - this.phase;
            if (delta < -0.5f) delta += 1;
            animator.speed = Mathf.Clamp(delta * 0.8f / Time.deltaTime, 0.55f, 3.3f);
        }
        if (level != equipmentLevel || arriving != Arriving(this.pose))
            ChangeTools(equipmentLevel, arriving);
        UpdateTransfer(pose, facing, phase);
        this.pose = pose;
        this.facing = facing < 0 ? -1 : 1;
        this.phase = Mathf.Clamp01(phase);
        if (cargo != cargoTier)
        {
            cargo = cargoTier;
            if (cargo > 0) ore = WorkerGear.Equip(transform, ore, WorkerGear.Kind.Ore, cargo);
            if (ore) ore.gameObject.SetActive(cargo > 0);
        }
        if (!Application.isPlaying) LateUpdate();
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

    /// <summary>在 Animator 采样后覆盖关节，侧墙的位移与关节共用动作相位。地面待机和步行保留原动画。</summary>
    private void LateUpdate()
    {
        if (level == 0) return;
        bool onWall = SideClimb(pose) || pose == WorkerPose.WallMine;
        bool ceiling = pose == WorkerPose.CeilingClimb || pose == WorkerPose.CeilingMine;
        if (onWall)
        {
            wallFrame = pose == WorkerPose.WallMine ? WallMine() : WallClimb();
            if (transfer < 1f) wallFrame = ShiftWall(wallFrame);
            if (paused) wallFrame = RestWall(wallFrame);
        }
        float yaw = onWall ? wallFrame.Look.x : ceiling ? 57 : paused ? 25 : pose == WorkerPose.Idle ? 32 : 62;
        transform.localRotation = Quaternion.Euler(0, -facing * yaw, 0);
        // 转角、地面眩晕恢复时沿屏幕横轴收回，侧攀与侧挖之间的蹬踏由 ShiftWall 直接控制。
        float target = onWall ? facing * wallFrame.Offset : paused && level < 0 ? pauseInset : 0;
        poseOffset = Application.isPlaying && transfer >= 1f
            ? Mathf.MoveTowards(poseOffset, target, ClimbOffset * Time.deltaTime / 0.14f)
            : target;
        rig.localPosition = Quaternion.Inverse(transform.localRotation) * (Vector3.right * poseOffset);
        Limb near = facing > 0 ? right : left;
        Limb far = facing > 0 ? left : right;
        if (paused && !onWall && !ceiling)
            PauseGround();
        else switch (pose)
        {
            case WorkerPose.Eject:
            case WorkerPose.Roll:
            case WorkerPose.Rise:
                Arrival();
                break;
            case WorkerPose.WallClimb:
            case WorkerPose.WallDescend:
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
        if (!ceiling)
        {
            if (nearRope && nearRope.gameObject.activeSelf) nearRope.gameObject.SetActive(false);
            if (farRope && farRope.gameObject.activeSelf) farRope.gameObject.SetActive(false);
            return;
        }
        bool climbing = pose == WorkerPose.CeilingClimb;
        Vector3 anchor = Vector3.up * TetherHeight;
        float reach = climbing ? 0.48f + Mathf.Sin(phase * Mathf.PI * 2) * 0.29f : 1.24f;
        Vector3 gripOffset = Vector3.right * (facing * reach);
        if (climbing) Tether(ref nearRope, near.grip, anchor - gripOffset);
        else if (nearRope && nearRope.gameObject.activeSelf) nearRope.gameObject.SetActive(false);
        Tether(ref farRope, far.grip, anchor + gripOffset);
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
    /// <summary>仅在顶部使用悬挂绳，仰挖时空出挥镐的手。</summary>
    private void Tether(ref Transform rope, Transform grip, Vector3 anchor)
    {
        if (!rope) rope = WorkerGear.Equip(transform, null, WorkerGear.Kind.Rope, 1);
        if (!rope.gameObject.activeSelf) rope.gameObject.SetActive(true);
        float scale = transform.lossyScale.y;
        if (scale <= Mathf.Epsilon) return;
        Vector3 delta = transform.position + anchor * scale - grip.position;
        rope.SetPositionAndRotation(grip.position, Quaternion.FromToRotation(Vector3.up, delta));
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

    /// <summary>首镐蓄力时蹬上矿沿，离开时用下一步的路程收镐。提前换点时从当前关节姿势接续。</summary>
    private void UpdateTransfer(WorkerPose next, int side, float progress)
    {
        bool reversing = SideClimb(pose) && SideClimb(next);
        if (facing != side || pose != next && !reversing)
        {
            bool enter = SideClimb(pose) && next == WorkerPose.WallMine;
            bool leave = pose == WorkerPose.WallMine && SideClimb(next);
            transfer = 1f;
            if (side != facing || !(enter || leave)) return;
            startFrame = wallFrame;
            transfer = 0;
            if (leave) return;
        }
        if (transfer >= 1f) return;
        transfer = next == WorkerPose.WallMine
            ? Mathf.Clamp01(progress / 0.66f)
            : Mathf.Min(1f, transfer + Mathf.Repeat(progress - phase, 1f) / 0.6f);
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

    /// <summary>上爬前倾抬头，下爬挺背侧看。两侧手脚分别错开半个周期。</summary>
    private WallFrame WallClimb()
    {
        float cycle = phase * Mathf.PI * 2;
        float stride = Mathf.Sin(cycle), shift = Mathf.Cos(cycle);
        float bob = stride * stride;
        var frame = new WallFrame { Offset = ClimbOffset };
        if (pose == WorkerPose.WallDescend)
        {
            frame.Torso = new(0.57f - 0.06f * bob, 0.17f + 0.02f * bob, 15 + 4 * bob, -8 * stride);
            frame.Look = new(87, -30 - 3 * stride, 51);
            frame.Tool = new(0, 55 - shift * 6);
            Limb.DescendSide(stride, shift, out frame.NearArm, out frame.NearLeg);
            Limb.DescendSide(-stride, -shift, out frame.FarArm, out frame.FarLeg);
        }
        else
        {
            frame.Torso = new(0.53f + 0.069f * bob, 0.042f + 0.045f * bob, -13 + 5 * bob, -7 * stride);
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
        return new WallFrame
        {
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
        private readonly Transform arm, forearm, thigh, shin, foot;
        private readonly int side;
        private Transform glove;

        /// <summary>按 Worker.fbx 的骨骼命名绑定，左手在角色坐标正 X。</summary>
        internal Limb(Transform hips, Transform spine, int side)
        {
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

        /// <summary>计算上爬的手脚角度，抬手时先收肘再向上够，换脚时屈膝让出蹬踏空间。</summary>
        internal static void ClimbSide(float stride, float swing, out Vector4 arm, out Vector3 leg)
        {
            float liftHand = Mathf.Max(0, swing);
            float liftFoot = Mathf.Max(0, -swing);
            arm = new(74 + 38 * stride - 53 * liftHand, 109 + 20 * stride + 36 * liftHand,
                6 + 17 * liftHand, -6 + 9 * liftHand);
            leg = new(86 - 38 * stride + 18 * liftFoot, 31 - 32 * stride - 45 * liftFoot, 58 - 12 * liftFoot);
        }

        /// <summary>计算下爬的手脚角度，上手承重时屈膝探脚，脚尖抵墙后收肘下移抓点。</summary>
        internal static void DescendSide(float stride, float shift, out Vector4 arm, out Vector3 leg)
        {
            float release = Mathf.Max(0, -shift);
            float reach = Mathf.Max(0, shift);
            arm = new(82 + 31 * stride - 47 * release, 104 + 26 * stride + 32 * release,
                5 + 23 * release, -10 + 8 * release);
            leg = new(84 - 34 * stride + 17 * reach, 27 - 22 * stride - 53 * reach, 57 - 23 * stride + 17 * reach);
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
            Quaternion frame = thigh.parent.rotation;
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
