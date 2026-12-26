using UnityEngine;

/// <summary>用停工时间同步打盹和眩晕的姿势、表情与标记，手动点醒后独立显示感叹号。</summary>
public sealed partial class WorkerRig
{
    #region 状态与表情
    private static readonly int ExpressionMap = Shader.PropertyToID("_ExpressionMap");
    private bool paused, dizzy, fallStunned;
    private float elapsed, breath, pauseInset;
    private int expressionFrame;
    private MaterialPropertyBlock pauseFace;
    private SpriteRenderer[] marks;
    private Transform[] markTransforms;
    private const float WakeDuration = 0.6f;
    private int wakeRevision;
    private float wakeLeft;

    /// <summary>只在状态切换时更换贴图和开关标记，通知动作采样恢复表情和脚步。</summary>
    private bool SetPause(bool resting, bool stunned, float seconds)
    {
        elapsed = Mathf.Max(0, seconds);
        bool active = resting || stunned;
        if (active) breath = Mathf.Sin(elapsed * 3.8f);
        if (paused == active && dizzy == stunned) return false;
        paused = active;
        dizzy = stunned;
        if (marks == null) CreatePauseMarks();
        foreach (var mark in marks)
        {
            mark.enabled = active;
            if (active) mark.sprite = dizzy ? star : snore;
        }
        if (!active) return true;
        pauseFace.SetTexture(ExpressionMap, wholeModel ? body.sharedMaterial.GetTexture(ExpressionMap) : dizzy ? spirals : eyelids);
        expressionFrame = -1;
        return true;
    }

    /// <summary>点醒首帧复用第一个睡眠标记。再次停工时交回全部标记，拖起或到时收起感叹号。</summary>
    private void SetWakeMark(bool woke, float dt)
    {
        if (paused)
        {
            wakeLeft = 0;
            return;
        }
        if (woke)
        {
            if (marks == null) CreatePauseMarks();
            marks[0].sprite = exclamation;
            wakeLeft = WakeDuration;
        }
        else wakeLeft = Mathf.Max(0, wakeLeft - dt);
        if (Airborne) wakeLeft = 0;
        marks[0].enabled = wakeLeft > 0f;
    }

    /// <summary>取采样后的头部中心，为突出帽顶的装饰让出高度，再沿镜头方向移到本工人模型前方。</summary>
    private Vector3 MarkAnchor(float scale)
    {
        Vector3 anchor = head.TransformPoint(0, 0.41f, -0.02f);
        if (wholeModel) anchor.y += 0.13f * scale;
        else if (hatStyle > 0)
            anchor.y = Mathf.Max(anchor.y, WorkerGear.HatEdge(hatIndex, head, true) - 0.44f * scale);
        anchor.z = transform.position.z - scale;
        return anchor;
    }

    /// <summary>感叹号在帽子上方弹起、回落并缩小。顶边居中放在双绳之间，给弹起峰值留出空间。</summary>
    private void UpdateWakeMark()
    {
        float age = WakeDuration - wakeLeft;
        float pop = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / 0.2f));
        float scale = transform.lossyScale.y;
        Vector3 anchor = MarkAnchor(scale);
        anchor.y += (0.93f + 0.14f * pop) * scale;
        if (OnCeiling(pose))
        {
            anchor.x = transform.position.x;
            anchor.y = Mathf.Min(anchor.y, transform.position.y + (TetherHeight - 0.42f) * scale);
        }
        var symbol = markTransforms[0];
        symbol.SetPositionAndRotation(anchor, Quaternion.identity);
        symbol.localScale = Vector3.one * ((1.2f + 0.25f * pop) * Mathf.SmoothStep(0, 1, wakeLeft / 0.12f));
    }

    /// <summary>随骨骼采样更新表情和标记。标记沿用模型根的位移，采样时按头部位置重算浮动。</summary>
    private void UpdatePauseMarks()
    {
        int frame = dizzy ? (int)(elapsed * 12) % 4 : Mathf.RoundToInt(1.5f + 1.5f * breath);
        if (frame != expressionFrame)
        {
            expressionFrame = frame;
            pauseFace.SetFloat(Expression, wholeModel ? (dizzy ? 8 : 4) + frame : frame);
            body.SetPropertyBlock(pauseFace);
        }

        float scale = transform.lossyScale.y;
        Vector3 anchor = MarkAnchor(scale);
        for (int i = 0; i < markTransforms.Length; i++)
        {
            float x, y, size;
            if (dizzy)
            {
                float angle = elapsed * 8.5f + i * (Mathf.PI * 2 / 3);
                float depth = Mathf.Sin(angle);
                x = 0.44f * Mathf.Cos(angle);
                y = 0.91f - 0.18f * depth;
                size = 0.88f + 0.17f * depth;
            }
            else
            {
                float wave = Mathf.Sin(elapsed * 4.5f - i * 1.3f);
                x = (i - 1) * 0.34f;
                y = 0.61f + 0.19f * i + wave * 0.055f;
                size = 0.68f + 0.19f * i + wave * 0.08f;
            }
            var symbol = markTransforms[i];
            symbol.SetPositionAndRotation(anchor + new Vector3(x, y, 0) * scale, Quaternion.identity);
            symbol.localScale = Vector3.one * size;
        }
    }
    #endregion

    #region 停工动作
    /// <summary>按当前身高把停工命中的靠边补偿换成模型单位。只偏移骨架。</summary>
    internal void FitGroundPause(float inset, float workerHeight)
    {
        pauseInset = inset * Height / workerHeight;
    }

    /// <summary>贴回墙面才松肩打盹，镐留在背上，保持远手和高脚支撑。</summary>
    private WallFrame RestWall(in WallFrame climb)
    {
        var rest = new WallFrame
        {
            Offset = ClimbOffset,
            Torso = new(0.46f + 0.03f * breath, 0.095f, 1 + breath, 4),
            Look = new(80, -2 + 4 * breath, 44),
            NearArm = new(1, 37 + 9 * breath, 23, 4), FarArm = new(77, 114, 10, -10),
            NearLeg = new(62 + 6 * breath, -16, 24), FarLeg = new(95, 64, 24),
            Tool = new(0, 51 + 3 * breath)
        };
        return WallFrame.Blend(climb, rest, elapsed / 0.26f);
    }

    /// <summary>从仰挖收回握镐手，保持腰间双绳悬挂。身体随呼吸起伏，双腿错开摆动。</summary>
    private void RestCeiling(Limb near, Limb far)
    {
        float relax = Mathf.SmoothStep(0, 1, elapsed / 0.3f);
        float sway = Mathf.Sin(elapsed * 3.3f) * relax;
        float lift = wholeModel ? 1 - relax : 0;
        Body(0.765f + lift * WholeModelLift - (0.14f - 0.03f * breath) * relax, 0.034f + 0.067f * sway,
            18 + 5 * sway, 37 - (55 - 6 * breath) * relax, -2 + 6 * sway, 17 + 32 * relax);
        near.Arm(116 - 123 * relax, 163 - 137 * relax + 5 * sway, 24, 15);
        near.Leg(60 - 40 * relax + 20 * sway, -23 - 25 * relax + 11 * sway, -9);
        far.Leg(69 - 16 * relax + 14 * sway, -37 - 24 * relax + 19 * sway, -14);
        HoldPick(near.grip.position, 35 + lift * WholeModelSwing + 98 * relax + 6 * sway);
    }

    /// <summary>双脚着地后屈膝缓冲并回弹，双臂从头侧甩落，再随上身左右踉跄保持平衡。</summary>
    private void StaggerAfterFall()
    {
        float impact = Mathf.Exp(-9 * elapsed) * Mathf.Sin(23 * elapsed);
        float lower = Mathf.SmoothStep(0, 1, elapsed / 0.12f);
        float sway = Mathf.Sin(9 * elapsed) * lower;
        float bend = 31 + 55 * impact + 5 * sway;
        float height = 0.098f + 0.385f * Mathf.Cos(bend * Mathf.Deg2Rad);
        Body(height, 0, 4 - 36 * impact, 28 * impact - 6 * sway, 18 * sway, 25 - 12 * sway);
        left.Leg(bend, -bend, 0);
        right.Leg(bend, -bend, 0);
        float upper = 154 - 146 * lower;
        float forearm = 185 - 145 * lower;
        left.Arm(upper, forearm + 28 * sway, 60 - 22 * sway, 35);
        right.Arm(upper, forearm - 28 * sway, 60 + 22 * sway, 35);
    }

    /// <summary>搬运工休息时屈膝打盹，落矿砸中时先下蹲再左右摇晃。空手张臂平衡，有货则始终抱住。</summary>
    private void PauseGround()
    {
        float sway = dizzy ? Mathf.Sin(elapsed * 10) : breath;
        float impact = dizzy ? Mathf.Clamp01(1 - elapsed / 0.24f) : 0;
        float bend = dizzy ? 31 + impact * 24 + 6 * sway : 48 - 6 * sway;
        float height = 0.098f + 0.385f * Mathf.Cos(bend * Mathf.Deg2Rad);
        float tilt = dizzy ? 13 * sway : -5;
        // 打盹时上身前倾，头部略抬，长帽檐在最低点也要露出闭眼表情。
        Body(height, 0, dizzy ? 4 - 15 * impact : -4 + 4 * sway,
            dizzy ? 8 * Mathf.Cos(elapsed * 10) : 1 + 3 * sway, tilt, 23);
        left.Leg(bend, -bend, 0);
        right.Leg(bend, -bend, 0);
        if (cargo > 0)
            HoldOre(19 + 7 * sway, 94 + 8 * sway, 9 + tilt);
        else
        {
            left.Arm(8, 52 + 27 * sway, 43 - 17 * sway, 23);
            right.Arm(8, 52 - 27 * sway, 43 + 17 * sway, 23);
        }
    }
    #endregion

    #region 共享状态图集
    private static int pauseUsers;
    private static Sprite snore, star, exclamation;
    private static Texture2D eyelids, spirals;
    private static Material markMaterial;

    /// <summary>首次显示状态时建立三个可复用的标记。所有工人共用两套四帧表情与三种像素图案。</summary>
    private void CreatePauseMarks()
    {
        // 任意一种模型都可能先进入停工。只有普通工人需要生成旧式单色表情。
        if (!wholeModel && !eyelids)
        {
            eyelids = MakeFace(false);
            spirals = MakeFace(true);
        }
        if (++pauseUsers == 1)
        {
            markMaterial = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
            snore = MakeMark(new Color32(91, 208, 255, 255),
                "#########", "#WWWWWWW#", "#+++++WW#", "####+W+##", "...#W+#..",
                "..#W+####", ".#W+WWWW#", "#+++++++#", "#########");
            star = MakeMark(new Color32(255, 183, 28, 255),
                ".....#.....", "....#W#....", "....#W#....", ".###WWW###.", "#WWWWWWW++#",
                ".#+WWWW++#.", "..#+WW++#..", "..#+++++#..", "..#++#++#..", ".#+##.##+#.", ".##.....##.");
            exclamation = MakeMark(new Color32(255, 207, 43, 255),
                "....#####....", "...#WW+++#...", "...#W++++#...", "...#W++++#...",
                "...#+++++#...", "....#+++#....", "....#+++#....", "....#####....",
                ".............", "....#####....", "....#W++#....", "....#+++#....", "....#####....");
        }
        pauseFace = new MaterialPropertyBlock();
        body.GetPropertyBlock(pauseFace);
        marks = new SpriteRenderer[3];
        markTransforms = new Transform[marks.Length];
        for (int i = 0; i < marks.Length; i++)
        {
            var mark = new GameObject("工人状态") { layer = gameObject.layer };
            markTransforms[i] = mark.transform;
            markTransforms[i].SetParent(transform, false);
            marks[i] = mark.AddComponent<SpriteRenderer>();
            marks[i].enabled = false;
            marks[i].sharedMaterial = markMaterial;
            marks[i].sortingOrder = 1;
        }
    }

    /// <summary>按 Worker.shader 的四列红通道生成闭眼呼吸或转动的螺旋眼。</summary>
    private static Texture2D MakeFace(bool stunned)
    {
        const int size = 32;
        var map = new Texture2D(4 * size, size, TextureFormat.RGBA32, false, true)
        {
            wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[4 * size * size];
        for (int frame = 0; frame < 4; frame++)
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x - 15.5f;
            float eye = Mathf.Abs(dx) - 5.5f;
            bool ink;
            if (stunned)
            {
                float dy = y - 19;
                float radius = Mathf.Sqrt(eye * eye + dy * dy);
                float phase = Mathf.Atan2(dy, eye) + radius * 1.6f - frame * Mathf.PI * 0.5f;
                ink = radius <= 4.3f && (radius <= 1 || Mathf.Cos(phase) > -0.14f)
                    || Mathf.Abs(dx) < 5 && Mathf.Abs(y - 11 - Mathf.Sin(dx + frame)) < 1.2f;
            }
            else
            {
                float mouth = y - 11;
                ink = Mathf.Abs(eye) < 4 && Mathf.Abs(y - 18 - eye * eye * 0.21f) < 1.55f
                    || dx * dx + mouth * mouth < 2 + frame * 2.2f;
            }
            if (ink) pixels[(y * 4 + frame) * size + x] = new Color32(255, 255, 255, 255);
        }
        map.SetPixels32(pixels);
        map.Apply(false, true);
        return map;
    }

    /// <summary>用深色轮廓包围亮色符号，在明暗桌面上保持清晰。</summary>
    private static Sprite MakeMark(Color32 accent, params string[] rows)
    {
        int size = rows.Length;
        var map = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
        };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Color32 color = rows[y][x] switch
            {
                '#' => new Color32(18, 19, 34, 255),
                'W' => new Color32(255, 255, 238, 255),
                '+' => accent,
                _ => default
            };
            map.SetPixel(x, size - 1 - y, color);
        }
        map.Apply(false, true);
        var sprite = Sprite.Create(map, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 26, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    /// <summary>最后一位使用标记的工人离场时释放三种符号、表情和共享材质。</summary>
    private void ReleasePauseArt()
    {
        if (marks == null || --pauseUsers != 0) return;
        Release(snore.texture);
        Release(star.texture);
        Release(exclamation.texture);
        Release(snore);
        Release(star);
        Release(exclamation);
        Release(markMaterial);
        if (eyelids) Release(eyelids);
        if (spirals) Release(spirals);
        eyelids = spirals = null;
    }

    /// <summary>编辑态预览结束立即回收，运行时延后到帧末销毁。</summary>
    private static void Release(Object asset)
    {
        if (Application.isPlaying) Destroy(asset);
        else DestroyImmediate(asset);
    }
    #endregion
}
