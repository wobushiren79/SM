using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>从工人原始 FBX 烘焙桌面尺寸的共用网格。只处理表层，按同一拓扑重建反向描边。</summary>
public static class MineWorkerMeshes
{
    #region 生成资源
    private const string Worker = "Assets/LoadResources/Characters/Worker/Worker.prefab";

    /// <summary>在换模后手动重建，保留原始预制体、动画和生成资源的引用。</summary>
    [MenuItem("游戏/屏幕矿工/重建工人轻量网格")]
    public static void Bake()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请在编辑态生成工人网格");
        var worker = AssetDatabase.LoadAssetAtPath<GameObject>(Worker);
        var skin = worker.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMesh;
        var hair = worker.transform.Find("Rig/Hips/Spine/Head/Hair/SidePart").GetComponent<MeshFilter>().sharedMesh;
        var body = new Surface(skin, true);
        var fringe = new Surface(hair, false);
        body.Reduce(2050);
        fringe.Reduce(520);
        Write(body.Build("MineWorkerBody"));
        Write(fringe.Build("MineWorkerHair"));
    }

    /// <summary>仅保存本次生成的资源，避免同时写入用户未保存的其他改动。</summary>
    private static void Write(Mesh mesh)
    {
        string path = $"Assets/Resources/{mesh.name}.asset";
        var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!asset)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return;
        }
        EditorUtility.CopySerialized(mesh, asset);
        Object.DestroyImmediate(mesh);
        AssetDatabase.SaveAssetIfDirty(asset);
    }
    #endregion

    private sealed class Surface
    {
        #region 表层拓扑
        private readonly Mesh source;
        private readonly bool skin;
        private readonly Vector3[] positions, normals;
        private readonly Vector2[] expressions;
        private readonly Color32[] colors;
        private readonly BoneWeight[] weights;
        private readonly bool[] pinned;
        private readonly List<int> faces = new();
        private readonly List<int>[] adjacent;

        /// <summary>合并未被角色着色器使用的 UV0 接缝，保留表情区、接地面及它们的边界。</summary>
        public Surface(Mesh mesh, bool skin)
        {
            source = mesh;
            this.skin = skin;
            positions = mesh.vertices;
            normals = mesh.normals;
            expressions = mesh.uv2;
            colors = mesh.colors32;
            weights = mesh.boneWeights;
            pinned = new bool[positions.Length];
            adjacent = new List<int>[positions.Length];
            if (mesh.subMeshCount != 1 || colors.Length != positions.Length ||
                skin && (expressions.Length != positions.Length || weights.Length != positions.Length))
                throw new InvalidOperationException($"{mesh.name} 的材质槽、顶点色、表情或骨骼数据已改变");
            var vertices = new Dictionary<Vector3, int>();
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                if (colors[triangles[i]].a == 0) continue;
                bool face = skin && (colors[triangles[i]].b | colors[triangles[i + 1]].b | colors[triangles[i + 2]].b) != 0;
                for (int j = i; j < i + 3; j++)
                {
                    int v = triangles[j];
                    if (!vertices.TryGetValue(positions[v], out int id))
                    {
                        vertices.Add(positions[v], id = v);
                        adjacent[id] = new List<int>(8);
                    }
                    else if (normals[v] != normals[id] || !colors[v].Equals(colors[id]) ||
                             skin && (!weights[v].Equals(weights[id]) || face && expressions[v] != expressions[id]))
                        throw new InvalidOperationException($"{mesh.name} 存在不能直接焊接的硬边或表情接缝");
                    pinned[id] |= face || skin && positions[id].z > mesh.bounds.max.z - 0.01f;
                    faces.Add(id);
                }
            }
        }
        #endregion

        #region 端点折叠
        /// <summary>每轮优先折叠平坦处的短边，相邻三角形只改一次，始终使用原始端点的完整蒙皮。</summary>
        public void Reduce(int target)
        {
            var edges = new List<(float cost, int from, int to)>();
            var touched = new bool[positions.Length];
            while (faces.Count > target * 3)
            {
                edges.Clear();
                Array.Clear(touched, 0, touched.Length);
                foreach (var list in adjacent) list?.Clear();
                for (int i = 0; i < faces.Count; i += 3)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        int a = faces[i + j], b = faces[i + (j + 1) % 3];
                        adjacent[a].Add(i);
                        if (pinned[a]) continue;
                        float bend = (normals[a] - normals[b]).sqrMagnitude;
                        float cost = (positions[a] - positions[b]).sqrMagnitude * (0.08f + bend);
                        if (skin && weights[a].boneIndex0 != weights[b].boneIndex0) cost *= 3;
                        edges.Add((cost, a, b));
                    }
                }
                edges.Sort();
                int remaining = faces.Count / 3;
                foreach (var (_, from, to) in edges)
                {
                    if (remaining <= target) break;
                    if (touched[from] || touched[to] || !CanCollapse(from, to)) continue;
                    foreach (int i in adjacent[from])
                        for (int j = i; j < i + 3; j++)
                        {
                            touched[faces[j]] = true;
                            if (faces[j] == from) faces[j] = to;
                        }
                    remaining -= 2;
                }
                if (remaining == faces.Count / 3) break;
                int write = 0;
                for (int i = 0; i < faces.Count; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                    if (a == b || a == c || b == c) continue;
                    faces[write++] = a;
                    faces[write++] = b;
                    faces[write++] = c;
                }
                faces.RemoveRange(write, faces.Count - write);
            }
        }

        /// <summary>只允许闭合曲面上的普通边，防止翻面、跨孔焊接和细长退化面。</summary>
        private bool CanCollapse(int from, int to)
        {
            int shared = 0;
            foreach (int i in adjacent[from])
            {
                int j = faces[i] == from ? 0 : faces[i + 1] == from ? 1 : 2;
                int b = faces[i + (j + 1) % 3], c = faces[i + (j + 2) % 3];
                if (b == to || c == to)
                {
                    shared++;
                    continue;
                }
                var edge = positions[c] - positions[b];
                var oldNormal = Vector3.Cross(edge, positions[from] - positions[b]);
                var newNormal = Vector3.Cross(edge, positions[to] - positions[b]);
                if (Vector3.Dot(oldNormal, newNormal) < 0.15f * oldNormal.sqrMagnitude) return false;
                foreach (int k in adjacent[to])
                    if (faces[k] == b || faces[k + 1] == b || faces[k + 2] == b)
                    {
                        if (!SharesFace(from, to, b)) return false;
                        break;
                    }
            }
            return shared == 2;
        }

        /// <summary>校验两个端点的公共邻居确实位于即将移除的两个面之一。</summary>
        private bool SharesFace(int from, int to, int other)
        {
            foreach (int i in adjacent[from])
                if ((faces[i] == to || faces[i + 1] == to || faces[i + 2] == to) &&
                    (faces[i] == other || faces[i + 1] == other || faces[i + 2] == other)) return true;
            return false;
        }
        #endregion

        #region 输出
        /// <summary>压紧顶点并复制身体反壳。头发无表情、蒙皮和反壳，省去这些通道。</summary>
        public Mesh Build(string name)
        {
            var ids = new Dictionary<int, int>();
            foreach (int id in faces) ids.TryAdd(id, ids.Count);
            int layers = skin ? 2 : 1;
            int count = ids.Count * layers;
            var vertices = new Vector3[count];
            var lighting = new Vector3[count];
            var shape = new Color32[count];
            var uv = skin ? new Vector2[count] : null;
            var bones = skin ? new BoneWeight[count] : null;
            var triangles = new int[faces.Count * layers];
            foreach (var pair in ids)
            {
                int v = pair.Key, i = pair.Value;
                vertices[i] = positions[v];
                lighting[i] = normals[v];
                shape[i] = colors[v];
                if (!skin) continue;
                int shell = i + ids.Count;
                vertices[shell] = vertices[i];
                lighting[shell] = -lighting[i];
                shape[shell] = shape[i];
                shape[shell].a = 0;
                bones[shell] = bones[i] = weights[v];
                uv[shell] = uv[i] = expressions[v];
            }
            for (int i = 0; i < faces.Count; i++)
            {
                triangles[i] = ids[faces[i]];
                if (skin) triangles[triangles.Length - 1 - i] = triangles[i] + ids.Count;
            }
            var result = new Mesh { name = name, vertices = vertices, normals = lighting, colors32 = shape };
            if (skin)
            {
                result.uv2 = uv;
                result.bindposes = source.bindposes;
                result.boneWeights = bones;
            }
            result.triangles = triangles;
            result.bounds = source.bounds;
            return result;
        }
        #endregion
    }
}
