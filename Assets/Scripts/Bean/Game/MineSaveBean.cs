using System;

/// <summary>单个矿场的进度和偏好。只保存已结算的金币，旧档中的未售矿块随未知字段忽略。</summary>
[Serializable]
public sealed class MineSaveBean
{
    #region 存档内容
    /// <summary>个人工具、帽款和肤色。帽款零表示原职业帽，值类型可按数组复制快照。</summary>
    [Serializable]
    public struct Outfit
    {
        public int level;
        public int hat;
        // 不透明的 0xFFRRGGBB。旧档同名字段为 0～7 的色板编号。
        public int skin;
    }

    public long gold;
    public int miners = 1;
    public int porters = 1;
    [Newtonsoft.Json.JsonProperty(Required = Newtonsoft.Json.Required.Always)]
    public int[] levels = { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
    // 从二级起记录各档的持有总数，包含员工正在使用的装备。
    public int[] picks, gloves;
    // 两职业共享的帽子持有量，从款式一开始，包含已戴在头上的帽子。
    public int[] hats;
    // 按职业内的稳定序号保存，一级工具每人自带。
    public Outfit[] minerOutfits, porterOutfits;
    // 按矿点序号记录矿级。旧档没有此项，首次载入时继承原统一矿级。
    public int[] oreTiers;
    public float cartPosition = 1f;
    public float volume = 0.4f;
    // 1 表示原始美术尺寸的 4/5，旧档沿用这个比例。
    public float sizeMultiplier = 1f;
    public bool muted;
    public bool effects = true;
    #endregion
}
