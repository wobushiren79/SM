using System;

/// <summary>单个矿场的进度和偏好。只保存已结算的金币，旧档中的未售矿块随未知字段忽略。</summary>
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
    #endregion
}
