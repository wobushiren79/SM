using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>在编辑器预览场景检查矿点与散矿网格、图集切片和帧间更新。不访问玩家存档。</summary>
public sealed class MineChunkGraphicTests : MineStepInfoCfg
{
    #region 编辑态入口

    private const int Count = 512;
    private static readonly Vector2[] Corners = { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
    private static readonly int[] Triangles = { 0, 1, 2, 0, 2, 3 };

    /// <summary>临时加载成长表和图集，核对车斗、显隐、身体换装、庆祝队形和矿物绘制，释放预览对象并还原缓存。</summary>
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("仅支持在编辑态检查散矿合批");
        var original = dicData;
        using var pixels = new MinePixels();
        var preview = EditorSceneManager.NewPreviewScene();
        GameObject root = null;
        try
        {
            var table = LoadResourcesUtil.SyncLoadData<TextAsset>($"JsonText/{fileName}");
            if (!table) throw new InvalidOperationException("找不到矿场成长表");
            InitData(JsonUtil.FromJsonByNet<MineStepInfoBean[]>(table.text));
            root = EditorUtility.CreateGameObjectWithHideFlags("散矿网格测试", HideFlags.HideAndDontSave,
                typeof(RectTransform), typeof(CanvasRenderer));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = rect.pivot = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = new Vector2(1920f, 1080f);
            var graphic = root.AddComponent<MineChunkGraphic>();
            graphic.Initialize(pixels);
            if (graphic.raycastTarget || graphic.mainTexture != pixels.Chunk(1).texture)
                throw new InvalidOperationException("合批图元拦截了输入或未使用矿块图集");

            VerifyCart(pixels);
            VerifyVisibility(rect, pixels);
            VerifyBodies(rect);
            VerifyVeins(rect, pixels);
            VerifyFade(rect, pixels);
            VerifyGroundCache(graphic, pixels);
            Verify(graphic, pixels);
            return $"空车、七块矿显示与透明区域、隐藏期间交付、八款身体混用与还原、庆祝排队与复工、满编遮挡和矿物合批通过。已检查 100 个矿点、耐久条、淡出和复用，{Count} 块散矿的双层绘制、各帧率下的拾取交付、重叠顺序、十级图集、三种尺寸、飞行和弹跳角度及清空。";
        }
        finally
        {
            dicData = original;
            if (root) UnityEngine.Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    #endregion

    #region 整模换装
    /// <summary>同场放置有帽服的矿工、DeepSeek 搬运工和 GPT 矿工。检查逐款领取、切回、全员庆祝和同组释放。</summary>
    private static void VerifyBodies(RectTransform parent)
    {
        const string folder = "Assets/LoadResources/Characters";
        string[] names = { "Worker", "DeepSeek", "GPT", "Claude", "Gemini", "Grok", "Kimi", "Qwen", "GLM" };
        var icons = Array.ConvertAll(names, name => AssetDatabase.LoadAssetAtPath<Sprite>($"{folder}/BodyIcons/{name}.png"));
        var prefabs = Array.ConvertAll(names, name => AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{name}/{name}.prefab"));
        if (names.Length != MineGame.BodyCount + 1 || Array.Exists(icons, icon => !icon) || Array.Exists(prefabs, item => !item))
            throw new InvalidOperationException("工人预制体或身体头像缺失");
        var save = new MineSaveBean
        {
            miners = 2, porters = 1, effects = false,
            hats = new[] { 1 }, suits = new[] { 1 }, bodies = new int[MineGame.BodyCount],
            minerOutfits = new[] { new MineSaveBean.Outfit { hat = 1, suit = 1 }, new MineSaveBean.Outfit { body = 2 } },
            porterOutfits = new[] { new MineSaveBean.Outfit { body = 1 } }
        };
        Array.Fill(save.levels, 99);
        Array.Fill(save.bodies, 2);
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1920, 1080, 53);
        foreach (var worker in world.Workers)
        {
            worker.Waiting = false;
            worker.Position = new Vector2(world.CartX - 128, 4);
        }
        var models = new GameObject("混合工人").transform;
        models.SetParent(parent, false);
        var layer = (RectTransform)new GameObject("身体派送", typeof(RectTransform)).transform;
        layer.SetParent(parent, false);
        layer.sizeDelta = parent.rect.size;
        using var pixels = new MinePixels(icons);
        var graphField = typeof(WorkerRig).GetField("graph", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        UnityEngine.Playables.PlayableGraph graph = default;
        try
        {
            var view = new MineView(world, game, pixels, layer, null, models, prefabs[0], new ArraySegment<GameObject>(prefabs, 1, MineGame.BodyCount).ToArray());
            view.Draw(0);
            var miner = models.Find("矿工 1");
            var porter = models.Find("搬运工 1");
            var peer = models.Find("矿工 2");
            if (!porter.Find("DeepSeekBody") || !porter.Find("Rig/Hips/Spine/UpperArm.L/Forearm.L/Glove") ||
                !peer.Find("GPTBody") || !peer.Find("Pick") || !miner.Find("Suit"))
                throw new InvalidOperationException("混合出场的模型或职业工具不匹配");
            graph = (UnityEngine.Playables.PlayableGraph)graphField.GetValue(miner.GetComponent<WorkerRig>());
            var pick = miner.Find("Pick").GetComponent<MeshFilter>().sharedMesh;
            foreach (int style in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 0, 1, 0 })
            {
                var worker = world.Workers[0];
                if (!world.RequestEquipment(worker, GearSlot.Body, style))
                    throw new InvalidOperationException($"身体 {style} 无法派送");
                view.Draw(0);
                var delivery = layer.GetComponentInChildren<Image>();
                if (!delivery || delivery.sprite != icons[style] || !miner)
                    throw new InvalidOperationException($"身体 {style} 派送图标错误或提前换装");
                if (style == 8) view.SetHidden(true);
                for (int frame = 0; frame < 180 && worker.Delivery != null; ++frame)
                {
                    world.Advance(1f / 30f);
                    view.Draw(1f / 30f);
                    if ((worker.Delivery != null || view.Hidden) && !miner)
                        throw new InvalidOperationException("尚未领取或处于隐藏状态时替换了工人");
                }
                view.SetHidden(false);
                if (worker.Delivery != null || delivery.gameObject.activeSelf || miner ||
                    !graph.IsValid() || graph.GetOutputCount() != 2 || !peer || !porter ||
                    models.GetComponentsInChildren<WorkerRig>(true).Length != 3)
                    throw new InvalidOperationException($"身体 {style} 换装超时、残留实例或影响同组工人");
                miner = models.Find("矿工 1");
                var head = miner.Find("Rig/Hips/Spine/Head");
                if (style == 0 ? !head.Find("CandyBunny") || !miner.Find("Suit") :
                    !miner.Find($"{names[style]}Body") || head.childCount != 0 || miner.Find("Suit"))
                    throw new InvalidOperationException($"身体 {style} 的模型或帽服错误");
                if (miner.Find("Pick").GetComponent<MeshFilter>().sharedMesh != pick)
                    throw new InvalidOperationException($"身体 {style} 未复用本人矿镐");
            }
            VerifyCelebration(game, world, view, models);
        }
        finally
        {
            foreach (var rig in models.GetComponentsInChildren<WorkerRig>(true)) rig.Retire();
            UnityEngine.Object.DestroyImmediate(models.gameObject);
            UnityEngine.Object.DestroyImmediate(layer.gameObject);
        }
        if (graph.IsValid()) throw new InvalidOperationException("末位工人离场后仍保留分组动画图");
    }

    /// <summary>三人已出洞，其余人仍等候。核对两种桌面上的队形、舞步、复工和隐藏时中断集合。</summary>
    private static void VerifyCelebration(MineGame game, MineWorld world, MineView view, Transform models)
    {
        game.GmApply(GmPreset.Crew);
        world.Sync();
        var porter = world.Workers[1];
        porter.Pose = WorkerPose.Carry;
        porter.CargoTiers.Clear();
        porter.CargoTiers.Add(3);
        var miner = models.Find("矿工 1");
        var carrier = models.Find("搬运工 1");
        var arm = carrier.Find("Rig/Hips/Spine/UpperArm.L");
        foreach (var (width, height, cart, size) in new[] { (1920, 1080, 1f, 1f), (760, 560, 0.5f, MineGame.MaxSize) })
        {
            world.Resize(width, height);
            world.MoveCart(cart);
            world.SetSize(size);
            view.Draw(0);
            var position = porter.Position;
            var scale = carrier.localScale;
            var cargo = carrier.Find("Ore");
            if (!cargo || !cargo.gameObject.activeInHierarchy)
                throw new InvalidOperationException("庆祝前搬运工未显示手持矿");
            long stock = world.StockCount;
            view.SetCelebrating(true);
            view.DrawCelebration(2f);
            var midway = carrier.localPosition;
            view.DrawCelebration(4f);
            if (midway == carrier.localPosition || (Vector2)midway == position * 0.01f)
                throw new InvalidOperationException("搬运工没有从原位移动到队伍");
            var rigs = models.GetComponentsInChildren<WorkerRig>();
            if (rigs.Length != world.Workers.Count || !miner.gameObject.activeInHierarchy ||
                !carrier.gameObject.activeInHierarchy || miner.Find("Pick").gameObject.activeSelf || cargo.gameObject.activeSelf)
                throw new InvalidOperationException("庆祝未让全员入队，或未收起矿镐与手持矿");
            float body = carrier.localScale.y * WorkerRig.Height * 100f;
            Array.Sort(rigs, (a, b) => a.transform.localPosition.x.CompareTo(b.transform.localPosition.x));
            float previous = float.NegativeInfinity;
            foreach (var rig in rigs)
            {
                var foot = rig.transform.localPosition * 100f;
                if (foot.y < 0 || foot.y > body * 0.5f || foot.x < 0 || foot.x > width ||
                    Mathf.Abs(foot.x - world.CartX) < 56f || foot.x - previous < body * 0.6f)
                    throw new InvalidOperationException($"{width} 宽度下庆祝队伍越界、重叠或被矿车遮挡");
                previous = foot.x;
            }
            var pose = arm.localRotation;
            view.DrawCelebration(4.5f);
            if (Quaternion.Angle(pose, arm.localRotation) < 5f)
                throw new InvalidOperationException("半拍后搬运工没有挥臂");
            view.SetCelebrating(false);
            if (porter.Position != position || porter.Pose != WorkerPose.Carry || porter.Cargo != 3 ||
                world.StockCount != stock || !world.Workers[3].Waiting ||
                models.GetComponentsInChildren<WorkerRig>().Length != 3 || !cargo.gameObject.activeInHierarchy ||
                !miner.Find("Pick").gameObject.activeInHierarchy || carrier.localScale != scale ||
                (Vector2)carrier.localPosition != position * 0.01f)
                throw new InvalidOperationException("庆祝后未原地复工，或改变了货物、装备、出洞队列");
        }
        view.SetHidden(true);
        view.SetCelebrating(true);
        view.DrawCelebration(1f);
        if (!miner.gameObject.activeInHierarchy || models.Find("矿点").gameObject.activeInHierarchy)
            throw new InvalidOperationException("隐藏时庆祝应只显示舞队");
        view.SetCelebrating(false);
        if (!view.Hidden || models.gameObject.activeSelf)
            throw new InvalidOperationException("中断集合没有恢复之前的隐藏状态");
        view.SetHidden(false);
        world.Advance(1f / 30f);
        view.Draw(1f / 30f);
        if (world.Workers[3].Waiting || models.GetComponentsInChildren<WorkerRig>().Length != 4)
            throw new InvalidOperationException("庆祝结束后下一名等待者未正常出洞");
    }
    #endregion

    #region 矿车、矿点与耐久
    /// <summary>回抛十种矿石并核对七个固定位置的切面，满载后只替换最早入车的矿块，保留角标和轮间空白。</summary>
    private static void VerifyCart(MinePixels atlas)
    {
        var cart = atlas.Cart;
        var rect = cart.rect;
        if (rect.size != new Vector2(56, 36) || !cart.texture.isReadable)
            throw new InvalidOperationException("矿车切片尺寸或透明命中纹理异常");
        var pixels = cart.texture.GetPixels((int)rect.x, (int)rect.y, 56, 36);
        if (pixels[18 * 56 + 28].a < 0.5f || pixels[28 * 56 + 7].a >= 0.5f || pixels[28].a >= 0.5f ||
            pixels[16].a < 0.5f || pixels[39].a < 0.5f)
            throw new InvalidOperationException("矿车车斗、车轮或背景的透明命中异常");
        for (int i = 22 * 56; i < pixels.Length; ++i)
            if (pixels[i].a != 0) throw new InvalidOperationException("空车残留固定矿石");

        var original = cart.texture.GetPixels32();
        var save = new MineSaveBean();
        var world = new MineWorld(new MineGame(save), save, 1024, 600, 53);
        world.Workers.Clear();
        // 取各矿块自左上角起 (5, 3) 的未遮挡切面，按车图左下角换算采样点。
        (int x, int y)[] samples = { (27, 26), (16, 25), (38, 25), (22, 32), (32, 32), (14, 30), (40, 30) };
        // 第九块替换同级矿，画面不变，第十块仍须替换第三个位置。
        int[] arrivals = { 4, 3, 1, 2, 5, 6, 7, 8, 3, 9, 10 };
        var tiers = new int[samples.Length];
        for (int n = 0; n < arrivals.Length; ++n)
        {
            world.PlaceGroundForTest(arrivals[n], 200f);
            if (!world.Pointer(world.Surface()[0].Position, true))
                throw new InvalidOperationException($"第 {n + 1} 块矿未能回抛");
            world.Advance(1f);
            atlas.SetCartLoad(world.CartTiers);
            tiers[n % samples.Length] = arrivals[n];
            for (int i = 0; i < samples.Length && i <= n; ++i)
            {
                var ore = atlas.Chunk(tiers[i]).rect;
                var expected = cart.texture.GetPixel((int)ore.x + 5, (int)ore.yMax - 4);
                var (x, y) = samples[i];
                if (expected.a == 0 || cart.texture.GetPixel((int)rect.x + x, (int)rect.y + y) != expected)
                    throw new InvalidOperationException($"第 {n + 1} 块矿入车后，第 {i + 1} 个位置的矿级或坐标不符");
            }
        }
        var loaded = cart.texture.GetPixels((int)rect.x, (int)rect.y, 56, 36);
        for (int y = 27; y < 36; ++y)
            for (int x = 47; x < 56; ++x)
                if (loaded[y * 56 + x].a >= 0.5f) throw new InvalidOperationException("矿车遮住菜单角标预留区域");

        atlas.SetCartLoad(default);
        if (cart != atlas.Cart || !System.Linq.Enumerable.SequenceEqual(original, cart.texture.GetPixels32()))
            throw new InvalidOperationException("清空车斗后未复原图集或替换了矿车精灵");
    }

    /// <summary>回抛途中隐藏两层，验证照常入账，恢复时显示最新落点且不重放收款飘字。</summary>
    private static void VerifyVisibility(RectTransform parent, MinePixels pixels)
    {
        var save = new MineSaveBean();
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1920, 1080, 53);
        world.Workers.Clear();
        var models = new GameObject("模型").transform;
        models.SetParent(parent, false);
        var layer = (RectTransform)new GameObject("矿物", typeof(RectTransform)).transform;
        layer.SetParent(parent, false);
        layer.sizeDelta = parent.rect.size;
        var view = new MineView(world, game, pixels, layer, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), models, null);
        world.PlaceGroundForTest(1, 100);
        world.Pointer(world.Surface()[0].Position, true);
        world.Advance(1f);
        view.Draw(0f);
        var coin = layer.GetComponentInChildren<Text>();
        if (!coin) throw new InvalidOperationException("隐藏前缺少收款飘字");
        long balance = game.Gold;
        world.PlaceGroundForTest(2, 200);
        world.Pointer(world.Surface()[0].Position, true);
        view.Draw(0f);
        var batches = layer.GetComponentsInChildren<MineChunkGraphic>();
        var stream = new List<UIVertex>();
        ReadMesh(batches[1], stream, 1);
        view.SetHidden(true);
        world.Advance(1f);
        world.PlaceGroundForTest(3, 300);
        view.Draw(1f);
        if (!view.Hidden || models.gameObject.activeSelf || layer.gameObject.activeSelf ||
            game.Gold != balance + game.OreValue(2) || world.StockCount != 1)
            throw new InvalidOperationException("隐藏未同时收起模型和矿物，或中断了在途矿块结算");
        view.SetHidden(false);
        if (view.Hidden || !models.gameObject.activeSelf || !layer.gameObject.activeSelf ||
            layer.GetComponentInChildren<Text>() || layer.GetComponentsInChildren<Text>(true).Length != 1)
            throw new InvalidOperationException("恢复后缺少显示层或残留收款飘字");
        ReadMesh(batches[1], stream, 0);
        ReadMesh(batches[0], stream, 1);
        CheckQuad(stream, 0, pixels.Chunk(3), new Vector2(300, world.GroundY), world.ChunkWidth, 0);
    }

    /// <summary>检查同一矿场从三处扩至一百处混合矿级，招募、十级矿受击、切屏、重生与静止时的显示。</summary>
    private static void VerifyVeins(RectTransform parent, MinePixels pixels)
    {
        var save = new MineSaveBean { effects = false };
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1920, 1080, 53);
        world.Workers.Clear();
        var layer = (RectTransform)new GameObject("矿点测试", typeof(RectTransform)).transform;
        layer.SetParent(parent, false);
        layer.sizeDelta = parent.rect.size;
        var view = new MineView(world, game, pixels, layer, null, layer, null);
        world.Advance(MineWorld.EmergeTime);
        view.Draw(0);
        var renderer = layer.GetComponentInChildren<MeshRenderer>();
        var bars = layer.GetComponentInChildren<MineVeinGraphic>();
        if (!renderer || !bars || bars.raycastTarget || bars.transform.GetSiblingIndex() != 0 ||
            renderer.sharedMaterial != pixels.VeinMaterial || renderer.transform.localPosition.z != 1f)
            throw new InvalidOperationException("矿点材质、前后层级或耐久条射线配置错误");
        var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        CheckVeinMesh(world, pixels, mesh);
        if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            CheckVeinPixels(renderer, world.Veins[2]);
        // 单独增加排队人数，矿点版本不变时也必须留出工人深度。
        for (int i = 0; i < 20; ++i) world.Workers.Add(new MineWorld.Worker());
        view.Draw(0);
        float lastWorker = (world.Workers.Count - 1) * WorkerRig.DepthStep;
        if (renderer.transform.localPosition.z <= lastWorker + MineWorld.Body * MineGame.MaxSize * 0.01f)
            throw new InvalidOperationException("满编时矿面未退至全部工人后方");
        world.Workers.Clear();
        view.Draw(0);
        // 仅扩展内存档，保持正式成长表与玩家进度不变。
        Array.Resize(ref save.oreTiers, 100);
        for (int i = 0; i < save.oreTiers.Length; ++i) save.oreTiers[i] = i % game.MaxLevel(Talent.Ore) + 1;
        world.Sync();
        world.Workers.Clear();
        world.Advance(0.18f);
        view.Draw(0);
        CheckVeinMesh(world, pixels, mesh);
        if (layer.GetComponentsInChildren<MeshRenderer>().Length != 1 || mesh.vertexCount != 400 ||
            layer.GetComponentsInChildren<SpriteRenderer>().Length != 0 || bars.transform.childCount != 0)
            throw new InvalidOperationException("百处矿点未复用一张矿面和一张耐久网格");
        world.Advance(0.2f);
        view.Draw(0);
        CheckVeinMesh(world, pixels, mesh);
        var front = world.Veins[99];
        int hp = front.Hp;
        if (!world.Pointer(front.Position, true) || front.Hp != hp - 1)
            throw new InvalidOperationException("未按绘制顺序击中最前方的矿面");
        view.Draw(0);
        CheckVeinMesh(world, pixels, mesh);
        bars.Rebuild(CanvasUpdate.PreRender);
        var barMesh = bars.canvasRenderer.GetMesh();
        if (!barMesh || barMesh.vertexCount != 8)
            throw new InvalidOperationException("一处受伤应只产生一对耐久条四边形");
        float fill = barMesh.vertices[6].x - barMesh.vertices[4].x;
        if (Mathf.Abs(fill - 40f * world.Scale * front.Hp / hp) > 0.001f)
            throw new InvalidOperationException("耐久条剩余比例错误");
        world.Advance(0.3f);
        view.Draw(0);
        CheckVeinMesh(world, pixels, mesh);
        int revision = world.VeinRevision;
        int dirty = 0;
        bars.RegisterDirtyVerticesCallback(() => ++dirty);
        world.Advance(1f);
        view.Draw(0);
        if (revision != world.VeinRevision || dirty != 0)
            throw new InvalidOperationException("静止矿点仍在更新");
        world.Resize(1440, 900);
        world.SetSize(1.5f);
        view.Draw(0);
        CheckVeinMesh(world, pixels, mesh);
        for (int i = front.Hp; i > 0; --i) world.Pointer(front.Position, true);
        view.Draw(0);
        bars.Rebuild(CanvasUpdate.PreRender);
        barMesh = bars.canvasRenderer.GetMesh();
        if (front.Age != 0 || barMesh && barMesh.vertexCount != 0)
            throw new InvalidOperationException("破碎重生后耐久条仍有残留");
        CheckVeinMesh(world, pixels, mesh);
        UnityEngine.Object.DestroyImmediate(layer.gameObject);
        if (mesh) throw new InvalidOperationException("卸载后未释放矿点网格");
    }

    /// <summary>用真实模型材质和属性块离屏绘制一块矿，防止切换渲染组件后图集变成白片或透明。</summary>
    private static void CheckVeinPixels(MeshRenderer renderer, MineWorld.Vein vein)
    {
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(64, 64, 24, RenderTextureFormat.ARGB32);
        var copy = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        using var cmd = new CommandBuffer();
        try
        {
            var center = renderer.transform.TransformPoint(vein.Position * 0.01f);
            cmd.SetRenderTarget(target);
            cmd.ClearRenderTarget(true, true, Color.clear);
            cmd.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1, 1, -1)),
                Matrix4x4.Ortho(center.x - 0.32f, center.x + 0.32f, center.y - 0.32f, center.y + 0.32f, -5, 5));
            cmd.DrawRenderer(renderer, renderer.sharedMaterial, 0, 0);
            Graphics.ExecuteCommandBuffer(cmd);
            RenderTexture.active = target;
            copy.ReadPixels(new Rect(0, 0, 64, 64), 0, 0, false);
            var colors = new HashSet<Color32>();
            foreach (var pixel in copy.GetPixels32())
                if (pixel.a > 128) colors.Add(pixel);
            if (colors.Count < 3) throw new InvalidOperationException("矿点离屏绘制缺少图集颜色");
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(copy);
        }
    }

    /// <summary>按原精灵中心、贴边深度和旋转独立还原所有矿面的四角及图集坐标。</summary>
    private static void CheckVeinMesh(MineWorld world, MinePixels pixels, Mesh mesh)
    {
        if (!mesh || mesh.vertexCount != world.Veins.Count * 4 || mesh.subMeshCount != 1)
            throw new InvalidOperationException("矿点数量与批量网格不一致");
        var vertices = mesh.vertices;
        var uv = mesh.uv;
        var indices = mesh.triangles;
        for (int i = 0; i < world.Veins.Count; i++)
        {
            var v = world.Veins[i];
            float height = Mathf.Max(2f * world.OreInset, v.Depth);
            var size = new Vector2(world.OreWidth, height);
            var center = v.Position + v.Inward * (v.Depth - world.OreInset - height * 0.5f);
            var rotation = Quaternion.Euler(0, 0, -90f * v.Side);
            var sprite = pixels.Vein(v.Tier);
            for (int k = 0; k < 6; ++k)
            {
                var corner = Corners[Triangles[k]];
                var point = center + (Vector2)(rotation * Vector2.Scale(corner - Vector2.one * 0.5f, size));
                var texel = sprite.rect.position + Vector2.Scale(corner, sprite.rect.size);
                var expected = new Vector2(texel.x / sprite.texture.width, texel.y / sprite.texture.height);
                int index = indices[i * 6 + k];
                if (((Vector2)vertices[index] * 100f - point).sqrMagnitude > 1e-6f ||
                    (uv[index] - expected).sqrMagnitude > 1e-10f)
                    throw new InvalidOperationException($"第 {i} 个矿面的方向、位置或图集错误");
            }
        }
    }
    #endregion

    #region 网格与快照
    /// <summary>核对淡出帧实际上传的颜色，以及清空后同数量矿块复用时的透明度。</summary>
    private static void VerifyFade(RectTransform parent, MinePixels pixels)
    {
        var save = new MineSaveBean { effects = false };
        var game = new MineGame(save);
        var world = new MineWorld(game, save, 1920, 1080, 73);
        world.Workers.Clear();
        var layer = (RectTransform)new GameObject("淡出测试", typeof(RectTransform)).transform;
        layer.SetParent(parent, false);
        layer.sizeDelta = parent.rect.size;
        var view = new MineView(world, game, pixels, layer, null, layer, null);
        var ground = layer.GetComponentsInChildren<MineChunkGraphic>()[0];
        var stream = new List<UIVertex>();
        world.PlaceGroundForTest(1, 80);
        world.Advance(2);
        world.PlaceGroundForTest(2, 180);
        world.Advance(MineWorld.GroundLifetime - 2f);
        view.Draw(0);
        ReadMesh(ground, stream, 2);
        int revision = world.GroundRevision;
        for (int step = 1; step <= 3; ++step)
        {
            world.Advance(MineWorld.FadeDuration * 0.25f);
            view.Draw(0);
            ReadMesh(ground, stream, 2);
            for (int i = 0; i < stream.Count; ++i)
            {
                float alpha = i < 6 ? 255f * (1f - step * 0.25f) : 255f;
                if (Mathf.Abs(stream[i].color.a - alpha) > 1 || revision != world.GroundRevision)
                    throw new InvalidOperationException("淡出期间透明度不正确或重复重排地面");
            }
        }
        world.Advance(MineWorld.FadeDuration * 0.25f);
        world.PlaceGroundForTest(3, 80);
        view.Draw(0);
        ReadMesh(ground, stream, 2);
        CheckQuad(stream, 0, pixels.Chunk(3), new Vector2(80, world.GroundY), world.ChunkWidth, 0);
        world.Advance(MineWorld.GroundLifetime + MineWorld.FadeDuration);
        view.Draw(0);
        ReadMesh(ground, stream, 0);
        UnityEngine.Object.DestroyImmediate(layer.gameObject);
    }


    /// <summary>同一槽的矿级、落点和全局布局分别变化，延迟提交仍须保留最后一次采样。</summary>
    private static void VerifyGroundCache(MineChunkGraphic graphic, MinePixels pixels)
    {
        var save = new MineSaveBean { effects = false };
        var world = new MineWorld(new MineGame(save), save, 1920, 1080, 74);
        world.Workers.Clear();
        world.MoveCart(1);
        world.PlaceGroundForTest(1, 500f);
        world.PlaceGroundForTest(3, 920f);
        var surface = world.Surface();
        var stream = new List<UIVertex>();
        graphic.Sample(surface, world.ChunkWidth, world.GroundLayoutRevision);
        ReadMesh(graphic, stream, 2);
        int dirty = 0;
        UnityEngine.Events.UnityAction onDirty = () => ++dirty;
        graphic.RegisterDirtyVerticesCallback(onDirty);
        graphic.Sample(surface, world.ChunkWidth, world.GroundLayoutRevision);
        graphic.UnregisterDirtyVerticesCallback(onDirty);
        if (dirty != 0) throw new InvalidOperationException("未变的落点和矿级重复提交网格");

        surface[0].Tier = 4;
        graphic.Sample(surface, world.ChunkWidth, world.GroundLayoutRevision);
        surface[1].GroundOffset += 3f;
        graphic.Sample(surface, world.ChunkWidth, world.GroundLayoutRevision);
        ReadMesh(graphic, stream, 2);
        CheckQuad(stream, 0, pixels.Chunk(4), surface[0].Position, world.ChunkWidth, 0f);
        CheckQuad(stream, 1, pixels.Chunk(3), surface[1].Position, world.ChunkWidth, 0f);

        var before = surface[0].Position;
        world.MoveCart(0);
        surface = world.Surface();
        if (surface[0].Position == before) throw new InvalidOperationException("测试矿块未跨过车位");
        graphic.Sample(surface, world.ChunkWidth, world.GroundLayoutRevision);
        ReadMesh(graphic, stream, 2);
        for (int i = 0; i < surface.Count; ++i)
            CheckQuad(stream, i, pixels.Chunk(surface[i].Tier), surface[i].Position, world.ChunkWidth, 0f);
    }

    /// <summary>每列按顺序放置一至十级散矿，两个用例使用独立的矿场。</summary>
    private static MineWorld CreateWorld(out MineGame game)
    {
        var save = new MineSaveBean();
        game = new MineGame(save);
        var world = new MineWorld(game, save, 1920f, 1080f, 61);
        for (int i = 0; i < Count; ++i)
            world.PlaceGroundForTest(i % game.MaxLevel(Talent.Ore) + 1, 24f + i / 10 * 31f);
        world.Surface();
        return world;
    }

    /// <summary>同一图元连续采样地面和空中状态，检查重建前世界变化不会改写已经采样的内容。</summary>
    private static void Verify(MineChunkGraphic graphic, MinePixels pixels)
    {
        var stream = new List<UIVertex>(Count * 6);
        VerifyLayers(graphic.rectTransform, pixels);
        var world = CreateWorld(out _);
        foreach (float scale in new[] { 0.5f, 1f, 1.5f })
        {
            world.SetSize(scale);
            var surface = world.Surface();
            if (surface.Count != Count) throw new InvalidOperationException("测试库存意外超过分区可见上限");
            graphic.Sample(surface, world.ChunkWidth, world.GroundLayoutRevision);
            ReadMesh(graphic, stream, Count);
            for (int i = 0; i < Count; ++i)
                CheckQuad(stream, i, pixels.Chunk(surface[i].Tier), surface[i].Position, world.ChunkWidth, 0f);
        }

        world.SetSize(1f);
        var falling = new MineWorld.Chunk { State = MineWorld.Travel.Falling, Tier = 2, Current = new Vector2(89f, 73f), Time = 0.25f };
        var flying = new MineWorld.Chunk { State = MineWorld.Travel.Flying, Tier = 4, Current = new Vector2(550f, 80f), Time = 0.125f };
        var bounce = new MineWorld.Chunk
        {
            State = MineWorld.Travel.Bouncing, Tier = 3, Landing = world.Surface()[0].Landing,
            GroundOffset = 322f, Duration = 0.25f, Time = 0.4f
        };
        var airborne = new List<MineWorld.Chunk> { falling, flying, bounce };
        graphic.Sample(airborne, world.ChunkWidth);
        var sampled = falling.Position;
        falling.Current += Vector2.right * 25f;
        falling.Time = 0.5f;
        falling.Tier = 1;
        airborne.Clear();
        ReadMesh(graphic, stream, 3);
        CheckQuad(stream, 0, pixels.Chunk(2), sampled, world.ChunkWidth, -90f);
        CheckQuad(stream, 1, pixels.Chunk(4), flying.Position, world.ChunkWidth, -45f);
        CheckQuad(stream, 2, pixels.Chunk(3), bounce.Position, world.ChunkWidth, -22.5f);

        graphic.Sample(airborne, world.ChunkWidth);
        ReadMesh(graphic, stream, 0);
        airborne.Add(falling);
        graphic.Sample(airborne, world.ChunkWidth);
        ReadMesh(graphic, stream, 1);
        CheckQuad(stream, 0, pixels.Chunk(1), falling.Position, world.ChunkWidth, -180f);
    }

    /// <summary>验证双层顺序与静止帧复用，再按各手动帧率逐帧推进拾取和交付。</summary>
    private static void VerifyLayers(RectTransform parent, MinePixels pixels)
    {
        var world = CreateWorld(out var game);
        var layer = (RectTransform)new GameObject("显示层", typeof(RectTransform)).transform;
        layer.SetParent(parent, false);
        layer.sizeDelta = parent.rect.size;
        // 隔离手动拾取，避免自动搬运或收入飘字干扰网格检查。
        world.Workers.Clear();
        game.Effects = false;
        var view = new MineView(world, game, pixels, layer, null, layer, null);
        view.Draw(0);
        var batches = layer.GetComponentsInChildren<MineChunkGraphic>();
        var sparks = layer.GetComponentInChildren<MineSparkGraphic>();
        if (batches.Length != 2 || !sparks || sparks.raycastTarget ||
            batches[1].transform.GetSiblingIndex() >= sparks.transform.parent.GetSiblingIndex())
            throw new InvalidOperationException("矿块与前景层级错误");
        foreach (var batch in batches)
        {
            if (batch.transform.childCount != 0 || batch.raycastTarget || batch.rectTransform.rect != parent.rect)
                throw new InvalidOperationException("合批层出现多余对象、输入拦截或坐标偏移");
            batch.Rebuild(CanvasUpdate.PreRender);
        }
        int dirty = 0;
        foreach (var batch in batches) batch.RegisterDirtyVerticesCallback(() => ++dirty);
        view.Draw(0);
        if (dirty != 0) throw new InvalidOperationException("静止帧重复刷新矿块网格");
        var stream = new List<UIVertex>(Count * 6);
        foreach (int fps in DesktopOverlay.FrameRates)
        {
            float dt = 1f / fps;
            long balance = game.Gold, stock = world.StockCount;
            var surface = world.Surface();
            int ground = surface.Count;
            var point = surface[0].Position;
            var cargo = surface.FindLast(c => c.Position == point);
            if (!world.Pointer(point, true) || world.Airborne.Count != 1 || world.Airborne[0] != cargo ||
                world.StockCount != stock || game.Gold != balance)
                throw new InvalidOperationException($"{fps} FPS 拾取未单独取走最前面的矿块或提前结算");

            // 最长回抛 0.85 秒。继续绘制到一秒，检查抵达帧及之后的空网格。
            long price = game.OreValue(cargo.Tier);
            for (int frame = 1; frame <= fps; ++frame)
            {
                world.Advance(dt);
                view.Draw(dt);
                if (frame == 1) ReadMesh(batches[0], stream, ground - 1);
                float elapsed = frame * dt;
                bool delivered = world.Airborne.Count == 0;
                if (delivered ? elapsed < cargo.Duration - 0.0001f : elapsed > cargo.Duration + 0.0001f)
                    throw new InvalidOperationException($"{fps} FPS 第 {frame} 帧交付时机错误");
                if (game.Gold != balance + (delivered ? price : 0) || world.StockCount != stock - (delivered ? 1 : 0))
                    throw new InvalidOperationException($"{fps} FPS 第 {frame} 帧余额或库存异常");
                ReadMesh(batches[1], stream, delivered ? 0 : 1);
                if (delivered) continue;
                if (Mathf.Abs(cargo.Time - elapsed) > 0.0001f)
                    throw new InvalidOperationException($"{fps} FPS 第 {frame} 帧矿块飞行时间错误");
                CheckQuad(stream, 0, pixels.Chunk(cargo.Tier), cargo.Position, world.ChunkWidth, -360f * cargo.Time);
            }
        }
    }

    /// <summary>只读画布实际提交的网格，按索引还原三角形并确认缩减和清空后没有残留。</summary>
    private static void ReadMesh(MineChunkGraphic graphic, List<UIVertex> stream, int count)
    {
        graphic.Rebuild(CanvasUpdate.PreRender);
        var mesh = graphic.canvasRenderer.GetMesh();
        stream.Clear();
        if (!mesh)
        {
            if (count == 0) return;
            throw new InvalidOperationException($"预期 {count} 块散矿，画布未提交网格");
        }
        var indices = mesh.triangles;
        if (mesh.vertexCount != count * 4 || indices.Length != count * 6)
            throw new InvalidOperationException($"预期 {count} 块，实际 {mesh.vertexCount} 顶点、{indices.Length} 索引");
        if (count == 0) return;
        var vertices = mesh.vertices;
        var uvs = mesh.uv;
        var colors = mesh.colors32;
        if (uvs.Length != vertices.Length || colors.Length != vertices.Length)
            throw new InvalidOperationException("散矿网格缺少图集坐标或顶点颜色");
        foreach (int i in indices)
            stream.Add(new UIVertex { position = vertices[i], uv0 = uvs[i], color = colors[i] });
    }

    /// <summary>用原图切片和绕中心旋转的四角坐标，按绘制次序独立核对两组三角形。</summary>
    private static void CheckQuad(List<UIVertex> stream, int index, Sprite sprite, Vector2 center, float size, float angle)
    {
        var rect = sprite.rect;
        var rotation = Quaternion.Euler(0f, 0f, angle);
        for (int j = 0; j < Triangles.Length; ++j)
        {
            var corner = Corners[Triangles[j]];
            var point = center + (Vector2)(rotation * ((corner - Vector2.one * 0.5f) * size));
            var pixel = rect.position + Vector2.Scale(rect.size, corner);
            var uv = new Vector2(pixel.x / sprite.texture.width, pixel.y / sprite.texture.height);
            var vertex = stream[index * 6 + j];
            if (((Vector2)vertex.position - point).sqrMagnitude > 1e-6f ||
                ((Vector2)vertex.uv0 - uv).sqrMagnitude > 1e-10f || vertex.color.a != 255)
                throw new InvalidOperationException($"第 {index} 块的三角形顶点 {j} 坐标、角度、透明度或图集切片错误");
        }
    }

    #endregion
}
