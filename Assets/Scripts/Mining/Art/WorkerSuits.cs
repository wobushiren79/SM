using UnityEngine;
using UnityEngine.Rendering;

/// <summary>服装与帽子共用三色网格、材质和图标投影。每名工人仅在首次穿衣时创建一件蒙皮模型。</summary>
internal static partial class WorkerGear
{
    #region 服装款式与挂载
    private const int Cloth = 0, Lining = 1, Ornament = 2;

    // 零号只用于换回初始装束的按钮和派送。其余按成长表 1901～1917 排列。
    private static readonly Wearable[] Suits = new Wearable[MineGame.SuitCount + 1]
    {
        new("Hanger", 0xB76B3C, 0xFFD88A, 0x537797, b => b.Hanger()),
        new("BunnyDress", 0xFFF1E5, 0xFF83B2, 0xE82E68, b => b.BunnyDress()),
        new("TabbySuit", 0xFF9E43, 0xFFF1CF, 0xAD4935, b => b.TabbySuit()),
        new("FrogCape", 0x80E96C, 0xFFF8D1, 0xFF78AF, b => b.FrogCape()),
        new("ShroomSkirt", 0xF13254, 0xFFF0D1, 0x39C488, b => b.ShroomSkirt()),
        new("ChickShell", 0xFFD045, 0xFFFBE5, 0xF47D26, b => b.ChickShell()),
        new("WhaleSuit", 0x33DBD1, 0xEDFFFF, 0xFFBD2B, b => b.WhaleSuit()),
        new("LambCoat", 0xFFF0E5, 0xFFAB31, 0xF56591, b => b.LambCoat()),
        new("StarRobe", 0x713ECD, 0x27204D, 0xFFDD45, b => b.StarRobe()),
        new("RubyArmor", 0xD22046, 0xDBEEFF, 0xFFB62E, b => b.RubyArmor(), 0.08f),
        new("HoneyCourt", 0x932253, 0xFFB92A, 0x55FFE0, b => b.HoneyCourt(), 0.04f),
        new("PuppyFlight", 0xAB532D, 0xFFF2D5, 0x24DACA, b => b.PuppyFlight(), 0.05f),
        new("BambooVest", 0xFFF8E8, 0x292938, 0x49CE75, b => b.BambooVest()),
        new("RedPandaShirt", 0xE56A32, 0xFFE9C5, 0x492A30, b => b.RedPandaShirt()),
        new("PenguinTux", 0x202F50, 0xFFFDF0, 0xFFAC32, b => b.PenguinTux()),
        new("SailorSeal", 0xE5F4FC, 0x536882, 0x258CE9, b => b.SailorSeal()),
        new("WebSuit", 0xF33D33, 0x2466E8, 0x211D24, b => b.WebSuit()),
        new("NightCape", 0x969498, 0x27262C, 0xFFDF56, b => b.NightCape())
    };

    /// <summary>正面略偏转，保留领口、袖口、前襟饰件和下摆的轮廓。</summary>
    internal static Color32[] SuitPixels(int style) => Suits[style].Pixels(Quaternion.Euler(-7, 168, 0));

    /// <summary>同款共用网格和材质，骨骼引用始终取自本人。换回初始装束时隐藏衣物。</summary>
    internal static SkinnedMeshRenderer EquipSuit(SkinnedMeshRenderer body, SkinnedMeshRenderer item, int style)
    {
        if (style == 0)
        {
            if (item) item.gameObject.SetActive(false);
            return item;
        }
        var suit = Suits[style];
        suit.Prepare(body);
        if (!item)
        {
            var part = new GameObject("Suit", typeof(SkinnedMeshRenderer));
            part.transform.SetParent(body.transform.parent, false);
            part.layer = body.gameObject.layer;
            item = part.GetComponent<SkinnedMeshRenderer>();
            item.shadowCastingMode = ShadowCastingMode.Off;
            item.receiveShadows = false;
            item.lightProbeUsage = LightProbeUsage.Off;
            item.reflectionProbeUsage = ReflectionProbeUsage.Off;
            item.quality = SkinQuality.Bone2;
            item.rootBone = body.rootBone;
            item.bones = body.bones;
        }
        item.sharedMesh = suit.Model;
        item.sharedMaterials = suit.Materials;
        item.localBounds = body.localBounds;
        item.gameObject.SetActive(true);
        return item;
    }
    #endregion

    private sealed partial class Builder
    {
        #region 剪裁与蒙皮
        private int leftSleeve, rightSleeve;
        private (string bone, int first, int end)[] limbBindings;

        /// <summary>衣身在髋骨和脊柱间过渡，袖管随上臂转动。连体服的手套、裤腿和鞋子各自跟随对应骨骼。</summary>
        private void BindSuit(Mesh mesh, SkinnedMeshRenderer body)
        {
            var bones = body.bones;
            int hips = System.Array.FindIndex(bones, b => b.name == "Hips");
            int spine = System.Array.FindIndex(bones, b => b.name == "Spine");
            int left = System.Array.FindIndex(bones, b => b.name == "UpperArm.L");
            int right = System.Array.FindIndex(bones, b => b.name == "UpperArm.R");
            var weights = new BoneWeight[vertices.Count];
            for (int i = 0; i < vertices.Count; ++i)
            {
                if (i >= leftSleeve)
                {
                    weights[i] = new BoneWeight { boneIndex0 = i < rightSleeve ? left : right, weight0 = 1f };
                    continue;
                }
                float t = Mathf.InverseLerp(0.52f, 0.87f, vertices[i].y);
                weights[i] = new BoneWeight
                {
                    boneIndex0 = t < 0.5f ? hips : spine, weight0 = Mathf.Max(t, 1f - t),
                    boneIndex1 = t < 0.5f ? spine : hips, weight1 = Mathf.Min(t, 1f - t)
                };
            }
            if (limbBindings != null)
            {
                foreach (var part in limbBindings)
                {
                    int bone = System.Array.FindIndex(bones, b => b.name == part.bone);
                    if (bone < 0) continue;
                    var weight = new BoneWeight { boneIndex0 = bone, weight0 = 1f };
                    for (int i = part.first; i < part.end; ++i) weights[i] = weight;
                }
            }
            // 服装按工人根坐标建模，原身体网格有单独的 FBX 轴向变换。
            var skin = body.transform;
            var toSkin = Matrix4x4.TRS(skin.localPosition, skin.localRotation, skin.localScale).inverse;
            var poses = body.sharedMesh.bindposes;
            for (int i = 0; i < poses.Length; ++i) poses[i] *= toSkin;
            mesh.bindposes = poses;
            mesh.boneWeights = weights;
        }

        /// <summary>按腰围、肩宽和衣长放样衣身，略向前包住工人圆腹。</summary>
        private void Coat(int slot, float hem, float width, float shoulder = 0.378f)
        {
            Loft(slot, new Vector3(0, 0, -0.02f), Quaternion.identity, 0.90f, 12,
                new(0, hem, width), new(0, 0.57f, 0.436f), new(0, 0.77f, 0.419f),
                new(0, 0.963f, shoulder), new(0, 1.07f, 0.287f));
        }

        /// <summary>在衣身外绕一圈撞色布边、腰封或护甲。</summary>
        private void Banding(int slot, float y, float width, float height, float taper = 0)
        {
            Loft(slot, new Vector3(0, y, -0.02f), Quaternion.identity, 0.91f, 12,
                new(0, 0, width), new(0, height, width + taper));
        }

        /// <summary>左右袖从肩关节向肘部延伸，包边、飞羽和胸鳍随同一根骨骼运动。每款最后调用。</summary>
        private void Sleeves(int cloth, int cuff, float length, float radius, float opening,
            System.Action<int> detail = null, bool puffed = false)
        {
            leftSleeve = vertices.Count;
            for (int side = 1; side >= -1; side -= 2)
            {
                if (side < 0) rightSleeve = vertices.Count;
                Vector3 shoulder = new(0.312f * side, 0.998f, -0.006f);
                var axis = Quaternion.AngleAxis(-144 * side, Vector3.forward);
                if (puffed)
                    Loft(cloth, shoulder, axis, 1, 10, new(0, -0.097f, 0.089f), new(0, -0.036f, radius * 0.85f),
                        new(0, 0.071f, radius), new(0, length - 0.066f, radius * 0.93f), new(0, length, opening));
                else
                    Loft(cloth, shoulder, axis, 1, 8, new(0, -0.089f, 0.092f), new(0, 0.042f, radius),
                        new(0, length, opening));
                Loft(cuff, shoulder, axis, 1, 8, new(0, length - 0.041f, opening + 0.016f),
                    new(0, length + 0.014f, opening + 0.012f));
                detail?.Invoke(side);
            }
        }

        /// <summary>宽腰、收口下摆的圆鼓连体衣，保留肩膀和腿部的动作空间。</summary>
        private void PlushBody(float width, float hem, float depth = 0.9f)
        {
            Loft(Cloth, new Vector3(0, 0, -0.02f), Quaternion.identity, depth, 12,
                new(0, hem, width * 0.68f), new(0, hem + 0.097f, width * 0.92f),
                new(0, 0.633f, width), new(0, 0.87f, width * 0.94f),
                new(0, 1.005f, 0.366f), new(0, 1.07f, 0.29f));
        }

        /// <summary>向前隆起的椭圆布贴。外缘压入衣身，用于白绒前襟、肚皮和肉垫。</summary>
        private void Applique(int slot, Vector3 center, float width, float height, float rise)
        {
            Loft(slot, center, Quaternion.AngleAxis(-90, Vector3.right), height / width, 12,
                new(0, -rise, width * 0.85f), new(0, 0, width), new(0, rise * 0.72f, width * 0.84f),
                new(0, rise, width * 0.49f));
        }

        /// <summary>沿五个截面收圆两端，制作绒球、软垫和花瓣。</summary>
        private void Bobble(int slot, Vector3 center, float x, float y, float z, float tilt = 0)
        {
            Loft(slot, center, Quaternion.AngleAxis(tilt, Vector3.forward), z / x, 8,
                new(0, -y, x * 0.25f), new(0, -y * 0.66f, x * 0.78f), new(0, 0, x),
                new(0, y * 0.66f, x * 0.78f), new(0, y, x * 0.25f));
        }

        /// <summary>向外鼓起的缎带双环和垂下的短带，结心突出在衣襟外。</summary>
        private void Ribbon(int slot, int knot, Vector3 center, float size)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Loft(slot, center, Quaternion.AngleAxis(-79 * side, Vector3.forward), 0.66f, 8,
                    new(0, 0, size * 0.16f), new(0, 0.52f * size, size * 0.51f),
                    new(0, 0.84f * size, size * 0.52f), new(0, size, size * 0.29f));
                Loft(slot, center + Vector3.forward * size * 0.1f, side * -148, 0.42f,
                    new(0, 0, size * 0.12f), new(0, 0.88f * size, size * 0.236f));
            }
            Bobble(knot, center + Vector3.back * size * 0.21f, size * 0.31f, size * 0.33f, size * 0.28f);
        }

        /// <summary>环绕躯干铺开一圈松软的羊毛或裙边，让背面也有起伏。</summary>
        private void FluffRing(int slot, float y, float radius, int count, float size, float height)
        {
            for (int i = 0; i < count; ++i)
            {
                float angle = 2f * Mathf.PI * i / count;
                Bobble(slot, new Vector3(radius * Mathf.Sin(angle), y, -0.02f - radius * 0.91f * Mathf.Cos(angle)),
                    size, height, size);
            }
        }

        /// <summary>正面朝负 Z 的棱形胸章，四边或八边决定轮廓。</summary>
        private void Brooch(int slot, float x, float y, float z, float radius, int sides = 4)
        {
            Loft(slot, new Vector3(x, y, z), Quaternion.AngleAxis(-90, Vector3.right), 1.16f, sides,
                new(0, -0.054f, radius), new(0, 0.024f, radius), new(0, 0.062f, radius * 0.56f));
        }

        #endregion

        #region 初始装束与商店服装
        /// <summary>空衣架表示卸下服装。金属钩由数段短杆围成开口弧。</summary>
        internal void Hanger()
        {
            for (int i = 0; i < 6; ++i)
            {
                float angle = 45 * i;
                var turn = Quaternion.AngleAxis(angle, Vector3.forward);
                Loft(Ornament, new Vector3(0, 0.97f, 0) + turn * Vector3.right * 0.103f, angle, 1,
                    new(0, -0.052f, 0.034f), new(0, 0.052f, 0.034f));
            }
            Rod(Ornament, 0, 0.761f, 0.89f, 0.035f);
            for (int side = -1; side <= 1; side += 2)
                Loft(Cloth, new Vector3(0, 0.79f, 0), -119 * side, 1,
                    new(0, -0.033f, 0.069f), new(0, 0.60f, 0.093f));
            Loft(Lining, new Vector3(0, 0.474f, 0), 90, 1,
                new(0, -0.53f, 0.045f), new(0, 0.53f, 0.045f));
        }

        /// <summary>奶糖兔裙。草莓色大领结、泡泡袖、层叠的奶油裙边和圆绒尾。</summary>
        internal void BunnyDress()
        {
            Coat(Cloth, 0.36f, 0.441f);
            FluffRing(Cloth, 0.326f, 0.429f, 12, 0.152f, 0.104f);
            Loft(Lining, new Vector3(0, 0, -0.02f), Quaternion.identity, 0.925f, 16,
                new(0, 0.355f, 0.529f), new(0, 0.422f, 0.572f), new(0, 0.532f, 0.546f),
                new(0, 0.646f, 0.444f), new(0, 0.675f, 0.41f));
            Banding(Ornament, 0.611f, 0.477f, 0.072f, -0.036f);
            for (int i = 0; i < 10; ++i)
            {
                var dot = Quaternion.AngleAxis(i * 36, Vector3.up) * new Vector3(0, 0.463f, -0.526f);
                Bobble(Cloth, dot + Vector3.back * 0.021f, 0.063f, 0.065f, 0.065f);
            }
            Ribbon(Ornament, Lining, new Vector3(0, 0.899f, -0.409f), 0.246f);
            Bobble(Cloth, new Vector3(-0.113f, 0.524f, 0.519f), 0.202f, 0.202f, 0.197f);
            Sleeves(Lining, Cloth, 0.215f, 0.216f, 0.146f, puffed: true);
        }

        /// <summary>蜜橘猫装。奶油围兜托起四趾肉垫，腰侧虎斑和卷尾同色。</summary>
        internal void TabbySuit()
        {
            PlushBody(0.48f, 0.337f);
            Applique(Lining, new Vector3(0, 0.663f, -0.36f), 0.315f, 0.298f, 0.151f);
            Banding(Lining, 0.935f, 0.438f, 0.093f, -0.064f);
            FluffRing(Lining, 0.954f, 0.326f, 9, 0.142f, 0.095f);
            for (int s = -1; s <= 1; s += 2)
            {
                Bobble(Ornament, new Vector3(0.064f * s, 0.593f, -0.509f), 0.092f, 0.076f, 0.044f, -16 * s);
                Bobble(Ornament, new Vector3(0.064f * s, 0.791f, -0.511f), 0.053f, 0.068f, 0.037f, -7 * s);
                Bobble(Ornament, new Vector3(0.174f * s, 0.724f, -0.495f), 0.047f, 0.061f, 0.036f, -29 * s);
                for (int row = 0; row < 2; ++row)
                    Bobble(Ornament, new Vector3(s * 0.41f, 0.53f + row * 0.189f, -0.008f),
                        0.087f, 0.054f, 0.281f, -18 * s);
            }
            Bobble(Ornament, new Vector3(0, 0.638f, -0.514f), 0.101f, 0.077f, 0.051f);
            TabbyTail();
            Sleeves(Cloth, Lining, 0.23f, 0.195f, 0.147f, puffed: true);
        }

        /// <summary>把各色尾节沿同一条卷曲弧线弯折，相邻截面相接，末端收成奶油白绒球。</summary>
        private void TabbyTail()
        {
            Vector3 center = new(-0.434f, 0.691f, 0.577f);
            var turn = Quaternion.AngleAxis(26, Vector3.up);
            var stem = new Vector3(0, 0.467f, 0.252f);
            var axis = center - Vector3.up * 0.303f - stem;
            Loft(Cloth, stem, Quaternion.FromToRotation(Vector3.up, axis), 1, 8,
                new(0, -0.031f, 0.107f), new(0, axis.magnitude, 0.119f));
            const int bands = 6;
            const float arc = 3.39f / bands;
            for (int band = 0; band < bands; ++band)
            {
                int slot = band == bands - 1 ? Lining : band % 2 == 0 ? Cloth : Ornament;
                int first = vertices.Count;
                Loft(slot, Vector3.zero, Quaternion.identity, 1f, 8,
                    new(0, -0.007f, 0.113f), new(0, 0.5f * arc, 0.116f), new(0, arc + 0.007f, 0.113f));
                for (int j = first; j < vertices.Count; ++j)
                {
                    var p = vertices[j];
                    float angle = band * arc + p.y;
                    float radius = 0.303f - 0.029f * angle - p.x;
                    vertices[j] = center + turn * new Vector3(-Mathf.Sin(angle) * radius, -Mathf.Cos(angle) * radius, p.z);
                }
            }
            const float tip = bands * arc;
            var offset = new Vector3(-Mathf.Sin(tip), -Mathf.Cos(tip), 0) * (0.303f - 0.029f * tip);
            Bobble(Lining, center + turn * offset, 0.122f, 0.122f, 0.123f);
        }

        /// <summary>荷叶蛙披风。圆荷叶领围住肩膀，侧面别一朵粉荷花，袖口垂着三枚圆蹼趾。</summary>
        internal void FrogCape()
        {
            PlushBody(0.482f, 0.326f);
            Applique(Lining, new Vector3(0, 0.606f, -0.359f), 0.357f, 0.248f, 0.138f);
            Banding(Cloth, 0.833f, 0.523f, 0.214f, -0.196f);
            FluffRing(Cloth, 0.841f, 0.405f, 10, 0.17f, 0.108f);
            var flower = new Vector3(-0.19f, 0.864f, -0.486f);
            for (int i = 0; i < 5; ++i)
            {
                float tilt = 72 * i + 13;
                var offset = Quaternion.AngleAxis(tilt, Vector3.forward) * Vector3.up * 0.112f;
                Bobble(Ornament, flower + offset, 0.087f, 0.103f, 0.069f, tilt);
            }
            Bobble(Lining, flower + Vector3.back * 0.057f, 0.082f, 0.082f, 0.052f);
            Sleeves(Cloth, Cloth, 0.215f, 0.184f, 0.151f, WebbedCuff);
        }

        /// <summary>让蹼趾随袖口运动，指尖向外侧呈扇形展开。</summary>
        private void WebbedCuff(int side)
        {
            for (int i = -1; i <= 1; ++i)
            {
                Vector3 tip = new((0.44f + i * 0.092f) * side, 0.741f + 0.044f * i, -0.118f);
                Bobble(Cloth, tip, 0.056f, 0.104f, 0.066f, (26 + i * 27) * side);
            }
        }

        /// <summary>莓果菇裙。层叠菌褶托起红伞，圆点沿裙摆错落分布，绿叶领下缀一颗小草莓。</summary>
        internal void ShroomSkirt()
        {
            Coat(Lining, 0.377f, 0.382f);
            FluffRing(Lining, 0.316f, 0.469f, 14, 0.146f, 0.093f);
            Loft(Cloth, new Vector3(0, 0, -0.021f), Quaternion.identity, 0.943f, 16,
                new(0, 0.343f, 0.546f), new(0, 0.371f, 0.617f), new(0, 0.443f, 0.646f),
                new(0, 0.565f, 0.583f), new(0, 0.664f, 0.495f), new(0, 0.709f, 0.408f));
            for (int i = 0; i < 12; ++i)
            {
                var turn = Quaternion.AngleAxis(i * 30 + 1, Vector3.up);
                bool large = i % 2 != 0;
                float radius = large ? 0.113f : 0.069f;
                var center = new Vector3(0, large ? 0.536f : 0.441f, large ? -0.565f : -0.599f);
                Loft(Lining, Vector3.back * 0.021f + turn * center, turn * Quaternion.AngleAxis(-62, Vector3.right), 1, 10,
                    new(0, -0.067f, radius), new(0, 0.038f, radius), new(0, 0.054f, radius * 0.72f));
            }
            Banding(Ornament, 0.944f, 0.398f, 0.101f, -0.057f);
            for (int s = -1; s <= 1; s += 2)
                Bobble(Ornament, new Vector3(0.156f * s, 0.947f, -0.38f), 0.092f, 0.186f, 0.081f, s * 68);
            Loft(Cloth, new Vector3(0, 0.812f, -0.446f), Quaternion.identity, 0.82f, 10,
                new(0, -0.149f, 0.026f), new(0, -0.047f, 0.118f), new(0, 0.059f, 0.154f), new(0, 0.116f, 0.104f));
            Bobble(Lining, new Vector3(-0.075f, 0.874f, -0.549f), 0.026f, 0.037f, 0.018f, -26);
            Sleeves(Cloth, Lining, 0.19f, 0.223f, 0.157f, puffed: true);
        }

        /// <summary>煎蛋鸡套装。裂开的蛋壳下摆、圆翅膀和斜挎的小煎蛋包。</summary>
        internal void ChickShell()
        {
            PlushBody(0.491f, 0.353f);
            Loft(Lining, new Vector3(0, 0, -0.02f), Quaternion.identity, 0.931f, 16,
                new(0, 0.299f, 0.277f), new(0, 0.33f, 0.381f), new(0, 0.394f, 0.455f), new(0, 0.51f, 0.514f));
            for (int i = 0; i < 10; ++i)
            {
                var turn = Quaternion.AngleAxis(18 + i * 36, Vector3.up);
                Loft(Lining, Vector3.back * 0.02f + turn * new Vector3(0, 0.465f, -0.445f), turn, 0.372f, 6,
                    new(0, 0, 0.179f), new(0, 0.046f, 0.18f), new(0.028f, i % 2 == 0 ? 0.148f : 0.197f, 0.018f));
            }
            for (int i = -1; i <= 1; ++i)
                Bobble(Cloth, new Vector3(0.108f * i, 0.593f, 0.476f), 0.092f, 0.206f, 0.111f, -i * 36);
            Loft(Ornament, new Vector3(0.012f, 0.793f, -0.02f), Quaternion.AngleAxis(-35, Vector3.forward), 0.904f, 16,
                new(0, -0.035f, 0.553f), new(0, 0.035f, 0.553f));
            var bag = new Vector3(0.139f, 0.721f, -0.463f);
            Applique(Ornament, bag, 0.21f, 0.186f, 0.078f);
            for (int i = 0; i < 6; ++i)
            {
                var offset = Quaternion.AngleAxis(i * 60 + 15, Vector3.forward) * Vector3.up * 0.083f;
                Bobble(Lining, bag + offset + Vector3.back * 0.067f, 0.105f, 0.086f, 0.033f);
            }
            Bobble(Cloth, bag + Vector3.back * 0.101f, 0.087f, 0.086f, 0.064f);
            Sleeves(Cloth, Cloth, 0.161f, 0.18f, 0.159f, ChickWing);
        }

        /// <summary>长短三枚圆飞羽从袖根伸出，末端稍微翘起。</summary>
        private void ChickWing(int side)
        {
            for (int i = 0; i < 3; ++i)
                Bobble(Cloth, new Vector3((0.504f + 0.039f * i) * side, 0.783f + 0.077f * i, -0.065f),
                    0.084f, 0.145f + 0.038f * i, 0.118f, (-123 + 23 * i) * side);
        }

        /// <summary>薄荷鲸装。白色水手领和小海星贴在胸前，胸鳍和分叉尾鳍采用圆头轮廓。</summary>
        internal void WhaleSuit()
        {
            PlushBody(0.498f, 0.337f, 0.941f);
            Loft(Lining, new Vector3(0, 0, -0.028f), Quaternion.identity, 0.946f, 16,
                new(0, 0.294f, 0.316f), new(0, 0.333f, 0.407f), new(0, 0.422f, 0.486f), new(0, 0.533f, 0.511f));
            Applique(Lining, new Vector3(0, 0.526f, -0.385f), 0.373f, 0.141f, 0.137f);
            for (int i = -1; i <= 1; ++i)
                Loft(Cloth, new Vector3(0.126f * i, 0.526f, -0.514f), -9 * i, 1,
                    new(0, -0.093f, 0.009f), new(0, 0.012f, 0.014f), new(0, 0.099f, 0.009f));
            for (int s = -1; s <= 1; s += 2)
            {
                Loft(Lining, new Vector3(0, 0.801f, -0.454f), Quaternion.Euler(26, 0, -52 * s), 0.51f, 6,
                    new(0, 0, 0.044f), new(0, 0.214f, 0.088f), new(0, 0.408f, 0.073f));
            }
            var star = new Vector3(0, 0.807f, -0.494f);
            for (int i = 0; i < 5; ++i)
                Loft(Ornament, star, i * 72 - 12, 0.69f, new(0, 0, 0.081f),
                    new(0, 0.094f, 0.06f), new(0, 0.168f, 0.024f));
            Bobble(Ornament, star, 0.088f, 0.088f, 0.062f);
            Loft(Cloth, new Vector3(0, 0.527f, 0.273f), Quaternion.AngleAxis(58, Vector3.right), 0.77f, 8,
                new(0, -0.033f, 0.222f), new(-0.136f, 0.281f, 0.143f), new(-0.311f, 0.596f, 0.084f));
            Vector3 tail = new(-0.31f, 0.83f, 0.769f);
            for (int s = -1; s <= 1; s += 2)
                Loft(Cloth, tail, Quaternion.Euler(0, 32, -54 * s), 0.58f, 8,
                    new(0, -0.048f, 0.065f), new(0, 0.156f, 0.136f), new(0, 0.277f, 0.132f),
                    new(-s * 0.028f, 0.388f, 0.07f), new(-s * 0.041f, 0.414f, 0.028f));
            Sleeves(Cloth, Cloth, 0.167f, 0.178f, 0.147f, Flipper);
        }

        /// <summary>从袖根向外下方展开扁平的胸鳍。</summary>
        private void Flipper(int side)
        {
            Loft(Cloth, new Vector3(0.389f * side, 0.937f, -0.083f), -124 * side, 0.61f,
                new(0, -0.045f, 0.108f), new(0, 0.148f, 0.151f), new(0, 0.303f, 0.111f),
                new(0.039f * side, 0.387f, 0.066f), new(0.041f * side, 0.409f, 0.028f));
        }

        /// <summary>云朵羊绒衣。层叠羊毛延伸到两袖，桃粉色缎带中央系着小金铃。</summary>
        internal void LambCoat()
        {
            PlushBody(0.447f, 0.317f);
            FluffRing(Cloth, 0.457f, 0.383f, 9, 0.183f, 0.174f);
            FluffRing(Cloth, 0.696f, 0.384f, 10, 0.172f, 0.169f);
            FluffRing(Cloth, 0.944f, 0.353f, 9, 0.149f, 0.145f);
            Bobble(Cloth, new Vector3(0, 0.485f, 0.542f), 0.147f, 0.156f, 0.141f);
            Banding(Ornament, 0.862f, 0.524f, 0.083f, 0.021f);
            Ribbon(Ornament, Lining, new Vector3(0, 0.869f, -0.504f), 0.207f);
            var bell = new Vector3(0, 0.688f, -0.563f);
            Bobble(Lining, bell, 0.127f, 0.129f, 0.118f);
            Loft(Lining, bell, Quaternion.identity, 0.94f, 10, new(0, -0.046f, 0.139f), new(0, -0.006f, 0.139f));
            Puff(Ornament, bell + new Vector3(0, -0.062f, -0.104f), 0.024f, 0.052f, 0.023f);
            Bobble(Cloth, bell + new Vector3(-0.04f, 0.061f, -0.096f), 0.031f, 0.024f, 0.019f);
            Sleeves(Cloth, Ornament, 0.252f, 0.226f, 0.157f, puffed: true);
        }

        /// <summary>星愿法袍，金边长摆、深紫披肩和五芒星胸针。</summary>
        internal void StarRobe()
        {
            Coat(Cloth, 0.266f, 0.494f);
            Banding(Ornament, 0.258f, 0.502f, 0.053f, -0.008f);
            Banding(Lining, 0.475f, 0.472f, 0.136f, -0.025f);
            Banding(Lining, 0.792f, 0.471f, 0.277f, -0.141f);
            for (int i = 0; i < 5; ++i)
                Loft(Ornament, new Vector3(0, 0.814f, -0.449f), 72 * i, 0.61f,
                    new(0, -0.04f, 0.086f), new(0, 0.192f, 0.012f));
            Sleeves(Cloth, Ornament, 0.264f, 0.146f, 0.209f);
        }

        /// <summary>绯红骑士甲，银白甲片叠在红色内衬上，宽肩甲与金框红宝石呼应。</summary>
        internal void RubyArmor()
        {
            Coat(Cloth, 0.363f, 0.429f);
            Banding(Ornament, 0.462f, 0.45f, 0.082f, 0.002f);
            Banding(Lining, 0.574f, 0.457f, 0.126f, -0.014f);
            Banding(Lining, 0.717f, 0.472f, 0.251f, -0.044f);
            Banding(Ornament, 0.951f, 0.437f, 0.07f, -0.06f);
            Brooch(Ornament, 0, 0.803f, -0.453f, 0.159f);
            Brooch(Cloth, 0, 0.803f, -0.503f, 0.09f);
            Sleeves(Cloth, Ornament, 0.135f, 0.221f, 0.231f);
        }

        /// <summary>蜂蜜礼服，金色镶边、长翻领和一排薄荷色宝石扣。</summary>
        internal void HoneyCourt()
        {
            Coat(Cloth, 0.318f, 0.455f, 0.403f);
            Banding(Lining, 0.291f, 0.471f, 0.091f, -0.007f);
            Banding(Lining, 0.972f, 0.401f, 0.134f, -0.073f);
            for (int side = -1; side <= 1; side += 2)
                Loft(Lining, new Vector3(0.051f * side, 0.668f, -0.39f), Quaternion.Euler(19, 0, -32 * side), 0.684f, 4,
                    new(0, 0, 0.029f), new(0, 0.335f, 0.113f), new(0, 0.431f, 0.089f));
            Brooch(Ornament, 0, 0.918f, -0.383f, 0.111f);
            Brooch(Ornament, 0, 0.668f, -0.409f, 0.054f);
            Brooch(Ornament, 0, 0.503f, -0.409f, 0.054f);
            Sleeves(Lining, Cloth, 0.238f, 0.211f, 0.14f);
        }

        /// <summary>犬仔飞行服。皮夹克配羊羔绒领、斜插袋和绕到肩后的双尾飞行围巾。</summary>
        internal void PuppyFlight()
        {
            Coat(Cloth, 0.354f, 0.408f, 0.406f);
            Banding(Lining, 0.318f, 0.422f, 0.095f, 0.019f);
            Banding(Cloth, 0.393f, 0.449f, 0.076f, 0.012f);
            Loft(Lining, new Vector3(0, 0, -0.412f), Quaternion.identity, 1, 6,
                new(0, 0.382f, 0.021f), new(0, 0.665f, 0.023f), new(0, 0.897f, 0.02f));
            for (int side = -1; side <= 1; side += 2)
            {
                var pocket = new Vector3(side * 0.245f, 0.578f, -0.35f);
                var turn = Quaternion.Euler(0, -32 * side, -24 * side);
                Loft(Cloth, pocket, turn, 0.47f, 8, new(0, -0.118f, 0.097f),
                    new(0, -0.062f, 0.148f), new(0, 0.079f, 0.143f));
                Loft(Lining, pocket, turn, 0.48f, 8, new(0, 0.059f, 0.155f), new(0, 0.108f, 0.14f));
                Puff(Ornament, pocket + turn * new Vector3(0, 0.013f, -0.071f), 0.034f, 0.034f, 0.026f);
            }
            FluffRing(Lining, 0.902f, 0.358f, 10, 0.158f, 0.143f);
            Banding(Ornament, 0.969f, 0.455f, 0.129f, -0.101f);
            var knot = new Vector3(-0.228f, 0.967f, -0.402f);
            Loft(Ornament, knot, 164, 0.49f, new(0, 0.04f, 0.061f), new(0, 0.197f, 0.086f),
                new(-0.11f, 0.344f, 0.103f), new(-0.12f, 0.382f, 0.075f));
            Bobble(Ornament, knot, 0.129f, 0.112f, 0.117f, 22);
            Loft(Ornament, new Vector3(-0.23f, 0.988f, 0.206f), Quaternion.Euler(0, 24, 114), 0.38f, 8,
                new(0, 0, 0.075f), new(0, 0.204f, 0.106f), new(-0.044f, 0.402f, 0.107f),
                new(0.073f, 0.594f, 0.117f), new(0.093f, 0.648f, 0.078f));
            Bobble(Cloth, new Vector3(0.136f, 0.521f, 0.424f), 0.122f, 0.171f, 0.157f, -30);
            Bobble(Lining, new Vector3(0.199f, 0.626f, 0.484f), 0.111f, 0.108f, 0.103f);
            Sleeves(Cloth, Lining, 0.274f, 0.222f, 0.169f, puffed: true);
        }

        #endregion

        #region 连体服四肢
        /// <summary>手掌跟随前臂，预留职业手套和工具的握点。鞋子默认与手套同色，可另指定脚蹼颜色。</summary>
        private void SuitLimbs(int trousers, int gloves, int? webbing = null)
        {
            int shoes = webbing ?? gloves;
            limbBindings = new (string bone, int first, int end)[8];
            int part = 0;
            for (int side = 1; side >= -1; side -= 2)
            {
                float x = side * 0.192f;
                int first = vertices.Count;
                Loft(trousers, new Vector3(x, 0, -0.009f), Quaternion.identity, 1.17f, 12,
                    new(0, 0.228f, 0.149f), new(0, 0.277f, 0.178f),
                    new(0, 0.384f, 0.207f), new(0, 0.501f, 0.19f));
                limbBindings[part++] = (side > 0 ? "Thigh.L" : "Thigh.R", first, vertices.Count);

                first = vertices.Count;
                Loft(trousers, new Vector3(x, 0, -0.008f), Quaternion.identity, 1.12f, 12,
                    new(0, 0.124f, 0.148f), new(0, 0.209f, 0.169f),
                    new(0, 0.274f, 0.177f), new(0, 0.317f, 0.153f));
                Loft(shoes, new Vector3(x, 0, -0.009f), Quaternion.identity, 1.12f, 12,
                    new(0, 0.093f, 0.158f), new(0, 0.159f, 0.175f), new(0, 0.202f, 0.179f));
                limbBindings[part++] = (side > 0 ? "Shin.L" : "Shin.R", first, vertices.Count);

                first = vertices.Count;
                Loft(shoes, new Vector3(x, 0, -0.041f), Quaternion.identity, 1.30f, 12,
                    new(0, 0, 0.154f), new(0, 0.041f, 0.173f), new(0, 0.105f, 0.174f),
                    new(0, 0.153f, 0.156f), new(0, 0.182f, 0.129f));
                if (webbing.HasValue)
                {
                    for (int toe = -1; toe <= 1; ++toe)
                        Bobble(shoes, new Vector3((0.211f + toe * 0.109f) * side, 0.061f, -0.203f),
                            0.094f, 0.059f, toe == 0 ? 0.169f : 0.134f);
                }
                limbBindings[part++] = (side > 0 ? "Foot.L" : "Foot.R", first, vertices.Count);

                first = vertices.Count;
                var elbow = new Vector3(0.48f * side, 0.79f, 0);
                var arm = Quaternion.FromToRotation(Vector3.up, new Vector3(0.174f * side, -0.964f, -0.199f));
                // 前臂弯曲时，手套上沿仍伸进袖口，遮住肘关节外侧。
                Loft(gloves, elbow, arm, 1, 12, new(0, -0.09f, 0.126f), new(0, -0.032f, 0.157f),
                    new(0, 0.018f, 0.149f),
                    new(0, 0.139f, 0.137f), new(0, 0.216f, 0.141f),
                    new(0, 0.28f, 0.125f), new(0, 0.326f, 0.084f), new(0, 0.34f, 0.034f));
                limbBindings[part++] = (side > 0 ? "Forearm.L" : "Forearm.R", first, vertices.Count);
            }
        }
        #endregion

        #region 动物连体服
        /// <summary>竹叶背心。黑肩和黑爪衬托白肚皮，颈间的翠绿围巾在一侧打成两片竹叶。</summary>
        internal void BambooVest()
        {
            PlushBody(0.512f, 0.323f, 0.925f);
            Loft(Lining, new Vector3(0, 0, -0.02f), Quaternion.identity, 0.94f, 16,
                new(0, 0.742f, 0.519f), new(0, 0.873f, 0.509f),
                new(0, 0.988f, 0.431f), new(0, 1.061f, 0.307f));
            Applique(Cloth, new Vector3(0, 0.596f, -0.369f), 0.377f, 0.256f, 0.152f);
            Bobble(Lining, new Vector3(0, 0.477f, 0.403f), 0.166f, 0.145f, 0.126f);
            Bobble(Cloth, new Vector3(0, 0.485f, 0.499f), 0.15f, 0.143f, 0.149f);

            Loft(Ornament, new Vector3(0, 0, -0.029f), Quaternion.identity, 0.956f, 16,
                new(0, 0.867f, 0.509f), new(0, 0.928f, 0.524f),
                new(0, 1.04f, 0.452f), new(0, 1.112f, 0.371f));
            var knot = new Vector3(0.142f, 0.888f, -0.541f);
            BambooLeaf(knot, 148, 0.399f);
            BambooLeaf(knot, -124, 0.302f);
            Bobble(Ornament, knot, 0.103f, 0.092f, 0.085f);
            SuitLimbs(Lining, Lining);
            Sleeves(Lining, Lining, 0.248f, 0.207f, 0.152f, puffed: true);
        }

        /// <summary>扁平的竹叶在末端收成尖角，浅色中脉与叶片一同绕围巾结转动。</summary>
        private void BambooLeaf(Vector3 knot, float tilt, float length)
        {
            var axis = Quaternion.Euler(8, tilt < 0 ? -18 : 0, tilt);
            Loft(Ornament, knot, axis, 0.52f, 8, new(0, 0, 0.047f),
                new(0, length * 0.43f, 0.099f), new(0.013f, length * 0.75f, 0.07f),
                new(0.034f, length, 0.01f));
            Loft(Cloth, knot + Vector3.back * 0.043f, axis, 1, 6,
                new(0, length * 0.16f, 0.013f), new(0, length * 0.44f, 0.016f),
                new(0.011f, length * 0.73f, 0.008f));
        }

        /// <summary>栗尾短衫。赤棕短衫下露出深棕四肢，奶白色领毛从两肩向胸前逐层收拢。</summary>
        internal void RedPandaShirt()
        {
            PlushBody(0.479f, 0.344f);
            Loft(Ornament, new Vector3(0, 0, -0.02f), Quaternion.identity, 0.927f, 16,
                new(0, 0.297f, 0.27f), new(0, 0.361f, 0.411f),
                new(0, 0.476f, 0.469f), new(0, 0.553f, 0.483f));
            Banding(Lining, 0.914f, 0.471f, 0.189f, -0.099f);
            for (int side = -1; side <= 1; side += 2)
            {
                Bobble(Lining, new Vector3(0.284f * side, 0.918f, -0.29f), 0.121f, 0.187f, 0.11f, -55 * side);
                Bobble(Lining, new Vector3(0.145f * side, 0.839f, -0.411f), 0.128f, 0.191f, 0.088f, -44 * side);
            }
            Loft(Lining, new Vector3(0, 0.812f, -0.442f), Quaternion.identity, 0.623f, 10,
                new(0, -0.19f, 0.024f), new(0, -0.067f, 0.14f),
                new(0, 0.063f, 0.168f), new(0, 0.128f, 0.082f));
            RedPandaTail();
            SuitLimbs(Ornament, Ornament);
            Sleeves(Cloth, Ornament, 0.227f, 0.192f, 0.151f, puffed: true);
        }

        /// <summary>蓬松大尾巴从后腰向外绕到身侧再翘起，交替色环共用同一条圆弧。</summary>
        private void RedPandaTail()
        {
            const int count = 7;
            for (int band = 0; band < count; ++band)
            {
                int first = vertices.Count;
                float begin = 0.128f + 0.071f * Mathf.Sin(Mathf.PI * band / count);
                float end = 0.128f + 0.071f * Mathf.Sin(Mathf.PI * (band + 1) / count);
                Loft(band % 2 == 0 ? Cloth : Lining, Vector3.zero, Quaternion.identity, 0.97f, 10,
                    new(0, -0.012f, begin), new(0, 0.5f, (begin + end) * 0.54f),
                    new(0, 1.012f, end));
                for (int i = first; i < vertices.Count; ++i)
                {
                    var p = vertices[i];
                    float t = (band + p.y) / count;
                    float angle = -0.49f + 2.52f * t;
                    float radius = 0.456f - p.x;
                    vertices[i] = new Vector3(-0.253f - Mathf.Sin(angle) * radius,
                        0.836f - Mathf.Cos(angle) * radius,
                        0.313f + 0.27f * Mathf.Clamp01(3.2f * t) + p.z);
                }
            }
            Bobble(Cloth, new Vector3(-0.658f, 1.037f, 0.583f), 0.133f, 0.138f, 0.136f, -23);
        }

        /// <summary>企鹅礼服。雪白衬胸配橙领结和两颗深色纽扣，背后燕尾分成左右两片。</summary>
        internal void PenguinTux()
        {
            PlushBody(0.495f, 0.305f, 0.94f);
            Banding(Cloth, 0.943f, 0.436f, 0.174f, -0.082f);
            Loft(Lining, new Vector3(0, 0, -0.338f), Quaternion.identity, 0.514f, 16,
                new(0, 0.321f, 0.128f), new(0, 0.4f, 0.297f), new(0, 0.578f, 0.362f),
                new(0, 0.761f, 0.324f), new(0, 0.973f, 0.206f), new(0, 1.036f, 0.161f));
            for (int side = -1; side <= 1; side += 2)
            {
                Loft(Cloth, new Vector3(0.159f * side, 0.517f, 0.373f),
                    Quaternion.Euler(-23, 0, 17 * side), 0.365f, 10,
                    new(0.064f * side, -0.423f, 0.021f), new(0.023f * side, -0.224f, 0.131f),
                    new(0, -0.012f, 0.207f), new(0, 0.178f, 0.181f));
                Bobble(Lining, new Vector3(0.133f * side, 0.544f, 0.451f), 0.045f, 0.045f, 0.03f);
            }
            Bobble(Cloth, new Vector3(0, 0.646f, -0.523f), 0.05f, 0.05f, 0.031f);
            Bobble(Cloth, new Vector3(0, 0.487f, -0.507f), 0.046f, 0.046f, 0.031f);
            Ribbon(Ornament, Ornament, new Vector3(0, 0.87f, -0.471f), 0.218f);
            SuitLimbs(Cloth, Cloth, webbing: Ornament);
            Sleeves(Cloth, Cloth, 0.242f, 0.175f, 0.144f, PenguinWing);
        }

        /// <summary>长鳍翼沿上臂外侧展开，靠近翼尖时朝后弯，留出手上的工具。</summary>
        private void PenguinWing(int side)
        {
            var wing = new Vector3(0.364f * side, 0.953f, -0.023f);
            Loft(Cloth, wing, Quaternion.Euler(-14, 0, -136 * side), 0.74f, 10,
                new(0, -0.101f, 0.11f), new(0, 0.048f, 0.194f), new(0, 0.231f, 0.178f),
                new(0.022f * side, 0.424f, 0.12f), new(0.038f * side, 0.545f, 0.055f),
                new(0.038f * side, 0.566f, 0.02f));
        }

        /// <summary>浪花水手服。蓝色翻领绕到后背，白边围住领巾，灰蓝斑点散落在两肋与鳍肢上。</summary>
        internal void SailorSeal()
        {
            PlushBody(0.507f, 0.307f, 0.936f);
            Banding(Ornament, 0.906f, 0.469f, 0.192f, -0.126f);
            Loft(Ornament, new Vector3(0, 0, 0.382f), Quaternion.identity, 0.27f, 12,
                new(0, 0.727f, 0.278f), new(0, 0.811f, 0.351f),
                new(0, 0.938f, 0.35f), new(0, 1.031f, 0.23f));
            Bobble(Cloth, new Vector3(0, 0.8f, 0.474f), 0.28f, 0.023f, 0.019f);
            var knot = new Vector3(0, 0.742f, -0.489f);
            for (int side = -1; side <= 1; side += 2)
            {
                var turn = Quaternion.Euler(26, -9 * side, -51 * side);
                Loft(Ornament, knot, turn, 0.52f, 8, new(0, 0, 0.073f), new(0, 0.169f, 0.109f),
                    new(0, 0.368f, 0.123f), new(0, 0.468f, 0.084f));
                Loft(Cloth, knot + Vector3.back * 0.052f, turn, 0.91f, 6,
                    new(0, 0.063f, 0.018f), new(0, 0.336f, 0.024f), new(0, 0.437f, 0.015f));
                Loft(Ornament, knot, -155 * side, 0.58f, new(0, 0, 0.047f),
                    new(0, 0.151f, 0.077f), new(0.026f * side, 0.303f, 0.019f));
                Bobble(Lining, new Vector3(0.304f * side, 0.626f, -0.391f), 0.071f, 0.052f, 0.052f, 27 * side);
                Bobble(Lining, new Vector3(0.207f * side, 0.494f, -0.421f), 0.045f, 0.041f, 0.039f);
                Bobble(Lining, new Vector3(0.353f * side, 0.549f, 0.304f), 0.073f, 0.055f, 0.053f, -19 * side);
                Bobble(Lining, new Vector3(0.249f * side, 0.643f, 0.392f), 0.046f, 0.044f, 0.035f);
                Loft(Cloth, new Vector3(0.04f * side, 0.428f, 0.386f),
                    Quaternion.Euler(79, 0, -37 * side), 0.48f, 10,
                    new(0, -0.104f, 0.114f), new(0, 0.156f, 0.125f), new(0, 0.258f, 0.122f),
                    new(0.031f * side, 0.361f, 0.074f), new(0.044f * side, 0.378f, 0.036f));
            }
            Bobble(Ornament, knot + Vector3.back * 0.035f, 0.1f, 0.098f, 0.076f);
            SuitLimbs(Cloth, Cloth);
            Sleeves(Cloth, Ornament, 0.217f, 0.19f, 0.146f, SealFin, puffed: true);
        }

        /// <summary>短鳍前缘用三瓣收圆，外侧的两枚深色斑点随袖管移动。</summary>
        private void SealFin(int side)
        {
            for (int i = -1; i <= 1; ++i)
                Bobble(Cloth, new Vector3((0.622f + 0.066f * i) * side, 0.774f + 0.063f * i, -0.062f),
                    0.089f, i == 0 ? 0.228f : 0.168f, 0.093f, (43 + i * 14) * side);
            Bobble(Lining, new Vector3(0.629f * side, 0.771f, -0.147f), 0.05f, 0.043f, 0.025f);
            Bobble(Lining, new Vector3(0.714f * side, 0.819f, -0.143f), 0.028f, 0.029f, 0.021f);
        }
        #endregion

        #region 战衣和披风
        /// <summary>蛛网战衣。红布从肩头向下收窄成前后两片，露出蓝色的腰侧和裤腿。</summary>
        internal void WebSuit()
        {
            var body = new Vector3(0, 0, -0.02f);
            Loft(Lining, body, Quaternion.identity, 0.90f, 16, new(0, 0.315f, 0.184f),
                new(0, 0.384f, 0.364f), new(0, 0.555f, 0.44f), new(0, 0.761f, 0.429f),
                new(0, 0.898f, 0.407f), new(0, 0.978f, 0.346f));
            int first = vertices.Count;
            Loft(Cloth, body, Quaternion.identity, 1, 16, new(0, 0.511f, 0.34f),
                new(0, 0.665f, 0.346f), new(0, 0.84f, 0.331f), new(0, 0.935f, 0.414f),
                new(0, 1.008f, 0.39f), new(0, 1.082f, 0.285f));
            for (int i = first; i < vertices.Count; ++i)
            {
                var p = vertices[i];
                p.z += (p.z - body.z) * 0.27f * Mathf.InverseLerp(0.935f, 0.84f, p.y);
                vertices[i] = p;
            }

            // 腰线两侧抬高，在腹部形成向下的红色尖角。
            first = vertices.Count;
            Loft(Cloth, body, Quaternion.identity, 0.98f, 16,
                new(0, 0.45f, 0.45f), new(0, 0.548f, 0.459f));
            for (int i = first; i < vertices.Count; ++i)
            {
                var p = vertices[i];
                p.y += 0.19f * Mathf.Abs(p.x);
                vertices[i] = p;
            }
            SpiderMark();
            SuitLimbs(Lining, Cloth);
            Sleeves(Lining, Cloth, 0.239f, 0.168f, 0.139f, WebSleeve);
        }

        /// <summary>红色肩布顺着袖子外沿一直延伸到红手套，腋下保留蓝色。</summary>
        private void WebSleeve(int side)
        {
            var shoulder = new Vector3(side * 0.312f, 0.998f, -0.006f);
            Loft(Cloth, shoulder, Quaternion.AngleAxis(-144 * side, Vector3.forward), 1.12f, 10,
                new(0, -0.098f, 0.095f), new(-0.026f * side, -0.026f, 0.166f),
                new(-0.069f * side, 0.112f, 0.124f), new(-0.073f * side, 0.228f, 0.101f));
        }

        /// <summary>胸前黑蜘蛛的头腹用两块圆贴布，八条折足分开收尖，缩小后仍保留空隙。</summary>
        private void SpiderMark()
        {
            int first = vertices.Count;
            Applique(Ornament, new Vector3(0, 0.772f, 0), 0.065f, 0.078f, 0.022f);
            Applique(Ornament, new Vector3(0, 0.858f, 0), 0.044f, 0.043f, 0.022f);
            for (int side = -1; side <= 1; side += 2)
            {
                SpiderLeg(side, new(0.031f, 0.838f), new(0.097f, 0.886f), new(0.078f, 0.953f));
                SpiderLeg(side, new(0.041f, 0.817f), new(0.158f, 0.855f), new(0.174f, 0.918f));
                SpiderLeg(side, new(0.043f, 0.792f), new(0.174f, 0.775f), new(0.202f, 0.708f));
                SpiderLeg(side, new(0.038f, 0.764f), new(0.113f, 0.714f), new(0.107f, 0.646f));
            }
            CurveMark(first, -0.456f, 1.92f);
        }

        /// <summary>每条足由相交的两段短线组成，细端仍有可见的宽度。</summary>
        private void SpiderLeg(int side, Vector2 root, Vector2 joint, Vector2 tip)
        {
            root.x *= side;
            joint.x *= side;
            tip.x *= side;
            var a = joint - root;
            var b = tip - joint;
            Loft(Ornament, root, Quaternion.FromToRotation(Vector3.up, a), 0.78f, 6,
                new(0, 0, 0.021f), new(0, a.magnitude + 0.011f, 0.02f));
            Loft(Ornament, joint, Quaternion.FromToRotation(Vector3.up, b), 0.78f, 6,
                new(0, -0.012f, 0.02f), new(0, b.magnitude, 0.014f));
        }

        /// <summary>让两种胸前布贴沿着圆腹和收窄的肩部弯曲，边角不悬空。</summary>
        private void CurveMark(int first, float z, float curvature)
        {
            for (int i = first; i < vertices.Count; ++i)
            {
                var p = vertices[i];
                p.z += z + 0.135f * (p.y - 0.8f) + curvature * p.x * p.x;
                vertices[i] = p;
            }
        }

        /// <summary>夜巡披风。灰色短袖搭配黑三角短裤，黄色宽腰带在正面用两道黑线分段。</summary>
        internal void NightCape()
        {
            var body = new Vector3(0, 0, -0.02f);
            Loft(Cloth, body, Quaternion.identity, 0.91f, 16, new(0, 0.51f, 0.433f),
                new(0, 0.663f, 0.442f), new(0, 0.84f, 0.419f),
                new(0, 0.975f, 0.389f), new(0, 1.076f, 0.288f));
            int first = vertices.Count;
            Loft(Lining, body, Quaternion.identity, 0.92f, 16,
                new(0, 0.307f, 0.22f), new(0, 0.372f, 0.385f),
                new(0, 0.479f, 0.441f), new(0, 0.562f, 0.449f));
            for (int i = first; i < vertices.Count; ++i)
            {
                var p = vertices[i];
                p.y += Mathf.Abs(p.x) * 0.267f * Mathf.InverseLerp(0.562f, 0.374f, p.y);
                vertices[i] = p;
            }
            Loft(Ornament, body, Quaternion.identity, 0.924f, 16,
                new(0, 0.527f, 0.458f), new(0, 0.659f, 0.455f));
            for (int side = -1; side <= 1; side += 2)
                Loft(Lining, new Vector3(0.127f * side, 0, -0.42f), 0, 1,
                    new(0, 0.526f, 0.011f), new(0, 0.659f, 0.011f));
            BatMark();
            CurledCape();
            SuitLimbs(Cloth, Lining);
            Sleeves(Cloth, Lining, 0.242f, 0.178f, 0.149f, puffed: true);
        }

        /// <summary>蝙蝠布贴的外轮廓由翼尖、两耳和尾尖决定，中央的尖尾与腰带留出空隙。</summary>
        private void BatMark()
        {
            int first = vertices.Count;
            Loft(Lining, Vector3.zero, Quaternion.AngleAxis(-90, Vector3.forward), 0.33f, 8,
                WingSlice(-0.249f, 0.846f, 0.858f), WingSlice(-0.119f, 0.756f, 0.855f),
                WingSlice(-0.079f, 0.784f, 0.857f), WingSlice(-0.054f, 0.763f, 0.937f),
                WingSlice(-0.023f, 0.73f, 0.901f), WingSlice(0, 0.704f, 0.901f),
                WingSlice(0.023f, 0.73f, 0.901f), WingSlice(0.054f, 0.763f, 0.937f),
                WingSlice(0.079f, 0.784f, 0.857f), WingSlice(0.119f, 0.756f, 0.855f),
                WingSlice(0.249f, 0.846f, 0.858f));
            CurveMark(first, -0.416f, 1.16f);
        }

        /// <summary>把翼形布贴的上下边界转成沿 X 轴放样的截面。</summary>
        private static Vector3 WingSlice(float x, float bottom, float top) =>
            new(-0.5f * (bottom + top), x, 0.5f * (top - bottom));

        /// <summary>披风从肩后垂到脚踝，两角先向外展平再向上卷起，避开迈步时的鞋跟。</summary>
        private void CurledCape()
        {
            int first = vertices.Count;
            Loft(Lining, Vector3.zero, Quaternion.identity, 0.18f, 16,
                new(0, 0.068f, 0.355f), new(0, 0.124f, 0.552f),
                new(0, 0.282f, 0.56f), new(0, 0.511f, 0.484f),
                new(0, 0.882f, 0.441f), new(0, 1.065f, 0.368f));
            for (int side = -1; side <= 1; side += 2)
                Loft(Lining, Vector3.zero, Quaternion.AngleAxis(-90 * side, Vector3.forward), 0.67f, 10,
                    new(-0.271f * side, 0.387f, 0.167f), new(-0.2f * side, 0.53f, 0.105f),
                    new(-0.179f * side, 0.63f, 0.077f), new(-0.199f * side, 0.721f, 0.068f),
                    new(-0.25f * side, 0.786f, 0.054f), new(-0.338f * side, 0.825f, 0.011f));
            for (int i = first; i < vertices.Count; ++i)
            {
                var p = vertices[i];
                p.z += 0.323f + 0.26f * (1.08f - p.y) - 0.49f * p.x * p.x;
                vertices[i] = p;
            }
        }
        #endregion
    }
}
