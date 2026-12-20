using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>角色动作。拖拽和自由下落按秒计时，其他动作按相位采样，开采相位到达 1 时镐喙击中矿脉。</summary>
public enum WorkerPose
{
    Idle, Walk, WallClimb, CeilingClimb, WallMine, CeilingMine, Carry, Throw, Eject, Roll, Rise, WallDescend, WallReturn,
    Drag, Fall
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
    internal const float MineOffset = Height * MineWorld.MineReach;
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
    private int hatStyle, hatIndex = -1;
    private float phase, poseOffset, pickup;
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

    #region 个人外观
    /// <summary>采样前指定已穿戴的帽子款式。0 由工种决定，切换工具等级不会改变帽子。</summary>
    internal void SetHat(int style) => hatStyle = style;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private Color32 skinColor = new(255, 255, 255, 255);

    /// <summary>仅显示时略微提亮近黑色，避免阴影落入桌面的纯黑透明色键。保留 RGB 通道间的差值。</summary>
    internal static Color32 DisplaySkin(Color32 rgb)
    {
        int lift = Mathf.Max(0, 16 - Mathf.Max(rgb.r, Mathf.Max(rgb.g, rgb.b)));
        return new Color32((byte)(rgb.r + lift), (byte)(rgb.g + lift), (byte)(rgb.b + lift), 255);
    }

    /// <summary>个人 RGB 变化时同时更新本人的普通与停工表情属性块，不受骨骼采样节拍影响。</summary>
    internal void SetSkin(Color32 rgb)
    {
        if (skinColor.r == rgb.r && skinColor.g == rgb.g && skinColor.b == rgb.b) return;
        if (face == null) Bind();
        skinColor = rgb;
        Color color = DisplaySkin(rgb);
        face.SetColor(BaseColor, color);
        pauseFace?.SetColor(BaseColor, color);
        body.SetPropertyBlock(paused ? pauseFace : face);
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
    /// <summary>根位移与侧墙攀爬逐帧跟随世界，拖起时临时置前。其余动作按 30 Hz 采样，点醒及拾取起止帧立即显示。</summary>
    internal void Present(MineWorld.Worker worker, int index, int equipmentLevel, float dt, bool resized)
    {
        bool first = !positioned;
        int layer = worker.Pose == WorkerPose.Drag ? -1 : index;
        Vector3 position = new(worker.Position.x * 0.01f, worker.Position.y * 0.01f, layer * DepthStep);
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
        bool woke = wakeRevision != worker.WakeRevision;
        float reach = worker.Delivery?.Pickup ?? 0f;
        if (!first && !due && !resized && !climbing && !woke && (reach > 0) == (pickup > 0) &&
            graph.IsValid() && !NeedsPose(worker, equipmentLevel)) return;

        wakeRevision = worker.WakeRevision;
        ApplyPose(worker.Pose, worker.Facing, worker.Phase, equipmentLevel, worker.Cargo,
            worker.Resting, worker.Stunned, worker.PauseTime, worker.FallStunned, sampleDelta, climbCycles, woke, reach);
        sampleDelta = 0f;
    }

    /// <summary>动作或朝向切换、换装、货物离手、停工变化、眩晕来源改变、再次受击和落镐帧都不能等到下一次采样。</summary>
    private bool NeedsPose(MineWorld.Worker worker, int equipmentLevel) =>
        pose != worker.Pose || facing != worker.Facing || cargo != worker.Cargo || level != equipmentLevel ||
        hatIndex != WorkerGear.HatIndex(equipmentLevel < 0, hatStyle) ||
        paused != (worker.Resting || worker.Stunned) || dizzy != worker.Stunned || fallStunned != worker.FallStunned ||
        worker.PauseTime < elapsed ||
        phase < 1f && (worker.Phase >= 1f ||
            (pose is WorkerPose.WallMine or WorkerPose.CeilingMine) && worker.Phase < phase);

    /// <summary>立即预览给定姿势，可指定摔落眩晕或装备拾取进度。正等级为镐，负等级为手套。</summary>
    public void Pose(WorkerPose pose, int facing, float phase, int equipmentLevel, int cargoTier,
        bool resting = false, bool stunned = false, float pauseTime = 0, bool fallStunned = false, float pickup = 0)
    {
        ApplyPose(pose, facing, phase, equipmentLevel, cargoTier, resting, stunned, pauseTime, fallStunned,
            Application.isPlaying ? Time.deltaTime : 0f, reach: pickup);
        if (pending) group.Flush();
    }

    /// <summary>按采样间隔推进控制器和点醒提示，拾取时暂停脚步，拖放与停工立即退出拾取姿势。</summary>
    private void ApplyPose(WorkerPose pose, int facing, float phase, int equipmentLevel, int cargoTier,
        bool resting, bool stunned, float pauseTime, bool fromFall, float dt, float climbCycles = -1f, bool woke = false,
        float reach = 0)
    {
        if (face == null) Bind();
        bool wasUnarmed = Unarmed;
        bool changed = SetPause(resting, stunned, pauseTime);
        bool wasPickingUp = pickup > 0;
        pickup = !paused && pose is WorkerPose.Idle or WorkerPose.Carry ? Mathf.Clamp01(reach) : 0;
        bool moving = !paused && pickup <= 0 && (pose == WorkerPose.Walk || pose == WorkerPose.Carry);
        bool transition = this.pose != pose || changed || wasPickingUp != (pickup > 0);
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
            // 独立预览没有控制器，拾取结束、放下或复工时用起身末帧复位手脚。
            if (!graph.IsValid() && !paused && (changed || Airborne || wasPickingUp))
            {
                Body(0.478f, 0, 0, 0, 0, 0);
                left.Fold(0, 0);
                right.Fold(0, 0);
            }
            face.SetFloat(Expression, pose switch
            {
                WorkerPose.Idle or WorkerPose.Walk => 0,
                WorkerPose.Throw or WorkerPose.Rise => 1,
                WorkerPose.Eject or WorkerPose.Roll or WorkerPose.Fall => 3,
                _ => 2
            });
            if (!paused) body.SetPropertyBlock(face);
        }
        bool ceiling = OnCeiling(pose);
        if (OnCeiling(this.pose) != ceiling)
        {
            SetRope(ref nearRope, ceiling);
            SetRope(ref farRope, ceiling);
        }
        UpdateTransfer(pose, facing, phase, climbCycles);
        this.pose = pose;
        if (woke || wakeLeft > 0f) SetWakeMark(woke, dt);
        this.facing = facing < 0 ? -1 : 1;
        this.phase = Airborne ? phase : Mathf.Clamp01(phase);
        fallStunned = stunned && fromFall;
        int nextHat = WorkerGear.HatIndex(equipmentLevel < 0, hatStyle);
        if (hatIndex != nextHat)
        {
            hat = WorkerGear.EquipHat(head, hat, nextHat);
            hatIndex = nextHat;
        }
        if (level != equipmentLevel || wasUnarmed != Unarmed)
            ChangeTools(equipmentLevel, Unarmed);
        if (Unarmed) cargoTier = 0;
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

    /// <summary>出洞、被拖起、自由下落与摔晕时只保留当前帽子，复工时按个人选择穿戴工具。</summary>
    private bool Unarmed => Arriving(pose) || Airborne || fallStunned;

    /// <summary>按当前动作和个人装备等级显隐矿镐与手套，帽子单独更新。</summary>
    private void ChangeTools(int value, bool unarmed)
    {
        level = value;
        bool hasPick = !unarmed && level > 0;
        if (hasPick) pick = WorkerGear.Equip(transform, pick, WorkerGear.Kind.Pick, level);
        if (pick) pick.gameObject.SetActive(hasPick);
        left.Glove(unarmed ? 0 : -level);
        right.Glove(unarmed ? 0 : -level);
    }

    /// <summary>侧墙位移与关节共用相位，头顶标记与顶边双绳跟随采样后的骨骼。拖起时立即脱离攀附位置。</summary>
    private void ApplyJoints(float dt)
    {
        if (level == 0) return;
        if (Arriving(pose))
        {
            Arrival();
            return;
        }
        bool onWall = SideClimb(pose) || pose is WorkerPose.WallMine or WorkerPose.WallReturn;
        bool ceiling = OnCeiling(pose);
        if (onWall)
        {
            wallFrame = pose == WorkerPose.WallMine ? WallMine() : WallClimb();
            if (transfer < 1f) wallFrame = ShiftWall(wallFrame);
            if (paused) wallFrame = RestWall(wallFrame);
        }
        float yaw = -facing * (onWall ? wallFrame.Look.x : ceiling ? 57 : paused || Airborne ? 25 : pose == WorkerPose.Idle ? 32 : 62);
        if (lastYaw != yaw)
        {
            lastYaw = yaw;
            rootRotation = Quaternion.Euler(0, yaw, 0);
            transform.localRotation = rootRotation;
        }
        // 转角、地面眩晕恢复时沿屏幕横轴收回，侧攀与侧挖之间的蹬踏由 ShiftWall 直接控制。
        float target = onWall ? facing * wallFrame.Offset : paused && level < 0 ? pauseInset : 0;
        poseOffset = Application.isPlaying && !Airborne && transfer >= 1f && !(paused && onWall)
            ? Mathf.MoveTowards(poseOffset, target, ClimbOffset * dt / 0.14f)
            : target;
        Vector3 offset = poseOffset == 0f ? Vector3.zero : Quaternion.Inverse(rootRotation) * (Vector3.right * poseOffset);
        if (!rig.localPosition.Equals(offset)) rig.localPosition = offset;
        Limb near = facing > 0 ? right : left;
        Limb far = facing > 0 ? left : right;
        if (fallStunned)
            StaggerAfterFall();
        else if (paused && !onWall && !ceiling)
            PauseGround();
        else if (pickup > 0)
            PickUpGear(near, far);
        else switch (pose)
        {
            case WorkerPose.Drag:
                Struggle(near, far);
                break;
            case WorkerPose.Fall:
                FreeFall(near, far);
                break;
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
                far.Arm(76, 126, 2, -20); // 远手放低扶绳，收镐时保持姿势。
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
        else if (wakeLeft > 0f) UpdateWakeMark();
        if (ceiling) ApplyRopes(near, far);
    }
    #endregion

    #region 鼠标拖拽与自由下落
    /// <summary>拖起和松手后的空中动作使用世界层的秒数与脚底位置。</summary>
    private bool Airborne => pose is WorkerPose.Drag or WorkerPose.Fall;

    /// <summary>头部靠近悬吊点，髋部反向摆动，双手轮流向上抓挠，双脚以更快节奏交替踢蹬。</summary>
    private void Struggle(Limb near, Limb far)
    {
        float swing = Mathf.Sin(phase * 9f);
        float reach = Mathf.Sin(phase * 15f + 0.6f);
        float kick = Mathf.Sin(phase * 19f);
        Body(0.51f + 0.025f * Mathf.Abs(kick), 0, -8 + 5 * reach, 21 + 6 * reach, 16 * swing, 25 + 16 * swing);
        hips.localPosition += Vector3.right * (facing * 0.13f * swing);
        near.Arm(53 + 67 * reach, 103 + 67 * reach, 44 + 15 * reach, 23);
        far.Arm(53 - 67 * reach, 103 - 67 * reach, 44 - 15 * reach, 23);
        near.Leg(43 - 40 * kick, -19 - 50 * kick, -10 - 24 * kick);
        far.Leg(43 + 40 * kick, -19 + 50 * kick, -10 + 24 * kick);
    }

    /// <summary>松手后仰身闭眼，颈部略回收，让长帽檐露出眼睛。双臂随下坠扬起，两腿分开摆动。</summary>
    private void FreeFall(Limb near, Limb far)
    {
        float lift = Ease(0, 0.13f);
        float flutter = Mathf.Sin(phase * 16f);
        Body(0.51f, 0, 8 + 9 * lift, -7 - 8 * lift, 5 * flutter, 22);
        near.Arm(88 + 69 * lift + 9 * flutter, 119 + 68 * lift, 58, 28 + 10 * flutter);
        far.Arm(88 + 69 * lift - 9 * flutter, 119 + 68 * lift, 58, 28 - 10 * flutter);
        near.Leg(47 + 17 * flutter, -25 + 19 * flutter, -21, 24);
        far.Leg(47 - 17 * flutter, -25 - 19 * flutter, -21, 24);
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

    /// <summary>空中固定团身重心，翻滚时以帽面最低点、背部和手脚托住身体。只偏移骨架，保留世界层脚底坐标。</summary>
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
        low = Mathf.Min(low, WorkerGear.HatEdge(hatIndex, head, false));
        float support = (transform.position.y - low) / scale;
        float height = Mathf.Lerp(0.73f, support, contact);
        rig.localPosition = Quaternion.Inverse(transform.localRotation) * (Vector3.up * height);
    }
    #endregion

    #region 动作
    /// <summary>顶边横移、仰挖及仰挖后的打盹都使用双绳。</summary>
    private static bool OnCeiling(WorkerPose pose) => pose is WorkerPose.CeilingClimb or WorkerPose.CeilingMine;

    /// <summary>仅在进出顶边时切换挂绳显隐，离开后保留模型供下一次复用。</summary>
    private void SetRope(ref Transform rope, bool visible)
    {
        if (visible && !rope) rope = WorkerGear.Equip(transform, null, WorkerGear.Kind.Rope, 1);
        else if (rope && rope.gameObject.activeSelf != visible) rope.gameObject.SetActive(visible);
    }

    /// <summary>横移时双手交替抓索，仰挖和打盹时从固定的左右顶锚斜挂到腰部两侧。</summary>
    private void ApplyRopes(Limb near, Limb far)
    {
        float scale = transform.lossyScale.y;
        if (scale <= Mathf.Epsilon) return;
        Vector3 anchor = transform.position + Vector3.up * (TetherHeight * scale);
        Vector3 side = Vector3.right * (facing * scale);
        if (pose == WorkerPose.CeilingClimb)
        {
            Vector3 reach = side * (0.48f + Mathf.Sin(phase * Mathf.PI * 2) * 0.29f);
            Tether(nearRope, near.grip.position, anchor - reach, scale);
            Tether(farRope, far.grip.position, anchor + reach, scale);
            return;
        }

        Vector3 waist = hips.TransformPoint(0, 0.10f, 0);
        Vector3 beltOffset = side * 0.23f;
        Vector3 anchorOffset = side * 1.50f;
        Tether(nearRope, waist - beltOffset, anchor - anchorOffset, scale);
        Tether(farRope, waist + beltOffset, anchor + anchorOffset, scale);
    }

    /// <summary>将绳索两端对齐身体挂点和顶部锚点，跳过采样时两端随模型根平移。</summary>
    private static void Tether(Transform rope, Vector3 attachment, Vector3 anchor, float scale)
    {
        Vector3 delta = anchor - attachment;
        rope.SetPositionAndRotation(attachment, Quaternion.FromToRotation(Vector3.up, delta));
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
    /// <summary>装备抬升前先屈膝俯身，再伸手接住并抬头。矿工让开原镐，持货的搬运工始终双手托矿。</summary>
    private void PickUpGear(Limb near, Limb far)
    {
        const float grasp = MineWorld.PickupGrasp;
        float rise = Mathf.InverseLerp(grasp, 1, pickup);
        float dip = Mathf.SmoothStep(0, 1, pickup < grasp ? pickup / grasp : 1 - rise);
        float lift = Mathf.Sin(Mathf.PI * rise);
        bool loaded = cargo > 0;
        float bend = 13 + (loaded ? 28 : 39) * dip;
        float height = 0.098f + 0.385f * Mathf.Cos(bend * Mathf.Deg2Rad);
        Body(height, 0, loaded ? 7 - 18 * dip : -22 * dip, (loaded ? -12 : 0) - 9 * dip + 11 * lift, 0, 15);
        left.Leg(bend, -bend, 0);
        right.Leg(bend, -bend, 0);
        if (loaded)
        {
            HoldOre(39 - 8 * dip, 116 - 14 * dip, 9 + 6 * dip);
            return;
        }

        var free = level > 0 ? far : near;
        var other = level > 0 ? near : far;
        free.Arm(-5 + 16 * dip + 24 * lift, 18 + 6 * dip + 72 * lift, 33 - 17 * dip, 7 - 24 * dip);
        other.Arm(-5 - 12 * dip, 18 + 23 * dip, 33 + 15 * dip, 7 + 14 * dip);
        if (level > 0) HoldPick(near.grip.position, 38 + 31 * dip);
    }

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

    /// <summary>腰间双绳承重，近侧手先缓慢蓄力再加速挥向上方。</summary>
    private void CeilingMine(Limb near, Limb far)
    {
        float strike = 1 - Ease(0.035f, 0.66f) + Ease(0.73f, 0.975f);
        float recoil = Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase / 0.19f));
        Body(0.68f + 0.085f * strike, 0.034f, 33 - 15 * strike, 25 + 12 * strike, 5 - 7 * strike);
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

    /// <summary>抱矿、拾取装备、休息和眩晕均用两手握点的中点托矿，离手帧对齐世界层的投掷起点。</summary>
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

        /// <summary>分别控制抬膝、小腿前伸、足尖蹬踏和双腿外展角。</summary>
        internal void Leg(float upper, float lower, float toe, float spread = 0)
        {
            thigh.localRotation = Quaternion.Euler(180 + upper, 0, -side * spread);
            shin.localRotation = Quaternion.Euler(lower - upper, 0, 0);
            foot.localRotation = Quaternion.Euler(76 + toe - lower, 0, 0);
        }
    }
    #endregion
}
