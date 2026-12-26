using System.Collections.Generic;
using UnityEngine;

/// <summary>桌面矿场共用 152×152 像素图集。装备投影按需生成，角色头像引用预览精灵。</summary>
public sealed class MinePixels : System.IDisposable
{
    #region 精灵缓存

    private const int Size = 152;
    private readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
    private readonly Sprite[] veins = new Sprite[WorkerGear.OreTiers];
    private readonly Sprite[] chunks = new Sprite[WorkerGear.OreTiers];
    private Texture2D atlas;
    private const int ToolCount = 2 * WorkerGear.ToolTiers;
    private const int SuitStart = ToolCount + 2 + MineGame.HatCount;
    private readonly Sprite[] gearIcons = new Sprite[SuitStart + 1 + MineGame.SuitCount];
    private readonly Sprite[] bodyIcons;
    private Texture2D gearAtlas;

    /// <summary>56×36 的矿车入口，车身与实时矿堆共用透明命中轮廓，右上角留给菜单角标。</summary>
    public Sprite Cart { get; }

    /// <summary>场景内矿脉共享无光照材质，沿用图集颜色，与工人按深度遮挡。</summary>
    internal Material VeinMaterial { get; }

    /// <summary>未绑定场景头像的独立预览使用职业图标。</summary>
    public MinePixels() : this(null) { }

    /// <summary>借用按款号排列的角色头像，创建矿脉材质和原生图集，保留像素供透明度测试。</summary>
    public MinePixels(Sprite[] bodyIcons)
    {
        this.bodyIcons = bodyIcons;
        VeinMaterial = new Material(Shader.Find("Sprites/Default")) { name = "ScreenMiner Ore" };
        atlas = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = "ScreenMiner",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        atlas.SetPixels32(new Color32[Size * Size]);
        Cart = DrawCart();
        DrawOres();
        DrawIcons();
        atlas.Apply(false, false);
    }

    /// <summary>取 26×22 矿脉，默认岩层贴顶、晶簇向下，等级从 1 开始。</summary>
    public Sprite Vein(int tier) => veins[tier - 1];

    /// <summary>取对应矿脉的 12×12 掉落物，等级从 1 开始。</summary>
    public Sprite Chunk(int tier) => chunks[tier - 1];

    /// <summary>按功能名取 16×16 的图标。</summary>
    public Sprite Icon(string key) => icons[key];

    /// <summary>按职业和档位缓存 64×64 模型投影，供装备、商店和研究界面以 32×32 显示。</summary>
    public Sprite ToolIcon(bool porter, int level)
    {
        int slot = (porter ? WorkerGear.ToolTiers : 0) + level - 1;
        if (gearIcons[slot]) return gearIcons[slot];
        return GearIcon(slot, porter ? $"Glove{level}" : $"Pick{level}", WorkerGear.ToolPixels(porter, level));
    }

    /// <summary>默认帽按工种取图，商店款按外观编号取图，跨职业、换装和空中投递共用同一切片。</summary>
    public Sprite HatIcon(bool porter, int style)
    {
        int index = WorkerGear.HatIndex(porter, style);
        int slot = ToolCount + index;
        if (gearIcons[slot]) return gearIcons[slot];
        return GearIcon(slot, $"Hat{index}", WorkerGear.HatPixels(index));
    }

    /// <summary>服装图标跨职业复用，零号用空衣架表示恢复初始装束。</summary>
    internal Sprite SuitIcon(int style)
    {
        if (style is < 0 or > MineGame.SuitCount) style = 0;
        int slot = SuitStart + style;
        if (gearIcons[slot]) return gearIcons[slot];
        return GearIcon(slot, $"Suit{style}", WorkerGear.SuitPixels(style));
    }

    /// <summary>零号为原工人，整模头像跨职业共用。缺图时沿用原生职业图标。</summary>
    internal Sprite BodyIcon(bool porter, int style) =>
        bodyIcons != null && (uint)style < bodyIcons.Length && bodyIcons[style]
            ? bodyIcons[style] : Icon(porter ? "porter" : "miner");

    /// <summary>商店、个人页和派送共用装备投影与整模头像。</summary>
    internal Sprite EquipmentIcon(GearSlot slot, bool porter, int id) => slot switch
    {
        GearSlot.Hat => HatIcon(porter, id),
        GearSlot.Suit => SuitIcon(id),
        GearSlot.Body => BodyIcon(porter, id),
        _ => ToolIcon(porter, id)
    };

    /// <summary>统一缓存装备图标。前两行保持工具顺序，其后依次为职业帽、商店帽、衣架和服装。</summary>
    private Sprite GearIcon(int slot, string name, Color32[] image)
    {
        const int size = WorkerGear.IconSize;
        const int columns = WorkerGear.ToolTiers;
        if (!gearAtlas)
        {
            int rows = (gearIcons.Length + columns - 1) / columns;
            gearAtlas = new Texture2D(columns * size, rows * size, TextureFormat.RGBA32, false)
            {
                name = "ScreenMiner Gear", filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            // 图标按需生成，旋转时双线性过滤可能采到相邻的未写入格。
            var buffer = gearAtlas.GetRawTextureData<Color32>();
            for (int i = 0; i < buffer.Length; ++i) buffer[i] = default;
        }
        int x = slot % columns * size, y = slot / columns * size;
        gearAtlas.SetPixels32(x, y, size, size, image);
        gearAtlas.Apply(false, false);
        var sprite = Sprite.Create(gearAtlas, new Rect(x, y, size, size), Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        gearIcons[slot] = sprite;
        return sprite;
    }

    /// <summary>退出时释放精灵、矿脉材质、矿场像素图集及已生成的装备投影图集。</summary>
    public void Dispose()
    {
        if (atlas == null) return;
        Release(Cart);
        foreach (Sprite sprite in icons.Values) Release(sprite);
        foreach (Sprite sprite in veins) Release(sprite);
        foreach (Sprite sprite in chunks) Release(sprite);
        foreach (Sprite sprite in gearIcons)
            if (sprite) Release(sprite);
        if (gearAtlas) Release(gearAtlas);
        Release(VeinMaterial);
        Release(atlas);
        atlas = null;
    }

    /// <summary>仅释放本实例创建的运行时对象，兼容编辑器非运行态预览。</summary>
    private static void Release(Object asset)
    {
        if (Application.isPlaying) Object.Destroy(asset);
        else Object.DestroyImmediate(asset);
    }

    #endregion

    #region 调色板与图集布局

    private static readonly Dictionary<char, Color32> Colors = new Dictionary<char, Color32>
    {
        ['.'] = default,
        ['1'] = Rgb(0x36374D), ['2'] = Rgb(0x4F556D), ['3'] = Rgb(0x6D7B96),
        ['4'] = Rgb(0xA1BAD0), ['5'] = Rgb(0xD7EDF6), ['#'] = Rgb(0x121322),
        [':'] = Rgb(0x232336), ['W'] = Rgb(0xFFFFEB), ['w'] = Rgb(0xFFEEC2),
        ['y'] = Rgb(0xA75929), ['Y'] = Rgb(0xEF8A2C), ['G'] = Rgb(0xFFC148),
        ['L'] = Rgb(0xFFEB85), ['e'] = Rgb(0x462937), ['b'] = Rgb(0x744035),
        ['B'] = Rgb(0xA35532), ['c'] = Rgb(0xC57237), ['C'] = Rgb(0xEB9A4D),
        ['r'] = Rgb(0x903849), ['R'] = Rgb(0xE35344), ['P'] = Rgb(0xFF966C),
        ['p'] = Rgb(0xFFCF9C), ['t'] = Rgb(0x19506A), ['T'] = Rgb(0x127D86),
        ['J'] = Rgb(0x28BAAD), ['A'] = Rgb(0x69EAC8), ['I'] = Rgb(0xC0FFE0),
        ['u'] = Rgb(0x2D4379), ['U'] = Rgb(0x3E75BB), ['F'] = Rgb(0x77C9F5),
        ['f'] = Rgb(0xB7F3FF), ['v'] = Rgb(0x482F70), ['V'] = Rgb(0x7852BE),
        ['M'] = Rgb(0xB17CFC), ['m'] = Rgb(0xF7B7FF), ['s'] = Rgb(0x314C46),
        ['S'] = Rgb(0x518748), ['D'] = Rgb(0x93BB4C), ['H'] = Rgb(0xD4E673),
        ['q'] = Rgb(0x192037), ['Q'] = Rgb(0x324362), ['Z'] = Rgb(0x5B7698),
        ['g'] = Rgb(0xE87034), ['l'] = Rgb(0xFFAE62), ['j'] = Rgb(0xF7CF5A),
        ['d'] = Rgb(0x721936), ['a'] = Rgb(0xC51E45), ['E'] = Rgb(0xFF3054),
        ['h'] = Rgb(0xFF95AB), ['n'] = Rgb(0x182057), ['k'] = Rgb(0x788299),
        ['K'] = Rgb(0xB9C2D2), ['o'] = Rgb(0xAA3C08), ['O'] = Rgb(0xFF8F09),
        ['i'] = Rgb(0xF7FFFF), ['x'] = Rgb(0x33256E), ['X'] = Rgb(0x483FB8)
    };

    /// <summary>把六位 RGB 色值转为不透明像素。</summary>
    private static Color32 Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    /// <summary>字符矩阵从上往下排，切片顶部可预留透明行，写入时换算为贴图的左下原点。</summary>
    private Sprite Draw(string name, int x, int y, string[] rows, int paddingTop = 0)
    {
        int width = rows[0].Length;
        int height = rows.Length + paddingTop;
        var pixels = new Color32[width * height];
        for (int row = 0; row < rows.Length; ++row)
        {
            int offset = (rows.Length - 1 - row) * width;
            for (int column = 0; column < width; ++column)
                pixels[offset + column] = Colors[rows[row][column]];
        }
        int bottom = Size - y - height;
        atlas.SetPixels32(x, bottom, width, height, pixels);
        var sprite = Sprite.Create(atlas, new Rect(x, bottom, width, height),
            new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        return sprite;
    }

    /// <summary>矿脉在右上方分三列排放，矿块位于矿车下方，相邻精灵间隔两像素。</summary>
    private void AddOre(int tier, string[] vein, string[] chunk)
    {
        int slot = tier - 1;
        veins[slot] = Draw($"Vein{tier}", 58 + slot % 3 * 28, slot / 3 * 24, vein);
        chunks[slot] = Draw($"Chunk{tier}", slot % 4 * 14, 38 + slot / 4 * 14, chunk);
    }

    /// <summary>避开四行矿脉，在图集下部按每行八个图标排列。</summary>
    private void AddIcon(string key, params string[] rows)
    {
        int slot = icons.Count;
        icons.Add(key, Draw(key, slot % 8 * 18, 96 + slot / 8 * 18, rows));
    }

    #endregion

    #region 矿车和矿石

    private const int CartRim = 14;
    // 以车图左上角为原点。前排从中央向两侧填三块，后排填四块，右上角留给菜单角标。
    private static readonly (int x, int y)[] CartSlots =
    {
        (22, 6), (11, 7), (33, 7),
        (17, 0), (27, 0), (9, 2), (35, 2)
    };
    private readonly int[] shownTiers = new int[CartSlots.Length];

    /// <summary>按固定位置从后向前绘制矿块，截到车沿为止。空列表还原空车，外观相同时跳过上传。</summary>
    internal void SetCartLoad(System.ReadOnlySpan<int> tiers)
    {
        bool changed = false;
        for (int i = 0; i < shownTiers.Length; ++i)
        {
            int tier = i < tiers.Length ? tiers[i] : 0;
            if (shownTiers[i] == tier) continue;
            shownTiers[i] = tier;
            changed = true;
        }
        if (!changed) return;

        var sheet = atlas.GetPixelData<Color32>(0);
        var cart = Cart.rect;
        int origin = ((int)cart.yMax - 1) * Size + (int)cart.x;
        for (int y = 0; y < CartRim; ++y)
            for (int x = 0; x < cart.width; ++x)
                sheet[origin - y * Size + x] = default;

        for (int i = shownTiers.Length - 1; i >= 0; --i)
        {
            if (shownTiers[i] == 0) continue;
            var source = Chunk(shownTiers[i]).rect;
            var (left, top) = CartSlots[i];
            for (int y = 0; y < source.height && top + y < CartRim; ++y)
            {
                int from = ((int)source.yMax - 1 - y) * Size + (int)source.x;
                int to = origin - (top + y) * Size + left;
                for (int x = 0; x < source.width; ++x)
                {
                    var pixel = sheet[from + x];
                    if (pixel.a != 0) sheet[to + x] = pixel;
                }
            }
        }
        atlas.Apply(false, false);
    }

    /// <summary>绘制居中的空木斗矿车，车沿上方十四行留给入车矿块，双轮贴底。</summary>
    private Sprite DrawCart() => Draw("Cart", 0, 0, new[]
    {
        ".....##############################################.....",
        "....#5WWWWW555445WW55555555555555555555WW4455555554#....",
        "....#4334433332124444444433##3333444444212333333332#....",
        ".....#11111111111111111111#LL#11111111111111111111#.....",
        "......#43Bcccc#443#Cccccc#WLGL#ccCCcc#443#BcBcB12#......",
        ".......#3BCCCB#3W2#CCCCC#WLLGGL#CCccc#3W2#BcccB2#.......",
        ".......#32BcBc#312#cBcB#WLLGGGGY#cBcB#312#cBBb12#.......",
        "........#32bbB#332#Bbb#wLGGGGGYYY#Bbb#332#BBb12#........",
        "........#42eee#332#eee#LGGGGYYYYy#eee#332#eee12#........",
        ".........#3BCC#342#CCCC#GGGYYYYy#Cccc#342#cB12#.........",
        ".........#32Bc#3W2#Bcccc#GYYYYy#cccBc#3W2#cb12#.........",
        "..........#32b#312#BBBBBb#YYYy#BbbBBB#312#b12#..........",
        "..........#334#####4333333#Yy#3333333#####432#..........",
        "..........#22#45543#2111111##1111111#45543#21#..........",
        "...........##4433332################4433332##...........",
        "...........#431111112#............#431111112#...........",
        "...........#31#wLG#12#............#31#wLG#12#...........",
        "...........#31#GYy#12#............#31#GYy#12#...........",
        "...........#21#ybb#12#............#21#ybb#12#...........",
        "............#2111112#..............#2111112#............",
        ".............#32222#................#32222#.............",
        "..............#####..................#####.............."
    }, CartRim);

    /// <summary>按矿级绘制同色的矿脉与掉落物，银矿保留金属反光，紫金以金色纹路区分星辉的星芒。</summary>
    private void DrawOres()
    {
        // 煤
        AddOre(1, new[]
        {
            "##########################",
            "#344443321223334333123332#",
            "#433321122333433222132221#",
            "#332211#3223322211222211:#",
            ".#211:#122211111#2#####:#.",
            ".#21:####11::###1#fZ4ZQ##.",
            ".#1##f4ZZ#:##11:#f4ZZZZQ#.",
            "..#f44ZZQ#:13211#4ZZQQQq#.",
            ".#44ZZQQQ########4ZQQZqq#.",
            ".#ZZQZQZ##fZ444Z##ZZQZQq#.",
            ".#QQZQZ#f44Z4ZZZQ#QZZQq#..",
            ".#qZQZQ#44ZfZZZZQ##qqq#...",
            "..#qqqq#ZZfZZZQQQ#1###....",
            "...#####ZZZQQQZZQq##......",
            ".......#ZZQQQZZZQq#.......",
            ".......#QQZQZZQQqq#.......",
            "........#ZZQQQqqQq#.......",
            "........#QQQqZZQqq#.......",
            "........#qqQqZQQq#........",
            ".........#qqqqqq#.........",
            "..........######..........",
            ".........................."
        }, new[]
        {
            "....####....",
            "..##f44Q#...",
            ".#f44fZZQ#..",
            ".#44f4ZZZq#.",
            "#Z4ZZQQQQq#.",
            "#ZZQZQQZZq#.",
            "#QQQQQQZqq#.",
            ".#QZZQZZqqq#",
            ".#qQZqqqQQQ#",
            "..#qqqqQQqq#",
            "...###qqqq#.",
            "......####.."
        });

        // 铜
        AddOre(2, new[]
        {
            "##########################",
            "#344443321223334333123332#",
            "#433321122333433222132221#",
            "#332211#3223322211222211:#",
            ".#211:#122211111#2####::#.",
            ".#21####111::###1#wllB#:#.",
            ".###wllg#::##11:#wlgggB##.",
            ".#wlllggB#:13211#lggBBB#..",
            ".#llggBBB#:####2#lggBgg#..",
            ".#gggBggb##wggg#1#gBBggb#.",
            ".#BBbggb#wllwggB##BbggBb#.",
            "..#bBgB#wlwlggBBB##bbBgb#.",
            "..#bbbb#llwgggBBB#1#bbb#..",
            "...#####lggggBgBB#:####...",
            ".......#gggBgglggb#.......",
            "........#BBbglggBb#.......",
            ".......#llBbglggBb#.......",
            ".......#ggBbbggBBb#.......",
            "........#BBbbbBBb#........",
            ".........##bbbbbb#........",
            "...........######.........",
            ".........................."
        }, new[]
        {
            ".....###....",
            "..###wgg#...",
            ".#wllglBg#..",
            "#wlllggBB#..",
            "#gllggBBB##.",
            ".#gggBgBBgB#",
            ".#gBBglgggb#",
            "#gBbBlggBBb#",
            "#BbbBlggBB#.",
            ".##BbBgBbb#.",
            "...#bbBBb#..",
            "....#####..."
        });

        // 银矿
        AddOre(3, new[]
        {
            "##########################",
            "#344443321223334333123332#",
            "#433321122333433222132221#",
            "#332211#3223322211222211:#",
            ".#211:#122211111#2####::#.",
            ".#21:#####1::###1#i55K#:#.",
            ".#1##i55Kk###11:#ii5KKk##.",
            "..#ii55KKk#13211#5KKKkk#..",
            "..#5KKKKk2#######KkkkKK#..",
            "..#KKkkk##i5555K##kK55Kk#.",
            ".#5kkK5#ii555KKKK##KKkk2#.",
            ".#K55K#i55KKKKKkk2#kk22#..",
            ".#KKkk#5KKKKkkkKK2#####...",
            "..#k22#KKKkkkK55Kk#.......",
            "...####KkkkK5ii5Kk2#......",
            "......#kkK55i5KKkk2#......",
            ".......#K55KKKkkkk2#......",
            ".......#KKKKkkk222#.......",
            "........#kkk2222##........",
            ".........#######..........",
            "..........................",
            ".........................."
        }, new[]
        {
            "....#####...",
            "..##ii55K#..",
            ".#ii55KKKk#.",
            "#i55KKKkk2#.",
            "#5KKKkkkKK2#",
            "#KKkkkK55Kk#",
            "#kkkK5ii5Kk#",
            ".#K55i5KKkk#",
            ".#55KKKkkk2#",
            "..#KKkkk22#.",
            "...#k222##..",
            "....####...."
        });

        // 金矿
        AddOre(4, new[]
        {
            "##########################",
            "#344443321223334333123332#",
            "#433321122333433222132221#",
            "#332211#3223322211222211:#",
            ".#211:#122211111#2##W#::#.",
            ".#21:####11::###1#WWWW#:#.",
            ".#1:#Wjjy#:##11:#WLjWjY##.",
            "..##LLjjY#:13211#LjjYYY#..",
            "..#LjjjYj#:######LjjjYY#..",
            "..#jjYYYj##WLLjY##jjYjY#..",
            "..#jYYYy#WLLWjjjY#YjjYy#..",
            ".#jYjjy#WLLLjjjjY##YjYy#..",
            ".#jYYy##jLLjjYYYy##YYjy#..",
            ".#jYyy##jjYYYLLYYy##Yyy#..",
            ".#yy##.#jjYWLjjjYy#.###...",
            "..##....#YYjjjjjYy#.......",
            ".........#YjjjYjYy#.......",
            ".........#YjjYYYyj#.......",
            "..........#jjYYyy#........",
            "..........#yyyy##.........",
            "...........####...........",
            ".........................."
        }, new[]
        {
            ".....####...",
            "....#WLLY#..",
            ".###WLjjjY#.",
            "#WLLjLjjYY#.",
            "#LjjYYYYYy#.",
            "#LjYYjLYYyy#",
            "#jjYWLjjjYy#",
            ".#YjjLjjjYy#",
            "..#YjjjYYyy#",
            "..#yjjYYyy#.",
            "...#yyyy##..",
            "....####...."
        });

        // 钻石矿
        AddOre(5, new[]
        {
            "##########################",
            "#344443321223334333123332#",
            "#433321122333433222132221#",
            "#332211#3223322211222211:#",
            ".#211:#122211111#2####::#.",
            ".#21:#####1::###1#fiiF#:#.",
            ".#1:#ifffF###11:#ifiifFU#.",
            "..##fifffFU#2#1#ifffFFUU#.",
            "..#ifffF##########ffFUU#..",
            "..#ffF##iiiffifffi##FU#...",
            "...#F#iiffiiifiiiffi#U#...",
            "....#ifFiiiFFFiiifFfi#....",
            "....#iffiiiifiiiifffi#....",
            "....#fFFFffiiiifFFFFU#....",
            ".....#fUFfFiifFiFFUU#.....",
            "......#fUFfiifFfFFU#......",
            ".......#FFfiifFFFU#.......",
            "........#FFifFFFU#........",
            ".........#FifFFU#.........",
            "..........#FffU#..........",
            "...........#FU#...........",
            "............##............"
        }, new[]
        {
            "...######...",
            "..#iiffii#..",
            ".#ififfifi#.",
            "#iFifffifFf#",
            "#iiiffffiii#",
            "#fFFffifFFU#",
            ".#fUFiifFU#.",
            "..#FfifFU#..",
            "...#FffU#...",
            "....#FU#....",
            ".....##.....",
            "............"
        });

        // 琥珀
        AddOre(6, new[]
        {
            "##########################",
            "#344443321223334333123332#",
            "#433321122333433222132221#",
            "#332211#3223322211222211:#",
            ".#211:#122211111#2####::#.",
            ".#21:####11::###1#LGOo#:#.",
            ".#1:#WLGG#:##11:#WGGGOo##.",
            "..##LGOOO#:13211#LGGOOo#..",
            "..#LGGOOOo######GOOOOOo#..",
            "..#GOOOOo#WLLLGO#OOOGOoo#.",
            ".#OOOGO#WLLGGGGOO#GGGOgo#.",
            ".#OOGG#LLWGOOOOOOg#OOgoo#.",
            ".#OGog#LWGOOGGGOOgo#ooo#..",
            "..#go#LGGOOGooGOOgo####...",
            "...###GGOOOgOoGOOgo#......",
            ".....#GOOOOGGGOOOgo#......",
            ".....#OOOOOOOOOOggo#......",
            "......#OOgOOOGGgoo#.......",
            "......#gOgggGGGgo#........",
            ".......#ggOOOOgo#.........",
            "........##gooo##..........",
            "..........####............"
        }, new[]
        {
            "....#####...",
            "..##LLGGO#..",
            ".#LWGOOOOg#.",
            "#LWGOOGGOgo#",
            "#GGOOGoGOgo#",
            "#GOOOgGGOgo#",
            "#OOOOOOOOgo#",
            ".#OgOOGGgo#.",
            ".#gOggGGgo#.",
            "..#gOOOgo#..",
            "...##oo##...",
            ".....##....."
        });

        // 翡翠
        AddOre(7, new[]
        {
            "##########################",
            "#344443321223334333123332#",
            "#433321122333433222132221#",
            "#332211#3223322211222211:#",
            ".#211:#122211111#2##W#::#.",
            ".#21:####11::###1#IWWW#:#.",
            ".#1:#IJJt#:##11:#IAJWJT##.",
            "..##AAJJT#:13211#AJJTTT#..",
            "..#AJJJTJ#:######AJJJTT#..",
            "..#JJTTTJ##IIAAT##JJTJT#..",
            "..#JTTTt#IAAIAJJT#TJJTt#..",
            ".#JTJJt#IAAIAJJJTt#TJTt#..",
            ".#JTTt##IAAIAJJJTt#TTJt#..",
            ".#JTtt##AJIJAJJJTt##Ttt#..",
            ".#tt##.#JJTJAJJTTt#.###...",
            "..##...#JJTJAJJTTt#.......",
            "........#JTJAJTTt#........",
            "........#JTJAJTTt#........",
            ".........#TTJJTt#.........",
            "..........#TJTt#..........",
            "...........#Jt#...........",
            "............##............"
        }, new[]
        {
            ".....##.....",
            "...##IA##...",
            "..#IAIJJT#..",
            ".#IAAIJJJT#.",
            "#IAAIAJJJTt#",
            "#JJIJAJJTTt#",
            "#JTJJAJTTTt#",
            ".#JTJAJTTt#.",
            "..#TTJTtt#..",
            "...##Jt##...",
            ".....##.....",
            "............"
        });

        // 宝石
        AddOre(8, new[]
        {
            "##########################",
            "#344443321223334333123332#",
            "#433321122333433222132221#",
            "#332211#3223322211222211:#",
            ".#211:#122211111#2#####:#.",
            ".#21#####11::###1#hhEEd##.",
            ".#1#WhhEE#:#111:#hWEEaad#.",
            "..#hhWEEa##1####1#EEEaadd#",
            ".#hWEEaa##WWhhhE##aEaaadd#",
            ".#hEEaa#WhhEEEEaaa#aaaad#.",
            ".#Eaaa#hhWEEEEEEaaa#ddd#..",
            "..#aa#hWWWEEEEEaaaad###...",
            "...#d#WaahhhhhhaaEad#.....",
            "....##hEaEEEEEEaEEad#.....",
            ".....#hEaEEEEEaaaEad#.....",
            ".....#EaEEEEEaaaaadd#.....",
            "......#aEaaaahhaaad#......",
            ".......#aaEEEEaaad#.......",
            "........#aadddddd#........",
            ".........########.........",
            "..........................",
            ".........................."
        }, new[]
        {
            "...######...",
            "..#WhhhEa#..",
            ".#hhWEEaaa#.",
            "#hWWWEEEaad#",
            "#Wahhhhhaad#",
            "#hEaEEEEaEd#",
            "#hEaEEEaaad#",
            "#EaEEEaaadd#",
            ".#aaaEhaad#.",
            "..#aEEaad#..",
            "...#dddd#...",
            "....####...."
        });

        // 紫金
        AddOre(9, new[]
        {
            "##########################",
            "#344443321223334333123332#",
            "#433321122333433222132221#",
            "#332211#3223322211222211:#",
            ".#211:#122211111#2##W#::#.",
            ".#21:####11::###1#mWmM#:#.",
            ".#1:#WmMv#:##11:#mMMMVV##.",
            "..##mmMMV#:13211#MMVGLG#..",
            "..#mMMVVG#:######VLGMVV#..",
            "..#MMVLGV##WmmmM##GVVVv#..",
            "..#VGLGv#WmmMMMVV#VVMVv#..",
            ".#MGLVv#mmmMMMVVVv#VVVv#..",
            ".#VVVv##mMMMVMVLWG#VVvv#..",
            ".#VVvv##MMMVVLWGGv##vvv#..",
            ".#vv##.#MVVLWLGMVv#.###...",
            "..##...#VLWLGVMVVv#.......",
            ".......#LGGMVVVMVv#.......",
            "........#GVVMVMVv#........",
            ".........#MVVMVv#.........",
            "..........#VVVv#..........",
            "...........#vv#...........",
            "............##............"
        }, new[]
        {
            "....####....",
            "...#WmmM#...",
            "..#mmmMMV#..",
            ".#mMMMVVVG#.",
            "#mMMMVVLWLv#",
            "#MMVVLWLGVv#",
            "#VVLWLGVMVv#",
            ".#GLGVMVVv#.",
            ".#GVMVVMVv#.",
            "..#MVVVvv#..",
            "...#Vvvv#...",
            "....####...."
        });

        // 星辉
        AddOre(10, new[]
        {
            "##########################",
            "#344443321223334333123332#",
            "#433321122333433222132221#",
            "#332211#3223322211222211:#",
            ".#211:#122211111#2#L#:::#.",
            ".#21:#MM##1::###1#MLXx#:#.",
            ".#1:#MMXXx###L##1#XWXxx##.",
            "..##MXWLXx##WLXx#XLWLXxn#.",
            "..#MXLWLX#MMLWMXx#XWXxxn#.",
            "..#XXXLX#MMXLWLXXx#LXxn#..",
            "..#XXxx#MMXXLWLXXxn#xn#...",
            "...#xn#MXXXLWWWLXXxn##....",
            "....##MXLLLWWWWWLLLXn#....",
            ".....#XGGLLWWWWWLLGGn#....",
            ".....#XxxxXLWWWLXxxxn#....",
            "......#XXxxxLWLxxxnn#.....",
            ".......#XxxGLWLxnnn#......",
            "........#nxXLWLxnn#.......",
            ".........#xxGLGnn#........",
            "..........#nGLGn#.........",
            "...........#nGn#..........",
            "............###..........."
        }, new[]
        {
            ".....##.....",
            "...##WL##...",
            "..#MXLWXx#..",
            ".#MXXLWLXx#.",
            "#MXXLWWWLXx#",
            "#GLLWWWWWLG#",
            "#xxXLWWWLXx#",
            ".#XxxLWLxn#.",
            "..#xxLWLn#..",
            "...#xGLn#...",
            "....#nG#....",
            ".....##....."
        });
    }

    #endregion

    #region 功能图标

    /// <summary>绘制经营、研究和设置图标。</summary>
    private void DrawIcons()
    {
        AddIcon("coin",
            ".....######.....",
            "...##WLLLGG##...",
            "..#WLLLGGGGGY#..",
            ".#WLLYYYYYGGYY#.",
            ".#LLYGLGLGYGYy#.",
            "#WLYGLGYGLGYGYy#",
            "#LLYGGLyYLGYGYy#",
            "#LGYGLYbyLGYGYy#",
            "#GGYGLYbyGGYGYy#",
            "#GGYGGYyGGGYGYy#",
            "#GGYGGGGGGGYGYy#",
            ".#GGYGGGGGYGYy#.",
            ".#YGGYYYYYGGYy#.",
            "..#YYGGGGGGYy#..",
            "...##yyyyyy##...",
            ".....######.....");

        AddIcon("miner",
            "......####......",
            "....##LGGY##....",
            "...#LLGLLGYy#...",
            "..#LLGYYYGGYy#..",
            "..#LGG#343#GY#..",
            "..#GGY3WLw2YY#..",
            ".#####3WLw2####.",
            "#LGGGGY232YGGYy#",
            "#yyyyyyyyyyyyyy#",
            ".#ebpwwwwwwbb#..",
            ".#Bpp#pppp#pb#..",
            ".#bPp#pppp#Pb#..",
            "..#PpppppppP#...",
            "...#PPpppPP#....",
            "..#uU#PPP#Uu#...",
            "..###########...");

        AddIcon("porter",
            "......#####.....",
            "....##IAAAT#....",
            "...#IAAJJJJT#...",
            "..#IAAJTTTJJT#..",
            "..#AJJTTJTTJT#..",
            ".##TTTTTTTTTt#..",
            ".#IAAAAJJJJJT##.",
            ".#AJJJTTTTtttt#.",
            "..#ebbpppppbe#..",
            ".##bpw#ppp#pb#..",
            "#CcPpp#ppp#pp#..",
            "#BcPPppppppP#...",
            "#bB#PPPppPP#....",
            "#c#RPRRRrrRr#...",
            "#b#rrrRrRTJt#...",
            "#############...");

        AddIcon("tree",
            "......####......",
            ".....#WLLG#.....",
            ".....#LGGY#.....",
            ".....#GGYy#.....",
            "......####......",
            "......#43#......",
            "..#####43#####..",
            ".#544454443333#.",
            ".#32###43###21#.",
            ".####.#43#.####.",
            "#IAAJ######mmMV#",
            "#AJJT#5FFU#MMVV#",
            "#JTTt#FFUu#MVVv#",
            ".#####UUuu#####.",
            "......####......",
            "................");

        AddIcon("settings",
            "......####......",
            "..##.#5443#.##..",
            ".#54##4333##54#.",
            ".#445543334443#.",
            "..#4444443333#..",
            ".##444####333##.",
            "#5444#3221#3333#",
            "#4433#1..1#3322#",
            "#4333#1..1#3322#",
            "#3333#1111#3222#",
            ".##333####322##.",
            "..#3333322222#..",
            ".#443333322222#.",
            ".#43##3222##22#.",
            "..##.#3222#.##..",
            "......####......");

        AddIcon("speed",
            ".........#####..",
            "........#WLGGY#.",
            "..###...#GGYy#..",
            ".#WWW#.#GGYY#...",
            ".#fFff##YYyy#...",
            "..#UfW#CYYy#....",
            "...#fFf#bBb#....",
            "..#WffFF#GYYy#..",
            "...#FFUU#GYy#...",
            "...#fFU#GYy#....",
            "....##GYyy#.....",
            "..##GGYYYy#.....",
            ".#LGYYyyyy#.....",
            "#544433331#.....",
            "#22222211#......",
            ".########.......");

        AddIcon("dig",
            "...####.....W...",
            "..#W555##..WWW..",
            "..###4455#..W...",
            ".....##445#...L.",
            "......#YG33#....",
            ".....#Cc#332#...",
            "....#Cc#.#32#...",
            "...#Cc#...#2#.L.",
            "..#Cc#..L.#2#L..",
            ".#Cc#....L.#..G.",
            ".#b#....L.G.L...",
            "..#..##..L###.#.",
            "....#43###433#3#",
            "...#43321133222#",
            "...#22112221111#",
            "...#############");

        AddIcon("ore",
            "...##########...",
            "..#IIAAIAAAAJ#..",
            ".#IAAJAIIAJTJJ#.",
            "#IAAWJIIAAJJTJT#",
            "#WIWWWAAAAAJJAT#",
            "#IJAWJJTTTJJTJT#",
            "#AJIAJJJJTJATTT#",
            ".#JJAATTJJJTJT#.",
            "..#JATTJJTTTT#..",
            "...#IATJJTTT#...",
            "....#IATJTT#....",
            ".....#IJTT#.....",
            "......#IT#......",
            ".......##.......",
            "................",
            "................");

        AddIcon("crew",
            "..####....####..",
            ".#LGLG#..#IAAJ#.",
            "#GLYYYG##IAJJJT#",
            "#YYYGGY##JJTTTT#",
            "#GLGGYY##IAAAJT#",
            "#yyyyyy##JJJTTt#",
            "#wp#p#p##wp#p#p#",
            "#pp#p#p##pp#p#p#",
            ".#PppP#..#PppP#.",
            "..####....####..",
            "..#ULUU#.#RRrR#.",
            ".#FUUUu##AJTTTt#",
            "#FUUUuu#AJJTTTt#",
            "#UUuuu#JJTTtttt#",
            ".##############.",
            "................");

        AddIcon("veins",
            "......##........",
            ".....#fF#...W...",
            "....#fFFU#.WWW..",
            "...#fFFUUu#.W...",
            "...#FFUUuu#.....",
            "....##uuu#..##..",
            "..###.###..#IA#.",
            ".#mMM#....#IAAJ#",
            "#mmMMV#..#IAJJT#",
            "#MMMVv#..#AJJTT#",
            ".#VVv#.#..#JTT#.",
            "..###.#G#..###..",
            ".....#LLGy#.....",
            "....#LGGYy#.....",
            ".....#Yyy#......",
            "......###.......");

        AddIcon("pick",
            "....######......",
            "..##W55444##....",
            ".#5555444443#...",
            ".#43433344443#..",
            "..#####G334443#.",
            "......#LCb3343#.",
            ".....#LCb##343#.",
            "....#LCb#.#343#.",
            "...#LCb#..#343#.",
            "..#GCb#....#43#.",
            ".#GGb#.....#33#.",
            "#B4b#......#31#.",
            "#cB#.......#2#..",
            ".##........##...",
            "................",
            "................");

        AddIcon("glove",
            ".......##.......",
            "....###LG##.....",
            "...#GL#GY#G##...",
            "...#GL#GY#GYG#..",
            "...#GG#GY#GYG#..",
            ".###GGYGY#GYG#..",
            "#GL#YYYYYYYYG#..",
            "#YGYyGGGGGYYY#..",
            ".#GGYyyyyyyyy#..",
            ".#YGGGYGGGYYy#..",
            "..#YGGYYGYYy#...",
            "...#yyyyyyy#....",
            "...#########....",
            "..#4554433C3#...",
            "..#3222111B2#...",
            "...#########....");

        AddIcon("drop",
            ".###.......###..",
            "#IAJ#.....#mMV#.",
            "#AJT#.###.#MVv#.",
            ".#J#.#WLL#.#V#..",
            "..#.#LGGGY#.#...",
            "....#GGGYY#.....",
            ".....#YYy#......",
            "......###.......",
            "......####......",
            "......#5F#......",
            "...####FF####...",
            "...#5FFFFFFU#...",
            "....#FFUUUU#....",
            ".....#FUUu#.....",
            "......#Uu#......",
            ".......##.......");

        AddIcon("shield",
            ".......##.......",
            ".....##LL##.....",
            "...##LLWWGG##...",
            ".##LLGGGGGGYY##.",
            ".#LG#ffffFFF#Y#.",
            ".#LG#FFffFUU#Y#.",
            ".#LG#FFWWFUU#Y#.",
            ".#LG#fWWWWFu#Y#.",
            ".#LG#UFWWUuu#Y#.",
            "..#G#UUFFuu#Y#..",
            "..#LY#UUuu#YG#..",
            "...#LG#uu#YG#...",
            "....#LG##YG#....",
            ".....#LGYG#.....",
            "......#GY#......",
            ".......##.......");

        AddIcon("focus",
            "......####...##.",
            "....##5555###A#.",
            "..##5PRRRR5#AJ##",
            "..#5PRRRRR#AJJT#",
            ".#5PRwWWw#AJ###.",
            ".#5RwWRR#AT#R5#.",
            "#5RRWRR#AT#RRR5#",
            "#5RRWR#W##RWRR5#",
            "#4RRWR####RWRR4#",
            "#4RRWRRRRRRWRR4#",
            ".#4RRwWRRWWRR4#.",
            ".#4rRRwWWwRRr4#.",
            "..#4rRRRRRRr4#..",
            "..##44rrrr44##..",
            "....##4444##....",
            "......####......");

        AddIcon("recovery",
            "..############..",
            ".#WLLGGGGGGYYy#.",
            "..############..",
            "...#ffffFFFF#...",
            "...#fAAAAAJF#...",
            "...#FAAJJJJU#...",
            "....#FJJTTU#....",
            ".....#FJTU#.....",
            ".....#fJAU#.....",
            "....#ffJFFU#....",
            "...#ffFJFFUU#...",
            "...#fFAAJJUU#...",
            "...#AAAJJJTT#...",
            "..############..",
            ".#WLLGGGGGGYYy#.",
            "..############..");

        AddIcon("trophy",
            "...##########...",
            "..#WLLLLLLLLG#..",
            ".##GGGGGGGGGY##.",
            "#LG#WWLGGGGY#GL#",
            "#G##WLGLGLGY##G#",
            "#Y##LGLLLLGY##Y#",
            ".#G#GGGLGGYY#G#.",
            "..#Y#GGGGYY#Y#..",
            "...###YGYY###...",
            "......#GY#......",
            "......#GY#......",
            ".....#LGGY#.....",
            "....########....",
            "...#3YYYYYY2#...",
            "...#2GGGGGG1#...",
            "...##########...");

        AddIcon("sound",
            "........#.......",
            ".......#4#..#...",
            "......#54#.#A#..",
            ".....#554#..#A#.",
            ".####5443#.#.#J#",
            "#55544443##A##J#",
            "#45334443#.#J#J#",
            "#44334433#.#J#J#",
            "#44334433#.#J#J#",
            "#34334433##J##J#",
            "#33334433#.#.#T#",
            ".####3433#..#T#.",
            ".....#333#.#T#..",
            "......#33#..#...",
            ".......#3#......",
            "........#.......");

        AddIcon("back",
            "................",
            "......##........",
            ".....#55#.......",
            "....#555#.......",
            "...#5554#.......",
            "..#55554#######.",
            ".#5555555555555#",
            "#55555554444444#",
            "#44444443333333#",
            ".#444443#######.",
            "..#44443#.......",
            "...#4433#.......",
            "....#433#.......",
            ".....#33#.......",
            "......##........",
            "................");

        AddIcon("close",
            "................",
            "..###......###..",
            ".#wPP#....#wPP#.",
            ".#PPRR#..#PPRr#.",
            ".#PRRRR##PPRRr#.",
            "..#PRRRRPPRRr#..",
            "...#PRRRRRRr#...",
            "....#PRRRRr#....",
            "....#PRRRRr#....",
            "...#PPRRRRRr#...",
            "..#PPRRRRRRRr#..",
            ".#PPRRrrrRRRRr#.",
            ".#PRRr#..#rRrr#.",
            ".#Rrr#....#rrr#.",
            "..###......###..",
            "................");

        AddIcon("quit",
            "......####......",
            "......#wP#......",
            "...##.#PR#.##...",
            "..#wP##PR##wP#..",
            ".#wPR##PR##PRr#.",
            ".#PRr##PR##Rrr#.",
            "#PPr#.#PR#.#RRr#",
            "#PRr#.#Rr#.#RRr#",
            "#PRr#.####.#RRr#",
            "#PRr#......#RRr#",
            ".#RRr#....#RRr#.",
            ".#PRRr####RRrr#.",
            "..#PRRRRRRRrr#..",
            "...#RRRRRRrr#...",
            "....##rrrr##....",
            "......####......");
    }

    #endregion
}
