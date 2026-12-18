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
                Talent.Skin => Talent.Shop,
                _ => null
            };
            for (int level = MineGame.UnlockLevel; level <= limits[i]; level++)
            {
                int step = level - 1;
                graph.Add(new Node
                {
                    talent = talent, level = level,
                    parentId = level == MineGame.UnlockLevel && parent.HasValue
                        ? MineGame.StepId(parent.Value, MineGame.UnlockLevel) : 0,
                    point = talent switch
                    {
                        Talent.Speed => new Vector2Int(0, 84 * (step - 1)),
                        Talent.Dig => new Vector2Int(-194 * step, 0),
                        Talent.Crew => new Vector2Int(194 * step, 0),
                        Talent.Pick => new Vector2Int(-194, 84 * step),
                        Talent.Veins => new Vector2Int(194, 84 * step),
                        Talent.Ore => new Vector2Int(-194, -84 * step),
                        Talent.Shop => new Vector2Int(0, -84 * step),
                        Talent.Skin => new Vector2Int(0, -84 * (step + 1)),
                        Talent.Glove => new Vector2Int(194, -84 * step),
                        Talent.Drop => new Vector2Int(-194 * (step + 1), -84),
                        Talent.Stun => new Vector2Int(194 * (step + 1), -84),
                        Talent.RestChance => new Vector2Int(-194 * (step + 1), 84),
                        Talent.RestTime => new Vector2Int(194 * (step + 1), 84),
                        _ => throw new ArgumentOutOfRangeException(nameof(talent))
                    }
                });
            }
        }
        return graph;
    }
    #endregion

    #region 合法性
    /// <summary>检查成长表覆盖、跨项连线、逐级依赖环和卡片间距，返回第一个需要定位的节点。</summary>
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
                if (Math.Abs(d.x) < MineResearchPath.Width + 8 && Math.Abs(d.y) < MineResearchPath.Height + 8)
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
