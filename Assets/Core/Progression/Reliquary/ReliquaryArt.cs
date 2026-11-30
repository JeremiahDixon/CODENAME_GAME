using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 16×16 pixel-art icons for the Reliquary (candles, items, add-ons, caches, relics), drawn from text
/// patterns in code so they match the Constellation's generated art. Show them at whole multiples
/// (32, 48, 64 units) so every art pixel is the same size.
/// Pattern key: o outline · m main colour · h highlight · s shade · w white · g grey · f flame · y hot flame · r red.
/// </summary>
public static class ReliquaryArt
{
    const int N = 16;
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    static readonly string[] CandleArt =
    {
        "................",
        ".......f........",
        "......fyf.......",
        "......fyf.......",
        ".......f........",
        ".......o........",
        ".....oooooo.....",
        ".....ohmmso.....",
        ".....ohmmso.....",
        ".....ohmmso.....",
        ".....ohmmso.....",
        ".....ohmmso.....",
        "...ooohmmsooo...",
        "...oggggggggo...",
        "....oooooooo....",
        "................",
    };

    static readonly string[] HourglassArt =
    {
        "................",
        "...oooooooooo...",
        "...ogwwwwwwgo...",
        "....ommmmmmo....",
        "....ohmmmmso....",
        ".....ohmmso.....",
        "......ohso......",
        ".......oo.......",
        "......ohso......",
        ".....oh..so.....",
        "....oh.mm.so....",
        "....ohmmmmso....",
        "...ogwwwwwwgo...",
        "...oooooooooo...",
        "................",
        "................",
    };

    static readonly string[] BellArt =
    {
        "................",
        ".......oo.......",
        "......ohso......",
        ".....ohmmso.....",
        "....ohmmmmso....",
        "....ohmmmmso....",
        "....ohmmmmso....",
        "...ohmmmmmmso...",
        "...ohmmmmmmso...",
        "..ohmmmmmmmmso..",
        "..oooooooooooo..",
        ".......oo.......",
        "......osso......",
        ".......oo.......",
        "................",
        "................",
    };

    static readonly string[] LanternArt =
    {
        "................",
        "......oooo......",
        ".....o....o.....",
        "....oooooooo....",
        "....osyyyyso....",
        "....osyffyso....",
        "....osyffyso....",
        "....osyffyso....",
        "....osyyyyso....",
        "....oooooooo....",
        ".....ommmmo.....",
        "......oooo......",
        "................",
        "................",
        "................",
        "................",
    };

    static readonly string[] FlaskArt =
    {
        "................",
        "......oooo......",
        "......owwo......",
        "......ogso......",
        ".....oooooo.....",
        "....ohmmmmso....",
        "...ohmwmmmmso...",
        "...ohmmmmmmso...",
        "...ohmmmmmmso...",
        "...ohmmmmmsso...",
        "....osmmmsso....",
        ".....oooooo.....",
        "................",
        "................",
        "................",
        "................",
    };

    static readonly string[] CoinArt =
    {
        "................",
        ".....oooooo.....",
        "....ohhhhhmo....",
        "...ohhmmmmmso...",
        "...ohmmsssmso...",
        "...ohmsmmmmso...",
        "...ohmmssmmso...",
        "...ohmmmmsmso...",
        "...ohmsssmmso...",
        "...ohmmmmmmso...",
        "....ommmmmso....",
        ".....oooooo.....",
        "................",
        "................",
        "................",
        "................",
    };

    static readonly string[] HornArt =
    {
        "................",
        "..............o.",
        ".............oho",
        "............ohmo",
        "..........oohmso",
        "........oohmmmso",
        ".....ooohmmmmso.",
        "..oooohmmmmsoo..",
        ".ohhmmmmssoo....",
        ".oossssoo.......",
        "..oooo..........",
        "................",
        "................",
        "................",
        "................",
        "................",
    };

    static readonly string[] TotemArt =
    {
        "......oooo......",
        ".....ohmmso.....",
        ".....owmmwo.....",
        ".....ommmmo.....",
        ".....osrrso.....",
        ".....ommmmo.....",
        "...ooohmmsooo...",
        "...ohhmmmmsso...",
        "...ooohmmsooo...",
        ".....ommmmo.....",
        ".....ohmmso.....",
        ".....ohmmso.....",
        ".....ohmmso.....",
        "....oooooooo....",
        "................",
        "................",
    };

    static readonly string[] JarArt =
    {
        "................",
        ".....oooooo.....",
        ".....oggggo.....",
        "......oooo......",
        ".....oyyyyo.....",
        "....oyhmmsyo....",
        "...oyhmmmmsyo...",
        "...oymmwwmmyo...",
        "...oymwmmwmyo...",
        "...oymmmmmmyo...",
        "....oymmmmyo....",
        ".....oooooo.....",
        "................",
        "................",
        "................",
        "................",
    };

    static readonly string[] BoltArt =
    {
        "................",
        "........oooo....",
        ".......ohmo.....",
        "......ohmo......",
        ".....ohmo.......",
        "....ohmmmmmo....",
        "....oooohmo.....",
        "......ohmo......",
        ".....ohmo.......",
        "....ohmo........",
        "....omo.........",
        "....oo..........",
        "................",
        "................",
        "................",
        "................",
    };

    static readonly string[] TrinketArt =
    {
        "................",
        ".......oo.......",
        "......ohso......",
        ".....ohmmso.....",
        "....ohmmmmso....",
        "...ohmmwwmmso...",
        "..ohmmwmmwmmso..",
        "..osmmwmmwmmso..",
        "...osmmwwmmso...",
        "....osmmmmso....",
        ".....osmmso.....",
        "......osso......",
        ".......oo.......",
        "................",
        "................",
        "................",
    };

    static readonly string[] DropArt =
    {
        ".......oo.......",
        "......ohso......",
        "......ohso......",
        ".....ohmmso.....",
        ".....ohmmso.....",
        "....ohwmmmso....",
        "...ohwmmmmmso...",
        "...ohmmmmmmso...",
        "...ohmmmmmmso...",
        "...osmmmmmsso...",
        "....osmmmsso....",
        ".....oossoo.....",
        "......oooo......",
        "................",
        "................",
        "................",
    };

    static readonly string[] AnkhArt =
    {
        "......oooo......",
        ".....ohmmso.....",
        "....oho..oso....",
        "....oho..oso....",
        ".....ohmmso.....",
        "..ooooohmooooo..",
        "..ohhhhhmmmmso..",
        "..ooooohmooooo..",
        "......ohmo......",
        "......ohmo......",
        "......ohmo......",
        "......ohmo......",
        "......ohso......",
        "......oooo......",
        "................",
        "................",
    };

    static readonly string[] EyeArt =
    {
        "................",
        "................",
        "................",
        ".....oooooo.....",
        "...oowwwwwwoo...",
        "..owwwommowwwo..",
        ".owwwommmmowwwo.",
        ".owwwommmmowwwo.",
        "..owwwommowwwo..",
        "...oowwwwwwoo...",
        ".....oooooo.....",
        "................",
        "................",
        "................",
        "................",
        "................",
    };

    static readonly string[] CheckArt =
    {
        "................",
        "................",
        "................",
        "............ooo.",
        "...........owwo.",
        "..........owwo..",
        "..ooo....owwo...",
        "..owwo..owwo....",
        "...owwoowwo.....",
        "....owwwwo......",
        ".....owwo.......",
        "......oo........",
        "................",
        "................",
        "................",
        "................",
    };

    public static Sprite Check() => Make("check", CheckArt, Color.white);
    public static Sprite Candle(Color color) => Make("candle", CandleArt, color);
    public static Sprite Trinket(Color color) => Make("trinket", TrinketArt, color);
    public static Sprite EssenceDrop() => Make("drop", DropArt, ReliquaryText.EssenceColor);
    public static Sprite Relic() => Make("ankh", AnkhArt, new Color(1f, 0.8f, 0.35f));
    public static Sprite CoreEye(Color color) => Make("eye", EyeArt, color);

    public static Sprite Item(ItemDef item)
    {
        if (item == null) return null;
        switch (item.kind)
        {
            case ItemKind.Hourglass: return Make("hourglass", HourglassArt, item.color);
            case ItemKind.GraveBell: return Make("bell", BellArt, item.color);
            case ItemKind.Lantern: return Make("lantern", LanternArt, item.color);
            case ItemKind.BoneFlask: return Make("flask", FlaskArt, item.color);
            case ItemKind.LuckyCoin: return Make("coin", CoinArt, item.color);
            case ItemKind.WarHorn: return Make("horn", HornArt, item.color);
            case ItemKind.BloodTotem: return Make("totem", TotemArt, item.color);
            case ItemKind.SoulJar: return Make("jar", JarArt, item.color);
            default: return Make("bolt", BoltArt, item.color);
        }
    }

    /// <summary>Icon for a candle, item or add-on.</summary>
    public static Sprite For(ReliquaryEntry entry)
    {
        switch (entry)
        {
            case CandleDef candle: return Candle(candle.color);
            case ItemDef item: return Item(item);
            case AddonDef addon: return Trinket(ReliquaryText.RarityColor(addon.rarity));
            default: return null;
        }
    }

    public static Sprite For(ReliquaryNode node)
    {
        switch (node.type)
        {
            case ReliquaryNodeType.Core: return CoreEye(new Color(0.85f, 0.35f, 0.45f));
            case ReliquaryNodeType.EssenceCache: return EssenceDrop();
            case ReliquaryNodeType.Relic: return Relic();
            default: return For(Reliquary.Config.FindEntry(node.contentId));
        }
    }

    static Sprite Make(string name, string[] art, Color main)
    {
        string key = name + ColorUtility.ToHtmlStringRGBA(main);
        if (cache.TryGetValue(key, out Sprite sprite) && sprite != null) return sprite;

        var pixels = new Color32[N * N];
        Color highlight = Color.Lerp(main, Color.white, 0.45f);
        Color shade = Color.Lerp(main, Color.black, 0.4f);
        for (int row = 0; row < N; row++)
        {
            string line = row < art.Length ? art[row] : "";
            for (int x = 0; x < N; x++)
            {
                char c = x < line.Length ? line[x] : '.';
                Color32 colour;
                switch (c)
                {
                    case 'o': colour = new Color32(14, 12, 22, 255); break;
                    case 'm': colour = main; break;
                    case 'h': colour = highlight; break;
                    case 's': colour = shade; break;
                    case 'w': colour = new Color32(245, 244, 232, 255); break;
                    case 'g': colour = new Color32(140, 132, 128, 255); break;
                    case 'f': colour = new Color32(255, 140, 40, 255); break;
                    case 'y': colour = new Color32(255, 238, 150, 255); break;
                    case 'r': colour = new Color32(215, 50, 50, 255); break;
                    default: colour = new Color32(0, 0, 0, 0); break;
                }
                if (c != '.' && c != ' ') colour.a = 255;
                pixels[(N - 1 - row) * N + x] = colour; // texture rows go bottom-up
            }
        }

        var texture = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply();
        sprite = Sprite.Create(texture, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = "reliquary_" + key;
        cache[key] = sprite;
        return sprite;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => cache.Clear();
}
