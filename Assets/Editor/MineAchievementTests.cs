using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>独立预览成就册，并为矿场规则测试提供首次发现与每档大小设置检查。</summary>
public sealed class MineAchievementTests : MineStepInfoCfg
{
    #region 成就册预览
    /// <summary>使用内存档和真实 HUD 检查保密、首次解锁、重复打开、重建及批量解锁，不修改玩家进度。</summary>
    public static string Run()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "仅支持在编辑态检查成就册");
        var original = dicData;
        using var pixels = new MinePixels();
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var table = LoadResourcesUtil.SyncLoadData<TextAsset>($"JsonText/{fileName}");
            InitData(JsonUtil.FromJsonByNet<MineStepInfoBean[]>(table.text));
            var save = new MineSaveBean { gold = 100000, effects = false };
            var game = new MineGame(save);
            var hud = CreateHud(preview, game, pixels);
            CheckRows(hud, game, pixels, 0);
            Check(game.Upgrade(Talent.Speed) && game.Upgrade(Talent.Ore), "成就册首项研究失败");
            CheckRows(hud, game, pixels, 1);
            hud.transform.Find("AchievementList/Back").GetComponent<Button>().onClick.Invoke();
            hud.transform.Find("Management/Achievements").GetComponent<Button>().onClick.Invoke();
            CheckRows(hud, game, pixels, 1);

            var resumed = new MineGame(save);
            var rebuilt = CreateHud(preview, resumed, pixels);
            CheckRows(rebuilt, resumed, pixels, 1);
            Check(!rebuilt.transform.Find("AchievementToast"), "读档重播了成就横幅");
            rebuilt.ResumeAchievement(hud);
            Check(rebuilt.transform.Find("AchievementToast").gameObject.activeInHierarchy, "重建界面未接续成就横幅");
            resumed.GmApply(GmPreset.Achievements);
            CheckRows(rebuilt, resumed, pixels, resumed.AchievementCount);
            return "成就册通过。已检查纯黑奖杯与无文字、首项解锁、重复打开、读档重建及横幅播放时批量解锁。";
        }
        finally
        {
            dicData = original;
            foreach (var root in preview.GetRootGameObjects()) UnityEngine.Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    /// <summary>在隔离场景按正式回调刷新界面，通过矿车与管理页按钮打开成就册。</summary>
    private static MineHud CreateHud(UnityEngine.SceneManagement.Scene preview, MineGame game, MinePixels pixels)
    {
        var root = EditorUtility.CreateGameObjectWithHideFlags("成就册测试", HideFlags.HideAndDontSave, typeof(RectTransform));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
        ((RectTransform)root.transform).sizeDelta = new Vector2(1280, 720);
        var hud = root.AddComponent<MineHud>();
        hud.Initialize(game, pixels, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        game.Changed += hud.Refresh;
        game.AchievementUnlocked += tier => hud.ShowAchievement(tier);
        root.transform.Find("Cart").GetComponent<Button>().onClick.Invoke();
        root.transform.Find("Management/Achievements").GetComponent<Button>().onClick.Invoke();
        return hud;
    }

    /// <summary>逐行核对唯一可见图标及解锁文字，未解锁时连隐藏的文字组件也不应创建。</summary>
    private static void CheckRows(MineHud hud, MineGame game, MinePixels pixels, int earned)
    {
        var list = hud.transform.Find("AchievementList");
        Check(list && list.gameObject.activeInHierarchy, "成就册没有打开");
        int index = 0;
        foreach (Transform row in list)
        {
            if (row.name != "Discovery") continue;
            int tier = index + 2;
            var icons = Array.FindAll(row.GetComponentsInChildren<Image>(), image => image.enabled && image.sprite);
            var labels = row.GetComponentsInChildren<Text>(true);
            Check(icons.Length == 1, $"矿级 {tier} 的成就图标缺失或重复");
            if (index < earned)
            {
                Check(icons[0].sprite == pixels.Chunk(tier) && icons[0].color == Color.white, $"矿级 {tier} 图标未点亮");
                var tokens = new Dictionary<TextReplaceEnum, string> { [TextReplaceEnum.Name] = game.OreName(tier) };
                string target = TextHandler.Instance.GetTextReplace(game.Text(1087), tokens);
                Check(labels.Length == 3 && Array.TrueForAll(labels, label => label.isActiveAndEnabled && !string.IsNullOrWhiteSpace(label.text)) &&
                    Array.Exists(labels, label => label.text == game.Text(1088 + index)) &&
                    Array.Exists(labels, label => label.text == target) &&
                    Array.Exists(labels, label => label.text == game.Text(1092)), $"矿级 {tier} 解锁文字异常");
            }
            else
                Check(icons[0].sprite == pixels.Icon("trophy") && icons[0].color == Color.black && labels.Length == 0,
                    $"矿级 {tier} 的未解锁条目透露了图文");
            ++index;
        }
        Check(index == game.AchievementCount, "成就条目数量错误");
    }
    #endregion

    #region 研究与设置
    /// <summary>验证失败、逐点、扩容及重新载入均不会重复颁发同一矿种的成就。</summary>
    internal static void Verify()
    {
        var save = new MineSaveBean { gold = 100000000 };
        var game = new MineGame(save);
        Check(game.AchievementCount == 4 && game.EarnedAchievements == 0, "初始煤矿不产生新矿成就");
        int awarded = 0;
        game.AchievementUnlocked += tier =>
        {
            awarded++;
            Check(tier == awarded + 1 && game.EarnedAchievements == awarded, "新矿成就顺序或数量错误");
        };
        Check(!game.Upgrade(Talent.Ore) && game.Upgrade(Talent.Speed), "前置研究校验异常");
        save.gold = 0;
        Check(!game.Upgrade(Talent.Ore) && awarded == 0, "研究失败时发放了成就");
        save.gold = 100000000;
        for (int tier = 2; tier <= 5; tier++)
        {
            for (int i = 0; i < game.OreSlots; i++)
            {
                Check(game.Upgrade(Talent.Ore, tier), "矿级研究未逐点完成");
                Check(awarded == tier - 1, "每种矿应仅在首个矿点升级时解锁");
            }
        }
        Check(game.Upgrade(Talent.Crew) && game.Upgrade(Talent.Veins), "矿点扩容失败");
        var resumed = new MineGame(save);
        resumed.AchievementUnlocked += _ => throw new InvalidOperationException("扩容后补齐矿级重复触发成就");
        Check(resumed.EarnedAchievements == 4 && awarded == 4, "读档或扩容丢失了已获成就");
        for (int tier = 2; tier <= 5; tier++) Check(resumed.Upgrade(Talent.Ore, tier), "新增矿点无法升级");
        Check(!resumed.Upgrade(Talent.Ore), "达到上限后仍能继续升级");

        var legacy = new MineSaveBean { sizeMultiplier = float.NaN };
        legacy.levels[(int)Talent.Ore] = 3;
        var other = new MineGame(legacy);
        Check(other.EarnedAchievements == 2 && other.SizeMultiplier == 1f, "旧档成就或默认大小异常");
        int resized = 0, changed = 0;
        other.SizeChanged += size => { Check(size == legacy.sizeMultiplier, "大小通知早于存档赋值"); resized++; };
        other.Changed += () => changed++;
        other.SizeMultiplier = 0.1f;
        other.SizeMultiplier = 0.5f;
        Check(other.SizeMultiplier == 0.5f && resized == 1, "最小值或重复设置检测异常");
        other.SizeMultiplier = 2f;
        Check(other.SizeMultiplier == 1.5f && resized == 2 && changed == 2 && resumed.SizeMultiplier == 1f,
            "大小上限、变更通知或档位隔离错误");
    }

    /// <summary>报告第一项不符合预期的行为。</summary>
    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
    }
    #endregion
}
