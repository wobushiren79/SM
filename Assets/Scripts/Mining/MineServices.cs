using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

/// <summary>选档页使用的只读摘要，区分空槽、损坏和可正常读取的进度。</summary>
internal struct MineSlotInfo
{
    public bool Exists, Readable;
    public long Gold;
    public int Miners, Porters;
    public string Modified;
}

/// <summary>每个矿场独立保存。第一槽沿用原始文件名，其余槽分别维护自己的主档与备份。</summary>
internal sealed class MineSaveService : BaseDataService<MineSaveBean>
{
    #region 槽位和预览
    internal const int SlotCount = 3;
    private bool recovered;

    /// <summary>槽号从一开始，与菜单显示的编号相同。</summary>
    internal MineSaveService(int slot) : base(slot == 1 ? "ScreenMiner.json" : $"ScreenMiner_{slot}.json")
    {
        if (slot < 1 || slot > SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
    }

    /// <summary>新建前只检查主档与备份是否存在，损坏的档位也必须确认覆盖。</summary>
    internal bool Exists()
    {
        string path = Path.Combine(StoragePath, FileName);
        return File.Exists(path) || File.Exists($"{path}_Backup");
    }

    /// <summary>读取指定槽的摘要，允许编辑态回归测试使用隔离目录。</summary>
    internal static MineSlotInfo Inspect(int slot, string folder = null)
    {
        var service = new MineSaveService(slot);
        if (folder != null) service.StoragePath = folder;
        if (!service.Exists()) return default;
        var save = service.Open();
        if (save == null) return new MineSlotInfo { Exists = true };
        string path = Path.Combine(service.StoragePath, service.FileName);
        return new MineSlotInfo
        {
            Exists = true, Readable = true, Gold = save.gold, Miners = save.miners, Porters = save.porters,
            Modified = File.GetLastWriteTime(service.recovered ? $"{path}_Backup" : path).ToString("yyyy-MM-dd HH:mm")
        };
    }
    #endregion

    #region 存档恢复
    /// <summary>只读取已有进度，主档和备份都无效时由菜单报告失败，禁止隐式开新档。</summary>
    internal MineSaveBean Open()
    {
        var save = Read(this);
        recovered = save == null;
        return save ?? Read(new BaseDataService<MineSaveBean>($"{FileName}_Backup") { StoragePath = StoragePath });
    }

    /// <summary>从备份恢复后的首次写入保留完好的备份，后续由框架正常轮换。</summary>
    public override bool SaveAtomic(MineSaveBean data)
    {
        try
        {
            if (!recovered) return base.SaveAtomic(data);
            string path = Path.Combine(StoragePath, FileName);
            string temp = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                if (!FileUtil.TryCreateTextFileAtomic(temp, JsonUtil.ToJson(data, JsonType))) return false;
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                recovered = false;
                return true;
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
        catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning($"矿场存档 {FileName} 写入失败。{e.Message}");
            return false;
        }
    }

    /// <summary>损坏的存档不可被当作初始进度，缺少旧版已有的等级数据时尝试另一份。</summary>
    private static MineSaveBean Read(BaseDataService<MineSaveBean> service)
    {
        if (!File.Exists(Path.Combine(service.StoragePath, service.FileName))) return null;
        try
        {
            var save = service.Load(false);
            if (save?.levels == null || save.levels.Length == 0) return null;
            if (!float.IsFinite(save.cartPosition)) save.cartPosition = 1f;
            save.cartPosition = Mathf.Clamp01(save.cartPosition);
            return save;
        }
        catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning($"无法读取矿场存档 {service.FileName}，将尝试恢复。{e.Message}");
            return null;
        }
    }
    #endregion
}

/// <summary>一个矿场共用一个写入队列。主线程取快照，后台串行写盘，连购时只保留最新的待写进度。</summary>
internal sealed class MineSaveQueue
{
    #region 主线程快照
    private readonly Func<MineSaveBean, bool> write;
    private readonly object gate = new();
    private MineSaveBean pending, spare;
    private Task writer;
    private bool failed;

    /// <summary>绑定本局的存档服务，保留该服务从备份恢复后的首次写入状态。</summary>
    internal MineSaveQueue(Func<MineSaveBean, bool> write) => this.write = write;

    /// <summary>复制本次提交的全部可变数据。锁只保护缓冲区交接，不覆盖序列化和文件操作。</summary>
    internal void Queue(MineSaveBean data, MineWorld world)
    {
        lock (gate)
        {
            var snapshot = pending ?? spare ?? new MineSaveBean();
            if (pending == null) spare = null;
            snapshot.gold = data.gold;
            snapshot.miners = data.miners;
            snapshot.porters = data.porters;
            snapshot.levels = (int[])data.levels.Clone();
            snapshot.oreTiers = (int[])data.oreTiers?.Clone();
            snapshot.volume = data.volume;
            snapshot.muted = data.muted;
            snapshot.effects = data.effects;
            snapshot.sizeMultiplier = data.sizeMultiplier;
            if (world != null) world.Snapshot(snapshot);
            else
            {
                snapshot.cartPosition = data.cartPosition;
                snapshot.freeDropPositions = data.freeDropPositions;
                snapshot.stock.Clear();
                if (data.stock != null) snapshot.stock.AddRange(data.stock);
            }
            pending = snapshot;
            // GTask 的等待在主线程推进，文件任务需要独立线程且关停时不能依赖下一帧。
            writer ??= Task.Run(WritePending);
        }
    }
    #endregion

    #region 后台写入与收尾
    /// <summary>最近完成的写入是否失败。下次提交成功前，定时保存仍需重试。</summary>
    internal bool Failed
    {
        get { lock (gate) return failed; }
    }

    /// <summary>主线程显示手动保存结果前，等待最新进度也已处理。</summary>
    internal bool Idle
    {
        get { lock (gate) return writer == null; }
    }

    /// <summary>只消费独立快照。当前写入结束后才允许复用缓冲，避免旧进度覆盖较新的主档。</summary>
    private void WritePending()
    {
        while (true)
        {
            MineSaveBean current;
            lock (gate)
            {
                current = pending;
                pending = null;
            }
            bool success;
            try
            {
                success = write(current);
            }
            catch (Exception e)
            {
                success = false;
                Debug.LogWarning($"矿场后台保存失败。{e}");
            }
            lock (gate)
            {
                failed = !success;
                spare = current;
                if (pending != null) continue;
                writer = null;
                return;
            }
        }
    }

    /// <summary>主线程离场或挂起前等到所有提交完成。等待期间不持锁，结果以最后一次写入为准。</summary>
    internal bool Drain()
    {
        Task task;
        lock (gate) task = writer;
        task?.GetAwaiter().GetResult();
        return !Failed;
    }
    #endregion
}

/// <summary>桌面矿场离线读取随包的中英文表，语言偏好在本机各档之间共享。</summary>
public partial class TextHandler
{
    #region 矿场文案
    private const string MineLanguageKey = "ScreenMiner.MineEnglish";
    private bool? mineEnglish;
    private Dictionary<long, LanguageBean> mineChineseTexts, mineEnglishTexts;

    /// <summary>当前是否使用英文。首次读取本机偏好时默认中文。</summary>
    public bool MineEnglish => mineEnglish ??= PlayerPrefs.GetInt(MineLanguageKey, 0) == 1;

    /// <summary>立即保存语言选择，启动菜单和局内界面都可调用。</summary>
    public void SetMineEnglish(bool english)
    {
        if (MineEnglish == english) return;
        mineEnglish = english;
        PlayerPrefs.SetInt(MineLanguageKey, english ? 1 : 0);
        PlayerPrefs.Save();
    }

    /// <summary>按 ID 与内容索引取当前语言。缺少文本时查询另一种语言，双方均缺失时返回空串。</summary>
    public string MineText(int id, int index = 0)
    {
        if (id == 0) return string.Empty;
        bool english = MineEnglish;
        return ReadMineText(english, id, index) ?? ReadMineText(!english, id, index) ?? string.Empty;
    }

    /// <summary>两种语言按需分别缓存，切换时复用已解析的 LanguageBean。</summary>
    private string ReadMineText(bool english, int id, int index)
    {
        var table = english
            ? (mineEnglishTexts ??= LoadMineTexts("en"))
            : (mineChineseTexts ??= LoadMineTexts("cn"));
        if (!table.TryGetValue(id, out var item)) return null;
        string text = index == 1 ? item.content_1 : index == 2 ? item.content_2 : item.content;
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    /// <summary>直接读取矿场的离线资源。缺表或格式损坏时缓存空表，避免每次查询重复加载。</summary>
    private static Dictionary<long, LanguageBean> LoadMineTexts(string language)
    {
        var table = new Dictionary<long, LanguageBean>();
        var source = LoadResourcesUtil.SyncLoadData<TextAsset>($"JsonText/Language_UIText_{language}");
        if (source == null) return table;
        try
        {
            var rows = JsonUtil.FromJsonByNet<LanguageBean[]>(source.text);
            if (rows == null) return table;
            foreach (var row in rows)
                if (row != null) table[row.id] = row;
        }
        catch (JsonException e)
        {
            Debug.LogWarning($"无法读取矿场语言表 {language}，将尝试另一种语言。{e.Message}");
        }
        return table;
    }
    #endregion
}
