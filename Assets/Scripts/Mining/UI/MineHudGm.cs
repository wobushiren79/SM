#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.UI;

/// <summary>只在编辑器和开发包内提供矿车 GM 操作。选档后首次打开时创建面板。</summary>
public sealed partial class MineHud
{
    #region 开发版矿车入口
    private RectTransform gmPanel;
    private Text gmGold;
    private readonly (GmPreset preset, Button button, Text state)[] gmRows =
        new (GmPreset, Button, Text)[3];

    /// <summary>将测试入口放在成就按钮下方，沿用管理页的命中和移车逻辑。</summary>
    private void BuildGmButton()
    {
        var button = ActionBar(menu, "GM", 16, 296, 288, 44, Night, OpenGm);
        Icon(button, "speed", 12, 5, 32);
        Label(button, 54, 4, 160, 32, 18, Gold, TextAnchor.MiddleLeft, game.Text(1094));
        Icon(button, "back", 246, 13, 16).rectTransform.localRotation = Quaternion.Euler(0, 180, 0);
    }

    /// <summary>展示生效档位、金币余额和三种独立的测试预设。</summary>
    private void OpenGm()
    {
        if (gmPanel == null)
        {
            gmPanel = Panel("GmPanel", 396, 390, 1094);
            SlotIndicator(gmPanel);
            Label(gmPanel, 16, 54, 364, 26, 14, Coral, TextAnchor.MiddleCenter, game.Text(1102));
            Icon(gmPanel, "coin", 20, 88, 16);
            Label(gmPanel, 44, 82, 144, 28, 16, Light, TextAnchor.MiddleLeft, game.Text(1095));
            gmGold = Label(gmPanel, 190, 82, 186, 28, 18, Gold, TextAnchor.MiddleRight);
            GmCoinButton(16, 1_000);
            GmCoinButton(140, 100_000);
            GmCoinButton(264, 10_000_000);
            Block(gmPanel, 16, 166, 364, 2, Steel);
            GmRow(0, GmPreset.MaxAll, "tree", 1096, 1099);
            GmRow(1, GmPreset.Achievements, "trophy", 1097, 1100);
            GmRow(2, GmPreset.Crew, "crew", 1098, 1101);
        }
        Show(gmPanel);
    }

    /// <summary>金币按钮支持连续点击，使用与矿车一致的千位分隔符。</summary>
    private void GmCoinButton(int x, long amount)
    {
        var button = ActionBar(gmPanel, "AddGold", x, 114, 116, 42, Stone, () => game.GmAddGold(amount), false);
        Label(button, 3, 4, 110, 32, 16, Gold, TextAnchor.MiddleCenter, $"+{Amount(amount)}");
    }

    /// <summary>说明每个预设会更改的进度，右侧显示执行结果。</summary>
    private void GmRow(int index, GmPreset preset, string icon, int title, int description)
    {
        bool all = preset == GmPreset.MaxAll;
        var row = ActionBar(gmPanel, preset.ToString(), 16, 178 + index * 68, 364, 62,
            all ? Pine : Stone, () => game.GmApply(preset), false);
        Icon(row, icon, 10, 13, 32);
        Label(row, 52, 4, 220, 26, 17, all ? Mint : Light, TextAnchor.MiddleLeft, game.Text(title));
        Label(row, 52, 29, 304, 25, 14, Muted, TextAnchor.MiddleLeft, game.Text(description));
        var state = Label(row, 272, 4, 80, 26, 14, Mint, TextAnchor.MiddleRight, game.Text(1103));
        gmRows[index] = (preset, row.GetComponent<Button>(), state);
    }

    /// <summary>当前档案变更后更新余额及按钮状态，避免同一批员工重复出洞。</summary>
    private void RefreshGm()
    {
        gmGold.text = Amount(game.Gold);
        foreach (var row in gmRows)
        {
            bool done = game.GmCompleted(row.preset);
            row.button.interactable = !done;
            row.state.enabled = done;
        }
    }
    #endregion
}
#endif
