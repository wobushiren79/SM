using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>矿场显示层。批量绘制矿点、耐久、散矿和碎屑，复用飘字和工人。</summary>
internal sealed class MineView
{
    #region 画布与图元
    private readonly RectTransform minerals, effectLayer;
    private readonly MineVeinGraphic veins;
    private readonly MineChunkGraphic ground, airborne;
    private readonly MineSparkGraphic sparks;
    private readonly Transform models;
    private readonly GameObject prefab;
    private readonly GameObject[] bodyPrefabs;
    private readonly Material equipmentSkin;
    private readonly MineGame game;
    private readonly MinePixels pixels;
    private readonly List<Image> deliveries = new();
    private readonly MineWorld world;
    private readonly Font font;
    private readonly List<(WorkerRig Rig, int Style, int Level)> rigs = new();
    private readonly WorkerRig.AnimationGroup[] groups = { new(), new() };
    private int equipmentRevision = -1;
    private int groundRevision = -1;
    private float appliedSize;
    private readonly List<CoinLabel> coins = new();

    private sealed class CoinLabel
    {
        internal Text Label;
        internal float Life;
        internal bool Fresh;
    }

    /// <summary>保留各款预制体和共用装备色板来源，画布按耐久、散矿、空中矿块和前景特效的顺序绘制。</summary>
    internal MineView(MineWorld world, MineGame game, MinePixels pixels, RectTransform layer,
        Font font, Transform models, GameObject prefab, GameObject[] bodyPrefabs = null)
    {
        this.world = world;
        this.game = game;
        this.pixels = pixels;
        minerals = layer;
        veins = Batch<MineVeinGraphic>(layer, "矿脉耐久");
        veins.Initialize(pixels, models);
        ground = Batch<MineChunkGraphic>(layer, "地面");
        airborne = Batch<MineChunkGraphic>(layer, "空中");
        ground.Initialize(pixels);
        airborne.Initialize(pixels);
        effectLayer = Layer(layer, "前景特效");
        sparks = Batch<MineSparkGraphic>(effectLayer, "碎屑");
        this.models = models;
        this.font = font;
        this.prefab = prefab;
        this.bodyPrefabs = bodyPrefabs;
        if (prefab) equipmentSkin = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true)?.sharedMaterial;
        world.Hit += ShowHit;
        world.Collected += ShowCoin;
    }

    /// <summary>容器随矿物画布伸展，保持同一坐标系，不添加射线目标或额外画布。</summary>
    private static RectTransform Layer(RectTransform parent, string name)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    /// <summary>整层共用一个图元，世界坐标直接对应左下角，命中仍由矿场判断。</summary>
    private static T Batch<T>(RectTransform parent, string name) where T : Graphic
    {
        var rect = Layer(parent, name);
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;
        var graphic = rect.gameObject.AddComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    /// <summary>创建以父节点左下角为坐标原点、不拦截 UI 射线的像素图元。</summary>
    private static T Graphic<T>(string name, Transform parent, float width, float height) where T : Graphic
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.sizeDelta = new Vector2(width, height);
        var graphic = rect.gameObject.AddComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    /// <summary>用矿车界面的深紫色为收入飘字描边，保持浅色桌面上的对比度。</summary>
    private Text Caption(Transform parent)
    {
        var label = Graphic<Text>("收入", parent, 112, 22);
        label.font = font;
        label.fontSize = 14;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        var edge = label.gameObject.AddComponent<Outline>();
        edge.effectColor = MineHud.Night;
        edge.effectDistance = new Vector2(1, -1);
        return label;
    }
    #endregion

    #region 场景同步
    /// <summary>本局画面是否收起。矿场模拟、库存和收款不受影响。</summary>
    internal bool Hidden { get; private set; }

    /// <summary>同步开关模型和矿物画布，丢弃短时反馈，重新显示时立即按当前世界采样。</summary>
    internal void SetHidden(bool hidden)
    {
        if (Hidden == hidden) return;
        Hidden = hidden;
        models.gameObject.SetActive(!hidden);
        minerals.gameObject.SetActive(!hidden);
        if (hidden)
        {
            foreach (var coin in coins)
            {
                coin.Life = 0;
                coin.Label.gameObject.SetActive(false);
            }
            return;
        }
        // 强制重采样骨骼，避免把隐藏期间的位移计作一帧攀爬行程。
        appliedSize = 0f;
        Draw(0f);
    }

    /// <summary>按当前身高换算模型根缩放。帽子、工具、货物和标记均从根节点继承。</summary>
    private Vector3 WorkerScale => Vector3.one * (world.WorkerHeight / (100f * WorkerRig.Height));

    /// <summary>倍率变化时调整模型大小，矿点、耐久条和散矿按世界重排后的尺寸重新采样。</summary>
    private void ApplySize()
    {
        appliedSize = world.SizeMultiplier;
        Vector3 workerScale = WorkerScale;
        foreach (var slot in rigs) slot.Rig.transform.localScale = workerScale;
    }

    /// <summary>出场和进度变化时读取已拾取的外观。仅换身体才替换实例，保持原全局序号、分组和职业。</summary>
    private void SyncEquipment(MineWorld.Worker worker, int index)
    {
        if (index == rigs.Count) rigs.Add(default);
        var slot = rigs[index];
        bool porter = worker.Porter;
        int id = worker.Index;
        int style = game.WornStyle(GearSlot.Body, porter, id);
        if (bodyPrefabs == null || style <= 0 || style > bodyPrefabs.Length || !bodyPrefabs[style - 1])
            style = 0;
        if (!slot.Rig || slot.Style != style)
        {
            var source = style == 0 ? prefab : bodyPrefabs[style - 1];
            var model = Object.Instantiate(source, models, false);
            model.name = porter ? $"搬运工 {id + 1}" : $"矿工 {id + 1}";
            model.transform.localScale = WorkerScale;
            var next = model.AddComponent<WorkerRig>();
            next.Join(groups[index & 1], worker.WakeRevision, equipmentSkin);
            if (slot.Rig) slot.Rig.Retire();
            slot.Rig = next;
            slot.Style = style;
        }
        if (style == 0)
        {
            slot.Rig.SetHat(game.WornStyle(GearSlot.Hat, porter, id));
            slot.Rig.SetSuit(game.WornStyle(GearSlot.Suit, porter, id));
        }
        int level = game.EquipmentLevel(porter, id);
        slot.Level = porter ? -level : level;
        rigs[index] = slot;
    }

    /// <summary>复用装备投影和整模头像。抛出时翻转，落地后保持正向，拾取时向穿戴部位收拢。</summary>
    private void DrawDelivery(MineWorld.Worker worker, int slot)
    {
        if (slot == deliveries.Count)
            deliveries.Add(Graphic<Image>("换装", effectLayer, world.EquipmentSize, world.EquipmentSize));
        var image = deliveries[slot];
        var drop = worker.Delivery;
        if (!image.gameObject.activeSelf) image.gameObject.SetActive(true);
        image.sprite = pixels.EquipmentIcon(drop.Slot, worker.Porter, drop.Id);
        var rect = image.rectTransform;
        var position = drop.Position;
        // 帽子从手边绕过脸颊再戴到头顶。
        if (drop.Slot == GearSlot.Hat && drop.Lift > 0)
            position.x += worker.Facing * world.WorkerHeight * 0.45f * Mathf.Sin(Mathf.PI * drop.Lift);
        rect.anchoredPosition = position;
        rect.sizeDelta = Vector2.one * (world.EquipmentSize * (1f - 0.45f * drop.Pickup));
        rect.localRotation = Quaternion.Euler(0, 0, -drop.Direction * 360f * drop.Flight);
    }

    /// <summary>按实际出洞进度同步工人和矿物。庆祝时预先出场的模型在正式出洞时重新核对装备。</summary>
    internal void Draw(float dt)
    {
        if (Hidden) return;
        bool resized = appliedSize != world.SizeMultiplier;
        if (resized) ApplySize();
        bool changed = equipmentRevision != game.ProgressRevision;
        equipmentRevision = game.ProgressRevision;
        int deliveryCount = 0;
        for (int i = 0; i < world.Workers.Count; ++i)
        {
            var w = world.Workers[i];
            if (w.Delivery != null) DrawDelivery(w, deliveryCount++);
            if (w.Waiting) continue;
            if (changed || i == rigs.Count || !rigs[i].Rig.gameObject.activeSelf) SyncEquipment(w, i);
            var (rig, _, level) = rigs[i];
            if (!rig.gameObject.activeSelf) rig.gameObject.SetActive(true);
            if (w.Porter && (w.Resting || w.Stunned))
                rig.FitGroundPause(world.PauseInset(w), world.WorkerHeight);
            rig.Present(w, i, level, dt, resized);
            rig.SetSkin(game.SkinColor(w.Porter, w.Index));
        }
        for (int i = deliveryCount; i < deliveries.Count; ++i)
            if (deliveries[i].gameObject.activeSelf) deliveries[i].gameObject.SetActive(false);
        foreach (var group in groups) group.Flush();
        veins.Sample(world, game);
        if (groundRevision != world.GroundRevision)
        {
            groundRevision = world.GroundRevision;
            ground.Sample(world.Surface(), world.ChunkWidth, world.GroundLayoutRevision);
        }
        else if (world.HasFadingGround) ground.UpdateFade(world.Surface());
        airborne.Sample(world.Airborne, world.ChunkWidth);
        sparks.Advance(dt, game.Effects);
        foreach (var coin in coins)
        {
            if (coin.Life <= 0) continue;
            // 反馈在本帧的世界推进中生成，首帧只走一步，避免慢帧吞掉整段火花。
            float step = coin.Fresh ? Mathf.Min(dt, 1f / 60f) : dt;
            coin.Fresh = false;
            coin.Life -= step;
            if (coin.Life <= 0 || !game.Effects)
            {
                coin.Life = 0;
                coin.Label.gameObject.SetActive(false);
                continue;
            }
            var rect = coin.Label.rectTransform;
            rect.anchoredPosition = new Vector2(CoinX, rect.anchoredPosition.y + 58f * step);
        }
    }

    #endregion

    #region 制作人庆祝
    internal const float GatherBeats = 4f;

    /// <summary>借用所有在册工人的模型，暂时清空矿物画面。保留原先的显隐选择以及尚未出洞的次序。</summary>
    internal void SetCelebrating(bool active)
    {
        veins.SetVeinsVisible(!active);
        minerals.gameObject.SetActive(!active && !Hidden);
        models.gameObject.SetActive(active || !Hidden);
        if (active)
        {
            for (int i = 0; i < world.Workers.Count; ++i)
            {
                var worker = world.Workers[i];
                SyncEquipment(worker, i);
                var rig = rigs[i].Rig;
                rig.gameObject.SetActive(true);
                rig.SetSkin(game.SkinColor(worker.Porter, worker.Index));
            }
            DrawCelebration(0f);
            return;
        }
        for (int i = 0; i < rigs.Count; ++i)
            if (world.Workers[i].Waiting) rigs[i].Rig.gameObject.SetActive(false);
        appliedSize = 0f;
        Draw(0f);
    }

    /// <summary>把车身和计数器占用的宽度留空，在剩余底边居中排一行。小窗口满员时等比缩小舞者。</summary>
    internal void DrawCelebration(float beat)
    {
        int count = rigs.Count;
        if (count == 0) return;
        const float margin = 92f;
        float space = world.Width - 2f * margin;
        float stride = Mathf.Min(world.WorkerHeight * 1.35f, space / (count + 1));
        float height = Mathf.Min(world.WorkerHeight, stride / 1.12f);
        float half = (count - 1) * stride * 0.5f;
        float split = world.CartX - margin;
        float center = world.Width * 0.5f;
        center -= Mathf.Clamp(center - split, 0f, 2f * margin);
        center = Mathf.Clamp(center, half + stride, space - half - stride);
        for (int i = 0; i < count; ++i)
        {
            var worker = world.Workers[i];
            var (rig, _, level) = rigs[i];
            float x = center - half + i * stride;
            if (x >= split) x += 2f * margin;
            var target = new Vector2(x, Mathf.Max(3f, height * 0.06f));
            var start = worker.Waiting ? new Vector2(world.CartX, 28f) : worker.Position;
            // 错开起步，高处的工人先沿抛物线落地，再沿底边跑完剩下的距离。
            float delay = i % 5 * 0.1f;
            float arrival = Mathf.InverseLerp(delay, GatherBeats, beat);
            float progress = Mathf.SmoothStep(0f, 1f, arrival);
            var foot = Vector2.Lerp(start, target, progress);
            float fall = Mathf.Clamp01(arrival * 1.75f);
            float lift = Mathf.Min(height * 0.8f, (world.Height - start.y) * 0.5f);
            foot.y = Mathf.Lerp(start.y, target.y, fall * fall) + 4f * fall * (1f - fall) * lift;
            float size = Mathf.Lerp(world.WorkerHeight, height, progress);
            var scale = Vector3.one * (size / (100f * WorkerRig.Height));
            if (rig.transform.localScale != scale) rig.transform.localScale = scale;
            rig.Celebrate(foot, i, level, beat - GatherBeats, arrival, x >= start.x ? 1 : -1);
        }
        foreach (var group in groups) group.Flush();
    }
    #endregion

    #region 开采与收款反馈
    /// <summary>在碎屑上方复用收入飘字，每次发射都保留第一帧。</summary>
    private Text SpawnCoin(Vector2 at)
    {
        CoinLabel item = null;
        foreach (var coin in coins)
        {
            if (coin.Life > 0) continue;
            item = coin;
            break;
        }
        if (item == null)
        {
            item = new CoinLabel { Label = Caption(effectLayer) };
            coins.Add(item);
        }
        item.Label.gameObject.SetActive(true);
        item.Label.rectTransform.anchoredPosition = at;
        item.Fresh = true;
        item.Life = 0.72f;
        return item.Label;
    }

    /// <summary>可见时为敲击和破碎发射碎屑，隐藏期间不积压事件。</summary>
    private void ShowHit(Vector2 at, bool broken)
    {
        if (!Hidden && game.Effects) sparks.Emit(at, broken);
    }

    /// <summary>矿车收款文字显示在靠屏幕中心的一侧，避开车斗和计数板。</summary>
    private float CoinX => world.CartX + (world.CartPosition < 0.5f ? 147f : -147f);

    /// <summary>仅为显示期间的收入创建金色飘字，在车斗旁上浮并跟随矿车拖动。</summary>
    private void ShowCoin(Vector2 at, long value)
    {
        if (Hidden || !game.Effects) return;
        at.x = CoinX;
        at.y += 18f;
        var label = SpawnCoin(at);
        label.color = MineHud.Gold;
        label.text = $"+{value}";
    }
    #endregion
}
