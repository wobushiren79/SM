using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>矿车启动菜单、选档预览与存档操作。进入和离开矿场由场景入口负责。</summary>
public sealed partial class MineHud
{
    #region 会话入口
    /// <summary>当前游戏使用的存档位，由入口在初始化前赋值。</summary>
    public int ActiveSlot { get; set; }

    /// <summary>请求进入指定档位，第二个参数为是否创建新进度。</summary>
    public event System.Action<int, bool> SlotChosen;

    /// <summary>手动保存当前档位。</summary>
    public event System.Action SaveRequested;

    /// <summary>保存成功后返回选档入口。</summary>
    public event System.Action HomeRequested;

    /// <summary>从启动菜单直接退出。</summary>
    public event System.Action QuitRequested;

    private RectTransform slots, confirm;
    private Text mode, slotMessage, question, saveMessage;
    private SlotRow[] rows;
    private bool creating;
    private int overwriteSlot;

    /// <summary>每个档位复用一行摘要控件。</summary>
    private sealed class SlotRow
    {
        public Button button;
        public Text date, status, action, gold, miners, porters;
        public GameObject details;
    }

    /// <summary>通过语言表模板填入指定档位，启动阶段不依赖游戏实例。</summary>
    private string SlotText(int id, int slot)
    {
        tokens.Clear();
        tokens[TextReplaceEnum.Value] = slot.ToString();
        return TextHandler.Instance.GetTextReplace(TextHandler.Instance.MineText(id), tokens);
    }

    /// <summary>管理和设置页均显示当前档位。</summary>
    private void SlotIndicator(RectTransform panel)
    {
        Label(panel, 150, 12, 110, 28, 15, Muted, TextAnchor.MiddleRight, SlotText(1062, ActiveSlot));
    }

    /// <summary>手动保存尚未完成时清除上次提示，切换语言也不提前显示成功。</summary>
    internal void BeginSave()
    {
        LastSaveResult = null;
        saveMessage.text = string.Empty;
    }

    /// <summary>记录本次设置页的保存结果供切换语言时重绘，进入档位失败时恢复列表。</summary>
    public void SaveResult(bool success)
    {
        if (game == null)
        {
            if (success) return;
            OpenSlots(creating);
            slotMessage.color = Coral;
            slotMessage.text = TextHandler.Instance.MineText(creating ? 1056 : 1057);
            return;
        }
        LastSaveResult = success;
        saveMessage.text = game.Text(success ? 1055 : 1056);
        saveMessage.color = success ? Mint : Coral;
    }
    #endregion

    #region 启动与档位摘要
    /// <summary>启动阶段不创建经营界面，进入选档时才读取数据。</summary>
    private void BuildStart()
    {
        menu = Panel("Start", 240, 244, 1041, true);
        StartAction("New", "pick", 62, 1042, Pine, Mint, () => OpenSlots(true));
        StartAction("Load", "ore", 112, 1043, Stone, Light, () => OpenSlots(false));
        StartAction("Exit", "quit", 162, 1044, Stone, Coral, () => QuitRequested?.Invoke());
        Label(menu, 12, 208, 216, 26, 14, Muted, TextAnchor.MiddleCenter, TextHandler.Instance.MineText(1058));

        slots = Panel("Slots", 368, 360, 1045);
        mode = Label(slots, 204, 12, 100, 28, 15, Mint, TextAnchor.MiddleRight);
        rows = new SlotRow[MineSaveService.SlotCount];
        for (int i = 0; i < rows.Length; i++) rows[i] = CreateSlot(i + 1, 64 + i * 80);
        slotMessage = Label(slots, 16, 311, 336, 30, 15, Muted, TextAnchor.MiddleCenter);

        // 确认按钮低于所有档位行，避免双击旧档时误确认覆盖。
        confirm = Panel("Overwrite", 368, 204, 1049);
        question = Label(confirm, 16, 62, 336, 32, 18, Light, TextAnchor.MiddleCenter);
        Label(confirm, 16, 98, 336, 28, 15, Coral, TextAnchor.MiddleCenter, TextHandler.Instance.MineText(1051));
        var cancel = ActionBar(confirm, "Cancel", 16, 146, 160, 42, Stone, () => OpenSlots(true));
        Label(cancel, 8, 5, 144, 30, 16, Light, TextAnchor.MiddleCenter, TextHandler.Instance.MineText(1052));
        var accept = ActionBar(confirm, "Confirm", 192, 146, 160, 42, Coral, ConfirmOverwrite);
        Label(accept, 8, 5, 144, 30, 16, Ink, TextAnchor.MiddleCenter, TextHandler.Instance.MineText(1049));
    }

    /// <summary>带像素图标的启动菜单按钮。</summary>
    private void StartAction(string key, string icon, int y, int id, Color fill, Color tint, UnityAction action)
    {
        var row = ActionBar(menu, key, 16, y, 208, 44, fill, action);
        Icon(row, icon, 38, 5, 32);
        Label(row, 84, 5, 110, 32, 18, tint, TextAnchor.MiddleLeft, TextHandler.Instance.MineText(id));
    }

    /// <summary>创建固定的档位编号、时间、数量和操作区，空档与坏档替换数量行。</summary>
    private SlotRow CreateSlot(int slot, int y)
    {
        var row = ActionBar(slots, $"Slot{slot}", 16, y, 336, 72, Stone, () => Choose(slot));
        Label(row, 12, 6, 78, 26, 16, Light, TextAnchor.MiddleLeft, SlotText(1046, slot));
        Block(row, 262, 15, 62, 38, Night);
        var details = Place(row, "Summary", 12, 36, 240, 26);
        Icon(details, "coin", 0, 5, 16);
        Icon(details, "miner", 128, 5, 16);
        Icon(details, "porter", 185, 5, 16);
        return new SlotRow
        {
            button = row.GetComponent<Button>(),
            date = Label(row, 88, 6, 162, 26, 14, Muted, TextAnchor.MiddleRight),
            status = Label(row, 12, 36, 240, 26, 15, Muted),
            action = Label(row, 264, 16, 58, 36, 16, Mint, TextAnchor.MiddleCenter),
            details = details.gameObject,
            gold = Label(details, 23, 0, 100, 26, 16, Gold),
            miners = Label(details, 150, 0, 30, 26, 16, Light),
            porters = Label(details, 207, 0, 30, 26, 16, Light)
        };
    }

    /// <summary>每次进入时重新检查各档位，读取模式仅开放有可用进度的档位。</summary>
    private void OpenSlots(bool create)
    {
        creating = create;
        overwriteSlot = 0;
        mode.text = TextHandler.Instance.MineText(create ? 1042 : 1043);
        slotMessage.text = TextHandler.Instance.MineText(1058);
        slotMessage.color = Muted;
        for (int i = 0; i < rows.Length; i++)
        {
            var info = MineSaveService.Inspect(i + 1);
            var row = rows[i];
            bool valid = info.Exists && info.Readable;
            row.button.interactable = create || valid;
            row.date.text = info.Exists ? info.Modified : "";
            row.status.enabled = !valid;
            row.status.text = TextHandler.Instance.MineText(info.Exists ? 1048 : 1047);
            row.status.color = info.Exists ? Coral : Muted;
            row.action.text = TextHandler.Instance.MineText(create ? info.Exists ? 1060 : 1059 : 1061);
            row.action.color = !row.button.interactable ? Steel : create && info.Exists ? Coral : Mint;
            row.details.SetActive(valid);
            if (!valid) continue;
            row.gold.text = Amount(info.Gold);
            row.miners.text = info.Miners.ToString();
            row.porters.text = info.Porters.ToString();
        }
        Show(slots);
    }

    /// <summary>新建时复核文件是否存在。读档由 Enter 直接加载和校验，避免再次解析整份库存。</summary>
    private void Choose(int slot)
    {
        if (creating && new MineSaveService(slot).Exists())
        {
            overwriteSlot = slot;
            question.text = SlotText(1050, slot);
            Show(confirm);
            return;
        }
        SlotChosen?.Invoke(slot, creating);
    }

    /// <summary>只有明确确认后才能请求替换已有进度，同一次确认只消费一次。</summary>
    private void ConfirmOverwrite()
    {
        if (visible != confirm || overwriteSlot == 0) return;
        int slot = overwriteSlot;
        overwriteSlot = 0;
        SlotChosen?.Invoke(slot, true);
    }
    #endregion
}
