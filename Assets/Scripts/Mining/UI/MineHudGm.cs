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

    /// <summary>测试入口沿用成就行的米色键面，与上下两行各留六像素间距。</summary>
    private void BuildGmButton()
    {
        var button = ActionBar(menu, "GM", 16, 296, 288, 38, KeyStyle.Row, OpenGm);
        Icon(button, "speed", 12, 2, 32);
        Label(button, 54, 1, 160, 32, 18, Ink, TextAnchor.MiddleLeft, game.Text(1094));
        Icon(button, "back", 246, 10, 16).rectTransform.localRotation = Quaternion.Euler(0, 180, 0);
    }

    /// <summary>展示生效档位、深色余额槽和三种独立的测试预设。</summary>
    private void OpenGm()
    {
        if (gmPanel == null)
        {
            gmPanel = Panel("GmPanel", 396, 390, 1094);
            SlotIndicator(gmPanel);
            Label(gmPanel, 16, 54, 364, 26, 14, Coral, TextAnchor.MiddleCenter, game.Text(1102));
            Icon(gmPanel, "coin", 20, 88, 16);
            Label(gmPanel, 44, 82, 144, 28, 16, Ink, TextAnchor.MiddleLeft, game.Text(1095));
            Inset(gmPanel, 190, 80, 190, 32);
            gmGold = Label(gmPanel, 198, 82, 174, 28, 18, Gold, TextAnchor.MiddleRight);
            GmCoinButton(16, 1_000);
            GmCoinButton(140, 100_000);
            GmCoinButton(264, 10_000_000);
            Block(gmPanel, 16, 166, 364, 2, Rule);
            GmRow(0, GmPreset.MaxAll, "tree", 1096, 1099);
            GmRow(1, GmPreset.Achievements, "trophy", 1097, 1100);
            GmRow(2, GmPreset.Crew, "crew", 1098, 1101);
        }
        Show(gmPanel);
    }

    /// <summary>可连续点击的浅色金币键用赭色标出金额，数字格式与矿车一致。</summary>
    private void GmCoinButton(int x, long amount)
    {
        var button = ActionBar(gmPanel, "AddGold", x, 114, 116, 42, KeyStyle.Ivory, () => game.GmAddGold(amount), false);
        Label(button, 3, 4, 110, 32, 16, Copper, TextAnchor.MiddleCenter, $"+{Amount(amount)}");
    }

    /// <summary>预设说明和深绿色完成标记共用键面，由固定按钮控制完成后的禁用状态。</summary>
    private void GmRow(int index, GmPreset preset, string icon, int title, int description)
    {
        bool all = preset == GmPreset.MaxAll;
        var row = ActionBar(gmPanel, preset.ToString(), 16, 178 + index * 68, 364, 62,
            KeyStyle.Row, () => game.GmApply(preset), out var button, false);
        Icon(row, icon, 10, 13, 32);
        Label(row, 52, 4, 220, 26, 17, all ? Pine : Ink, TextAnchor.MiddleLeft, game.Text(title));
        Label(row, 52, 29, 304, 25, 14, Muted, TextAnchor.MiddleLeft, game.Text(description));
        var state = Label(row, 272, 4, 80, 26, 14, Pine, TextAnchor.MiddleRight, game.Text(1103));
        gmRows[index] = (preset, button, state);
    }

    /// <summary>打开面板或经营进度变化时更新预设状态，普通入账只需同步计数器的余额。</summary>
    private void RefreshGm()
    {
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
