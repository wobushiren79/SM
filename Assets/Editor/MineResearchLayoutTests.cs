using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>用内存研究图回归编辑器校验与实际解锁，不依赖项目当前保存的布局。</summary>
public sealed class MineResearchLayoutTests : MineStepInfoCfg
{
    #region 编辑态入口
    /// <summary>临时读取成长表，检查换入口、逐级前置和研究面板，结束后恢复缓存。</summary>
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
            layout.nodes = MineResearchLayout.Defaults(limits);
            Check(MineResearchLayout.Validate(layout.nodes, limits, out _) == null, "默认研究图无效");
            foreach (var node in layout.nodes)
                Check(game.Visible(node.talent, node.level) == (node.Id == 102), "默认开局只应显示移速二级");
            CheckValidation(limits);

            var dig = layout.nodes.Find(n => n.Id == 202);
            var speed = layout.nodes.Find(n => n.Id == 102);
            dig.parentId = 0;
            speed.parentId = 203;
            speed.point = new Vector2Int(-388, 184);
            layout.nodes.Find(n => n.Id == 603).parentId = 302;
            layout.nodes.Reverse();
            string error = MineResearchLayout.Validate(layout.nodes, limits, out _);
            Check(error == null, $"自定义研究图被拒绝，{error}");
            CheckProgress(layout);
            CheckPanel(layout, speed.point - dig.point);
            CheckPath();
            return "研究布局通过。已核对默认图、前置校验、换入口、双前置、旧档、逐点矿级、卡片位置与折线。";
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
        speed3.parentId = 0;
        Check(MineResearchLayout.Validate(nodes, limits, out _) == null, "断开环路后仍不允许保存");
        dig.point = speed3.point;
        Check(MineResearchLayout.Validate(nodes, limits, out id) != null && id == dig.Id, "重叠卡片未定位");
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
            Check(speed && ((RectTransform)speed.transform.parent).anchoredPosition == speedOffset, "移速卡未按新入口偏移");
        }
        finally
        {
            if (root) UnityEngine.Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    /// <summary>无遮挡时贴边直连，中间放入卡片后用正交折线绕过。</summary>
    private static void CheckPath()
    {
        Vector2 a = Vector2.zero, b = new Vector2(480, 0);
        var line = MineResearchPath.Build(a, b, new[] { a, b });
        Check(line.Length == 2 && line[0] == new Vector2(82, 0) && line[1] == new Vector2(398, 0), "直线未连接卡片边缘");
        var path = MineResearchPath.Build(a, b, new[] { a, b, new Vector2(240, 0) });
        Check(path.Length >= 4, "未绕开中间卡片");
        for (int i = 1; i < path.Length; ++i)
        {
            Vector2 p = path[i - 1], q = path[i];
            Check((p.x == q.x) != (p.y == q.y), "折线含斜边或零长度段");
            Check(Mathf.Max(p.x, q.x) < 158 || Mathf.Min(p.x, q.x) > 322 ||
                Mathf.Max(p.y, q.y) < -28 || Mathf.Min(p.y, q.y) > 28, "折线穿过中间卡片");
        }
    }
    #endregion
}
