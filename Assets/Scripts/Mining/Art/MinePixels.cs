using System.Collections.Generic;
using UnityEngine;

/// <summary>桌面矿场的像素图集。每局共用一张 128×128 纹理，菜单刷新和矿点重生只读缓存。</summary>
public sealed class MinePixels : System.IDisposable
{
    #region 精灵缓存

    private const int Size = 128;
    private readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
    private readonly Sprite[] veins = new Sprite[5];
    private readonly Sprite[] chunks = new Sprite[5];
    private Texture2D atlas;

    /// <summary>56×36 的满载矿车入口，右上角为菜单角标预留空位。</summary>
    public Sprite Cart { get; }

    /// <summary>场景内矿脉共享无光照材质，沿用图集颜色，与工人按深度遮挡。</summary>
    internal Material VeinMaterial { get; }

    /// <summary>创建矿脉材质及原生像素图集，保留 CPU 像素供 UI 透明度测试使用。</summary>
    public MinePixels()
    {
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

    /// <summary>退出时释放精灵、矿脉材质与共享纹理。</summary>
    public void Dispose()
    {
        if (atlas == null) return;
        Release(Cart);
        foreach (Sprite sprite in icons.Values) Release(sprite);
        foreach (Sprite sprite in veins) Release(sprite);
        foreach (Sprite sprite in chunks) Release(sprite);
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
        ['g'] = Rgb(0xE87034), ['l'] = Rgb(0xFFAE62), ['j'] = Rgb(0xF7CF5A)
    };

    /// <summary>把六位 RGB 色值转为不透明像素。</summary>
    private static Color32 Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    /// <summary>字符矩阵从上往下排，写入时换算为 Unity 贴图的左下原点。</summary>
    private Sprite Draw(string name, int x, int y, params string[] rows)
    {
        int width = rows[0].Length;
        int height = rows.Length;
        var pixels = new Color32[width * height];
        for (int row = 0; row < height; ++row)
        {
            int offset = (height - 1 - row) * width;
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

    /// <summary>矿脉在右上方分两列排放，矿块位于矿车下方，相邻精灵间隔两像素。</summary>
    private void AddOre(int tier, string[] vein, string[] chunk)
    {
        int slot = tier - 1;
        veins[slot] = Draw($"Vein{tier}", 58 + slot % 2 * 28, slot / 2 * 24, vein);
        chunks[slot] = Draw($"Chunk{tier}", slot % 4 * 14, 38 + slot / 4 * 14, chunk);
    }

    /// <summary>图集下部按每行七个图标排列。</summary>
    private void AddIcon(string key, params string[] rows)
    {
        int slot = icons.Count;
        icons.Add(key, Draw(key, slot % 7 * 18, 72 + slot / 7 * 18, rows));
    }

    #endregion

    #region 矿车和矿石

    /// <summary>绘制居中的木斗矿车与晶矿，双轮贴底，车身外留透明背景。</summary>
    private Sprite DrawCart() => Draw("Cart", 0, 0,
        "..............................##........................",
        ".............................#II#.......................",
        "...................W........#WIA#.......................",
        ".............####..W.......#IIAAJ#......................",
        "............#mWWmWWWWW....#IIAAAJ#.....###..............",
        "............#mMmmMMW#....#IIAAAJJ#...##ffF#.............",
        ".............#mMMMVWM#..#IIAAAAJJT###WffFU#.............",
        ".............#mMMMVVVM##IIAAAAJJJT#fWWWFFU#.............",
        "............####MMVVVM#IIAAAAAJJJT#FfWFUUu#.............",
        "..........##55ZZ#VVVVM#IAAAAAJJJTT#FfFFUU###............",
        ".........#f54ZZZQ#####IAAAAAAJ#####FFUUU#wLL##..........",
        "........#444ZZQZ##wwLL#AAAAAJ#55ZZ##UU##LLLGGY#.........",
        "........#Z4ZZZQ#wLLLGGY#AAAJ#54ZZZZQ##wLLGGGYY#.........",
        ".......#ZZZQQQ#LLLGGGYy#AAA#Z4ZZZQQQ#LLGGGGYYy#.........",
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
        "..............#####..................#####..............");

    /// <summary>矿脉和对应的矿块采用相同色阶，煤块与金属保留碎边，宝石突出切面。</summary>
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

        // 金
        AddOre(3, new[]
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

        // 翡翠
        AddOre(4, new[]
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

        // 紫晶
        AddOre(5, new[]
        {
            "##########################",
            "#344443321223334333123332#",
            "#433321122333433222132221#",
            "#332211#3223322211222211:#",
            ".#211:#122211111#2##W#::#.",
            ".#21:####11::###1#WWWW#:#.",
            ".#1:#WMMv#:##11:#WmMWMV##.",
            "..##mmMMV#:13211#mMMVVV#..",
            "..#mMMMVM#:######mMMMVV#..",
            "..#MMVWVM##WmmmM##MMVMV#..",
            "..#MVVWv#WmWmMMMV#VMMVv#..",
            ".#MVWWWWWmWmMMMVVv#VMVv#..",
            ".#MVVvW#WmWmMMMVVv#VVMv#..",
            ".#MVvvW#mWMmMMMVVv##Vvv#..",
            ".#vv##.#mMMmMMMVVv#.###...",
            "..##....#MMmMMVVv#........",
            "........#VMmMMVVv#........",
            ".........#VMMMVv#.........",
            "..........#VMVv#..........",
            "...........#Mv#...........",
            "............##............",
            ".........................."
        }, new[]
        {
            "......#.....",
            ".....#W#....",
            "....#Wmm#...",
            "...#WWmmM#..",
            "..#mWmmMMV#.",
            ".#WmMMMVVVv#",
            ".#mmMMVVVvM#",
            "..#MMVVVMv#.",
            "...#MMVMv#..",
            "....#MVv#...",
            ".....#v#....",
            "......#....."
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
