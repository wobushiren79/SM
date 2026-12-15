using UnityEngine;
using UnityEngine.UI;

/// <summary>矿车上方的像素烟花。多发烟花共用一张动态网格，无粒子对象和独立计时器。</summary>
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class MineFireworks : MaskableGraphic
{
    #region 烟花编排
    internal const float Duration = 2.25f;
    private static readonly Color Amber = new Color32(255, 200, 63, 255);
    private static readonly Color Aqua = new Color32(72, 249, 221, 255);
    private static readonly Color Rose = new Color32(255, 119, 164, 255);
    private float cartX, age;

    /// <summary>跟随界面的计时和车位，避免使用矿场的随机数序列。</summary>
    internal void Sample(float center, float seconds)
    {
        cartX = center;
        age = seconds;
        SetVerticesDirty();
    }

    /// <summary>靠近屏幕两端时将齐射方向折向内侧，最高处避开面板标题。</summary>
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float width = rectTransform.rect.width;
        float inward = cartX > width * 0.5f ? -1f : 1f;
        float start = Mathf.Clamp(cartX, 154, width - 154);
        Burst(mesh, start - inward * 68f, 304, age, 58, Amber);
        Burst(mesh, start + inward * 110f, 319, age - 0.16f, 56, Aqua);
        Burst(mesh, start + inward * 15f, 377, age - 0.39f, 76, Rose);
        Burst(mesh, start - inward * 86f, 332, age - 0.78f, 48, Aqua);
        Burst(mesh, start + inward * 79f, 301, age - 0.94f, 62, Amber);
    }

    /// <summary>升空时绘制短尾迹，绽放时内外两圈星屑减速、下坠并依次熄灭。</summary>
    private void Burst(VertexHelper mesh, float x, float y, float t, float radius, Color tint)
    {
        if (t < 0 || t >= 1.3f) return;
        const float launch = 0.34f;
        var origin = new Vector2(cartX, 54);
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
