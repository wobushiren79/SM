using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>独立预览两职满编时的网格、动作采样与装备实例化，不创建矿场或接触存档。</summary>
public static class MineWorkerTests
{
    #region 编辑态入口
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>先独立验证模型图标，再用实际预制体轮换所有帽服，检查顶级工具预算、同位遮挡、分组动画、肤色及装备绘制。</summary>
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑态验证工人");
        CheckToolIcons();
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LoadResources/Characters/Worker/Worker.prefab");
        var shader = LoadResourcesUtil.SyncLoadData<Shader>("MineGear");
        if (!shader || !shader.isSupported) throw new InvalidOperationException("缺少可用的装备着色器");
        foreach (var message in ShaderUtil.GetShaderMessages(shader))
            if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                throw new InvalidOperationException(message.message);
        var preview = EditorSceneManager.NewPreviewScene();
        var workers = new WorkerRig[20];
        GameObject root = null;
        bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            root = EditorUtility.CreateGameObjectWithHideFlags("工人预览", HideFlags.HideAndDontSave);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
            for (int i = 0; i < workers.Length; ++i)
            {
                var model = Object.Instantiate(source, root.transform, false);
                model.transform.localScale = Vector3.one * (49.6f / (100f * WorkerRig.Height));
                workers[i] = model.AddComponent<WorkerRig>();
                workers[i].Pose(WorkerPose.Idle, 1, 0, i < 10 ? WorkerGear.ToolTiers : -WorkerGear.ToolTiers, 0);
            }
            int triangles = CheckModels(root, source);
            CheckSampling(workers[0], 0);
            CheckSampling(workers[11], 11);
            CheckWallRest(workers[2]);
            CheckCeilingTransfer(workers[4]);
            CheckCeilingRopes(workers[4]);
            CheckDragPoses(workers[3], WorkerGear.ToolTiers);
            CheckDragPoses(workers[12], -WorkerGear.ToolTiers);
            CheckPickupPose(workers[6], WorkerGear.ToolTiers, 0);
            CheckPickupPose(workers[15], -WorkerGear.ToolTiers, 0);
            CheckPickupPose(workers[15], -WorkerGear.ToolTiers, WorkerGear.OreTiers);
            string gpu = "设备不支持实例化";
            if (SystemInfo.supportsInstancing)
            {
                var helmet = workers[1].transform.Find("Rig/Hips/Spine/Head/Helmet");
                CheckInstancing(helmet.GetComponent<MeshFilter>().sharedMesh, helmet.GetComponent<MeshRenderer>().sharedMaterial);
                gpu = "普通绘制与实例化像素一致";
            }
            CheckDepth(workers);
            CheckHats(workers);
            CheckSuits(workers);
            CheckAnimationGroups(source, root.transform);
            return $"二十件工具、两顶职业帽、{MineGame.HatCount} 顶商店帽、衣架及 {MineGame.SuitCount} 套服装图标轮廓独立，图集已释放。帽服混搭、蒙皮跟随、跨职业共享、翻滚接地、俯身拾取及职业帽恢复正常。满编待机 {triangles} 面、90 个单槽模型。三种尺寸同位分层正常。60 帧稳定采样 30 次，独立与分组骨骼一致，动画图已释放。个人换装与 RGB 肤色、脚步、转向、落镐、顶边双绳、双墙休息、点醒感叹号、离手、挣扎、下落和摔晕正常，{gpu}。";
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = asyncCompilation;
            var release = typeof(WorkerRig).GetMethod("OnDestroy", Private);
            foreach (var worker in workers)
                if (worker) release.Invoke(worker, null);
            if (root) Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    /// <summary>不创建工人即可生成 57 张装备图标。逐个检查图集边界、透明留边、切面、轮廓差异、复用和释放。</summary>
    private static void CheckToolIcons()
    {
        var pixels = new MinePixels();
        const int tools = WorkerGear.ToolTiers * 2;
        var icons = new Sprite[tools + 3 + MineGame.HatCount + MineGame.SuitCount];
        var shapes = new System.Collections.Generic.HashSet<uint>();
        Texture2D sheet = null;
        try
        {
            for (int i = 0; i < tools; ++i)
            {
                bool porter = i >= WorkerGear.ToolTiers;
                int level = i % WorkerGear.ToolTiers + 1;
                var icon = icons[i] = pixels.ToolIcon(porter, level);
                if (i == 0)
                {
                    sheet = icon.texture;
                    if (sheet.GetPixel((int)icon.rect.xMax, (int)icon.rect.center.y).a != 0)
                        throw new InvalidOperationException("装备旋转时会采到未生成图标的底色");
                }
                if (!icon || icon != pixels.ToolIcon(porter, level) || icon.texture != sheet || sheet == pixels.Cart.texture)
                    throw new InvalidOperationException($"工具图标 {i} 未复用独立装备图集");
            }
            icons[tools] = pixels.HatIcon(false, 0);
            icons[tools + 1] = pixels.HatIcon(true, 0);
            for (int style = 1; style <= MineGame.HatCount; ++style)
            {
                var icon = icons[tools + 1 + style] = pixels.HatIcon(false, style);
                if (!icon || icon != pixels.HatIcon(true, style) || icon.texture != sheet)
                    throw new InvalidOperationException($"帽子 {style} 没有跨职业复用同一张装备图");
            }
            for (int style = 0; style <= MineGame.SuitCount; ++style)
            {
                var icon = icons[tools + 2 + MineGame.HatCount + style] = pixels.SuitIcon(style);
                if (!icon || icon != pixels.EquipmentIcon(GearSlot.Suit, true, style) || icon.texture != sheet)
                    throw new InvalidOperationException($"服装 {style} 没有跨职业复用同一张装备图");
            }
            var image = sheet.GetPixels32();
            foreach (var icon in icons)
            {
                var rect = icon.rect;
                if (rect.size != Vector2.one * WorkerGear.IconSize || rect.xMin < 0 || rect.yMin < 0 ||
                    rect.xMax > sheet.width || rect.yMax > sheet.height)
                    throw new InvalidOperationException($"{icon.name} 切片大小异常或超出装备图集");
                int filled = 0;
                uint shape = 2166136261;
                var shades = new System.Collections.Generic.HashSet<Color32>();
                for (int y = 0; y < rect.height; ++y)
                for (int x = 0; x < rect.width; ++x)
                {
                    var color = image[((int)rect.y + y) * sheet.width + (int)rect.x + x];
                    shape = unchecked((shape ^ color.a) * 16777619);
                    if (color.a == 0) continue;
                    if (x < 2 || y < 2 || x >= rect.width - 2 || y >= rect.height - 2)
                        throw new InvalidOperationException($"{icon.name} 图标无透明边距");
                    ++filled;
                    shades.Add(color);
                }
                if (filled < rect.width * rect.height / 8 || shades.Count < 8 || !shapes.Add(shape))
                    throw new InvalidOperationException($"{icon.name} 投影过小、缺少明暗或与其他档位轮廓相同");
            }
        }
        finally
        {
            pixels.Dispose();
        }
        if (sheet || Array.Exists(icons, icon => icon != null))
            throw new InvalidOperationException("装备图集或精灵未随 MinePixels 释放");
    }

    /// <summary>两职轮换全部帽款，检查同款共享网格和材质、翻滚与拖拽沿用头部挂点，重置后各自恢复职业帽。</summary>
    private static void CheckHats(WorkerRig[] workers)
    {
        const string head = "Rig/Hips/Spine/Head";
        var models = new System.Collections.Generic.HashSet<Mesh>();
        for (int style = 1; style <= MineGame.HatCount; ++style)
        {
            int index = (style - 1) % (workers.Length / 2);
            var miner = workers[index];
            var porter = workers[workers.Length / 2 + index];
            var a = miner.transform.Find($"{head}/Helmet").GetComponent<MeshFilter>();
            var b = porter.transform.Find($"{head}/Cap").GetComponent<MeshFilter>();
            var helmet = a.sharedMesh;
            var cap = b.sharedMesh;
            miner.SetHat(style);
            porter.SetHat(style);
            miner.Pose(WorkerPose.Drag, 1, 0.2f, 5, 0);
            porter.Pose(WorkerPose.Carry, -1, 0.1f, -5, 3);
            if (!a.gameObject.activeInHierarchy || !b.gameObject.activeInHierarchy || a.sharedMesh == helmet ||
                b.sharedMesh == cap || a.sharedMesh != b.sharedMesh || !models.Add(a.sharedMesh) ||
                a.sharedMesh.subMeshCount != 1 || a.GetComponent<Renderer>().sharedMaterial != b.GetComponent<Renderer>().sharedMaterial)
                throw new InvalidOperationException($"帽子 {style} 拖拽或搬矿时未共用同款模型与材质");
            for (int step = 0; step <= 8; ++step)
            {
                miner.Pose(WorkerPose.Roll, 1, step / 8f, 1, 0);
                float low = WorkerGear.HatEdge(WorkerGear.HatIndex(false, style), a.transform.parent, false);
                if (low < miner.transform.position.y - 0.0001f || a.sharedMesh != b.sharedMesh)
                    throw new InvalidOperationException($"帽子 {style} 在翻滚第 {step} 段穿地或随工具切换");
            }
            miner.SetHat(0);
            porter.SetHat(0);
            miner.Pose(WorkerPose.Idle, 1, 0, 1, 0);
            porter.Pose(WorkerPose.Idle, -1, 0, -5, 0);
            if (a.sharedMesh != helmet || b.sharedMesh != cap)
                throw new InvalidOperationException($"帽子 {style} 卸下后未恢复原职业帽");
            miner.SetHat(style);
            porter.SetHat(style);
        }
        CheckDepth(workers);
    }

    /// <summary>两职轮换全部服装，检查两侧衣袖及四套动物服、两套战衣的手脚随骨骼移动。还原时不动帽子。</summary>
    private static void CheckSuits(WorkerRig[] workers)
    {
        var models = new System.Collections.Generic.HashSet<Mesh>();
        var baked = new Mesh();
        try
        {
            for (int style = 1; style <= MineGame.SuitCount; ++style)
            {
                int index = (style - 1) % (workers.Length / 2);
                var miner = workers[index];
                var porter = workers[workers.Length / 2 + index];
                var skin = miner.GetComponentInChildren<SkinnedMeshRenderer>();
                miner.SetSuit(style);
                porter.SetSuit(style);
                miner.Pose(WorkerPose.Idle, 1, 0, 1, 0);
                porter.Pose(WorkerPose.Carry, -1, 0.1f, -5, 3);
                var a = miner.transform.Find("Suit").GetComponent<SkinnedMeshRenderer>();
                var b = porter.transform.Find("Suit").GetComponent<SkinnedMeshRenderer>();
                if (!a.gameObject.activeInHierarchy || !b.gameObject.activeInHierarchy || a.sharedMesh != b.sharedMesh ||
                    !models.Add(a.sharedMesh) || a.sharedMaterial != b.sharedMaterial || a.sharedMesh.subMeshCount != 1 ||
                    a.rootBone != skin.rootBone || a.rootBone == b.rootBone || a.sharedMesh.bindposeCount != skin.bones.Length)
                    throw new InvalidOperationException($"服装 {style} 网格、材质或骨骼绑定错误");
                a.BakeMesh(baked, true);
                var standing = baked.vertices;
                var limbs = SuitBones(miner, style);
                var before = limbs.ConvertAll(bone => bone.worldToLocalMatrix * a.transform.localToWorldMatrix);
                var worn = (Transform)typeof(WorkerRig).GetField("hat", Private).GetValue(miner);
                var hat = worn.GetComponent<MeshFilter>();
                var model = hat.sharedMesh;
                miner.Pose(WorkerPose.Drag, 1, 0.2f, 1, 0);
                a.BakeMesh(baked, true);
                var lifted = baked.vertices;
                if (!a.gameObject.activeInHierarchy) throw new InvalidOperationException($"服装 {style} 拖拽时消失");
                for (int i = 0; i < limbs.Count; ++i)
                    CheckSuitBinding(standing, lifted, before[i], limbs[i].worldToLocalMatrix * a.transform.localToWorldMatrix,
                        style, limbs[i].name);
                miner.SetSuit(0);
                miner.Pose(WorkerPose.Idle, 1, 0, 1, 0);
                if (a.gameObject.activeSelf || !b.gameObject.activeSelf || !hat.gameObject.activeInHierarchy || hat.sharedMesh != model)
                    throw new InvalidOperationException($"服装 {style} 还原时影响他人或帽子");
                miner.SetSuit(style);
            }
            CheckDepth(workers);
        }
        finally
        {
            Object.DestroyImmediate(baked);
        }
    }

    /// <summary>所有款式都检查上臂。从熊猫套开始另查双侧前臂、大腿、小腿和脚。</summary>
    private static System.Collections.Generic.List<Transform> SuitBones(WorkerRig worker, int style)
    {
        var hips = worker.transform.Find("Rig/Hips");
        var limbs = new System.Collections.Generic.List<Transform>();
        foreach (string side in new[] { "L", "R" })
        {
            var arm = hips.Find($"Spine/UpperArm.{side}");
            limbs.Add(arm);
            if (style < 12) continue;
            var thigh = hips.Find($"Thigh.{side}");
            var shin = thigh.Find($"Shin.{side}");
            limbs.Add(arm.Find($"Forearm.{side}"));
            limbs.Add(thigh);
            limbs.Add(shin);
            limbs.Add(shin.Find($"Foot.{side}"));
        }
        return limbs;
    }

    /// <summary>切换姿势后，衣物顶点应随对应骨骼移动，并在该骨骼局部坐标中保持位置。</summary>
    private static void CheckSuitBinding(Vector3[] standing, Vector3[] lifted, Matrix4x4 before, Matrix4x4 after,
        int style, string bone)
    {
        int following = 0;
        for (int i = 0; i < standing.Length; ++i)
        {
            if (Vector3.Distance(standing[i], lifted[i]) < 0.01f) continue;
            if (Vector3.Distance(before.MultiplyPoint3x4(standing[i]), after.MultiplyPoint3x4(lifted[i])) < 0.001f)
                ++following;
        }
        if (following < 8) throw new InvalidOperationException($"服装 {style} 未随 {bone} 移动");
    }

    /// <summary>检查两职各十人共用轻量身体、发型和装备材质。原模型仍能从预制体取得。</summary>
    private static int CheckModels(GameObject root, GameObject source)
    {
        var original = source.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
        var body = LoadResourcesUtil.SyncLoadData<Mesh>("MineWorkerBody");
        var hair = LoadResourcesUtil.SyncLoadData<Mesh>("MineWorkerHair");
        if (!body || !hair || body == original || body.bindposeCount != original.bindposeCount ||
            body.uv2.Length != body.vertexCount || body.colors32.Length != body.vertexCount ||
            body.boneWeights.Length != body.vertexCount)
            throw new InvalidOperationException("网格未独立生成或表情、描边、骨骼数据丢失");
        var renderers = root.GetComponentsInChildren<Renderer>();
        int triangles = 0, skins = 0, hairstyles = 0;
        var shared = new System.Collections.Generic.Dictionary<Mesh, Material>();
        foreach (var renderer in renderers)
        {
            Mesh mesh;
            if (renderer is SkinnedMeshRenderer skin)
            {
                mesh = skin.sharedMesh;
                if (mesh != body || skin.quality != SkinQuality.Bone4) throw new InvalidOperationException("身体蒙皮异常");
                ++skins;
            }
            else mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            if (mesh == hair) ++hairstyles;
            if (mesh.subMeshCount != 1 || renderer.sharedMaterials.Length != 1 ||
                shared.TryGetValue(mesh, out var material) && material != renderer.sharedMaterial)
                throw new InvalidOperationException($"{renderer.name} 未复用同档单槽材质");
            shared[mesh] = renderer.sharedMaterial;
            triangles += (int)mesh.GetIndexCount(0) / 3;
        }
        if (renderers.Length != 90 || skins != 20 || hairstyles != 20 || shared.Count != 6 || triangles > 150000)
            throw new InvalidOperationException($"满编待机模型异常，{renderers.Length} 个模型，{shared.Count} 种网格，{triangles} 面");
        return triangles;
    }
    #endregion

    #region 采样
    /// <summary>全员共用同一脚底坐标，核对缩放和转向前后每人的身体、十级装备与货物、停工标记均在相邻工人之前。</summary>
    private static void CheckDepth(WorkerRig[] workers)
    {
        var feet = new Vector2(240, 110);
        var depths = new float[workers.Length];
        foreach (float size in new[] { 1f, MineGame.MaxSize, MineGame.MinSize })
        {
            float previousBack = float.NegativeInfinity;
            for (int i = 0; i < workers.Length; i++)
            {
                bool porter = i >= workers.Length / 2;
                var state = new MineWorld.Worker
                {
                    Position = feet, Waiting = false, Porter = porter, Facing = (i % 2 == 0 ? 1 : -1) * (size > 1f ? -1 : 1),
                    Pose = porter ? WorkerPose.Carry : i % 2 == 0 ? WorkerPose.CeilingMine : WorkerPose.WallMine,
                    Phase = 1f,
                    Pause = i % 4 == 0 ? MineWorld.PauseKind.Rest : MineWorld.PauseKind.None
                };
                if (porter) state.CargoTiers.Add(WorkerGear.OreTiers);
                var rig = workers[i];
                rig.transform.localScale = Vector3.one * (MineWorld.Body * size / (100f * WorkerRig.Height));
                rig.Present(state, i, porter ? -WorkerGear.ToolTiers : WorkerGear.ToolTiers, 0, true);
                Vector3 position = rig.transform.localPosition;
                if (size == 1f) depths[i] = position.z;
                if ((Vector2)position != feet * 0.01f || position.z != depths[i])
                    throw new InvalidOperationException($"工人 {i} 缩放或转向时改变了脚底位置或深度");

                float back = float.NegativeInfinity;
                foreach (var renderer in rig.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled) continue;
                    var bounds = renderer.bounds;
                    if (bounds.min.z <= previousBack)
                        throw new InvalidOperationException($"倍率 {size} 下工人 {i} 的 {renderer.name} 穿入前一名工人");
                    back = Mathf.Max(back, bounds.max.z);
                }
                previousBack = back;
            }
        }
    }

    /// <summary>脚底寻路坐标不动，骨架从矿沿支撑点移回两侧墙面，休息与复工都不能弹回矿点。</summary>
    private static void CheckWallRest(WorkerRig worker)
    {
        const int level = WorkerGear.ToolTiers;
        var rig = worker.transform.Find("Rig");
        float mine = WorkerRig.MineOffset * worker.transform.lossyScale.x;
        float wall = (MineWorld.Wall - MineWorld.Body * MineWorld.WallReach) * 0.01f;
        foreach (int side in new[] { -1, 1 })
        {
            worker.Pose(WorkerPose.WallMine, side, 1, level, 0);
            Vector3 hit = rig.position;
            if (Mathf.Abs((hit.x - worker.transform.position.x) * side - mine) > 0.0001f)
                throw new InvalidOperationException($"侧墙 {side} 落镐时未落在矿沿支撑点");
            // 满级镐尖应击中矿体，远脚抵住下沿。两者都按屏幕边缘量，不依赖骨架偏移常量。
            string far = side < 0 ? "R" : "L";
            var tip = worker.transform.Find("Pick").TransformPoint(0.475f, 0.496f, 0);
            var toe = rig.Find($"Hips/Thigh.{far}/Shin.{far}/Foot.{far}").TransformPoint(0, 0.1f, 0);
            float edge = worker.transform.position.x + side * MineWorld.Wall * 0.01f;
            float depth = (edge - tip.x) * side;
            float center = worker.transform.position.y + 0.66f * MineWorld.Body * 0.01f;
            if (depth < 0f || depth > 0.12f || Mathf.Abs(tip.y - center) > 0.05f || (edge - toe.x) * side > 0.27f)
                throw new InvalidOperationException($"侧墙 {side} 镐尖或落脚点偏离矿体");
            worker.Pose(WorkerPose.WallReturn, side, 0, level, 0);
            if (Vector3.Distance(hit, rig.position) > 0.0001f) throw new InvalidOperationException("收镐首帧跳位");
            worker.Pose(WorkerPose.WallReturn, side, 0.5f, level, 0);
            if (Mathf.Abs((rig.position.x - hit.x) * side - (wall - mine) * 0.5f) > 0.001f)
                throw new InvalidOperationException("侧挖破矿后没有向墙面横移");
            worker.Pose(WorkerPose.WallReturn, side, 1, level, 0);
            Vector3 resting = rig.position;
            if (Mathf.Abs((resting.x - worker.transform.position.x) * side - wall) > 0.001f)
                throw new InvalidOperationException($"侧墙 {side} 收镐末帧未贴墙");
            foreach (float elapsed in new[] { 0f, 0.3f, 1f, 4.9f })
            {
                worker.Pose(WorkerPose.WallClimb, side, 0, level, 0, true, false, elapsed);
                if (Vector3.Distance(resting, rig.position) > 0.0001f)
                    throw new InvalidOperationException($"侧墙 {side} 休息时未贴墙");
            }
            worker.Pose(WorkerPose.WallDescend, side, 0.02f, level, 0);
            if (Vector3.Distance(resting, rig.position) > 0.0001f) throw new InvalidOperationException("醒来后离墙跳位");
        }
    }

    /// <summary>从两种换手极限姿势进入仰挖，检查第一帧、背后接镐和慢帧跨过首镐后的握点。</summary>
    private static void CheckCeilingTransfer(WorkerRig worker)
    {
        var hips = worker.transform.Find("Rig/Hips");
        var spine = hips.Find("Spine");
        var pick = worker.transform.Find("Pick");
        float scale = worker.transform.lossyScale.y;
        foreach (int facing in new[] { -1, 1 })
        foreach (float stride in new[] { 0.25f, 0.75f })
        {
            worker.Pose(WorkerPose.CeilingClimb, facing, stride, 5, 0);
            string side = facing > 0 ? "R" : "L";
            var grip = spine.Find($"UpperArm.{side}/Forearm.{side}/Grip.{side}");
            var ropes = Array.FindAll(worker.GetComponentsInChildren<Transform>(), t => t.name == "Rope");
            if (ropes.Length != 2) throw new InvalidOperationException("顶边取镐前缺少双绳");
            var joints = new[] { hips, spine, spine.Find("Head"), hips.Find("Thigh.L"), hips.Find("Thigh.R"),
                grip, pick, ropes[0], ropes[1] };
            var before = Array.ConvertAll(joints, t => (t.position, t.rotation, t.localScale));
            worker.Pose(WorkerPose.CeilingMine, facing, 0, 5, 0);
            for (int i = 0; i < joints.Length; ++i)
            {
                var joint = joints[i];
                if (Vector3.Distance(before[i].position, joint.position) > 0.0001f ||
                    Quaternion.Angle(before[i].rotation, joint.rotation) > 0.1f ||
                    Vector3.Distance(before[i].localScale, joint.localScale) > 0.0001f)
                    throw new InvalidOperationException($"顶攀转仰挖首帧跳变，朝向 {facing}，步幅 {stride}，节点 {joint.name}");
            }

            float start = Mathf.Abs(ropes[0].TransformPoint(Vector3.up).x - worker.transform.position.x) / scale;
            worker.Pose(WorkerPose.CeilingMine, facing, 0.165f, 5, 0);
            float spread = Mathf.Abs(ropes[0].TransformPoint(Vector3.up).x - worker.transform.position.x) / scale;
            if (spread <= start || spread >= 1.5f || Vector3.Distance(pick.position, spine.TransformPoint(0, 0.055f, 0.32f)) > 0.0001f)
                throw new InvalidOperationException("顶边松手时顶锚没有逐渐分开或矿镐提前脱离背带");
            worker.Pose(WorkerPose.CeilingMine, facing, 0.33f, 5, 0);
            if (Vector3.Distance(grip.position, pick.position) > scale * 0.01f ||
                Vector3.Distance(pick.position, spine.TransformPoint(0, 0.055f, 0.32f)) > scale * 0.01f)
                throw new InvalidOperationException("顶边反手接镐时手掌与背挂点错开");
            // 模拟慢帧跳过落镐，下一轮不能再从背上取一次。
            foreach (float phase in new[] { 0.52f, 0.04f })
            {
                worker.Pose(WorkerPose.CeilingMine, facing, phase, 5, 0);
                if (Vector3.Distance(grip.position, pick.position) > 0.0001f)
                    throw new InvalidOperationException($"顶边取镐后脱手，朝向 {facing}，相位 {phase}");
            }
        }
    }

    /// <summary>双向横移转仰挖和打盹时复用双绳，上端固定在顶边，下端跟随腰部，拖起后一起隐藏。</summary>
    private static void CheckCeilingRopes(WorkerRig worker)
    {
        var hips = worker.transform.Find("Rig/Hips");
        float scale = worker.transform.lossyScale.y;
        float ceiling = MineWorld.Ceiling * WorkerRig.Height / MineWorld.Body;
        foreach (int facing in new[] { -1, 1 })
        {
            worker.Pose(WorkerPose.CeilingClimb, facing, 0.25f, 5, 0);
            var ropes = Array.FindAll(worker.GetComponentsInChildren<Transform>(), t => t.name == "Rope");
            if (ropes.Length != 2) throw new InvalidOperationException("顶边横移缺少双绳");
            float reach = 0f;
            foreach (var (phase, resting, time) in new[] { (0.5f, false, 0f), (1f, false, 0f),
                         (1f, true, 0f), (1f, true, 0.4f), (1f, true, 1.4f) })
            {
                worker.Pose(WorkerPose.CeilingMine, facing, phase, 5, 0, resting, false, time);
                float previousX = 0f;
                foreach (var rope in ropes)
                {
                    Vector3 belt = (rope.position - hips.position) / scale;
                    Vector3 top = (rope.TransformPoint(Vector3.up) - worker.transform.position) / scale;
                    if (reach == 0f) reach = Mathf.Abs(top.x);
                    if (!rope.gameObject.activeSelf || previousX * belt.x > 0f ||
                        Mathf.Abs(belt.x) is < 0.1f or > 0.3f || belt.y is < 0f or > 0.3f ||
                        Mathf.Sign(belt.x) * top.x < 1f || Mathf.Abs(Mathf.Abs(top.x) - reach) > 0.001f ||
                        Mathf.Abs(top.y - ceiling) > 0.05f)
                        throw new InvalidOperationException($"顶边双绳偏离腰部或顶锚，朝向 {facing}，相位 {phase}，休息 {time} 秒");
                    previousX = belt.x;
                }
            }
            worker.Pose(WorkerPose.Drag, facing, 0, 5, 0);
            if (Array.Exists(ropes, t => t.gameObject.activeSelf)) throw new InvalidOperationException("从顶边拖起后仍有挂绳");
        }
    }

    /// <summary>对照两职在拖起一秒后、下落、摔晕与普通受击时的手臂姿势，检查工具和显示层恢复。</summary>
    private static void CheckDragPoses(WorkerRig rig, int level)
    {
        var arm = rig.transform.Find("Rig/Hips/Spine/UpperArm.L");
        var tool = level > 0 ? rig.transform.Find("Pick") : arm.Find("Forearm.L/Glove");
        var w = new MineWorld.Worker { Waiting = false, Porter = level < 0, Pose = WorkerPose.Drag, Phase = 1f };
        rig.Present(w, 1, level, 0, false);
        Quaternion first = arm.localRotation;
        w.Phase = 1.12f;
        rig.Present(w, 1, level, 0.12f, false);
        Quaternion drag = arm.localRotation;
        if (Quaternion.Angle(first, drag) < 1f || tool.gameObject.activeSelf || rig.transform.localPosition.z >= 0)
            throw new InvalidOperationException("长按一秒后挣扎停住、工具未隐藏或拖起时未置前");
        w.Pose = WorkerPose.Fall;
        w.Phase = 0.2f;
        rig.Present(w, 1, level, 0, false);
        Quaternion fall = arm.localRotation;
        if (Quaternion.Angle(drag, fall) < 1f || rig.transform.localPosition.z != WorkerRig.DepthStep)
            throw new InvalidOperationException("松手未切换自由落体姿势或恢复原层级");
        w.Pose = WorkerPose.Idle;
        w.Pause = MineWorld.PauseKind.FallStun;
        rig.Present(w, 1, level, 0, false);
        Quaternion impact = arm.localRotation;
        w.PauseTime = 0.15f;
        rig.Present(w, 1, level, w.PauseTime, false);
        Quaternion landed = arm.localRotation;
        if (Quaternion.Angle(impact, landed) < 1f || Quaternion.Angle(fall, landed) < 1f || tool.gameObject.activeSelf)
            throw new InvalidOperationException("摔晕未切换落地姿势或过早恢复工具");
        w.Pause = MineWorld.PauseKind.Stun;
        rig.Present(w, 1, level, 0, false);
        if (Quaternion.Angle(landed, arm.localRotation) < 1f || !tool.gameObject.activeSelf)
            throw new InvalidOperationException("摔晕与落矿受击姿势相同或工具未恢复");
    }

    /// <summary>取装备时屈膝接地、探手再抬头，原工具不脱手，带货时矿块始终在双手之间。</summary>
    private static void CheckPickupPose(WorkerRig worker, int level, int cargo)
    {
        var root = worker.transform;
        var pose = cargo > 0 ? WorkerPose.Carry : WorkerPose.Idle;
        var hips = root.Find("Rig/Hips");
        var head = hips.Find("Spine/Head");
        var foot = hips.Find("Thigh.L/Shin.L/Foot.L");
        var left = hips.Find("Spine/UpperArm.L/Forearm.L/Grip.L");
        var right = hips.Find("Spine/UpperArm.R/Forearm.R/Grip.R");
        var tool = root.Find(level > 0 ? "Pick" : "Rig/Hips/Spine/UpperArm.L/Forearm.L/Glove");
        var mesh = tool.GetComponent<MeshFilter>().sharedMesh;
        float scale = root.lossyScale.y;
        foreach (int facing in new[] { -1, 1 })
        {
            worker.Pose(pose, facing, 0, level, cargo);
            float stand = head.position.y;
            var near = facing > 0 ? right : left;
            var free = level < 0 ? near : facing > 0 ? left : right;
            worker.Pose(pose, facing, 0, level, cargo, pickup: 0.36f);
            float low = head.position.y;
            float hand = free.position.y;
            if (stand - low < 0.06f * scale || Mathf.Abs((foot.position.y - root.position.y) / scale - 0.1f) > 0.01f)
                throw new InvalidOperationException($"{level} 级装备拾取时未俯身或脚底离地");
            if (!tool.gameObject.activeSelf || mesh != tool.GetComponent<MeshFilter>().sharedMesh ||
                level > 0 && Vector3.Distance(tool.position, near.position) > 0.0001f)
                throw new InvalidOperationException("俯身时原工具消失、脱手或提前换装");
            if (cargo > 0)
            {
                var ore = root.Find("Ore");
                var held = (left.position + right.position) * 0.5f + root.TransformVector(0, 0.097f, -0.132f);
                if (!ore.gameObject.activeSelf || Vector3.Distance(ore.position, held) > 0.0001f)
                    throw new InvalidOperationException("搬运工俯身拾取时未托住原矿");
            }
            worker.Pose(pose, facing, 0, level, cargo, pickup: 0.72f);
            if (head.position.y <= low || cargo == 0 && free.position.y <= hand + 0.07f * scale)
                throw new InvalidOperationException("拾取过程中未抬头或空手未抬起");
            worker.Pose(pose, facing, 0, level, cargo);
            if (Mathf.Abs(head.position.y - stand) > 0.02f * scale)
                throw new InvalidOperationException("拾取结束后仍保留俯身姿势");
        }
    }

    /// <summary>在预览实例上接入原控制器，实际推进 60 Hz 根位移，观察错开的关节更新与强制刷新。</summary>
    private static void CheckSampling(WorkerRig rig, int index)
    {
        typeof(WorkerRig).GetMethod("BindController", Private).Invoke(rig, null);
        var phase = typeof(WorkerRig).GetField("phase", Private);
        var foot = rig.transform.Find("Rig/Hips/Thigh.L/Shin.L/Foot.L");
        var state = new MineWorld.Worker { Facing = 1, Pose = WorkerPose.Walk };
        int level = index == 0 ? 5 : -5;
        const float dt = 1f / 60f;
        int updates = 0;
        float previous = 0, travel = 0;
        var start = foot.localPosition;
        for (int i = 0; i <= 60; i++)
        {
            state.Position.x = i;
            state.Phase = i / 70f;
            rig.Present(state, index, level, dt, false);
            float sampled = (float)phase.GetValue(rig);
            if (sampled != previous) updates++;
            previous = sampled;
            travel = Mathf.Max(travel, Vector3.Distance(start, foot.localPosition));
            if (!Mathf.Approximately(rig.transform.localPosition.x, i * 0.01f))
                throw new InvalidOperationException("根位移跟随骨骼一起降频");
        }
        if (updates != 30 || travel < 0.00001f)
            throw new InvalidOperationException($"工人 {index} 动作采样异常，60 帧刷新 {updates} 次，脚部位移 {travel}");
        state.Facing = -1;
        state.Pose = index == 0 ? WorkerPose.WallMine : WorkerPose.Throw;
        state.Phase = 0.95f;
        if (index != 0) state.CargoTiers.Add(5);
        rig.Present(state, index, level, 0, false);
        if ((float)phase.GetValue(rig) != state.Phase || index != 0 && !rig.transform.Find("Ore").gameObject.activeSelf)
            throw new InvalidOperationException("切换动作或持货未及时更新");
        state.Phase = index == 0 ? 1f : 0.99f;
        state.CargoTiers.Clear();
        rig.Present(state, index, level, 0, false);
        if ((float)phase.GetValue(rig) != state.Phase || index != 0 && rig.transform.Find("Ore").gameObject.activeSelf)
            throw new InvalidOperationException("落镐或货物离手延后");
    }
    #endregion

    #region 分组动画
    /// <summary>同组另一名工人持续步行时，每个支撑半周的手掌与对侧脚尖纵向漂移应小于一个逻辑像素。</summary>
    private static void CheckWallStride(WorkerRig climber, WorkerRig walker, WorkerRig.AnimationGroup group)
    {
        const float dt = 1f / 60f;
        climber.transform.localScale = Vector3.one * (MineWorld.Body * 0.01f / WorkerRig.Height);
        var walk = new MineWorld.Worker { Facing = 1, Waiting = false, Pose = WorkerPose.Walk };
        var state = new MineWorld.Worker { Waiting = false };
        var hips = climber.transform.Find("Rig/Hips");
        foreach (int side in new[] { -1, 1 })
        foreach (var pose in new[] { WorkerPose.WallClimb, WorkerPose.WallDescend })
        foreach (int half in new[] { 0, 1 })
        {
            state.Facing = side;
            state.Pose = pose;
            string hand = (half == 0) == (side < 0) ? "L" : "R";
            string foot = hand == "L" ? "R" : "L";
            var grip = hips.Find($"Spine/UpperArm.{hand}/Forearm.{hand}/Grip.{hand}");
            var toe = hips.Find($"Thigh.{foot}/Shin.{foot}/Foot.{foot}");
            Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
            for (int i = 0; i <= 20; ++i)
            {
                float t = (pose == WorkerPose.WallClimb ? i : 20 - i) / 40f;
                state.Phase = Mathf.Repeat(0.25f + half * 0.5f + t, 1f);
                state.Position.y = 300f + MineWorld.Body * MineWorld.WallStride * t;
                walk.Phase = Mathf.Repeat(walk.Phase + 0.03f, 1f);
                walker.Present(walk, 0, 5, dt, false);
                climber.Present(state, 2, 5, dt, false);
                group.Flush();
                Vector2 y = new(grip.position.y, toe.TransformPoint(0, 0.1f, 0).y);
                low = Vector2.Min(low, y);
                high = Vector2.Max(high, y);
            }
            Vector2 drift = (high - low) * 100f;
            if (drift.x >= 1f || drift.y >= 1f)
                throw new InvalidOperationException($"侧墙 {side} {pose} 支撑手 {hand} 漂移 {drift.x:F2} 像素，脚尖漂移 {drift.y:F2} 像素");
        }

        // 最小尺寸下，20 FPS 的一帧可走过一整个周期。不能只按取余后的相位差收镐。
        const float height = MineWorld.Body * MineGame.MinSize;
        climber.transform.localScale = Vector3.one * (height * 0.01f / WorkerRig.Height);
        state.Facing = 1;
        state.Pose = WorkerPose.WallMine;
        state.Phase = 1f;
        climber.Present(state, 2, 5, dt, true);
        group.Flush();
        state.Pose = WorkerPose.WallDescend;
        state.Position.y -= height * MineWorld.WallStride * 1.25f;
        state.Phase = 0.75f;
        climber.Present(state, 2, 5, 1f / 20f, false);
        group.Flush();
        float inset = hips.parent.position.x - climber.transform.position.x;
        float wall = (MineWorld.Wall * MineGame.MinSize - height * MineWorld.WallReach) * 0.01f;
        if (Mathf.Abs(inset - wall) > 0.001f) throw new InvalidOperationException("跨周期下爬首帧未完成收镐贴墙");
    }

    /// <summary>用四位工人的独立动画图逐帧对照奇偶两组，核对个人外观、点醒标记与最后一位成员离开后的图释放。</summary>
    private static void CheckAnimationGroups(GameObject source, Transform parent)
    {
        var groups = new[] { new WorkerRig.AnimationGroup(), new WorkerRig.AnimationGroup() };
        var states = new MineWorld.Worker[]
        {
            new() { Pose = WorkerPose.Walk, Facing = 1 },
            new() { Pose = WorkerPose.Idle, Facing = -1, Porter = true },
            new() { Pose = WorkerPose.WallMine, Facing = 1 },
            new() { Pose = WorkerPose.Carry, Facing = -1, Porter = true, CargoTiers = { 2, 5 } }
        };
        var solo = new WorkerRig[states.Length];
        var batch = new WorkerRig[states.Length];
        var graphs = new PlayableGraph[states.Length];
        var bind = typeof(WorkerRig).GetMethod("BindController", Private);
        var release = typeof(WorkerRig).GetMethod("OnDestroy", Private);
        try
        {
            for (int frame = 0; frame < 106; ++frame)
            {
                // 同帧重排不应推进控制器；中途切换帧率时，跨过常规节拍也只采样一次。
                bool resized = frame == 18;
                int rate = frame >= 38 && frame - 38 < DesktopOverlay.FrameRates.Count
                    ? DesktopOverlay.FrameRates[frame - 38] : 60;
                float dt = resized ? 0 : 1f / rate;
                int count = frame < 7 ? 3 : 4;
                UpdateGroupStates(states, frame);
                for (int i = 0; i < count; ++i)
                {
                    var state = states[i];
                    int level = state.Porter ? -5 : 5;
                    if (!batch[i])
                    {
                        state.Waiting = false;
                        solo[i] = Object.Instantiate(source, parent, false).AddComponent<WorkerRig>();
                        solo[i].Pose(WorkerPose.Idle, 1, 0, level, 0);
                        bind.Invoke(solo[i], null);
                        batch[i] = Object.Instantiate(source, parent, false).AddComponent<WorkerRig>();
                        batch[i].Join(groups[i & 1]);
                    }
                    solo[i].Present(state, i, level, dt, resized);
                    batch[i].Present(state, i, level, dt, resized);
                }
                foreach (var group in groups) group.Flush();
                for (int i = 0; i < count; ++i)
                {
                    var graph = CompareGroupPose(solo[i], batch[i], frame, i);
                    if (frame == 0 || i == 3 && frame == 7) graphs[i] = graph;
                    if (!graphs[i].Equals(graph) || i == 1 && graphs[0].Equals(graph) || !graphs[i & 1].Equals(graph))
                        throw new InvalidOperationException($"第 {frame} 帧工人 {i} 的动画图分组不正确");
                }
            }
            CheckWallStride(batch[2], batch[0], groups[0]);
            CheckAppearance(batch[1], batch[3], groups[1]);
            CheckWakeMark(batch[2], groups[0], 2, WorkerPose.WallClimb);
            CheckWakeMark(batch[0], groups[0], 0, WorkerPose.CeilingClimb);
            CheckWakeMark(batch[3], groups[1], 3, WorkerPose.Carry);
            for (int i = 0; i < batch.Length; ++i)
            {
                release.Invoke(batch[i], null);
                batch[i] = null;
                if (graphs[i].IsValid() != (i < 2))
                    throw new InvalidOperationException($"工人 {i} 离开后共享动画图过早释放或仍然残留");
            }
        }
        finally
        {
            foreach (var rig in batch)
                if (rig) release.Invoke(rig, null);
            foreach (var rig in solo)
                if (rig) release.Invoke(rig, null);
        }
    }

    /// <summary>同组搬运工各自换装。检查 RGB 肤色与纯黑保护、停工表情和拖拽复工，不能改到另一人或共享材质。</summary>
    private static void CheckAppearance(WorkerRig rig, WorkerRig peer, WorkerRig.AnimationGroup group)
    {
        const string glovePath = "Rig/Hips/Spine/UpperArm.L/Forearm.L/Glove";
        var glove = rig.transform.Find(glovePath).GetComponent<MeshFilter>();
        var otherGlove = peer.transform.Find(glovePath).GetComponent<MeshFilter>();
        var original = otherGlove.sharedMesh;
        var body = rig.GetComponentInChildren<SkinnedMeshRenderer>();
        var other = peer.GetComponentInChildren<SkinnedMeshRenderer>();
        var shared = other.sharedMaterial;
        Color originalColor = shared.GetColor("_BaseColor");
        var properties = new MaterialPropertyBlock();
        var expected = new MaterialPropertyBlock();
        var worker = new MineWorld.Worker { Porter = true, Waiting = false };
        Color32 warm = new(202, 116, 73, 255), cool = new(73, 124, 227, 255);
        Color32 black = new(0, 0, 0, 255), white = new(255, 255, 255, 255);
        if (!WorkerRig.DisplaySkin(warm).Equals(warm) || !WorkerRig.DisplaySkin(black).Equals(new Color32(16, 16, 16, 255)))
            throw new InvalidOperationException("近黑色保护改变了普通肤色，或纯黑仍会透出桌面");
        foreach (var (pose, pause, level, skin) in new[]
        {
            (WorkerPose.Idle, MineWorld.PauseKind.None, -5, warm),
            (WorkerPose.Idle, MineWorld.PauseKind.Rest, -5, warm),
            (WorkerPose.Idle, MineWorld.PauseKind.Rest, -5, cool),
            (WorkerPose.Idle, MineWorld.PauseKind.Stun, -5, cool),
            (WorkerPose.Idle, MineWorld.PauseKind.None, -5, cool),
            (WorkerPose.Drag, MineWorld.PauseKind.None, -2, black),
            (WorkerPose.Idle, MineWorld.PauseKind.None, -2, black),
            (WorkerPose.Idle, MineWorld.PauseKind.None, -5, white)
        })
        {
            worker.Pose = pose;
            worker.Pause = pause;
            rig.Present(worker, 1, level, 0, false);
            rig.SetSkin(skin);
            group.Flush();
            body.GetPropertyBlock(properties);
            expected.SetColor("_BaseColor", WorkerRig.DisplaySkin(skin));
            if (properties.GetColor("_BaseColor") != expected.GetColor("_BaseColor") ||
                properties.HasTexture("_ExpressionMap") != (pause != MineWorld.PauseKind.None) ||
                glove.gameObject.activeSelf != (pose != WorkerPose.Drag) ||
                glove.gameObject.activeSelf && glove.sharedMesh.name != $"Glove {-level}")
                throw new InvalidOperationException($"{pose} {pause} 个人肤色 {skin}、表情或手套 {-level} 未正确呈现");
            other.GetPropertyBlock(properties);
            if (body.sharedMaterial != shared || other.sharedMaterial != shared || shared.GetColor("_BaseColor") != originalColor ||
                properties.HasColor("_BaseColor") || otherGlove.sharedMesh != original)
                throw new InvalidOperationException("个人换装或换肤影响了同组工人或共享材质");
        }
    }

    /// <summary>点醒后复用一个睡眠标记，检查弹起、顶边留白、到期收起与再次停工时的替换。</summary>
    private static void CheckWakeMark(WorkerRig rig, WorkerRig.AnimationGroup group, int index, WorkerPose pose)
    {
        bool porter = pose == WorkerPose.Carry;
        int level = porter ? -5 : 5;
        var w = new MineWorld.Worker
        {
            Waiting = false, Porter = porter, Pause = MineWorld.PauseKind.Rest,
            Pose = pose == WorkerPose.CeilingClimb ? WorkerPose.CeilingMine : pose
        };
        if (porter) w.CargoTiers.Add(2);
        rig.Present(w, index, level, 0, true);
        group.Flush();
        var marks = rig.GetComponentsInChildren<SpriteRenderer>();
        if (marks.Length != 3 || Array.Exists(marks, m => !m.enabled))
            throw new InvalidOperationException($"{pose} 休息标记不完整");
        var snore = marks[0].sprite;
        w.Pause = MineWorld.PauseKind.None;
        w.Pose = pose;
        ++w.WakeRevision;
        rig.Present(w, index, level, 0, false);
        group.Flush();
        var mark = marks[0];
        var head = rig.transform.Find("Rig/Hips/Spine/Head");
        if (!mark.enabled || !mark.sprite || mark.sprite == snore || marks[1].enabled || marks[2].enabled ||
            mark.bounds.min.y <= head.position.y || Quaternion.Angle(mark.transform.rotation, Quaternion.identity) > 0.1f)
            throw new InvalidOperationException($"{pose} 点醒时未在头上显示单个正立感叹号");
        float start = mark.transform.position.y;
        w.Position.y += 10;
        rig.Present(w, index, level, 0.1f, false);
        group.Flush();
        if (!mark.enabled || mark.transform.position.y <= start + 0.1f)
            throw new InvalidOperationException($"{pose} 感叹号未随工人弹起");
        if (pose == WorkerPose.CeilingClimb)
        {
            float top = rig.transform.position.y + MineWorld.Ceiling * WorkerRig.Height / MineWorld.Body * rig.transform.lossyScale.y;
            if (mark.bounds.max.y >= top || Mathf.Abs(mark.transform.position.x - rig.transform.position.x) > 0.001f)
                throw new InvalidOperationException("顶边感叹号越界或偏离双绳中心");
        }
        rig.Present(w, index, level, 0.55f, false);
        group.Flush();
        if (Array.Exists(marks, m => m.enabled)) throw new InvalidOperationException($"{pose} 感叹号未按时收起");
        ++w.WakeRevision;
        rig.Present(w, index, level, 0, false);
        group.Flush();
        if (!mark.enabled) throw new InvalidOperationException($"{pose} 再次点醒未显示感叹号");
        w.Pause = porter ? MineWorld.PauseKind.Stun : MineWorld.PauseKind.Rest;
        rig.Present(w, index, level, 0, false);
        group.Flush();
        if (Array.Exists(marks, m => !m.enabled || m.sprite != marks[1].sprite))
            throw new InvalidOperationException($"{pose} 再次停工时感叹号未被替换");
    }

    /// <summary>交替测试关键帧、上下攀爬与顶边首镐，同组两名搬运工分别触及步速上下限。</summary>
    private static void UpdateGroupStates(MineWorld.Worker[] states, int frame)
    {
        states[0].Position.x = frame;
        states[0].Phase = Mathf.Repeat(frame * 0.021f, 1f);
        if (frame == 12) states[0].Facing = -1;
        if (frame == 15) states[1].Pose = WorkerPose.Walk;
        states[1].Phase = Mathf.Max(0, frame - 15) * 0.004f;
        var miner = states[2];
        if (frame < 50) miner.Phase = frame == 24 ? 1f : frame % 24 / 24f;
        else if (frame < 80)
        {
            // 同组工人继续行走，手动图的采样不能重置逐帧攀爬的手脚。
            miner.Pose = frame < 65 ? WorkerPose.WallClimb : WorkerPose.WallDescend;
            float cycles = Mathf.Min(frame - 50, 80 - frame) / 12f;
            miner.Position.y = cycles * WorkerRig.Height * MineWorld.WallStride * 100f;
            miner.Phase = Mathf.Repeat(cycles, 1f);
        }
        else
        {
            miner.Pose = frame < 85 ? WorkerPose.CeilingClimb : WorkerPose.CeilingMine;
            miner.Phase = frame < 85 ? (frame - 80) / 16f : (frame - 85) / 20f;
        }
        var porter = states[3];
        porter.Phase = Mathf.Repeat(frame * 0.09f, 1f);
        if (frame == 32) porter.Pause = MineWorld.PauseKind.Rest;
        if (frame == 34) porter.Pause = MineWorld.PauseKind.Stun;
        if (frame == 38) porter.Pause = MineWorld.PauseKind.None;
        porter.PauseTime = porter.Pause == MineWorld.PauseKind.None ? 0 : (frame % 2) / 60f;
        if (frame == 46) porter.Pose = WorkerPose.Throw;
        if (frame >= 46) porter.Phase = Mathf.Clamp01((frame - 46) / 16f);
        if (frame == 62) porter.CargoTiers.Clear();
    }

    /// <summary>核对动作相位、控制器时间、根位移和全部蒙皮关节，捕捉同组提前刷新时其他人的自定义姿势被覆盖。</summary>
    private static PlayableGraph CompareGroupPose(WorkerRig solo, WorkerRig batch, int frame, int index)
    {
        var field = typeof(WorkerRig).GetField("controller", Private);
        var reference = (AnimatorControllerPlayable)field.GetValue(solo);
        var grouped = (AnimatorControllerPlayable)field.GetValue(batch);
        if (!reference.IsValid() || !grouped.IsValid() || reference.GetGraph().Equals(grouped.GetGraph()))
            throw new InvalidOperationException($"工人 {index} 未分别绑定独立和分组控制器");
        var phase = typeof(WorkerRig).GetField("phase", Private);
        if ((float)phase.GetValue(solo) != (float)phase.GetValue(batch))
            throw new InvalidOperationException($"第 {frame} 帧工人 {index} 的采样时机与独立图不一致");
        var expected = reference.GetCurrentAnimatorStateInfo(0);
        var actual = grouped.GetCurrentAnimatorStateInfo(0);
        if (expected.fullPathHash != actual.fullPathHash || Mathf.Abs(expected.normalizedTime - actual.normalizedTime) > 0.0001f ||
            reference.IsInTransition(0) != grouped.IsInTransition(0))
            throw new InvalidOperationException($"第 {frame} 帧工人 {index} 控制器进度不符，独立 {expected.normalizedTime}，分组 {actual.normalizedTime}");
        CheckJoint(solo.transform, batch.transform, frame, index);
        CheckJoint(solo.transform.Find("Rig"), batch.transform.Find("Rig"), frame, index);
        var left = solo.GetComponentInChildren<SkinnedMeshRenderer>().bones;
        var right = batch.GetComponentInChildren<SkinnedMeshRenderer>().bones;
        for (int i = 0; i < left.Length; ++i) CheckJoint(left[i], right[i], frame, index);
        if (index == 3 && batch.transform.Find("Ore").gameObject.activeSelf != (frame < 62))
            throw new InvalidOperationException($"第 {frame} 帧分组搬运工未按抛出时机更新货物");
        return grouped.GetGraph();
    }

    /// <summary>比较同一预制体的局部变换，容许曲线采样的微小浮点误差。</summary>
    private static void CheckJoint(Transform solo, Transform batch, int frame, int index)
    {
        float distance = Vector3.Distance(solo.localPosition, batch.localPosition);
        float angle = Quaternion.Angle(solo.localRotation, batch.localRotation);
        if (distance > 0.0001f || angle > 0.1f)
            throw new InvalidOperationException($"第 {frame} 帧工人 {index} 的 {solo.name} 与独立图相差 {distance} 单位、{angle} 度");
    }
    #endregion

    #region 装备实例化
    /// <summary>在不同朝向的十顶帽子上对照普通绘制与实例化，确认矩阵、颜色及轮廓一致。</summary>
    private static void CheckInstancing(Mesh mesh, Material palette)
    {
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(640, 64, 24, RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
        var material = new Material(palette);
        using var cmd = new CommandBuffer();
        try
        {
            var matrices = new Matrix4x4[10];
            for (int i = 0; i < matrices.Length; i++)
                matrices[i] = Matrix4x4.TRS(new Vector3(i * 1.4f + 0.7f, 0.1f, 0),
                    Quaternion.Euler(0, 15 * i - 70, 0), Vector3.one);
            Color32[] reference = null;
            for (int pass = 0; pass < 2; pass++)
            {
                cmd.Clear();
                cmd.SetRenderTarget(target);
                cmd.ClearRenderTarget(true, true, Color.clear);
                cmd.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1, 1, -1)), Matrix4x4.Ortho(0, 14, 0, 1.4f, -5, 5));
                material.enableInstancing = pass == 1;
                if (pass == 0)
                    foreach (var matrix in matrices) cmd.DrawMesh(mesh, matrix, material, 0, 0);
                else
                {
                    var props = new MaterialPropertyBlock();
                    props.SetFloatArray("_GearOutlineScale", Array.ConvertAll(matrices, _ => 1f));
                    cmd.DrawMeshInstanced(mesh, 0, material, 0, matrices, matrices.Length, props);
                }
                Graphics.ExecuteCommandBuffer(cmd);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                var data = pixels.GetPixels32();
                if (pass == 0)
                {
                    reference = data;
                    if (Array.FindAll(data, c => c.r > 120 && c.g > 80 && c.b < 100).Length < 1000)
                        throw new InvalidOperationException("普通绘制未能显示黄色安全帽");
                }
                else
                    for (int i = 0; i < data.Length; i++)
                        if (!data[i].Equals(reference[i]))
                            throw new InvalidOperationException($"实例化绘制与普通路径不符，像素 {i}，{data[i]} / {reference[i]}");
            }
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(pixels);
        }
    }
    #endregion
}
