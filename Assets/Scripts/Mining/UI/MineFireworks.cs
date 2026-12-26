using UnityEngine;
using UnityEngine.UI;

/// <summary>成就和制作人页共用的像素烟花。每组齐射共用一张动态网格，无粒子对象和独立计时器。</summary>
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class MineFireworks : MaskableGraphic
{
    #region 烟花编排
    internal const float Duration = 2.25f;
    private static readonly Color Amber = new Color32(255, 200, 63, 255);
    private static readonly Color Aqua = new Color32(72, 249, 221, 255);
    private static readonly Color Rose = new Color32(255, 119, 164, 255);
    private float cartX, age;
    private float danceBeat = -1f;
    private float panelCenter, panelHalf;

    /// <summary>跟随界面的计时和车位，避免使用矿场的随机数序列。</summary>
    internal void Sample(float center, float seconds)
    {
        danceBeat = -1f;
        cartX = center;
        age = seconds;
        SetVerticesDirty();
    }

    /// <summary>按起舞后的拍数和名单位置采样底边烟花，不占用成就队列或矿场随机数。</summary>
    internal void SampleDance(float beat, RectTransform panel)
    {
        danceBeat = beat;
        panelCenter = panel.anchoredPosition.x;
        panelHalf = panel.rect.width * 0.5f;
        SetVerticesDirty();
    }

    /// <summary>按音乐从底边发射，或从车斗向内侧齐射五发成就烟花。</summary>
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float width = rectTransform.rect.width;
        if (danceBeat >= 0f)
        {
            DanceBursts(mesh, width);
            return;
        }
        float inward = cartX > width * 0.5f ? -1f : 1f;
        float start = Mathf.Clamp(cartX, 154, width - 154);
        Burst(mesh, start - inward * 68f, 304, age, 58, Amber);
        Burst(mesh, start + inward * 110f, 319, age - 0.16f, 56, Aqua);
        Burst(mesh, start + inward * 15f, 377, age - 0.39f, 76, Rose);
        Burst(mesh, start - inward * 86f, 332, age - 0.78f, 48, Aqua);
        Burst(mesh, start + inward * 79f, 301, age - 0.94f, 62, Amber);
    }

    /// <summary>每拍左右轮换，每小节首拍成对升空，最后一拍加一发金色烟花呼应齐跳。</summary>
    private void DanceBursts(VertexHelper mesh, float width)
    {
        int latest = Mathf.FloorToInt(danceBeat);
        // 每发寿命 1.3 秒，只采样最近三拍。
        for (int i = Mathf.Max(0, latest - 2); i <= latest; ++i)
        {
            float t = (danceBeat - i) * ScreenMine.SecondsPerBeat;
            float x = Mathf.Lerp(82f, width * 0.45f, i * 5 % 8 / 7f);
            float y = 162f + (i * 3 % 5) * 23f;
            if ((i & 1) != 0) x = width - x;
            var tint = (i % 3) switch { 0 => Amber, 1 => Aqua, _ => Rose };
            DanceBurst(mesh, x, y, t, 48f + (i % 4) * 6f, tint, width);
            if (i % 4 == 0) DanceBurst(mesh, width - x, y, t, 58f, Rose, width);
            if (i % 16 == 15) DanceBurst(mesh, width * 0.5f, 216f, t, 78f, Amber, width);
        }
    }

    /// <summary>将名单背后的绽放点移到最近的可见一侧，车位贴边时改用另一侧。</summary>
    private void DanceBurst(VertexHelper mesh, float x, float y, float t, float radius, Color tint, float width)
    {
        float gap = panelHalf + radius;
        if (Mathf.Abs(x - panelCenter) < gap)
        {
            bool left = panelCenter - gap >= radius && (x < panelCenter || panelCenter + gap > width - radius);
            x = panelCenter + (left ? -gap : gap);
        }
        Burst(mesh, x, y, t, radius, tint, Mathf.Lerp(x, width * 0.5f, 0.12f));
    }

    /// <summary>从车斗或舞台升空时绘制短尾迹，绽放时内外两圈星屑减速、下坠并依次熄灭。</summary>
    private void Burst(VertexHelper mesh, float x, float y, float t, float radius, Color tint, float? launchX = null)
    {
        if (t < 0 || t >= 1.3f) return;
        const float launch = 0.34f;
        var origin = new Vector2(launchX ?? cartX, launchX.HasValue ? 8f : 54f);
        var center = new Vector2(x, y);
        if (t < launch)
        {
            for (int i = 0; i < 8; ++i)
            {
                float u = (t - i * 0.014f) / launch;
                if (u < 0f) break;
                Vector2 pos = Vector2.Lerp(origin, center, u);
                pos.y += 50f * u * (1f - u);
                tint.a = 1f - i / 8f;
                Dot(mesh, pos, 6 - i / 2, i == 0 ? Color.white : tint);
            }
            return;
        }
        t -= launch;
        for (int i = 0; i < 32; ++i)
        {
            float life = t / (0.68f + (i * 7 % 11) * 0.028f);
            if (life >= 1f) continue;
            float angle = i * (Mathf.PI / 16f) + radius;
            float length = radius * (((i & 1) == 0 ? 0.88f : 0.52f) + (i * 5 % 7) * 0.035f);
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length;
            Color spark = (i & 1) == 0 ? tint : Color.Lerp(tint, Color.white, 0.65f);
            for (int j = 0; j < 3; ++j)
            {
                float u = Mathf.Max(0f, t - 0.036f * j);
                float remaining = (1f - u) * (1f - u);
                Vector2 pos = center + dir * (1f - remaining * remaining);
                pos.y -= 60f * u * u;
                spark.a = Mathf.Clamp01((1f - life) * 3f) * (1f - j * 0.36f);
                int size = (life < 0.55f ? 5 : 4) - j;
                Dot(mesh, pos, size, spark);
                if (j == 0 && (i + Mathf.FloorToInt(t * 12)) % 9 == 0)
                {
                    Dot(mesh, pos, 2, new Color(1f, 1f, 1f, spark.a));
                    for (int k = 0; k < 4; ++k)
                        Dot(mesh, pos + (k < 2 ? Vector2.up : Vector2.right) * ((k & 1) == 0 ? 4 : -4), 2, spark);
                }
            }
        }
    }
    #endregion

    #region 像素绘制
    /// <summary>以整像素方块拼接星点和尾迹。</summary>
    private static void Dot(VertexHelper mesh, Vector2 point, int size, Color32 color)
    {
        int index = mesh.currentVertCount;
        float x = Mathf.Round(point.x) - size / 2;
        float y = Mathf.Round(point.y) - size / 2;
        mesh.AddVert(new Vector3(x, y), color, Vector2.zero);
        mesh.AddVert(new Vector3(x, y + size), color, Vector2.zero);
        mesh.AddVert(new Vector3(x + size, y + size), color, Vector2.zero);
        mesh.AddVert(new Vector3(x + size, y), color, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
        mesh.AddTriangle(index, index + 2, index + 3);
    }
    #endregion
}
