using UnityEngine;
using UnityEngine.UI;

/// <summary>新矿成就册和跟随矿车的非交互式庆祝提示。</summary>
public sealed partial class MineHud
{
    #region 成就册
    private RectTransform achievements;
    private Text achievementProgress;
    private (Text state, Image ore, Image edge)[] achievementRows;
    private int displayedProgress = -1;

    /// <summary>管理页先显示当前档位进度，需要查看时才创建成就册。</summary>
    private void BuildAchievementButton()
    {
        var button = ActionBar(menu, "Achievements", 16, 242, 288, 48, Stone, OpenAchievements);
        Icon(button, "trophy", 12, 7, 32);
        Label(button, 54, 6, 158, 34, 17, Light, TextAnchor.MiddleLeft, game.Text(1085));
        Block(button, 212, 8, 66, 30, Night);
        achievementProgress = Label(button, 212, 8, 66, 30, 16, Gold, TextAnchor.MiddleCenter);
    }

    /// <summary>展示矿物图标、成就名、达成条件与文字状态，解锁后点亮对应矿物。</summary>
    private void OpenAchievements()
    {
        if (achievements == null)
        {
            achievements = Panel("AchievementList", 392, 328, 1085);
            achievementRows = new (Text, Image, Image)[game.AchievementCount];
            for (int i = 0; i < achievementRows.Length; ++i)
            {
                int tier = i + 2;
                var row = Place(achievements, "Discovery", 16, 62 + i * 64, 360, 58);
                Paint(row, Stone);
                Block(row, 8, 7, 44, 44, Night);
                var ore = Paint(Place(row, "Ore", 12, 11, 36, 36), Color.white);
                ore.sprite = pixels.Chunk(tier);
                Label(row, 64, 3, 196, 26, 17, Light, TextAnchor.MiddleLeft, AchievementName(tier));
                tokens.Clear();
                tokens[TextReplaceEnum.Name] = game.OreName(tier);
                string target = TextHandler.Instance.GetTextReplace(game.Text(1087), tokens);
                Label(row, 64, 28, 286, 24, 14, Muted, TextAnchor.MiddleLeft, target);
                var state = Label(row, 264, 4, 86, 24, 14, Mint, TextAnchor.MiddleRight);
                achievementRows[i] = (state, ore, Block(row, 0, 0, 3, 58, Steel));
            }
            displayedProgress = -1;
            RefreshProgress();
        }
        Show(achievements);
    }

    /// <summary>只在新矿首次发现后刷新进度和已创建的成就册。</summary>
    private void RefreshProgress()
    {
        if (displayedProgress == game.EarnedAchievements) return;
        displayedProgress = game.EarnedAchievements;
        achievementProgress.text = $"{displayedProgress} / {game.AchievementCount}";
        if (achievementRows == null) return;
        for (int i = 0; i < achievementRows.Length; i++)
        {
            var row = achievementRows[i];
            bool unlocked = i < displayedProgress;
            row.state.text = game.Text(unlocked ? 1092 : 1093);
            row.state.color = unlocked ? Mint : Muted;
            row.ore.color = unlocked ? Color.white : Steel;
            row.edge.color = unlocked ? Gold : Steel;
        }
    }

    /// <summary>成就名称按铜矿到紫晶的顺序排列。</summary>
    private string AchievementName(int tier) => game.Text(1088 + tier - 2);
    #endregion

    #region 基地庆祝
    private const float ToastDuration = 2.6f;
    private RectTransform toast;
    private CanvasGroup toastGroup;
    private MineFireworks fireworks;
    private Text toastName;
    private Image toastOre;
    private int currentAchievement;
    private float toastAge;

    /// <summary>首次解锁时创建提示。新矿依次解锁，正在播放时由最高矿级记录后续待播数量。</summary>
    internal void ShowAchievement(int tier, float elapsed = 0f)
    {
        if (currentAchievement != 0) return;
        if (toast == null)
        {
            var area = Dock("Fireworks", 0, 0, 0);
            area.anchorMax = Vector2.one;
            fireworks = area.gameObject.AddComponent<MineFireworks>();
            fireworks.raycastTarget = false;
            toast = Frame("AchievementToast", 264, 64, 78, false);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            Block(toast, 4, 2, 256, 2, Gold);
            Block(toast, 4, 59, 256, 2, Gold);
            Icon(toast, "trophy", 12, 15, 32);
            Label(toast, 48, 5, 168, 24, 14, Gold, TextAnchor.MiddleCenter, game.Text(1086));
            toastName = Label(toast, 48, 26, 168, 30, 18, Light, TextAnchor.MiddleCenter);
            toastOre = Paint(Place(toast, "Ore", 216, 13, 36, 36), Color.white);
        }
        currentAchievement = tier;
        toastAge = elapsed;
        toastName.text = AchievementName(tier);
        toastOre.sprite = pixels.Chunk(tier);
        stats.gameObject.SetActive(false);
        toast.gameObject.SetActive(true);
        FollowCart(toast, cart.rectTransform.anchoredPosition.x, ((RectTransform)transform).rect.width);
        AdvanceAchievement(0f);
    }

    /// <summary>仅在同一局切换语言时使用，延续正在播放的进度。</summary>
    internal void ResumeAchievement(MineHud previous)
    {
        if (previous.currentAchievement != 0) ShowAchievement(previous.currentAchievement, previous.toastAge);
    }

    /// <summary>提示在计数器位置轻弹，依次播完后恢复玩家原本的展开或收起状态。</summary>
    private void AdvanceAchievement(float dt)
    {
        toastAge += dt;
        if (toastAge >= ToastDuration)
        {
            int next = currentAchievement + 1;
            currentAchievement = 0;
            if (next <= game.Level(Talent.Ore)) ShowAchievement(next);
            else
            {
                toast.gameObject.SetActive(false);
                fireworks.gameObject.SetActive(false);
                stats.gameObject.SetActive(true);
            }
            return;
        }
        float fade = Mathf.Clamp01((ToastDuration - toastAge) / 0.25f);
        toastGroup.alpha = Mathf.Min(1f, toastAge / 0.10f) * fade;
        float y = toastAge < 0.16f ? Mathf.SmoothStep(68f, 83f, toastAge / 0.16f) :
            Mathf.SmoothStep(83f, 78f, (toastAge - 0.16f) / 0.12f);
        toast.anchoredPosition = new Vector2(toast.anchoredPosition.x, Mathf.Round(y + 6f * (1f - fade)));
        bool sparks = game.Effects && toastAge < MineFireworks.Duration;
        if (fireworks.gameObject.activeSelf != sparks) fireworks.gameObject.SetActive(sparks);
        if (sparks) fireworks.Sample(cart.rectTransform.anchoredPosition.x, toastAge);
    }
    #endregion
}
