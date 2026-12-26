using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>用内存研究图回归编辑器校验与实际解锁，不依赖项目当前保存的布局。</summary>
public sealed class MineResearchLayoutTests : MineStepInfoCfg
{
    #region 编辑态入口
    /// <summary>临时读取成长表，检查旧图扩级及套装前置迁移、换入口、逐级前置和研究面板，结束后恢复缓存。</summary>
    public static string Run()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "仅支持在编辑态检查研究布局");
        var original = dicData;
        var layout = ScriptableObject.CreateInstance<MineResearchLayout>();
        try
        {
            var table = LoadResourcesUtil.SyncLoadData<TextAsset>($"JsonText/{fileName}");
            InitData(JsonUtil.FromJsonByNet<MineStepInfoBean[]>(table.text));
            var game = new MineGame(new MineSaveBean());
            var limits = Array.ConvertAll((Talent[])Enum.GetValues(typeof(Talent)), game.MaxLevel);
            CheckExtendedLayout(layout, limits);
            CheckOutfitBranch(layout, limits);
            CheckOutfitLayouts(layout, limits);
            layout.nodes = MineResearchLayout.Defaults(limits);
            Check(layout.nodes.Count == 89 && layout.nodes.Find(n => n.Id == 2102)?.parentId == 2017 &&
                MineResearchLayout.Validate(layout.nodes, limits, out _) == null,
                "默认研究图无效或节点数量异常");
            foreach (var node in layout.nodes)
                Check(game.Visible(node.talent, node.level) == (node.Id == 102), "默认开局只应显示移速二级");
            CheckColumns(layout.nodes);
            CheckValidation(limits);

            var dig = layout.nodes.Find(n => n.Id == 202);
            var speed = layout.nodes.Find(n => n.Id == 102);
            dig.parentId = 0;
            speed.parentId = 203;
            speed.point = new Vector2Int(-1100, 184);
            layout.nodes.Find(n => n.Id == 603).parentId = 302;
            layout.nodes.Reverse();
            string error = MineResearchLayout.Validate(layout.nodes, limits, out _);
            Check(error == null, $"自定义研究图被拒绝，{error}");
            CheckProgress(layout);
            CheckPanel(layout, speed.point - dig.point);
            CheckPath();
            Check(MineResearchLayout.Arrange(layout.nodes) && MineResearchLayout.Validate(layout.nodes, limits, out _) == null,
                "换入口后不能按编辑器规则自动排版");
            CheckColumns(layout.nodes);
            return "研究布局通过。已核对默认图、前置校验、换入口、双前置、旧档、逐点矿级、独立列、向上排版、圆标命中与折线。";
        }
        finally
        {
            dicData = original;
            UnityEngine.Object.DestroyImmediate(layout);
        }
    }

    /// <summary>首次失败时给出实际规则。</summary>
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    #endregion

    #region 配置与购买
    /// <summary>从五级矿石和工具、十级套装的旧图续排，保留手调位置和前置，不改原图或隐藏中间缺级。</summary>
    private static void CheckExtendedLayout(MineResearchLayout layout, int[] limits)
    {
        var old = (int[])limits.Clone();
        old[(int)Talent.Body] = 1;
        var branches = new[] { Talent.Ore, Talent.Pick, Talent.Glove, Talent.Outfit };
        foreach (var talent in branches) old[(int)talent] = talent == Talent.Outfit ? 10 : 5;
        layout.nodes = MineResearchLayout.Defaults(old);
        layout.nodes.Reverse();
        var pick = layout.nodes.Find(n => n.Id == 605);
        pick.point += Vector2Int.right * 12;
        pick.parentId = 305;
        layout.nodes.Find(n => n.Id == 2010).point += Vector2Int.left * 24;
        int count = layout.nodes.Count;
        var game = new MineGame(new MineSaveBean(), layout);
        Check(layout.nodes.Count == count && game.ResearchNode(605).parentId == 305, "扩级改写了旧图或丢失了前置");
        foreach (var talent in branches)
        {
            int previous = old[(int)talent];
            var tip = layout.nodes.Find(n => n.talent == talent && n.level == previous);
            for (int level = previous + 1; level <= limits[(int)talent]; ++level)
            {
                var node = game.ResearchNode(MineGame.StepId(talent, level));
                Check(node.Previous == node.Id - 1 && node.parentId == 0 &&
                    node.point == tip.point + Vector2Int.up * ((level - previous) * MineResearchLayout.LevelStep),
                    $"{talent} {level} 级没有接在原分支上方");
            }
        }
        layout.nodes.RemoveAll(n => n.Id == 304);
        Check(MineResearchLayout.Validate(layout.ExtendBranches(limits), limits, out int id) != null && id == 304,
            "补齐新等级时掩盖了原分支的中间缺级");
    }

    /// <summary>缺少整条套装分支的旧图应从商店补齐所有非默认款式，保留自定义坐标和前置。</summary>
    private static void CheckOutfitBranch(MineResearchLayout layout, int[] limits)
    {
        layout.nodes = MineResearchLayout.Defaults(limits);
        layout.nodes.RemoveAll(n => n.talent is Talent.Outfit or Talent.Body);
        int count = layout.nodes.Count;
        var shop = layout.nodes.Find(n => n.Id == 1402);
        shop.point += Vector2Int.left * 12;
        shop.parentId = 103;
        var expanded = layout.ExtendBranches(limits);
        Check(layout.nodes.Count == count && expanded.Count == count + 17 &&
            MineResearchLayout.Validate(expanded, limits, out _) == null, "套装分支补齐失败或改写了原图");
        var game = new MineGame(new MineSaveBean(), layout);
        Check(game.ResearchNode(1402).point == shop.point && game.ResearchNode(1402).parentId == 103 &&
            game.ResearchNode(2002).parentId == 1402 && game.ResearchNode(2017).Previous == 2016 &&
            game.ResearchNode(2102).parentId == 2017 && game.ResearchNode(2102).point.y > game.ResearchNode(2017).point.y,
            "补齐套装分支后丢失手调商店或套装前置");
    }

    /// <summary>两版旧图扩至十七级，跨项前置仍指向两套战衣，保留手调商店坐标和原始列表。</summary>
    private static void CheckOutfitLayouts(MineResearchLayout layout, int[] limits)
    {
        var old = (int[])limits.Clone();
        old[(int)Talent.Body] = 1;
        foreach (int level in new[] { 13, 14 })
        {
            old[(int)Talent.Outfit] = level;
            layout.nodes = MineResearchLayout.Defaults(old);
            layout.nodes.Reverse();
            int count = layout.nodes.Count, last = MineGame.StepId(Talent.Outfit, level);
            layout.nodes.Find(n => n.Id == 302).parentId = last - 1;
            layout.nodes.Find(n => n.Id == 1702).parentId = last;
            layout.nodes.Find(n => n.Id == last - 1).parentId = 202;
            layout.nodes.Find(n => n.Id == last).parentId = 103;
            var shop = layout.nodes.Find(n => n.Id == 1402);
            var point = shop.point + Vector2Int.left * 12;
            shop.point = point;
            var migrated = layout.ExtendBranches(limits);
            Check(migrated.Count == 89 && migrated.Find(n => n.Id == 2102)?.parentId == 2017 &&
                MineResearchLayout.Validate(migrated, limits, out _) == null,
                $"{level} 级旧图未正确扩至十七级");
            var game = new MineGame(new MineSaveBean(), layout);
            Check(game.ResearchNode(302).parentId == 2016 && game.ResearchNode(1702).parentId == 2017 &&
                game.ResearchNode(2016).parentId == 202 && game.ResearchNode(2017).parentId == 103 &&
                game.ResearchNode(last - 1).parentId == 0 && game.ResearchNode(last).parentId == 0,
                $"{level} 级旧图的战衣前置未随款号迁移");
            Check(layout.nodes.Find(n => n.Id == last - 1).parentId == 202 && layout.nodes.Find(n => n.Id == last).parentId == 103 &&
                game.ResearchNode(1402).point == point && layout.nodes.Count == count &&
                layout.nodes.Find(n => n.Id == 302).parentId == last - 1 && layout.nodes.Find(n => n.Id == 1702).parentId == last,
                $"{level} 级旧图扩级后未保留原图或手调坐标");
        }
    }

    /// <summary>自动排版必须与列表顺序无关，双前置节点排在两个条件上方，分支在相邻列间留白。</summary>
    private static void CheckColumns(System.Collections.Generic.List<MineResearchLayout.Node> nodes)
    {
        var centers = nodes.ConvertAll(n => (Vector2)n.point);
        foreach (var node in nodes)
        {
            int y = 0;
            foreach (int id in new[] { node.Previous, node.parentId })
            {
                if (id == 0) continue;
                var parent = nodes.Find(n => n.Id == id);
                y = Mathf.Max(y, parent.point.y + MineResearchLayout.LevelStep);
                var path = MineResearchPath.Build(parent.point, node.point, centers);
                Check(path.Length >= 2, $"节点 {node.Id} 缺少前置连线");
                if (node.point.y - parent.point.y != MineResearchLayout.LevelStep) continue;
                Check(path[0] == (Vector2)parent.point + Vector2.up * MineResearchPath.Radius &&
                    path[^1] == (Vector2)node.point - Vector2.up * MineResearchPath.Radius, $"节点 {node.Id} 连线未从下向上进入圆标");
            }
            Check(node.point.y == y, $"节点 {node.Id} 未排在最深前置的上方");
            foreach (var other in nodes)
            {
                int gap = Mathf.Abs(node.point.x - other.point.x);
                Check(node.talent == other.talent ? gap == 0 : gap >= MineResearchLayout.ColumnStep,
                    $"节点 {node.Id} 与 {other.Id} 的分支间距异常");
            }
        }
    }

    /// <summary>前置、隐式逐级边和几何冲突都应阻止保存，并能定位问题节点。</summary>
    private static void CheckValidation(int[] limits)
    {
        var nodes = MineResearchLayout.Defaults(limits);
        var dig = nodes.Find(n => n.Id == 202);
        dig.parentId = 9999;
        Check(MineResearchLayout.Validate(nodes, limits, out int id) != null && id == dig.Id, "缺失前置未定位");
        dig.parentId = dig.Id;
        Check(MineResearchLayout.Validate(nodes, limits, out id) != null && id == dig.Id, "允许自己作为前置");
        dig.parentId = 103;
        var speed3 = nodes.Find(n => n.Id == 103);
        speed3.parentId = 203;
        Check(MineResearchLayout.Validate(nodes, limits, out _) != null, "未发现挖速二级、挖速三级和移速三级的环");
        var point = dig.point;
        Check(!MineResearchLayout.Arrange(nodes) && dig.point == point, "循环前置排版未中止或改写了草稿");
        speed3.parentId = 0;
        Check(MineResearchLayout.Validate(nodes, limits, out _) == null, "断开环路后仍不允许保存");
        dig.point = speed3.point;
        Check(MineResearchLayout.Validate(nodes, limits, out id) != null && id == dig.Id, "重叠圆标未定位");
    }

    /// <summary>分别先满足同项上一级或跨项条件，只有两者同时满足才允许购买。</summary>
    private static void CheckProgress(MineResearchLayout layout)
    {
        foreach (bool pickFirst in new[] { true, false })
        {
            var game = new MineGame(new MineSaveBean { gold = 100000 }, layout);
            Check(game.Upgrade(Talent.Dig, 2) && !game.Visible(Talent.Speed, 2) && !game.Upgrade(Talent.Speed),
                "仅挖速二级就开放了移速");
            Check(game.Upgrade(Talent.Dig, 3) && game.Upgrade(Talent.Speed, 2), "完成挖速三级后移速仍被锁定");
            Check(game.Upgrade(pickFirst ? Talent.Pick : Talent.Ore, 2), "首条前置购买失败");
            long gold = game.Gold;
            Check(!game.Visible(Talent.Pick, 3) && !game.Upgrade(Talent.Pick, 3) && game.Gold == gold,
                "矿镐三级未满足双前置就被揭示或扣款");
            Check(game.Upgrade(pickFirst ? Talent.Ore : Talent.Pick, 2) && game.OreCountAtLeast(2) == 1 &&
                !game.Completed(Talent.Ore, 2) && game.Visible(Talent.Drop, 2) && game.Upgrade(Talent.Pick, 3),
                "第一处矿点升至二级后未开放掉落和矿镐三级");
        }
        var save = new MineSaveBean { gold = 1000, levels = new[] { 2, 1, 1, 1, 1, 1, 1, 1 } };
        var legacy = new MineGame(save, layout);
        Check(legacy.Completed(Talent.Speed, 2) && legacy.Visible(Talent.Speed, 2) && legacy.Upgrade(Talent.Speed, 3) &&
            legacy.Level(Talent.Dig) == 1, "换入口后旧档已有进度被锁定或自动补买了前置");
    }
    #endregion

    #region 布局与连线
    /// <summary>在隔离预览场景打开真实研究面板，检查挖速居中和移速相对位置。</summary>
    private static void CheckPanel(MineResearchLayout layout, Vector2 speedOffset)
    {
        using var pixels = new MinePixels();
        var preview = EditorSceneManager.NewPreviewScene();
        GameObject root = null;
        try
        {
            root = EditorUtility.CreateGameObjectWithHideFlags("研究布局测试", HideFlags.HideAndDontSave, typeof(RectTransform));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
            ((RectTransform)root.transform).sizeDelta = new Vector2(760, 560);
            var game = new MineGame(new MineSaveBean { gold = 1000 }, layout);
            var hud = root.AddComponent<MineHud>();
            hud.Initialize(game, pixels, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            root.transform.Find("Management/Research").GetComponent<Button>().onClick.Invoke();
            var map = root.GetComponentInChildren<MineResearchMap>();
            var cards = map.GetComponentsInChildren<MineResearchPress>();
            Check(cards.Length == 1 && cards[0].name == "Dig_2" &&
                ((RectTransform)cards[0].transform.parent).anchoredPosition == Vector2.zero, "新入口未单独居中");
            Check(game.Upgrade(Talent.Dig, 2) && game.Upgrade(Talent.Dig, 3), "预览解锁移速失败");
            hud.Refresh();
            var speed = Array.Find(map.GetComponentsInChildren<MineResearchPress>(), c => c.name == "Speed_2");
            Check(speed && ((RectTransform)speed.transform.parent).anchoredPosition == speedOffset, "移速圆标未按新入口偏移");
        }
        finally
        {
            if (root) UnityEngine.Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    /// <summary>无遮挡时贴边直连，中间放入圆标后用正交折线绕过。</summary>
    private static void CheckPath()
    {
        Check(MineResearchPath.Contains(Vector2.zero, false) && !MineResearchPath.Contains(new Vector2(25, 25), true) &&
            !MineResearchPath.Contains(new Vector2(0, -29), false) && MineResearchPath.Contains(new Vector2(0, -29), true),
            "圆标透明角或等级签命中错误");
        Vector2 a = Vector2.zero, b = new Vector2(480, 0);
        var line = MineResearchPath.Build(a, b, new[] { a, b });
        Check(line.Length == 2 && line[0] == new Vector2(27, 0) && line[1] == new Vector2(453, 0), "直线未连接圆标边缘");
        var path = MineResearchPath.Build(a, b, new[] { a, b, new Vector2(240, 0) });
        Check(path.Length >= 4, "未绕开中间圆标");
        for (int i = 1; i < path.Length; ++i)
        {
            Vector2 p = path[i - 1], q = path[i];
            Check((p.x == q.x) != (p.y == q.y), "折线含斜边或零长度段");
            Check(Mathf.Max(p.x, q.x) < 213 || Mathf.Min(p.x, q.x) > 267 ||
                Mathf.Max(p.y, q.y) < -28 || Mathf.Min(p.y, q.y) > 28, "折线穿过中间圆标");
        }
    }
    #endregion
}
