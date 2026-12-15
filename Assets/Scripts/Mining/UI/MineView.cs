using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>矿场显示层。批量绘制散矿和碎屑，复用矿点、飘字和工人。</summary>
internal sealed class MineView
{
    #region 画布与图元
    private readonly RectTransform barLayer, effectLayer;
    private readonly MineChunkGraphic ground, airborne;
    private readonly MineSparkGraphic sparks;
    private readonly Transform models;
    private readonly GameObject prefab;
    private readonly MineGame game;
    private readonly MineWorld world;
    private readonly MinePixels pixels;
    private readonly Font font;
    private readonly List<WorkerRig> rigs = new();
    private readonly List<Rock> rocks = new();
    private int groundRevision = -1;
    private float appliedSize;
    private readonly List<CoinLabel> coins = new();
    private static readonly Color Ink = new Color32(14, 18, 32, 255);
    private static readonly Color Amber = new Color32(255, 207, 100, 255);

    private sealed class Rock
    {
        internal SpriteRenderer Vein;
        internal Image Bar, Fill;
    }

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
        barLayer = Layer(layer, "矿脉耐久");
        ground = Batch<MineChunkGraphic>(layer, "地面");
        airborne = Batch<MineChunkGraphic>(layer, "空中");
        ground.Initialize(pixels);
        airborne.Initialize(pixels);
        effectLayer = Layer(layer, "前景特效");
        sparks = Batch<MineSparkGraphic>(effectLayer, "碎屑");
        this.pixels = pixels;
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

    /// <summary>深色描边保证在不同明暗的桌面上均可读。</summary>
    private Text Caption(Transform parent)
    {
        var label = Graphic<Text>("收入", parent, 112, 22);
        label.font = font;
        label.fontSize = 14;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        var edge = label.gameObject.AddComponent<Outline>();
        edge.effectColor = Ink;
        edge.effectDistance = new Vector2(1, -1);
        return label;
    }
    #endregion

    #region 场景同步
    /// <summary>按当前身高换算模型根缩放。帽子、工具、货物和标记均从根节点继承。</summary>
    private Vector3 WorkerScale => Vector3.one * (world.WorkerHeight / (100f * WorkerRig.Height));

    /// <summary>倍率变化时调整模型和耐久条。散矿按世界重排后的尺寸重新采样。</summary>
    private void ApplySize()
    {
        appliedSize = world.SizeMultiplier;
        foreach (var rig in rigs) rig.transform.localScale = WorkerScale;
        foreach (var rock in rocks) rock.Bar.rectTransform.localScale = Vector3.one * world.Scale;
    }

    /// <summary>同步动作、休息或眩晕、矿物和反馈。工人状态标记不受粒子特效开关影响。</summary>
    internal void Draw(float dt)
    {
        if (appliedSize != world.SizeMultiplier) ApplySize();
        int pick = game.Level(Talent.Pick), gloves = game.Level(Talent.Glove);
        for (int i = 0; i < world.Workers.Count; ++i)
        {
            var w = world.Workers[i];
            if (w.Waiting) continue;
            if (i == rigs.Count)
            {
                var model = Object.Instantiate(prefab, models, false);
                model.name = w.Porter ? $"搬运工 {w.Index + 1}" : $"矿工 {w.Index + 1}";
                model.transform.localScale = WorkerScale;
                rigs.Add(model.AddComponent<WorkerRig>());
            }
            var rig = rigs[i];
            rig.transform.localPosition = new Vector3(w.Position.x * 0.01f, w.Position.y * 0.01f, -0.01f * i);
            if (w.Porter && (w.Resting || w.Stunned))
                rig.FitGroundPause(world.PauseInset(w), world.WorkerHeight);
            rig.Pose(w.Pose, w.Facing, w.Phase, w.Porter ? -gloves : pick, w.Cargo,
                w.Resting, w.Stunned, w.PauseTime);
        }
        for (int i = 0; i < world.Veins.Count; ++i) DrawRock(i, world.Veins[i]);
        if (groundRevision != world.GroundRevision)
        {
            groundRevision = world.GroundRevision;
            ground.Sample(world.Surface(), world.ChunkWidth, false);
        }
        airborne.Sample(world.Airborne, world.ChunkWidth, true);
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

    /// <summary>矿脉在工人后方贴边探出。序号较大的矿脉和水平耐久条显示在前，对应世界层的逆序点击。</summary>
    private void DrawRock(int i, MineWorld.Vein v)
    {
        if (i == rocks.Count)
        {
            var rock = new Rock
            {
                Vein = new GameObject("矿点").AddComponent<SpriteRenderer>(),
                Bar = Graphic<Image>("耐久", barLayer, 44, 8)
            };
            rock.Vein.transform.SetParent(models, false);
            rock.Vein.sharedMaterial = pixels.VeinMaterial;
            // 从最低层开始，保留工人头顶标记的前景层。
            rock.Vein.sortingOrder = short.MinValue + i;
            rock.Bar.color = Ink;
            rock.Bar.rectTransform.localScale = Vector3.one * world.Scale;
            rock.Fill = Graphic<Image>("剩余", rock.Bar.transform, 40, 4);
            rock.Fill.rectTransform.pivot = new Vector2(0, 0.5f);
            rock.Fill.rectTransform.anchoredPosition = new Vector2(2, 4);
            rocks.Add(rock);
        }
        var r = rocks[i];
        float depth = v.Depth;
        float height = Mathf.Max(2f * world.OreInset, depth);
        Vector2 center = v.Position + v.Inward * (depth - world.OreInset - height * 0.5f);
        var sprite = pixels.Vein(v.Tier);
        r.Vein.sprite = sprite;
        var visual = r.Vein.transform;
        visual.localPosition = new Vector3(center.x * 0.01f, center.y * 0.01f, 1f);
        visual.localScale = new Vector3(world.OreWidth / sprite.rect.width, height / sprite.rect.height, 1);
        visual.localRotation = Quaternion.Euler(0, 0, -90f * v.Side);
        int hp = game.OreHp(v.Tier);
        r.Bar.gameObject.SetActive(v.Hp < hp);
        if (v.Hp == hp) return;
        r.Bar.rectTransform.anchoredPosition = v.Position + Vector2.up * ((v.Side == 0 ? 15f : 32f) * world.Scale);
        r.Fill.color = v.Hp * 3 > hp ? new Color32(118, 230, 194, 255) : Amber;
        r.Fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f / world.Scale, 40f * v.Hp / hp), 4);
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

    /// <summary>敲击时飞出碎屑，破碎时增加粒子数量。</summary>
    private void ShowHit(Vector2 at, bool broken)
    {
        if (game.Effects) sparks.Emit(at, broken);
    }

    /// <summary>矿车收款文字显示在靠屏幕中心的一侧，避开车斗和计数板。</summary>
    private float CoinX => world.CartX + (world.CartPosition < 0.5f ? 147f : -147f);

    /// <summary>手动与自动收入都在车斗旁上浮，期间跟随矿车拖动。</summary>
    private void ShowCoin(Vector2 at, long value)
    {
        if (!game.Effects) return;
        at.x = CoinX;
        at.y += 18f;
        var label = SpawnCoin(at);
        label.color = Amber;
        label.text = $"+{value}";
    }
    #endregion
}
