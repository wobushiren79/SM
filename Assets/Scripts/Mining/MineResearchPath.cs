using System.Collections.Generic;
using UnityEngine;

/// <summary>研究编辑器与游戏共用的卡片边缘连线，坐标以节点中心为准。</summary>
internal static class MineResearchPath
{
    #region 路径选择
    internal const int Width = 164, Height = 56;
    private const float Gap = 12f;
    private static readonly Vector2 Half = new(Width / 2f, Height / 2f);

    /// <summary>从前置卡边缘向目标卡延伸。拖动时两卡相交或相贴则暂不画线。</summary>
    internal static Vector2[] Build(Vector2 source, Vector2 target, IReadOnlyList<Vector2> centers)
    {
        Vector2 delta = target - source;
        float dx = Mathf.Abs(delta.x), dy = Mathf.Abs(delta.y);
        if (dx <= Width && dy <= Height) return System.Array.Empty<Vector2>();

        var route = new Route { source = source, target = target, centers = centers, hits = int.MaxValue };
        int primary = dx * Height >= dy * Width ? 0 : 1;
        // 优先走两卡之间的中线，再尝试靠近两端的空隙。
        for (int i = 0; i < 2; ++i)
        {
            int axis = i == 0 ? primary : 1 - primary;
            float space = Mathf.Abs(delta[axis]) - Half[axis] * 2;
            if (space <= 0) continue;
            if (route.TryLane(axis, (source[axis] + target[axis]) * 0.5f, true)) return route.points;
            if (space <= 2 * Gap) continue;
            float step = Mathf.Sign(delta[axis]) * (Half[axis] + Gap);
            if (route.TryLane(axis, source[axis] + step, true) ||
                route.TryLane(axis, target[axis] - step, true)) return route.points;
        }

        // 同行或同列中间有卡片时，从两侧绕过。所有候选都被遮挡时取穿过卡片最少的一条。
        for (int i = 0; i < 2; ++i)
        {
            int axis = i == 0 ? 1 - primary : primary;
            if (Mathf.Abs(delta[1 - axis]) <= Half[1 - axis] * 2) continue;
            float low = Mathf.Min(source[axis], target[axis]) - Half[axis] - Gap;
            float high = Mathf.Max(source[axis], target[axis]) + Half[axis] + Gap;
            if (route.TryLane(axis, low, false) || route.TryLane(axis, high, false)) break;
        }
        return route.points;
    }
    #endregion

    #region 遮挡检测
    /// <summary>只在找到更好的路线时记录顶点，不为每个候选分配列表。</summary>
    private struct Route
    {
        public Vector2 source, target;
        public IReadOnlyList<Vector2> centers;
        public int hits;
        public Vector2[] points;

        /// <summary>沿指定轴出入卡片，在指定位置转弯，返回是否已找到无遮挡路线。</summary>
        public bool TryLane(int axis, float lane, bool between)
        {
            Vector2 start = source, end = target;
            start[axis] += Mathf.Sign(lane - source[axis]) * Half[axis];
            end[axis] += Mathf.Sign(lane - target[axis]) * Half[axis];
            int cross = 1 - axis;
            // 错列分叉从源卡偏向目标的一侧出发，保留默认根节点下方的两条独立支路。
            if (between)
            {
                float limit = Half[cross] - Gap;
                start[cross] += Mathf.Clamp((target[cross] - source[cross]) * 0.5f, -limit, limit);
            }
            Vector2 a = start, b = end;
            a[axis] = b[axis] = lane;
            int count = 0;
            for (int i = 0; i < centers.Count; ++i)
            {
                Vector2 center = centers[i];
                if (center == source || center == target) continue;
                if (!Crosses(start, a, center) && !Crosses(a, b, center) && !Crosses(b, end, center)) continue;
                if (++count >= hits) return false;
            }
            hits = count;
            points = start[cross] == end[cross] ? new[] { start, end } : new[] { start, a, b, end };
            return hits == 0;
        }
    }

    /// <summary>检测水平或竖直线段是否经过卡片，并为四像素宽的连线留出边距。</summary>
    private static bool Crosses(Vector2 a, Vector2 b, Vector2 center) =>
        center.x > Mathf.Min(a.x, b.x) - Half.x - 4 && center.x < Mathf.Max(a.x, b.x) + Half.x + 4 &&
        center.y > Mathf.Min(a.y, b.y) - Half.y - 4 && center.y < Mathf.Max(a.y, b.y) + Half.y + 4;
    #endregion
}
