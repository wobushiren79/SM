using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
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

    /// <summary>玩家确认删除指定档位后，仅向启动入口发出一次请求。</summary>
    internal event System.Action<int> DeleteRequested;

    /// <summary>手动保存当前档位。</summary>
    public event System.Action SaveRequested;

    /// <summary>保存成功后返回选档入口。</summary>
    public event System.Action HomeRequested;

    /// <summary>从启动菜单直接退出。</summary>
    public event System.Action QuitRequested;

    private RectTransform slots, confirm;
    private Text slotMessage, question, saveMessage;
    private SlotRow[] rows;
    private int deleteSlot;
    private Task<MineSlotInfo[]> preview;

    /// <summary>选档页关闭时取消预览和读档回调，磁盘线程只持有独立的服务对象。</summary>
    internal GTaskCancel SlotReads { get; private set; }

    /// <summary>每个档位复用一行摘要控件。</summary>
    private sealed class SlotRow
    {
        public Button button, delete;
        public bool exists;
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

    /// <summary>基地主页最近一次保存结果，切换语言时用于恢复提示。</summary>
    internal bool? LastSaveResult { get; private set; }

    /// <summary>手动保存尚未完成时清除上次提示，切换语言也不提前显示成功。</summary>
    internal void BeginSave()
    {
        LastSaveResult = null;
        saveMessage.text = string.Empty;
    }

    /// <summary>在基地主页的操作提示行显示当前档位的保存结果。</summary>
    public void SaveResult(bool success)
    {
        LastSaveResult = success;
        saveMessage.text = game.Text(success ? 1055 : 1056);
        saveMessage.color = success ? Mint : Coral;
    }
    #endregion

    #region 启动与档位摘要
    /// <summary>启动菜单只有一个选档入口。删除时单独显示档号和不可恢复提示。</summary>
    private void BuildStart()
    {
        menu = Panel("Start", 240, 194, 1041, true);
        StartAction("StartGame", "pick", 62, 1042, Pine, Mint, () => OpenSlots());
        StartAction("Exit", "quit", 112, 1044, Stone, Coral, () => QuitRequested?.Invoke());
        Label(menu, 12, 158, 216, 26, 14, Muted, TextAnchor.MiddleCenter, TextHandler.Instance.MineText(1058));

        slots = Panel("Slots", 458, 360, 1045);
        rows = new SlotRow[MineSaveService.SlotCount];
        for (int i = 0; i < rows.Length; i++) rows[i] = CreateSlot(i + 1, 64 + i * 80);
        slotMessage = Label(slots, 16, 311, 426, 30, 15, Muted, TextAnchor.MiddleCenter);

        // 确认按钮低于所有档位行，避免连点删除按钮时误确认。
        confirm = Panel("DeleteSave", 368, 204, 1049, true);
        question = Label(confirm, 16, 62, 336, 32, 18, Light, TextAnchor.MiddleCenter);
        Label(confirm, 16, 98, 336, 28, 15, Coral, TextAnchor.MiddleCenter, TextHandler.Instance.MineText(1051));
        var cancel = ActionBar(confirm, "Cancel", 16, 146, 160, 42, Stone, () => OpenSlots());
        Label(cancel, 8, 5, 144, 30, 16, Light, TextAnchor.MiddleCenter, TextHandler.Instance.MineText(1052));
        var accept = ActionBar(confirm, "Confirm", 192, 146, 160, 42, Coral, ConfirmDelete);
        Label(accept, 8, 5, 144, 30, 16, Ink, TextAnchor.MiddleCenter, TextHandler.Instance.MineText(1049));
    }

    /// <summary>带像素图标的启动菜单按钮。</summary>
    private void StartAction(string key, string icon, int y, int id, Color fill, Color tint, UnityAction action)
    {
        var row = ActionBar(menu, key, 16, y, 208, 44, fill, action);
        Icon(row, icon, 38, 5, 32);
        Label(row, 84, 5, 110, 32, 18, tint, TextAnchor.MiddleLeft, TextHandler.Instance.MineText(id));
    }

    /// <summary>删除按钮直接挂在固定行根下，与摘要面层独立弹动，损坏的存档也能删除。</summary>
    private SlotRow CreateSlot(int slot, int y)
    {
        var row = ActionBar(slots, $"Slot{slot}", 16, y, 426, 72, Stone, () => Choose(slot), out var choose);
        Label(row, 12, 6, 78, 26, 16, Light, TextAnchor.MiddleLeft, SlotText(1046, slot));
        var delete = ActionBar(choose.transform, "Delete", 344, 15, 70, 40, Night, () => AskDelete(slot), out var remove);
        Label(delete, 2, 0, 66, 38, 15, Coral, TextAnchor.MiddleCenter, TextHandler.Instance.MineText(1060));
        var details = Place(row, "Summary", 12, 36, 240, 26);
        Icon(details, "coin", 0, 5, 16);
        Icon(details, "miner", 128, 5, 16);
        Icon(details, "porter", 185, 5, 16);
        return new SlotRow
        {
            button = choose,
            delete = remove,
            date = Label(row, 88, 6, 162, 26, 14, Muted, TextAnchor.MiddleRight),
            status = Label(row, 12, 36, 240, 26, 15, Muted),
            action = Label(row, 256, 15, 84, 38, 16, Mint, TextAnchor.MiddleCenter),
            details = details.gameObject,
            gold = Label(details, 23, 0, 100, 26, 16, Gold),
            miners = Label(details, 150, 0, 30, 26, 16, Light),
            porters = Label(details, 207, 0, 30, 26, 16, Light)
        };
    }

    /// <summary>刷新三槽时禁用旧操作，保留本次失败提示。快速重开时复用尚未结束的预览。</summary>
    internal void OpenSlots(int errorId = 0)
    {
        deleteSlot = 0;
        slotMessage.text = TextHandler.Instance.MineText(errorId == 0 ? 1058 : errorId);
        slotMessage.color = errorId == 0 ? Muted : Coral;
        foreach (var row in rows)
        {
            row.button.interactable = false;
            row.delete.gameObject.SetActive(false);
            row.details.SetActive(false);
            row.date.text = string.Empty;
            row.status.enabled = false;
            row.action.color = Muted;
            row.action.text = "…";
        }
        Show(slots);
        if (SlotReads == null) SlotReads = GTask.NewCancel(gameObject);
        else SlotReads.Reset();
        if (preview == null || preview.IsCompleted)
        {
            // 服务构造会读取 Unity 的持久化目录，必须留在主线程。
            var services = new MineSaveService[rows.Length];
            for (int i = 0; i < services.Length; i++) services[i] = new MineSaveService(i + 1);
            preview = Task.Run(() => System.Array.ConvertAll(services, service => service.Inspect()));
        }
        _ = ShowPreviews(preview);
    }

    /// <summary>只接收当前选档页的查询结果，整批查询失败时保持所有操作禁用。</summary>
    private async UniTaskVoid ShowPreviews(Task<MineSlotInfo[]> request)
    {
        await GTask.WaitUntil(() => request.IsCompleted, SlotReads);
        if (!this || !isActiveAndEnabled || visible != slots) return;
        if (request.IsFaulted)
        {
            Debug.LogWarning($"读取矿场档位摘要失败。{request.Exception.GetBaseException().Message}");
            slotMessage.color = Coral;
            slotMessage.text = TextHandler.Instance.MineText(1057);
            return;
        }
        ApplyPreviews(request.Result);
    }

    /// <summary>按摘要回填三行。空档可新建，可读档能继续，损坏档只开放删除。</summary>
    private void ApplyPreviews(MineSlotInfo[] summaries)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            var info = summaries[i];
            var row = rows[i];
            bool valid = info.Exists && info.Readable;
            row.exists = info.Exists;
            row.button.interactable = !info.Exists || valid;
            row.delete.interactable = info.Exists;
            row.delete.gameObject.SetActive(info.Exists);
            row.date.text = info.Exists ? info.Modified : "";
            row.status.enabled = !valid;
            row.status.text = TextHandler.Instance.MineText(info.Exists ? 1048 : 1047);
            row.status.color = info.Exists ? Coral : Muted;
            row.action.text = row.button.interactable ? TextHandler.Instance.MineText(valid ? 1061 : 1059) : "";
            row.action.color = Mint;
            row.details.SetActive(valid);
            if (!valid) continue;
            row.gold.text = Amount(info.Gold);
            row.miners.text = info.Miners.ToString();
            row.porters.text = info.Porters.ToString();
        }
    }

    /// <summary>按摘要选择继续或新建。进场前锁定全部行及删除按钮，仍允许返回或关闭。</summary>
    private void Choose(int slot)
    {
        var selected = rows[slot - 1];
        if (visible != slots || !selected.button.interactable) return;
        foreach (var row in rows)
        {
            row.button.interactable = false;
            row.delete.interactable = false;
        }
        selected.action.text = "…";
        SlotChosen?.Invoke(slot, !selected.exists);
    }

    /// <summary>只有选档页中已存在的档位可进入确认页，首次点击不改动磁盘。</summary>
    private void AskDelete(int slot)
    {
        var row = rows[slot - 1];
        if (visible != slots || !row.exists || !row.delete.isActiveAndEnabled || !row.delete.interactable) return;
        deleteSlot = slot;
        question.text = SlotText(1050, slot);
        Show(confirm);
    }

    /// <summary>只在确认页面消费一次指定档号，删除不触发进场。</summary>
    private void ConfirmDelete()
    {
        if (visible != confirm || deleteSlot == 0) return;
        int slot = deleteSlot;
        deleteSlot = 0;
        DeleteRequested?.Invoke(slot);
    }
    #endregion
}
