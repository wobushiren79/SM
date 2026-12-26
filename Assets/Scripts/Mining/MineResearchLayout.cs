using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>研究树的项目级布局。只存节点位置和跨项前置，效果、价格及等级上限仍由成长表提供。</summary>
public sealed class MineResearchLayout : ScriptableObject
{
    #region 节点
    internal const string ResourceName = "MineResearchLayout";
    [SerializeField, HideInInspector] internal List<Node> nodes = new();

    /// <summary>以成长表行号标识目标等级。零表示没有额外前置，同项始终逐级开放。</summary>
    [Serializable]
    internal sealed class Node
    {
        public Talent talent;
        public int level, parentId;
        public Vector2Int point;

        /// <summary>与列表顺序无关的成长表行号。</summary>
        internal int Id => MineGame.StepId(talent, level);

        /// <summary>不可跳过的同项上一级，二级不要求此连线。</summary>
        internal int Previous => level > MineGame.UnlockLevel ? Id - 1 : 0;

        /// <summary>没有任何前置的二级节点开局即可研究。</summary>
        internal bool IsStart => Previous == 0 && parentId == 0;

        /// <summary>复制值字段，将编辑草稿、已保存资源与本局进度隔离。</summary>
        internal Node Copy() => (Node)MemberwiseClone();
    }

    /// <summary>进入矿场时读取已保存的布局，资源缺失时使用初始图。</summary>
    internal static MineResearchLayout Load() => LoadResourcesUtil.SyncLoadData<MineResearchLayout>(ResourceName);

    /// <summary>多入口时优先居中最靠近原点的入口，距离相同时按成长表编号排序。</summary>
    internal static Node Start(List<Node> graph)
    {
        Node first = null;
        foreach (var node in graph)
        {
            if (!node.IsStart) continue;
            if (first == null || node.point.sqrMagnitude < first.point.sqrMagnitude ||
                node.point.sqrMagnitude == first.point.sqrMagnitude && node.Id < first.Id) first = node;
        }
        return first;
    }
    #endregion

    #region 初始布局
    /// <summary>按实际成长表上限还原原始分支、坐标及入口，供首次编辑、还原和异常回退使用。</summary>
    internal static List<Node> Defaults(int[] limits)
    {
        var graph = new List<Node>();
        for (int i = 0; i < limits.Length; i++)
        {
            var talent = (Talent)i;
            Talent? parent = talent switch
            {
                Talent.Dig or Talent.Crew or Talent.Ore or Talent.Glove or Talent.Shop => Talent.Speed,
                Talent.Pick => Talent.Dig,
                Talent.Drop => Talent.Ore,
                Talent.Veins => Talent.Crew,
                Talent.Stun => Talent.Glove,
                Talent.RestChance => Talent.Pick,
                Talent.RestTime => Talent.Veins,
                Talent.Skin or Talent.Outfit => Talent.Shop,
                Talent.Body => Talent.Outfit,
                _ => null
            };
            for (int level = MineGame.UnlockLevel; level <= limits[i]; level++)
            {
                graph.Add(new Node
                {
                    talent = talent, level = level,
                    parentId = level == MineGame.UnlockLevel && parent.HasValue
                        ? MineGame.StepId(parent.Value, talent == Talent.Body ? limits[(int)Talent.Outfit] : MineGame.UnlockLevel) : 0
                });
            }
        }
        Arrange(graph);
        return graph;
    }

    // 从左到右保持相依的分支相邻，向上逐级延伸。间距取编辑器吸附网格的整数倍。
    private static readonly Talent[] Columns =
    {
        Talent.Body, Talent.Outfit, Talent.Skin, Talent.Shop, Talent.Drop, Talent.Ore, Talent.Stun, Talent.Glove,
        Talent.Speed, Talent.Dig, Talent.Pick, Talent.RestChance, Talent.Crew, Talent.Veins, Talent.RestTime
    };
    internal const int ColumnStep = 132, LevelStep = 84;

    /// <summary>旧图续排套装、迁移英雄前置，再从末套接出身体替换。保留手调坐标，只修改副本。</summary>
    internal List<Node> ExtendBranches(int[] limits)
    {
        if (nodes == null) return null;
        var tips = new Node[limits.Length];
        int left = int.MaxValue;
        foreach (var node in nodes)
        {
            if (node == null || (uint)node.talent >= limits.Length) continue;
            left = Math.Min(left, node.point.x);
            int i = (int)node.talent;
            if (tips[i] == null || tips[i].level < node.level) tips[i] = node;
        }

        List<Node> expanded = null;
        for (int i = 0; i < tips.Length; ++i)
        {
            var tip = tips[i];
            if (tip == null && (Talent)i == Talent.Outfit && limits[i] >= MineGame.UnlockLevel &&
                tips[(int)Talent.Shop] is { } shop)
            {
                tip = new Node
                {
                    talent = Talent.Outfit, level = MineGame.UnlockLevel, parentId = shop.Id,
                    point = new Vector2Int(left - ColumnStep, shop.point.y + LevelStep)
                };
                expanded ??= new List<Node>(nodes);
                expanded.Add(tip);
            }
            if (tip == null || tip.level < MineGame.UnlockLevel || tip.level >= limits[i]) continue;
            expanded ??= new List<Node>(nodes);
            for (int level = tip.level + 1; level <= limits[i]; ++level)
                expanded.Add(new Node
                {
                    talent = tip.talent, level = level,
                    point = tip.point + Vector2Int.up * ((level - tip.level) * LevelStep)
                });
        }
        int outfit = (int)Talent.Outfit;
        if (expanded != null && outfit < limits.Length && limits[outfit] >= 17 && tips[outfit]?.level is 13 or 14)
            MoveHeroLinks(expanded, tips[outfit].level);
        int body = (int)Talent.Body;
        if (body < limits.Length && limits[body] >= MineGame.UnlockLevel && tips[body] == null)
        {
            int last = MineGame.StepId(Talent.Outfit, limits[outfit]);
            var parent = (expanded ?? nodes).Find(n => n?.Id == last);
            if (parent != null)
            {
                expanded ??= new List<Node>(nodes);
                expanded.Add(new Node
                {
                    talent = Talent.Body, level = MineGame.UnlockLevel, parentId = last,
                    point = new Vector2Int(Math.Min(left, parent.point.x) - ColumnStep, parent.point.y + LevelStep)
                });
            }
        }
        return expanded ?? nodes;
    }

    /// <summary>十三、十四级旧图的最后两级均为英雄。保留手调坐标，将指向英雄和英雄自身要求的前置移到新等级。</summary>
    private static void MoveHeroLinks(List<Node> graph, int oldMax)
    {
        int previous = MineGame.StepId(Talent.Outfit, oldMax);
        int delta = 17 - oldMax;
        for (int i = 0; i < graph.Count; ++i)
        {
            var node = graph[i];
            if (node == null) continue;
            if (node.parentId == previous || node.parentId == previous - 1)
            {
                graph[i] = node = node.Copy();
                node.parentId += delta;
            }
            if (node.talent != Talent.Outfit || node.parentId == 0 ||
                (node.level != oldMax && node.level != oldMax - 1)) continue;
            var hero = graph.Find(n => n?.Id == node.Id + delta);
            hero.parentId = node.parentId;
            graph[i] = node.Copy();
            graph[i].parentId = 0;
        }
    }

    /// <summary>同一研究独占一列，层高取两个前置中较深的一项。前置缺失或循环时保留原坐标。</summary>
    internal static bool Arrange(List<Node> graph)
    {
        var depth = new Dictionary<int, int> { [0] = -1 };
        while (depth.Count <= graph.Count)
        {
            int count = depth.Count;
            foreach (var node in graph)
                if (depth.TryGetValue(node.Previous, out int previous) && depth.TryGetValue(node.parentId, out int parent))
                    depth[node.Id] = Math.Max(previous, parent) + 1;
            if (depth.Count == count) return false;
        }
        int origin = Array.IndexOf(Columns, Talent.Speed);
        foreach (var node in graph)
        {
            int column = Array.IndexOf(Columns, node.talent);
            if (column < 0) throw new ArgumentOutOfRangeException(nameof(node.talent));
            node.point = new Vector2Int((column - origin) * ColumnStep, depth[node.Id] * LevelStep);
        }
        return true;
    }
    #endregion

    #region 合法性
    /// <summary>检查成长表覆盖、跨项连线、逐级依赖环和圆标间距，返回第一个需要定位的节点。</summary>
    internal static string Validate(List<Node> graph, int[] limits, out int problem)
    {
        problem = 0;
        if (graph == null || graph.Count == 0) return "研究树没有节点";
        var index = new Dictionary<int, Node>();
        foreach (var node in graph)
        {
            if (node == null) return "存在空节点";
            problem = node.Id;
            if ((uint)node.talent >= limits.Length || node.level < MineGame.UnlockLevel ||
                node.level > limits[(int)node.talent] || !index.TryAdd(node.Id, node))
                return $"节点 {problem} 重复或已不在成长表中";
            if (node.point.x is < -30000 or > 30000 || node.point.y is < -30000 or > 30000)
                return $"节点 {problem} 坐标超出 ±30000";
        }
        for (int i = 0; i < limits.Length; ++i)
            for (int level = MineGame.UnlockLevel; level <= limits[i]; ++level)
            {
                problem = MineGame.StepId((Talent)i, level);
                if (!index.ContainsKey(problem)) return $"缺少成长表节点 {problem}";
            }
        foreach (var node in graph)
        {
            problem = node.Id;
            if (node.parentId == 0) continue;
            if (!index.TryGetValue(node.parentId, out var parent)) return $"前置节点 {node.parentId} 不存在";
            if (parent.talent == node.talent) return "同一研究已自动逐级连接，请选择其他研究";
        }
        var visiting = new HashSet<int>();
        var visited = new HashSet<int>();
        foreach (var node in graph)
        {
            problem = node.Id;
            if (Cyclic(node.Id)) return $"节点 {problem} 的前置形成循环";
        }
        for (int i = 0; i < graph.Count; i++)
        {
            problem = graph[i].Id;
            for (int j = 0; j < i; j++)
            {
                var d = graph[i].point - graph[j].point;
                if (Math.Abs(d.x) < MineResearchPath.Width + 8 && Math.Abs(d.y) < MineResearchPath.Height + MineResearchPath.RankOverhang + 8)
                    return $"节点 {problem} 与 {graph[j].Id} 太近，请留出 8 像素间距";
            }
        }
        problem = 0;
        return null;

        /// <summary>显式前置和同项上一级共同参与环路检查。</summary>
        bool Cyclic(int id)
        {
            if (id == 0 || visited.Contains(id)) return false;
            if (!visiting.Add(id)) return true;
            var current = index[id];
            if (Cyclic(current.Previous) || Cyclic(current.parentId)) return true;
            visiting.Remove(id);
            visited.Add(id);
            return false;
        }
    }
    #endregion
}
