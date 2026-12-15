using System;
using System.Collections.Generic;

/// <summary>单个矿场的进度和偏好。槽位由文件名决定，旧存档未记录的基地默认为最右侧。</summary>
[Serializable]
public sealed class MineSaveBean
{
    #region 存档内容
    public long gold;
    public int miners = 1;
    public int porters = 1;
    [Newtonsoft.Json.JsonProperty(Required = Newtonsoft.Json.Required.Always)]
    public int[] levels = { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
    // 按矿点序号记录矿级。旧档没有此项，首次载入时继承原统一矿级。
    public int[] oreTiers;
    public float cartPosition = 1f;
    public float volume = 0.4f;
    // 1 表示原始美术尺寸的 4/5，旧档沿用这个比例。
    public float sizeMultiplier = 1f;
    public bool muted;
    public bool effects = true;
    public List<Stock> stock = new List<Stock>();

    /// <summary>旧档缺省为 false，首次恢复时打散整齐排列的库存。MineWorld.Snapshot 首次写入 true，Stock.x 仍为归一化横坐标。</summary>
    public bool freeDropPositions;

    /// <summary>用归一化横坐标保存未交付矿块，数量字段兼容旧版矿堆与工人携带的多块矿。</summary>
    [Serializable]
    public struct Stock
    {
        public float x;
        public int tier;
        public int count;
    }
    #endregion
}
