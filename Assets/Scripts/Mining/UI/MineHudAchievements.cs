using UnityEngine;
using UnityEngine.UI;

/// <summary>新矿成就册和跟随矿车的非交互式庆祝提示。</summary>
public sealed partial class MineHud
{
    #region 成就册
    private RectTransform achievements;
    private Text achievementProgress;
    private Image[] achievementGems;
    private (RectTransform plate, RectTransform row, Image cover)[] achievementRows;
    private int displayedProgress = -1;

    /// <summary>管理页显示已达成数量和对应的宝石槽，成就册仍在首次打开时创建。</summary>
    private void BuildAchievementButton()
    {
        var button = ActionBar(menu, "Achievements", 16, 242, 288, 48, KeyStyle.Row, OpenAchievements);
        Icon(button, "trophy", 8, 7, 32);
        Label(button, 44, 6, 88, 34, 17, Ink, TextAnchor.MiddleLeft, game.Text(1085));
        achievementProgress = Label(button, 132, 8, 36, 30, 16, Ink, TextAnchor.MiddleCenter);
        Block(button, 171, 12, 2, 22, Rule);
        achievementGems = new Image[game.AchievementCount];
        int spacing = Mathf.Min(26, 104 / Mathf.Max(1, achievementGems.Length));
        int size = Mathf.Clamp(spacing - 4, 1, 18);
        int left = 228 - ((achievementGems.Length - 1) * spacing + size) / 2;
        for (int i = 0; i < achievementGems.Length; ++i)
            achievementGems[i] = Jewel(button, left + spacing * i, 23 - size / 2, size);
    }

    /// <summary>按矿级从左到右每行放三项，未解锁的条目只显示相同的纯黑奖杯。</summary>
    private void OpenAchievements()
    {
        if (achievements == null)
        {
            const int columns = 3, width = 224, height = 96, gap = 8;
            int rows = (game.AchievementCount + columns - 1) / columns;
            achievements = Panel("AchievementList", 32 + columns * (width + gap) - gap,
                62 + rows * (height + gap) - gap + 16, 1085);
            achievementRows = new (RectTransform, RectTransform, Image)[game.AchievementCount];
            for (int i = 0; i < achievementRows.Length; ++i)
            {
                int x = 16 + i % columns * (width + gap);
                int y = 62 + i / columns * (height + gap);
                var plate = Place(achievements, "Plate", x, y, width, height);
                Sheet(plate);
                var row = Place(achievements, "Discovery", x, y, width, height);
                var cover = Icon(row, "trophy", (width - 32) / 2, (height - 32) / 2, 32);
                cover.color = Color.black;
                achievementRows[i] = (plate, row, cover);
            }
            displayedProgress = -1;
        }
        RefreshProgress();
        Show(achievements);
    }

    /// <summary>按存档进度点亮宝石，仅为新解锁的卡片补充矿图、标题、状态与解锁条件。</summary>
    private void RefreshProgress()
    {
        if (displayedProgress == game.EarnedAchievements) return;
        int first = Mathf.Max(0, displayedProgress);
        displayedProgress = game.EarnedAchievements;
        achievementProgress.text = $"{displayedProgress}/{game.AchievementCount}";
        for (int i = 0; i < achievementGems.Length; ++i)
            achievementGems[i].sprite = i < displayedProgress ? Skin.Gem : Skin.Socket;
        if (achievementRows == null) return;
        for (int i = first; i < displayedProgress; i++)
        {
            var (plate, row, cover) = achievementRows[i];
            cover.gameObject.SetActive(false);
            int tier = i + 2;
            Inset(plate, 10, 9, 44, 44);
            var ore = Paint(Place(row, "Ore", 14, 13, 36, 36), Color.white);
            ore.sprite = pixels.Chunk(tier);
            Label(row, 64, 8, 150, 24, 17, Ink, TextAnchor.MiddleLeft, AchievementName(tier));
            tokens.Clear();
            tokens[TextReplaceEnum.Name] = game.OreName(tier);
            string target = TextHandler.Instance.GetTextReplace(game.Text(1087), tokens);
            Label(row, 10, 54, 204, 34, 14, Muted, TextAnchor.MiddleLeft, target);
            Label(row, 64, 31, 150, 22, 14, Pine, TextAnchor.MiddleLeft, game.Text(1092));
        }
    }

    /// <summary>按矿级取成就标题，二至五级和六至十级各占一段连续编号。</summary>
    private string AchievementName(int tier) => game.Text(tier <= 5 ? 1088 + (tier - 2) : 1171 + (tier - 6));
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

    /// <summary>立即更新宝石和成就册，用矿物图标与名称按解锁顺序播放横幅。</summary>
    internal void ShowAchievement(int tier, float elapsed = 0f)
    {
        RefreshProgress();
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
            Icon(toast, "trophy", 12, 15, 32);
            Label(toast, 52, 6, 156, 24, 14, Pine, TextAnchor.MiddleCenter, game.Text(1086));
            toastName = Label(toast, 52, 26, 156, 30, 18, Ink, TextAnchor.MiddleCenter);
            Inset(toast, 212, 9, 44, 44);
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
