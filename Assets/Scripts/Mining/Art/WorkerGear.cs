using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>工人的职业帽和手持道具。由顶点色选择色材，保留 Worker 的棚拍光与墨线。</summary>
internal static class WorkerGear
{
    #region 模型缓存
    internal enum Kind { Pick, Glove, Ore, Rope, Helmet, Cap }

    private const int Metal = 0, Leather = 1, Trim = 2;
    private const int Crown = 0, Band = 1, Badge = 2;
    private const float OutlineWidth = 0.013f;
    internal const int ToolTiers = 5;
    internal const int IconSize = 64;
    private static readonly Mesh[,] Models = new Mesh[(int)Kind.Cap + 1, ToolTiers];
    private static readonly Material[][] Palettes = new Material[ToolTiers][];
    private static Material[] helmet, cap;
    private static readonly Color32 LeatherColor = new(130, 69, 42, 255);
    private static readonly Color32 TrimColor = new(255, 217, 115, 255);
    private static readonly Color32[] Colors = new Color32[ToolTiers]
    {
        new(132, 155, 185, 255), new(242, 126, 65, 255), new(255, 196, 44, 255),
        new(41, 222, 155, 255), new(184, 105, 255, 255)
    };

    private static int users;
    private static bool singleSlot;
    private static MaterialPropertyBlock instanceProperties;

    /// <summary>首位工人绑定时选择装备绘制方式。实例化模板只用作开关，源材质始终只读。</summary>
    internal static void Retain(Material skin)
    {
        if (++users != 1) return;
        Shader shader = LoadResourcesUtil.SyncLoadData<Shader>("MineGear");
        singleSlot = shader && shader.isSupported;
        Color32 navy = new(28, 45, 74, 255), enamel = new(255, 251, 204, 255), teal = new(35, 173, 201, 255);
        if (!singleSlot)
        {
            Material grip = Tint(skin, LeatherColor, 0.01f), detail = Tint(skin, TrimColor, 0.085f);
            for (int i = 0; i < Colors.Length; ++i)
                Palettes[i] = new[] { Tint(skin, Colors[i], 0.08f), grip, detail };
            helmet = new[] { Palettes[2][Metal], Tint(skin, navy, 0.025f), Tint(skin, enamel, 0.09f) };
            cap = new[] { Tint(skin, teal, 0.015f), helmet[Band], helmet[Badge] };
            return;
        }

        Material template = LoadResourcesUtil.SyncLoadData<Material>("MineGearInstanced");
        if (template && template.shader == shader && template.enableInstancing && SystemInfo.supportsInstancing)
        {
            // 仅实例化组使用属性块，让该组退出 SRP Batcher。属性必须在着色器的实例缓冲区中声明。
            instanceProperties = new MaterialPropertyBlock();
            instanceProperties.SetFloat("_GearOutlineScale", 1f);
        }

        Color ink = skin.GetColor("_InkColor");
        for (int i = 0; i < Colors.Length; ++i)
            Palettes[i] = Palette(shader, ink, Paint(Colors[i], 0.08f), Paint(LeatherColor, 0.01f), Paint(TrimColor, 0.085f));
        helmet = Palette(shader, ink, Paint(Colors[2], 0.08f), Paint(navy, 0.025f), Paint(enamel, 0.09f));
        cap = Palette(shader, ink, Paint(teal, 0.015f), Paint(navy, 0.025f), Paint(enamel, 0.09f));
    }

    /// <summary>不透明装备使用颜色的透明通道存放光泽系数，RGB 仍按材质颜色的规则转换色彩空间。</summary>
    private static Color Paint(Color32 tint, float sheen)
    {
        Color color = tint;
        color.a = sheen;
        return color;
    }

    /// <summary>每个工具等级和职业帽各用一份共享材质，由三个顶点色通道选取对应的颜色与光泽。</summary>
    private static Material[] Palette(Shader shader, Color ink, Color metal, Color leather, Color trim)
    {
        Material material = new(shader)
        {
            hideFlags = HideFlags.HideAndDontSave,
            enableInstancing = instanceProperties != null
        };
        material.SetColor("_Metal", metal);
        material.SetColor("_Leather", leather);
        material.SetColor("_Trim", trim);
        material.SetColor("_InkColor", ink);
        material.SetFloat("_OutlineWidth", OutlineWidth);
        return new[] { material };
    }

    /// <summary>装备着色器不可用时，从角色材质创建三槽回退所需的单色色材。</summary>
    private static Material Tint(Material skin, Color32 color, float sheen)
    {
        Material material = new(skin) { hideFlags = HideFlags.HideAndDontSave };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_OutlineWidth", OutlineWidth);
        material.SetFloat("_Sheen", sheen);
        return material;
    }

    /// <summary>最后一位工人离场后集中释放程序化网格及材质。</summary>
    internal static void Release()
    {
        if (--users != 0) return;
        Dispose(cap[Crown]);
        if (singleSlot) Dispose(helmet[Crown]);
        else
        {
            // 三槽时帽壳复用金色工具材质，帽带、帽章和工具辅色各只释放一次。
            Dispose(cap[Band]);
            Dispose(cap[Badge]);
            Dispose(Palettes[0][Leather]);
            Dispose(Palettes[0][Trim]);
        }
        helmet = cap = null;
        instanceProperties = null;
        singleSlot = false;
        for (int i = 0; i < Colors.Length; ++i)
        {
            Dispose(Palettes[i][Metal]);
            Palettes[i] = null;
            for (int type = 0; type < Models.GetLength(0); ++type)
            {
                Dispose(Models[type, i]);
                Models[type, i] = null;
            }
        }
    }

    /// <summary>编辑态预览结束时立即回收临时资源。</summary>
    private static void Dispose(Object item)
    {
        if (!item) return;
        if (Application.isPlaying) Object.Destroy(item);
        else Object.DestroyImmediate(item);
    }

    /// <summary>仅矿镐和手套按等级建模，同职业的帽子和同类矿块共用网格。</summary>
    internal static Transform Equip(Transform parent, Transform item, Kind kind, int tier = 1)
    {
        MeshRenderer renderer;
        if (!item)
        {
            item = new GameObject($"{kind}", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            item.SetParent(parent, false);
            item.gameObject.layer = parent.gameObject.layer;
            renderer = item.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (instanceProperties != null) renderer.SetPropertyBlock(instanceProperties);
        }
        else renderer = item.GetComponent<MeshRenderer>();

        int index = tier - 1;
        ref Mesh mesh = ref Models[(int)kind, kind is Kind.Pick or Kind.Glove ? index : 0];
        if (!mesh)
        {
            Builder builder = new();
            switch (kind)
            {
                case Kind.Pick: builder.Pick(tier); break;
                case Kind.Glove: builder.Glove(tier); break;
                case Kind.Ore: builder.Ore(); break;
                case Kind.Rope: builder.Rope(); break;
                case Kind.Helmet: builder.Helmet(); break;
                case Kind.Cap: builder.Cap(); break;
            }
            mesh = builder.Finish($"{kind} {tier}");
        }
        MeshFilter filter = item.GetComponent<MeshFilter>();
        if (filter.sharedMesh != mesh) filter.sharedMesh = mesh;
        Material[] palette = kind switch
        {
            Kind.Helmet => helmet,
            Kind.Cap => cap,
            _ => Palettes[index]
        };
        if (renderer.sharedMaterial != palette[0])
        {
            if (singleSlot) renderer.sharedMaterial = palette[0];
            else renderer.sharedMaterials = palette;
        }
        return item;
    }

    /// <summary>复用佩戴工具的造型和分色，不依赖已出场工人、共享材质或摄像机。</summary>
    internal static Color32[] ToolPixels(bool porter, int level)
    {
        var builder = new Builder(preview: true);
        if (porter) builder.Glove(level);
        else builder.Pick(level);
        return builder.DrawIcon(porter, Colors[level - 1]);
    }
    #endregion

    /// <summary>以不同截面的切角环构造连续曲面，每个道具合并为一个网格。</summary>
    private sealed class Builder
    {
        #region 装备造型
        /// <summary>以 Head 为原点的矿工安全帽，带弧形帽脊、深色灯带和朝向负 Z 的头灯。</summary>
        internal void Helmet()
        {
            Loft(Crown, Vector3.zero, Quaternion.identity, 1, 12,
                new(0, 0.41f, 0.502f), new(0, 0.53f, 0.48f), new(0, 0.65f, 0.414f),
                new(0, 0.746f, 0.3f), new(0, 0.795f, 0.18f), new(0, 0.81f, 0.08f));
            Loft(Crown, Vector3.zero, 0, 6.5f, new(0, 0.55f, 0.074f), new(0, 0.71f, 0.059f),
                new(0, 0.83f, 0.032f), new(0, 0.845f, 0.019f));
            Loft(Crown, new Vector3(0, 0, -0.028f), Quaternion.identity, 1.03f, 12,
                new(0, 0.39f, 0.53f), new(0, 0.407f, 0.559f), new(0, 0.445f, 0.535f));
            Loft(Band, Vector3.zero, Quaternion.identity, 1, 12, new(0, 0.448f, 0.512f), new(0, 0.516f, 0.497f));
            Vector3 lamp = new(0, 0.56f, -0.418f);
            Quaternion forward = Quaternion.AngleAxis(-90, Vector3.right);
            Loft(Band, lamp, forward, 1, 8, new(0, -0.08f, 0.139f), new(0, 0.093f, 0.155f), new(0, 0.13f, 0.135f));
            Loft(Badge, lamp, forward, 1, 8, new(0, 0.128f, 0.108f), new(0, 0.15f, 0.101f), new(0, 0.174f, 0.074f));
        }

        /// <summary>搬运工的青蓝布帽，前伸深色帽檐，帽顶与帽章采用亮色点缀。</summary>
        internal void Cap()
        {
            Loft(Crown, Vector3.zero, Quaternion.identity, 1, 12,
                new(0, 0.414f, 0.496f), new(0, 0.52f, 0.472f), new(0, 0.673f, 0.379f),
                new(0, 0.757f, 0.259f), new(0, 0.785f, 0.071f));
            Loft(Band, Vector3.zero, Quaternion.identity, 1, 12, new(0, 0.39f, 0.506f), new(0, 0.46f, 0.497f));
            Loft(Band, new Vector3(0, 0.43f, -0.415f), Quaternion.AngleAxis(-11, Vector3.right), 0.75f, 12,
                new(0, -0.043f, 0.374f), new(0, -0.018f, 0.41f), new(0, 0.027f, 0.384f));
            Rod(Badge, 0, 0.776f, 0.836f, 0.083f);
            Loft(Badge, new Vector3(0, 0.595f, -0.431f), Quaternion.AngleAxis(-58, Vector3.right), 1, 4,
                new(0, -0.029f, 0.112f), new(0, 0.032f, 0.107f));
        }

        /// <summary>木柄钢镐、铜锄镐、金月镐、翡翠分叉镐和紫晶冠镐。镐喙向局部正 X。</summary>
        internal void Pick(int tier)
        {
            Rod(Leather, 0, -0.205f, 0.72f, 0.052f);
            Rod(tier >= 3 ? Trim : Metal, 0, -0.24f, -0.17f, 0.074f);
            Rod(Metal, 0, 0.49f, 0.63f, 0.076f);
            Vector3 eye = new(0, 0.66f, 0);
            switch (tier)
            {
                case 1:
                    Loft(Metal, eye, -90, 0.95f, new(0.16f, -0.35f, 0.01f), new(0.032f, -0.19f, 0.067f),
                        new(0, 0, 0.084f), new(0.032f, 0.2f, 0.067f), new(0.16f, 0.36f, 0.01f));
                    break;
                case 2:
                    Loft(Metal, eye, -90, 1.05f, new(0.05f, -0.33f, 0.145f), new(0, -0.18f, 0.067f),
                        new(0, 0, 0.097f), new(0.04f, 0.23f, 0.072f), new(0.16f, 0.39f, 0.01f));
                    Rod(Trim, 0, 0.45f, 0.51f, 0.08f);
                    break;
                case 3:
                    Loft(Metal, eye, -90, 0.8f, new(0.2f, -0.42f, 0.012f), new(0.015f, -0.29f, 0.098f),
                        new(-0.054f, 0, 0.137f), new(0.015f, 0.29f, 0.098f), new(0.2f, 0.42f, 0.012f));
                    Rod(Trim, 0, 0.6f, 0.85f, 0.109f);
                    break;
                case 4:
                    Loft(Metal, eye, -90, 0.85f, new(-0.11f, -0.41f, 0.008f), new(0, -0.19f, 0.087f),
                        new(0, 0, 0.106f), new(-0.018f, 0.26f, 0.125f), new(0.17f, 0.43f, 0.008f));
                    Loft(Metal, eye, 116, 0.88f, new(0, 0, 0.075f), new(0, 0.2f, 0.09f), new(0, 0.4f, 0.01f));
                    Rod(Trim, 0, 0.51f, 0.79f, 0.114f);
                    break;
                case 5:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Loft(Metal, eye, -90 * side, 0.85f, new(0, 0, 0.122f), new(-0.018f * side, 0.24f, 0.138f),
                            new(0.164f * side, 0.475f, 0.012f));
                        Loft(Trim, eye, -53 * side, 0.9f, new(0, 0, 0.064f), new(0, 0.29f, 0.012f));
                    }
                    Loft(Metal, eye, 0, 1, new(0, 0, 0.14f), new(0, 0.13f, 0.105f), new(0, 0.32f, 0.009f));
                    Rod(Trim, 0, 0.46f, 0.59f, 0.106f);
                    break;
            }
            // 贯穿镐头的铆钉。
            Rod(Trim, 0, 0.62f, 0.70f, 0.055f, 2.75f);
        }

        /// <summary>皮手套、翻边铜手套、金属护指、宝石护腕与水晶重甲手套。</summary>
        internal void Glove(int tier)
        {
            Loft(tier <= 2 ? Leather : Metal, Vector3.zero, 0, 1,
                new(0, -0.11f, 0.134f), new(0, 0.02f, 0.151f), new(0, 0.107f, 0.113f));
            Loft(Leather, new Vector3(-0.096f, 0, 0.042f), 32, 1,
                new(0, -0.055f, 0.06f), new(0, 0.05f, 0.069f), new(0, 0.11f, 0.042f));
            for (int i = -1; i <= 1; ++i)
                Rod(tier >= 3 ? Trim : Leather, i * 0.086f, 0.051f, i == 0 ? 0.157f : 0.14f, 0.057f, 1.74f);

            Rod(Metal, 0, -0.147f, -0.08f, 0.146f);
            switch (tier)
            {
                case 1:
                    Rod(Trim, 0, -0.142f, -0.112f, 0.153f);
                    break;
                case 2:
                    Loft(Metal, Vector3.zero, 0, 1, new(0, -0.176f, 0.181f), new(0, -0.07f, 0.14f));
                    Rod(Trim, 0, -0.183f, -0.15f, 0.185f);
                    break;
                case 3:
                    Rod(Leather, 0, -0.19f, -0.106f, 0.158f);
                    Rod(Trim, 0, -0.2f, -0.16f, 0.167f);
                    break;
                case 4:
                    Rod(Trim, 0, -0.215f, -0.083f, 0.16f);
                    Loft(Metal, new Vector3(0.134f, -0.047f, 0), -90, 1,
                        new(0, -0.03f, 0.119f), new(0, 0.042f, 0.096f), new(0, 0.107f, 0.03f));
                    break;
                case 5:
                    Rod(Trim, 0, -0.24f, -0.079f, 0.177f);
                    for (int i = -1; i <= 1; ++i)
                        Loft(Metal, new Vector3(0.122f, -0.085f, 0.091f * i), -145 + 9 * i, 0.72f,
                            new(0, 0, 0.088f), new(0, 0.087f, 0.079f), new(0, 0.21f, 0.011f));
                    break;
            }
        }

        /// <summary>一端是握柄，另一端是固定在屏幕边缘的带箍楔扣。</summary>
        internal void Rope()
        {
            Rod(Leather, 0, 0, 0.945f, 0.029f);
            Rod(Trim, 0, 0.033f, 0.092f, 0.064f);
            Rod(Metal, 0, 0.898f, 1, 0.09f);
            Rod(Trim, 0, 0.893f, 0.946f, 0.108f);
        }

        /// <summary>双手夹住的原石及两枚不同角度的晶芽。</summary>
        internal void Ore()
        {
            Loft(Leather, Vector3.zero, 0, 1, new(0, -0.219f, 0.132f), new(0, -0.076f, 0.25f),
                new(0, 0.064f, 0.219f), new(0, 0.133f, 0.132f));
            Loft(Metal, Vector3.zero, 17, 1, new(0, -0.06f, 0.191f), new(0, 0.167f, 0.167f), new(0, 0.294f, 0.029f));
            Loft(Metal, new Vector3(0, 0, -0.071f), -33, 1, new(0, 0, 0.127f), new(0, 0.24f, 0.045f));
            Rod(Trim, 0.128f, -0.117f, -0.039f, 0.062f, 3.75f);
        }
        #endregion

        #region 网格构造
        private readonly List<Vector3> vertices = new();
        private readonly List<Color32> masks = new();
        private readonly List<int>[] indices;
        private readonly bool preview;

        /// <summary>图标保留三色顶点掩码，跳过只在场景着色器中使用的反向描边壳。</summary>
        internal Builder(bool preview = false)
        {
            this.preview = preview;
            indices = preview || singleSlot ? new List<int>[] { new() } : new List<int>[] { new(), new(), new() };
        }

        /// <summary>生成两端切角的杆件或箍带。</summary>
        private void Rod(int slot, float x, float y0, float y1, float radius, float depth = 1)
        {
            float bevel = Mathf.Min(radius * 0.28f, (y1 - y0) * 0.22f);
            Loft(slot, new Vector3(x, 0, 0), 0, depth, new(0, y0, radius - bevel), new(0, y0 + bevel, radius),
                new(0, y1 - bevel, radius), new(0, y1, radius - bevel));
        }

        /// <summary>六边形最深处位于 60°，补偿该处深度以保留原工具的握点、宽度与厚度。</summary>
        private void Loft(int slot, Vector3 origin, float angle, float depth, params Vector3[] rings)
        {
            const float depthScale = 1.15470054f; // 1 / sin(60°)
            Loft(slot, origin, Quaternion.AngleAxis(angle, Vector3.forward), depth * depthScale, 6, rings);
        }

        /// <summary>各截面给出横向偏移、轴向距离、半径。界面投影与场景网格共用表层，只有场景需要反向壳。</summary>
        private void Loft(int slot, Vector3 origin, Quaternion rotation, float depth, int sides, params Vector3[] rings)
        {
            // Worker 回退路径的绿、蓝通道表示体宽和面部，不能直接写入装备分色。
            Color32 mask = (indices.Length == 1 ? slot : Metal) switch
            {
                Leather => new Color32(0, 255, 0, 255),
                Trim => new Color32(0, 0, 255, 255),
                _ => new Color32(255, 0, 0, 255)
            };
            int first = vertices.Count;
            foreach (Vector3 ring in rings)
            {
                for (int i = 0; i < sides; ++i)
                {
                    float a = Mathf.PI * 2 * i / sides;
                    Vector3 point = new(ring.x + ring.z * Mathf.Cos(a), ring.y, ring.z * depth * Mathf.Sin(a));
                    vertices.Add(origin + rotation * point);
                    masks.Add(mask);
                }
            }

            int count = vertices.Count - first;
            int last = first + count - sides;
            List<int> triangles = indices[indices.Length == 1 ? 0 : slot];
            int start = triangles.Count;
            for (int r = first; r < last; r += sides)
            {
                for (int i = 0; i < sides; ++i)
                {
                    int a = r + i;
                    int b = r + (i + 1) % sides;
                    Triangle(triangles, a, a + sides, b + sides);
                    Triangle(triangles, a, b + sides, b);
                }
            }
            for (int i = 1; i < sides - 1; ++i)
            {
                Triangle(triangles, first, first + i, first + i + 1);
                Triangle(triangles, last, last + i + 1, last + i);
            }
            if (preview) return;
            for (int i = 0; i < count; ++i)
            {
                vertices.Add(vertices[first + i]);
                masks.Add(default);
            }
            int end = triangles.Count;
            for (int i = start; i < end; i += 3)
                Triangle(triangles, triangles[i] + count, triangles[i + 2] + count, triangles[i + 1] + count);
        }

        /// <summary>追加一个绕序确定的三角面。</summary>
        private static void Triangle(List<int> target, int a, int b, int c)
        {
            target.Add(a);
            target.Add(b);
            target.Add(c);
        }

        /// <summary>正常路径只提交一个子网格，回退时按三种色材分别提交。上传后释放 CPU 端副本。</summary>
        internal Mesh Finish(string name)
        {
            Mesh mesh = new() { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetColors(masks);
            mesh.subMeshCount = indices.Length;
            for (int i = 0; i < indices.Length; ++i)
                mesh.SetTriangles(indices[i], i, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
        #endregion

        #region 工具图标
        /// <summary>正交投影真实工具网格，按外接矩形等比居中，给深色轮廓和透明边距各留两个像素。</summary>
        internal Color32[] DrawIcon(bool porter, Color32 metal)
        {
            Quaternion view = Quaternion.AngleAxis(porter ? -16 : -45, Vector3.forward) *
                (porter ? Quaternion.Euler(28, -44, 0) : Quaternion.Euler(15, 13, 0));
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < vertices.Count; ++i)
            {
                Vector3 p = view * vertices[i];
                vertices[i] = p;
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            float scale = (IconSize - 8f) / Mathf.Max(max.x - min.x, max.y - min.y);
            Vector3 offset = Vector3.one * ((IconSize - 1) * 0.5f) - (min + max) * (0.5f * scale);
            for (int i = 0; i < vertices.Count; ++i) vertices[i] = vertices[i] * scale + offset;

            var pixels = new Color32[IconSize * IconSize];
            var depth = new float[pixels.Length];
            System.Array.Fill(depth, float.NegativeInfinity);
            var faces = indices[0];
            for (int i = 0; i < faces.Count; i += 3)
            {
                int first = faces[i];
                var mask = masks[first];
                Color32 tint = mask.g != 0 ? LeatherColor : mask.b != 0 ? TrimColor : metal;
                DrawFace(vertices[first], vertices[faces[i + 1]], vertices[faces[i + 2]], tint, pixels, depth);
            }
            // 按深度覆盖范围向外扩一圈，避免细长的镐柄和镐尖在深色面板上消失。
            var ink = new Color32(18, 19, 34, 255);
            for (int y = 2; y < IconSize - 2; ++y)
            for (int x = 2; x < IconSize - 2; ++x)
            {
                int p = y * IconSize + x;
                if (float.IsNegativeInfinity(depth[p])) continue;
                for (int dy = -2; dy <= 2; ++dy)
                for (int dx = -2; dx <= 2; ++dx)
                {
                    int q = p + dy * IconSize + dx;
                    if (dx * dx + dy * dy <= 4 && pixels[q].a == 0) pixels[q] = ink;
                }
            }
            return pixels;
        }

        /// <summary>剔除背面，按三角形法线取侧上方棚拍光。重心坐标插值深度，保留遮挡关系。</summary>
        private static void DrawFace(Vector3 a, Vector3 b, Vector3 c, Color32 tint, Color32[] pixels, float[] depth)
        {
            Vector3 ab = b - a, ac = c - a;
            Vector3 cross = Vector3.Cross(ab, ac);
            if (cross.z <= 0.0001f) return;
            Vector3 n = cross.normalized;
            float light = Mathf.Clamp01(Vector3.Dot(n, new Vector3(-0.423f, 0.739f, 0.524f)));
            float shine = Mathf.Pow(Mathf.Max(0, Vector3.Dot(n, new Vector3(-0.32f, 0.63f, 0.707f))), 12f);
            Color color = (Color)tint * (0.68f + 0.50f * light) + Color.white * (shine * 0.27f);
            color.a = 1f;
            Color32 pixel = color;
            Vector3 min = Vector3.Min(a, Vector3.Min(b, c)), max = Vector3.Max(a, Vector3.Max(b, c));
            for (int y = Mathf.CeilToInt(min.y); y <= max.y; ++y)
            for (int x = Mathf.CeilToInt(min.x); x <= max.x; ++x)
            {
                float u = ((x - a.x) * ac.y - (y - a.y) * ac.x) / cross.z;
                float v = ((y - a.y) * ab.x - (x - a.x) * ab.y) / cross.z;
                if (u < 0 || v < 0 || u + v > 1f) continue;
                int p = y * IconSize + x;
                float z = a.z + u * ab.z + v * ac.z;
                if (z <= depth[p]) continue;
                depth[p] = z;
                pixels[p] = pixel;
            }
        }
        #endregion
    }
}
