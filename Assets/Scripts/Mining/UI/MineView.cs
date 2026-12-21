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
    private readonly MineGame game;
    private readonly MinePixels pixels;
    private readonly List<Image> deliveries = new();
    private readonly MineWorld world;
    private readonly Font font;
    private readonly List<WorkerRig> rigs = new();
    private readonly WorkerRig.AnimationGroup[] groups = { new(), new() };
    private int groundRevision = -1;
    private float appliedSize;
    private readonly List<CoinLabel> coins = new();

    private sealed class CoinLabel
    {
        internal Text Label;
        internal float Life;
        internal bool Fresh;
    }

    /// <summary>矿脉位于模型后方，画布按耐久、散矿、空中矿块和前景特效的顺序绘制。</summary>
    internal MineView(MineWorld world, MineGame game, MinePixels pixels, RectTransform layer,
        Font font, Transform models, GameObject prefab)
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
        foreach (var rig in rigs) rig.transform.localScale = workerScale;
    }

    /// <summary>复用独立于散矿的装备图标。抛出时翻转，落地后保持正向，拾取时随手部或帽顶收拢。</summary>
    private void DrawDelivery(MineWorld.Worker worker, int slot)
    {
        if (slot == deliveries.Count)
            deliveries.Add(Graphic<Image>("换装", effectLayer, world.EquipmentSize, world.EquipmentSize));
        var image = deliveries[slot];
        var drop = worker.Delivery;
        if (!image.gameObject.activeSelf) image.gameObject.SetActive(true);
        image.sprite = drop.Hat ? pixels.HatIcon(worker.Porter, drop.Id) : pixels.ToolIcon(worker.Porter, drop.Id);
        var rect = image.rectTransform;
        var position = drop.Position;
        // 帽子从手边绕过脸颊再戴到头顶。
        if (drop.Hat && drop.Lift > 0)
            position.x += worker.Facing * world.WorkerHeight * 0.45f * Mathf.Sin(Mathf.PI * drop.Lift);
        rect.anchoredPosition = position;
        rect.sizeDelta = Vector2.one * (world.EquipmentSize * (1f - 0.45f * drop.Pickup));
        rect.localRotation = Quaternion.Euler(0, 0, -drop.Direction * 360f * drop.Flight);
    }

    /// <summary>仅在可见时同步工人、装备与矿物。派送图标及工人状态标记不受特效开关影响。</summary>
    internal void Draw(float dt)
    {
        if (Hidden) return;
        bool resized = appliedSize != world.SizeMultiplier;
        if (resized) ApplySize();
        int deliveryCount = 0;
        for (int i = 0; i < world.Workers.Count; ++i)
        {
            var w = world.Workers[i];
            if (w.Delivery != null) DrawDelivery(w, deliveryCount++);
            if (w.Waiting) continue;
            if (i == rigs.Count)
            {
                var model = Object.Instantiate(prefab, models, false);
                model.name = w.Porter ? $"搬运工 {w.Index + 1}" : $"矿工 {w.Index + 1}";
                model.transform.localScale = WorkerScale;
                var worker = model.AddComponent<WorkerRig>();
                worker.Join(groups[i & 1]);
                rigs.Add(worker);
            }
            var rig = rigs[i];
            if (w.Porter && (w.Resting || w.Stunned))
                rig.FitGroundPause(world.PauseInset(w), world.WorkerHeight);
            int level = game.EquipmentLevel(w.Porter, w.Index);
            rig.SetHat(game.HatStyle(w.Porter, w.Index));
            rig.Present(w, i, w.Porter ? -level : level, dt, resized);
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
