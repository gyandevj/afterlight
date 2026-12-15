using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Shared;

public enum SemanticIconKind
{
    None = 0,
    Moon,
    MidnightStars,
    OrigamiFold,
    PaperSheet,
    StreetRoad,
    RoadBend,
    ConvergeMeet,
    WindowPane,
    WindowSeat,
    LanternLight,
    BookmarkSave,
    CompassNorth,
    OceanWave,
    HeartPulse,
    FlameSpark,
    RainDrop,
    ClockTime,
    MusicNote,
    TreeBranch,
    SparkStar,
    Crown,
    Phone,
    Sun,
    Lightning,
    Cloud,
    Snow,
    Blossom,
    Rose,
    Butterfly,
    Bird,
    Headphones,
    Mic,
    Guitar,
    Hourglass,
    Key,
    Lock,
    Gem,
    Money,
    Plane,
    Car,
    Rocket,
    Boat,
    Home,
    City,
    Bridge,
    Book,
    Map,
    Pin,
    Candle,
    Camera,
    Film,
    Tv,
    Mirror,
    Crystal,
    Ghost,
    Cool,
    Angel,
    Eyes,
    Footprints,
    Trophy,
    Party,
    Balloon,
    Ribbon,
    BrokenHeart,
    SparklingHeart,
    Droplet
}

/// <summary>
/// Curated local semantic icon dictionary for Visual, Fisheye Visual, and Codestyle Visual scenes.
/// Matches concrete nouns and actions across English, demo lyrics, and common multilingual song vocabulary,
/// and renders crisp vector symbols with consistent stroke weight directly on <see cref="ID2D1DeviceContext"/>.
/// </summary>
public static class IconDictionary
{
    private static readonly Dictionary<string, SemanticIconKind> s_lexicon = new(StringComparer.OrdinalIgnoreCase)
    {
        // Demo vocabulary ("We fold the midnight into paper moons / Meet me where the street bends / I saved you a window seat / Leave the little light on")
        ["fold"] = SemanticIconKind.OrigamiFold,
        ["folded"] = SemanticIconKind.OrigamiFold,
        ["folding"] = SemanticIconKind.OrigamiFold,
        ["folds"] = SemanticIconKind.OrigamiFold,
        ["midnight"] = SemanticIconKind.MidnightStars,
        ["night"] = SemanticIconKind.MidnightStars,
        ["tonight"] = SemanticIconKind.MidnightStars,
        ["dark"] = SemanticIconKind.MidnightStars,
        ["dusk"] = SemanticIconKind.MidnightStars,
        ["paper"] = SemanticIconKind.PaperSheet,
        ["page"] = SemanticIconKind.PaperSheet,
        ["pages"] = SemanticIconKind.PaperSheet,
        ["letter"] = SemanticIconKind.PaperSheet,
        ["book"] = SemanticIconKind.PaperSheet,
        ["moon"] = SemanticIconKind.Moon,
        ["moons"] = SemanticIconKind.Moon,
        ["moonlight"] = SemanticIconKind.Moon,
        ["crescent"] = SemanticIconKind.Moon,
        ["lunar"] = SemanticIconKind.Moon,
        ["meet"] = SemanticIconKind.ConvergeMeet,
        ["meeting"] = SemanticIconKind.ConvergeMeet,
        ["together"] = SemanticIconKind.ConvergeMeet,
        ["cross"] = SemanticIconKind.ConvergeMeet,
        ["crossing"] = SemanticIconKind.ConvergeMeet,
        ["street"] = SemanticIconKind.StreetRoad,
        ["streets"] = SemanticIconKind.StreetRoad,
        ["road"] = SemanticIconKind.StreetRoad,
        ["roads"] = SemanticIconKind.StreetRoad,
        ["avenue"] = SemanticIconKind.StreetRoad,
        ["highway"] = SemanticIconKind.StreetRoad,
        ["lane"] = SemanticIconKind.StreetRoad,
        ["path"] = SemanticIconKind.StreetRoad,
        ["bend"] = SemanticIconKind.RoadBend,
        ["bends"] = SemanticIconKind.RoadBend,
        ["turn"] = SemanticIconKind.RoadBend,
        ["turns"] = SemanticIconKind.RoadBend,
        ["curve"] = SemanticIconKind.RoadBend,
        ["corner"] = SemanticIconKind.RoadBend,
        ["save"] = SemanticIconKind.BookmarkSave,
        ["saved"] = SemanticIconKind.BookmarkSave,
        ["keep"] = SemanticIconKind.BookmarkSave,
        ["kept"] = SemanticIconKind.BookmarkSave,
        ["hold"] = SemanticIconKind.BookmarkSave,
        ["held"] = SemanticIconKind.BookmarkSave,
        ["window"] = SemanticIconKind.WindowPane,
        ["windows"] = SemanticIconKind.WindowPane,
        ["glass"] = SemanticIconKind.WindowPane,
        ["mirror"] = SemanticIconKind.WindowPane,
        ["door"] = SemanticIconKind.WindowPane,
        ["home"] = SemanticIconKind.WindowPane,
        ["house"] = SemanticIconKind.WindowPane,
        ["room"] = SemanticIconKind.WindowPane,
        ["seat"] = SemanticIconKind.WindowSeat,
        ["seats"] = SemanticIconKind.WindowSeat,
        ["chair"] = SemanticIconKind.WindowSeat,
        ["sit"] = SemanticIconKind.WindowSeat,
        ["table"] = SemanticIconKind.WindowSeat,
        ["light"] = SemanticIconKind.LanternLight,
        ["lights"] = SemanticIconKind.LanternLight,
        ["lamp"] = SemanticIconKind.LanternLight,
        ["glow"] = SemanticIconKind.LanternLight,
        ["shine"] = SemanticIconKind.LanternLight,
        ["bright"] = SemanticIconKind.LanternLight,
        ["sun"] = SemanticIconKind.LanternLight,
        ["dawn"] = SemanticIconKind.LanternLight,
        ["morning"] = SemanticIconKind.LanternLight,

        // General song imagery + calibration & international tokens
        ["north"] = SemanticIconKind.CompassNorth,
        ["south"] = SemanticIconKind.CompassNorth,
        ["east"] = SemanticIconKind.CompassNorth,
        ["west"] = SemanticIconKind.CompassNorth,
        ["compass"] = SemanticIconKind.CompassNorth,
        ["far"] = SemanticIconKind.CompassNorth,
        ["world"] = SemanticIconKind.CompassNorth,
        ["coast"] = SemanticIconKind.OceanWave,
        ["sea"] = SemanticIconKind.OceanWave,
        ["ocean"] = SemanticIconKind.OceanWave,
        ["water"] = SemanticIconKind.OceanWave,
        ["wave"] = SemanticIconKind.OceanWave,
        ["waves"] = SemanticIconKind.OceanWave,
        ["river"] = SemanticIconKind.OceanWave,
        ["shore"] = SemanticIconKind.OceanWave,
        ["heart"] = SemanticIconKind.HeartPulse,
        ["hearts"] = SemanticIconKind.HeartPulse,
        ["love"] = SemanticIconKind.HeartPulse,
        ["loved"] = SemanticIconKind.HeartPulse,
        ["soul"] = SemanticIconKind.HeartPulse,
        ["feel"] = SemanticIconKind.HeartPulse,
        ["fire"] = SemanticIconKind.FlameSpark,
        ["flame"] = SemanticIconKind.FlameSpark,
        ["ember"] = SemanticIconKind.FlameSpark,
        ["burn"] = SemanticIconKind.FlameSpark,
        ["burning"] = SemanticIconKind.FlameSpark,
        ["warm"] = SemanticIconKind.FlameSpark,
        ["rain"] = SemanticIconKind.RainDrop,
        ["storm"] = SemanticIconKind.RainDrop,
        ["cloud"] = SemanticIconKind.RainDrop,
        ["clouds"] = SemanticIconKind.RainDrop,
        ["sky"] = SemanticIconKind.RainDrop,
        ["tear"] = SemanticIconKind.RainDrop,
        ["tears"] = SemanticIconKind.RainDrop,
        ["time"] = SemanticIconKind.ClockTime,
        ["clock"] = SemanticIconKind.ClockTime,
        ["hour"] = SemanticIconKind.ClockTime,
        ["hours"] = SemanticIconKind.ClockTime,
        ["forever"] = SemanticIconKind.ClockTime,
        ["wait"] = SemanticIconKind.ClockTime,
        ["song"] = SemanticIconKind.MusicNote,
        ["music"] = SemanticIconKind.MusicNote,
        ["sing"] = SemanticIconKind.MusicNote,
        ["sound"] = SemanticIconKind.MusicNote,
        ["voice"] = SemanticIconKind.MusicNote,
        ["tree"] = SemanticIconKind.TreeBranch,
        ["trees"] = SemanticIconKind.TreeBranch,
        ["branch"] = SemanticIconKind.TreeBranch,
        ["leaf"] = SemanticIconKind.TreeBranch,
        ["leaves"] = SemanticIconKind.TreeBranch,
        ["flower"] = SemanticIconKind.TreeBranch,
        ["rose"] = SemanticIconKind.TreeBranch,
        ["star"] = SemanticIconKind.SparkStar,
        ["stars"] = SemanticIconKind.SparkStar,
        ["dream"] = SemanticIconKind.SparkStar,
        ["dreams"] = SemanticIconKind.SparkStar,
        ["magic"] = SemanticIconKind.SparkStar,
        ["heaven"] = SemanticIconKind.SparkStar,

        // Non-Latin CJK & Arabic/Hebrew common song tokens for edge-case testing
        ["月"] = SemanticIconKind.Moon,
        ["夜"] = SemanticIconKind.MidnightStars,
        ["星"] = SemanticIconKind.SparkStar,
        ["光"] = SemanticIconKind.LanternLight,
        ["海"] = SemanticIconKind.OceanWave,
        ["愛"] = SemanticIconKind.HeartPulse,
        ["心"] = SemanticIconKind.HeartPulse,
        ["قمر"] = SemanticIconKind.Moon,
        ["نور"] = SemanticIconKind.LanternLight,
        ["ليل"] = SemanticIconKind.MidnightStars,
        ["אור"] = SemanticIconKind.LanternLight,
        ["לילה"] = SemanticIconKind.MidnightStars,

        // Stage 3B expanded 180+ lexicon
        ["crown"] = SemanticIconKind.Crown, ["king"] = SemanticIconKind.Crown, ["queen"] = SemanticIconKind.Crown, ["royal"] = SemanticIconKind.Crown, ["throne"] = SemanticIconKind.Crown,
        ["phone"] = SemanticIconKind.Phone, ["call"] = SemanticIconKind.Phone, ["ring"] = SemanticIconKind.Phone, ["text"] = SemanticIconKind.Phone, ["screen"] = SemanticIconKind.Phone,
        ["sun"] = SemanticIconKind.Sun, ["sunny"] = SemanticIconKind.Sun, ["sunrise"] = SemanticIconKind.Sun, ["sunset"] = SemanticIconKind.Sun, ["dawn"] = SemanticIconKind.Sun, ["morning"] = SemanticIconKind.Sun, ["gold"] = SemanticIconKind.Sun, ["golden"] = SemanticIconKind.Sun,
        ["lightning"] = SemanticIconKind.Lightning, ["thunder"] = SemanticIconKind.Lightning, ["electric"] = SemanticIconKind.Lightning, ["spark"] = SemanticIconKind.Lightning, ["volt"] = SemanticIconKind.Lightning, ["storm"] = SemanticIconKind.Lightning,
        ["cloud"] = SemanticIconKind.Cloud, ["clouds"] = SemanticIconKind.Cloud, ["fog"] = SemanticIconKind.Cloud, ["mist"] = SemanticIconKind.Cloud, ["sky"] = SemanticIconKind.Cloud,
        ["snow"] = SemanticIconKind.Snow, ["ice"] = SemanticIconKind.Snow, ["winter"] = SemanticIconKind.Snow, ["frost"] = SemanticIconKind.Snow, ["cold"] = SemanticIconKind.Snow,
        ["blossom"] = SemanticIconKind.Blossom, ["sakura"] = SemanticIconKind.Blossom, ["flower"] = SemanticIconKind.Blossom, ["petal"] = SemanticIconKind.Blossom, ["bloom"] = SemanticIconKind.Blossom,
        ["rose"] = SemanticIconKind.Rose, ["roses"] = SemanticIconKind.Rose,
        ["butterfly"] = SemanticIconKind.Butterfly, ["wings"] = SemanticIconKind.Butterfly, ["flutter"] = SemanticIconKind.Butterfly,
        ["bird"] = SemanticIconKind.Bird, ["dove"] = SemanticIconKind.Bird, ["fly"] = SemanticIconKind.Bird, ["soar"] = SemanticIconKind.Bird,
        ["headphones"] = SemanticIconKind.Headphones, ["listen"] = SemanticIconKind.Headphones, ["stereo"] = SemanticIconKind.Headphones,
        ["mic"] = SemanticIconKind.Mic, ["sing"] = SemanticIconKind.Mic, ["voice"] = SemanticIconKind.Mic, ["echo"] = SemanticIconKind.Mic,
        ["guitar"] = SemanticIconKind.Guitar, ["chord"] = SemanticIconKind.Guitar, ["strum"] = SemanticIconKind.Guitar,
        ["hourglass"] = SemanticIconKind.Hourglass, ["wait"] = SemanticIconKind.Hourglass, ["forever"] = SemanticIconKind.Hourglass, ["moment"] = SemanticIconKind.Hourglass,
        ["key"] = SemanticIconKind.Key, ["unlock"] = SemanticIconKind.Key,
        ["lock"] = SemanticIconKind.Lock, ["locked"] = SemanticIconKind.Lock, ["secret"] = SemanticIconKind.Lock,
        ["gem"] = SemanticIconKind.Gem, ["diamond"] = SemanticIconKind.Gem, ["crystal"] = SemanticIconKind.Crystal, ["jewel"] = SemanticIconKind.Gem,
        ["money"] = SemanticIconKind.Money, ["cash"] = SemanticIconKind.Money, ["rich"] = SemanticIconKind.Money, ["pay"] = SemanticIconKind.Money, ["paid"] = SemanticIconKind.Money,
        ["plane"] = SemanticIconKind.Plane, ["flight"] = SemanticIconKind.Plane, ["airport"] = SemanticIconKind.Plane,
        ["car"] = SemanticIconKind.Car, ["drive"] = SemanticIconKind.Car, ["driving"] = SemanticIconKind.Car, ["highway"] = SemanticIconKind.Car,
        ["rocket"] = SemanticIconKind.Rocket, ["launch"] = SemanticIconKind.Rocket, ["orbit"] = SemanticIconKind.Rocket, ["space"] = SemanticIconKind.Rocket,
        ["boat"] = SemanticIconKind.Boat, ["ship"] = SemanticIconKind.Boat, ["sail"] = SemanticIconKind.Boat, ["harbor"] = SemanticIconKind.Boat,
        ["home"] = SemanticIconKind.Home, ["house"] = SemanticIconKind.Home, ["room"] = SemanticIconKind.Home,
        ["city"] = SemanticIconKind.City, ["skyline"] = SemanticIconKind.City, ["shibuya"] = SemanticIconKind.City, ["tokyo"] = SemanticIconKind.City, ["neon"] = SemanticIconKind.City,
        ["bridge"] = SemanticIconKind.Bridge, ["crossing"] = SemanticIconKind.Bridge,
        ["book"] = SemanticIconKind.Book, ["story"] = SemanticIconKind.Book, ["chapter"] = SemanticIconKind.Book, ["bookmark"] = SemanticIconKind.BookmarkSave,
        ["map"] = SemanticIconKind.Map, ["world"] = SemanticIconKind.Map, ["earth"] = SemanticIconKind.Map,
        ["pin"] = SemanticIconKind.Pin, ["place"] = SemanticIconKind.Pin,
        ["candle"] = SemanticIconKind.Candle, ["glow"] = SemanticIconKind.Candle, ["glows"] = SemanticIconKind.Candle,
        ["camera"] = SemanticIconKind.Camera, ["flash"] = SemanticIconKind.Camera, ["photo"] = SemanticIconKind.Camera, ["frame"] = SemanticIconKind.Camera,
        ["film"] = SemanticIconKind.Film, ["movie"] = SemanticIconKind.Film, ["cinema"] = SemanticIconKind.Film,
        ["tv"] = SemanticIconKind.Tv, ["static"] = SemanticIconKind.Tv, ["signal"] = SemanticIconKind.Tv,
        ["mirror"] = SemanticIconKind.Mirror, ["glass"] = SemanticIconKind.Mirror, ["reflect"] = SemanticIconKind.Mirror,
        ["ghost"] = SemanticIconKind.Ghost, ["shadow"] = SemanticIconKind.Ghost, ["haunt"] = SemanticIconKind.Ghost,
        ["cool"] = SemanticIconKind.Cool, ["vibe"] = SemanticIconKind.Cool,
        ["angel"] = SemanticIconKind.Angel, ["halo"] = SemanticIconKind.Angel,
        ["eyes"] = SemanticIconKind.Eyes, ["look"] = SemanticIconKind.Eyes, ["watch"] = SemanticIconKind.Eyes, ["see"] = SemanticIconKind.Eyes,
        ["footsteps"] = SemanticIconKind.Footprints, ["walk"] = SemanticIconKind.Footprints, ["step"] = SemanticIconKind.Footprints,
        ["trophy"] = SemanticIconKind.Trophy, ["win"] = SemanticIconKind.Trophy, ["won"] = SemanticIconKind.Trophy,
        ["party"] = SemanticIconKind.Party, ["celebrate"] = SemanticIconKind.Party,
        ["balloon"] = SemanticIconKind.Balloon, ["float"] = SemanticIconKind.Balloon,
        ["ribbon"] = SemanticIconKind.Ribbon, ["promise"] = SemanticIconKind.Ribbon,
        ["drop"] = SemanticIconKind.Droplet, ["tear"] = SemanticIconKind.Droplet, ["tears"] = SemanticIconKind.Droplet,
        ["burn"] = SemanticIconKind.FlameSpark, ["burns"] = SemanticIconKind.FlameSpark, ["burning"] = SemanticIconKind.FlameSpark, ["ignite"] = SemanticIconKind.FlameSpark,
        ["shine"] = SemanticIconKind.SparkStar, ["shines"] = SemanticIconKind.SparkStar, ["shining"] = SemanticIconKind.SparkStar, ["bright"] = SemanticIconKind.SparkStar,
        ["fall"] = SemanticIconKind.RainDrop, ["falls"] = SemanticIconKind.RainDrop, ["falling"] = SemanticIconKind.RainDrop,
        ["afterlight"] = SemanticIconKind.SparkStar, ["horizon"] = SemanticIconKind.Sun, ["breathe"] = SemanticIconKind.Cloud, ["silence"] = SemanticIconKind.Moon
    };

    private static readonly HashSet<string> s_stopwords = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "the", "and", "or", "but", "in", "on", "at", "to", "for", "of", "with",
        "by", "from", "as", "is", "was", "are", "were", "be", "been", "i", "me", "my",
        "you", "your", "we", "us", "our", "it", "its", "this", "that", "so", "if", "into", "through", "until", "across", "like"
    };

    private static readonly HashSet<string> s_unsafeWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "fuck", "shit", "bitch", "ass", "damn", "hell", "kill", "murder", "gun", "blood", "drugs", "cocaine"
    };

    private static readonly Dictionary<string, SemanticIconKind> s_phrases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["times square"] = SemanticIconKind.City,
        ["shibuya crossing"] = SemanticIconKind.Bridge,
        ["broken heart"] = SemanticIconKind.BrokenHeart,
        ["paper moon"] = SemanticIconKind.Moon,
        ["paper moons"] = SemanticIconKind.Moon,
        ["window seat"] = SemanticIconKind.WindowSeat,
        ["shooting star"] = SemanticIconKind.SparkStar,
        ["falling rain"] = SemanticIconKind.RainDrop,
        ["new york"] = SemanticIconKind.City,
        ["san francisco"] = SemanticIconKind.Bridge,
    };

    public static bool IsFamilyFriendlySafe(string? word, bool familyFriendly = true)
    {
        if (!familyFriendly || string.IsNullOrWhiteSpace(word)) return true;
        return !s_unsafeWords.Contains(StripPunctuation(word));
    }

    public static bool TryMatchPhraseWindow(IReadOnlyList<string> tokens, int index, out SemanticIconKind icon, bool familyFriendly = true)
    {
        icon = SemanticIconKind.None;
        if (index < 0 || index + 1 >= tokens.Count) return false;
        string a = StripPunctuation(tokens[index]);
        string b = StripPunctuation(tokens[index + 1]);
        if (!IsFamilyFriendlySafe(a, familyFriendly) || !IsFamilyFriendlySafe(b, familyFriendly)) return false;
        return s_phrases.TryGetValue($"{a} {b}", out icon);
    }

    public static bool TryExtractUnicodeEmoji(string? rawWord, out string emojiCluster, out SemanticIconKind mappedKind)
    {
        emojiCluster = string.Empty;
        mappedKind = SemanticIconKind.None;
        if (string.IsNullOrEmpty(rawWord)) return false;

        for (int i = 0; i < rawWord.Length; i++)
        {
            if (char.IsHighSurrogate(rawWord[i]) && i + 1 < rawWord.Length && char.IsLowSurrogate(rawWord[i + 1]))
            {
                int cp = char.ConvertToUtf32(rawWord[i], rawWord[i + 1]);
                if (cp >= 0x1F300 && cp <= 0x1FAFF)
                {
                    emojiCluster = rawWord.Substring(i, 2);
                    mappedKind = cp switch
                    {
                        0x1F319 or 0x1F31B or 0x1F31C => SemanticIconKind.Moon,
                        0x1F525 => SemanticIconKind.FlameSpark,
                        0x1F451 => SemanticIconKind.Crown,
                        0x1F30A => SemanticIconKind.OceanWave,
                        0x1F494 => SemanticIconKind.BrokenHeart,
                        0x1F496 => SemanticIconKind.SparklingHeart,
                        0x1F4F1 => SemanticIconKind.Phone,
                        _ => SemanticIconKind.SparkStar
                    };
                    return true;
                }
                i++;
            }
            else if (rawWord[i] is >= '\u2600' and <= '\u27BF')
            {
                emojiCluster = rawWord.Substring(i, 1);
                mappedKind = rawWord[i] switch
                {
                    '✨' or '⭐' => SemanticIconKind.SparkStar,
                    '❤' => SemanticIconKind.HeartPulse,
                    '⚡' => SemanticIconKind.Lightning,
                    '❄' => SemanticIconKind.Snow,
                    '☀' => SemanticIconKind.Sun,
                    _ => SemanticIconKind.SparkStar
                };
                return true;
            }
        }
        return false;
    }

    public static string? GetPngSlug(SemanticIconKind kind) => kind switch
    {
        SemanticIconKind.Moon => "moon",
        SemanticIconKind.MidnightStars => "sparkles",
        SemanticIconKind.SparkStar => "star",
        SemanticIconKind.FlameSpark => "fire",
        SemanticIconKind.RainDrop => "rain",
        SemanticIconKind.Droplet => "drop",
        SemanticIconKind.HeartPulse => "heart",
        SemanticIconKind.SparklingHeart => "sparkling_heart",
        SemanticIconKind.BrokenHeart => "broken_heart",
        SemanticIconKind.Crown => "crown",
        SemanticIconKind.Phone => "phone",
        SemanticIconKind.OceanWave => "ocean",
        SemanticIconKind.StreetRoad or SemanticIconKind.RoadBend => "road",
        SemanticIconKind.Sun => "sun",
        SemanticIconKind.Lightning => "lightning",
        SemanticIconKind.Cloud => "cloud",
        SemanticIconKind.Snow => "snow",
        SemanticIconKind.Blossom => "blossom",
        SemanticIconKind.Rose => "rose",
        SemanticIconKind.TreeBranch => "tree",
        SemanticIconKind.Butterfly => "butterfly",
        SemanticIconKind.Bird => "bird",
        SemanticIconKind.MusicNote => "music",
        SemanticIconKind.Headphones => "headphones",
        SemanticIconKind.Mic => "mic",
        SemanticIconKind.Guitar => "guitar",
        SemanticIconKind.ClockTime => "clock",
        SemanticIconKind.Hourglass => "hourglass",
        SemanticIconKind.Key => "key",
        SemanticIconKind.Lock => "lock",
        SemanticIconKind.Gem => "gem",
        SemanticIconKind.Money => "money",
        SemanticIconKind.Plane => "plane",
        SemanticIconKind.Car => "car",
        SemanticIconKind.Rocket => "rocket",
        SemanticIconKind.Boat => "boat",
        SemanticIconKind.Home => "home",
        SemanticIconKind.City => "city",
        SemanticIconKind.Bridge => "bridge",
        SemanticIconKind.WindowPane => "window",
        SemanticIconKind.WindowSeat => "seat",
        SemanticIconKind.PaperSheet or SemanticIconKind.OrigamiFold => "paper",
        SemanticIconKind.Book => "book",
        SemanticIconKind.BookmarkSave => "bookmark",
        SemanticIconKind.CompassNorth => "compass",
        SemanticIconKind.Map => "map",
        SemanticIconKind.Pin => "pin",
        SemanticIconKind.LanternLight => "light",
        SemanticIconKind.Candle => "candle",
        SemanticIconKind.Camera => "camera",
        SemanticIconKind.Film => "film",
        SemanticIconKind.Tv => "tv",
        SemanticIconKind.Mirror => "mirror",
        SemanticIconKind.Crystal => "crystal",
        SemanticIconKind.Ghost => "ghost",
        SemanticIconKind.Cool => "cool",
        SemanticIconKind.Angel => "angel",
        SemanticIconKind.Eyes => "eyes",
        SemanticIconKind.Footprints => "footprints",
        SemanticIconKind.Trophy => "trophy",
        SemanticIconKind.Party => "party",
        SemanticIconKind.Balloon => "balloon",
        SemanticIconKind.Ribbon => "ribbon",
        _ => null
    };

    public static string GetUnicodeEmoji(SemanticIconKind kind) => kind switch
    {
        SemanticIconKind.Moon => "🌙",
        SemanticIconKind.MidnightStars => "✨",
        SemanticIconKind.SparkStar => "🌟",
        SemanticIconKind.FlameSpark => "🔥",
        SemanticIconKind.RainDrop => "🌧️",
        SemanticIconKind.Droplet => "💧",
        SemanticIconKind.HeartPulse => "❤️",
        SemanticIconKind.SparklingHeart => "💖",
        SemanticIconKind.BrokenHeart => "💔",
        SemanticIconKind.Crown => "👑",
        SemanticIconKind.Phone => "📱",
        SemanticIconKind.OceanWave => "🌊",
        SemanticIconKind.StreetRoad or SemanticIconKind.RoadBend => "🛣️",
        SemanticIconKind.Sun => "☀️",
        SemanticIconKind.Lightning => "⚡",
        SemanticIconKind.Cloud => "☁️",
        SemanticIconKind.Snow => "❄️",
        SemanticIconKind.Blossom => "🌸",
        SemanticIconKind.Rose => "🌹",
        SemanticIconKind.TreeBranch => "🌳",
        SemanticIconKind.Butterfly => "🦋",
        SemanticIconKind.Bird => "🕊️",
        SemanticIconKind.MusicNote => "🎶",
        SemanticIconKind.Headphones => "🎧",
        SemanticIconKind.Mic => "🎤",
        SemanticIconKind.Guitar => "🎸",
        SemanticIconKind.ClockTime => "⏰",
        SemanticIconKind.Hourglass => "⌛",
        SemanticIconKind.Key => "🔑",
        SemanticIconKind.Lock => "🔒",
        SemanticIconKind.Gem => "💎",
        SemanticIconKind.Money => "💸",
        SemanticIconKind.Plane => "✈️",
        SemanticIconKind.Car => "🚗",
        SemanticIconKind.Rocket => "🚀",
        SemanticIconKind.Boat => "⛵",
        SemanticIconKind.Home => "🏠",
        SemanticIconKind.City => "🌆",
        SemanticIconKind.Bridge => "🌉",
        SemanticIconKind.WindowPane => "🪟",
        SemanticIconKind.WindowSeat => "🪑",
        SemanticIconKind.PaperSheet or SemanticIconKind.OrigamiFold => "📄",
        SemanticIconKind.Book => "📖",
        SemanticIconKind.BookmarkSave => "🔖",
        SemanticIconKind.CompassNorth => "🧭",
        SemanticIconKind.Map => "🗺️",
        SemanticIconKind.Pin => "📍",
        SemanticIconKind.LanternLight => "💡",
        SemanticIconKind.Candle => "🕯️",
        SemanticIconKind.Camera => "📸",
        SemanticIconKind.Film => "🎞️",
        SemanticIconKind.Tv => "📺",
        SemanticIconKind.Mirror => "🪞",
        SemanticIconKind.Crystal => "🔮",
        SemanticIconKind.Ghost => "👻",
        SemanticIconKind.Cool => "😎",
        SemanticIconKind.Angel => "😇",
        SemanticIconKind.Eyes => "👀",
        SemanticIconKind.Footprints => "👣",
        SemanticIconKind.Trophy => "🏆",
        SemanticIconKind.Party => "🎉",
        SemanticIconKind.Balloon => "🎈",
        SemanticIconKind.Ribbon => "🎀",
        _ => string.Empty
    };

    public static bool TryMatch(string? rawWord, out SemanticIconKind icon)
    {
        icon = SemanticIconKind.None;
        if (string.IsNullOrWhiteSpace(rawWord))
        {
            return false;
        }

        string cleaned = StripPunctuation(rawWord);
        if (cleaned.Length == 0 || s_stopwords.Contains(cleaned) || !IsFamilyFriendlySafe(cleaned))
        {
            return false;
        }

        if (s_lexicon.TryGetValue(cleaned, out icon))
        {
            return true;
        }

        // Check CJK character containment when a multi-char token contains a known Kanji/Hanzi
        foreach (char c in cleaned)
        {
            if (c >= '\u4E00' && c <= '\u9FFF')
            {
                string single = c.ToString();
                if (s_lexicon.TryGetValue(single, out icon))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static SemanticIconKind MatchFirstInText(string? phraseText)
    {
        if (string.IsNullOrWhiteSpace(phraseText))
        {
            return SemanticIconKind.None;
        }

        string[] parts = phraseText.Split([' ', '\t', ',', '.', ';', ':', '!', '?', '(', ')', '"', '\''], StringSplitOptions.RemoveEmptyEntries);
        foreach (string part in parts)
        {
            if (TryMatch(part, out SemanticIconKind kind))
            {
                return kind;
            }
        }
        return SemanticIconKind.None;
    }

    /// <summary>
    /// Draws the specified semantic vector icon centered at <paramref name="center"/> with diameter <paramref name="sizeDip"/>
    /// and consistent stroke weight <paramref name="strokeWidthDip"/>.
    /// </summary>
    public static void DrawIcon(
        ID2D1DeviceContext context,
        SemanticIconKind kind,
        Vector2 center,
        float sizeDip,
        Color4 color,
        float strokeWidthDip = 1.75f,
        bool drawSubtleFrame = true)
    {
        if (kind == SemanticIconKind.None || sizeDip <= 2f || color.A <= 0.005f)
        {
            return;
        }

        float r = sizeDip * 0.44f;
        float stroke = Math.Max(1.25f, strokeWidthDip);

        using ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(color);
        using ID2D1StrokeStyle strokeStyle = context.Factory.CreateStrokeStyle(new StrokeStyleProperties
        {
            StartCap = CapStyle.Round,
            EndCap = CapStyle.Round,
            LineJoin = LineJoin.Round
        });

        if (drawSubtleFrame)
        {
            Color4 frameFill = new(color.R, color.G, color.B, color.A * 0.10f);
            Color4 frameRing = new(color.R, color.G, color.B, color.A * 0.24f);
            using ID2D1SolidColorBrush fillBrush = context.CreateSolidColorBrush(frameFill);
            using ID2D1SolidColorBrush ringBrush = context.CreateSolidColorBrush(frameRing);
            float outerR = sizeDip * 0.52f;
            context.FillEllipse(new Ellipse(center, outerR, outerR), fillBrush);
            context.DrawEllipse(new Ellipse(center, outerR, outerR), ringBrush, Math.Max(1.0f, stroke * 0.6f));
        }

        switch (kind)
        {
            case SemanticIconKind.Moon:
                DrawCrescentMoon(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.MidnightStars:
                DrawMidnightStars(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.OrigamiFold:
                DrawOrigamiFold(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.PaperSheet:
                DrawPaperSheet(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.StreetRoad:
                DrawStreetRoad(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.RoadBend:
                DrawRoadBend(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.ConvergeMeet:
                DrawConvergeMeet(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.WindowPane:
                DrawWindowPane(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.WindowSeat:
                DrawWindowSeat(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.LanternLight:
                DrawLanternLight(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.BookmarkSave:
                DrawBookmarkSave(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.CompassNorth:
                DrawCompassNorth(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.OceanWave:
                DrawOceanWave(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.HeartPulse:
                DrawHeartPulse(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.FlameSpark:
                DrawFlameSpark(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.RainDrop:
                DrawRainDrop(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.ClockTime:
                DrawClockTime(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.MusicNote:
                DrawMusicNote(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.TreeBranch:
                DrawTreeBranch(context, brush, strokeStyle, center, r, stroke);
                break;

            case SemanticIconKind.SparkStar:
            default:
                DrawSparkStar(context, brush, strokeStyle, center, r, stroke);
                break;
        }
    }

    private static void DrawCrescentMoon(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 top = new(c.X + r * 0.12f, c.Y - r * 0.86f);
            Vector2 bottom = new(c.X + r * 0.12f, c.Y + r * 0.86f);
            sink.BeginFigure(top, FigureBegin.Hollow);
            // Outer crescent arc
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.96f, c.Y - r * 0.72f),
                Point2 = new Vector2(c.X - r * 0.96f, c.Y + r * 0.72f),
                Point3 = bottom
            });
            // Inner cutout curve
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.34f, c.Y + r * 0.46f),
                Point2 = new Vector2(c.X - r * 0.34f, c.Y - r * 0.46f),
                Point3 = top
            });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
        ctx.FillEllipse(new Ellipse(new Vector2(c.X + r * 0.46f, c.Y - r * 0.26f), sw * 0.75f, sw * 0.75f), brush);
    }

    private static void DrawMidnightStars(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        DrawFourPointDiamond(ctx, brush, style, new Vector2(c.X - r * 0.18f, c.Y + r * 0.08f), r * 0.72f, sw);
        DrawFourPointDiamond(ctx, brush, style, new Vector2(c.X + r * 0.48f, c.Y - r * 0.44f), r * 0.38f, sw * 0.85f);
        ctx.FillEllipse(new Ellipse(new Vector2(c.X - r * 0.56f, c.Y - r * 0.48f), sw * 0.7f, sw * 0.7f), brush);
    }

    private static void DrawOrigamiFold(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        Vector2 top = new(c.X, c.Y - r * 0.86f);
        Vector2 right = new(c.X + r * 0.86f, c.Y - r * 0.05f);
        Vector2 bottom = new(c.X, c.Y + r * 0.86f);
        Vector2 left = new(c.X - r * 0.86f, c.Y - r * 0.05f);
        Vector2 mid = new(c.X + r * 0.16f, c.Y - r * 0.05f);

        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(top, FigureBegin.Hollow);
            sink.AddLine(right);
            sink.AddLine(bottom);
            sink.AddLine(left);
            sink.EndFigure(FigureEnd.Closed);

            sink.BeginFigure(top, FigureBegin.Hollow);
            sink.AddLine(mid);
            sink.AddLine(bottom);
            sink.EndFigure(FigureEnd.Open);

            sink.BeginFigure(left, FigureBegin.Hollow);
            sink.AddLine(right);
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawPaperSheet(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        float w = r * 0.64f;
        float h = r * 0.82f;
        float fold = r * 0.38f;
        Vector2 tl = new(c.X - w, c.Y - h);
        Vector2 trFold = new(c.X + w - fold, c.Y - h);
        Vector2 trEdge = new(c.X + w, c.Y - h + fold);
        Vector2 br = new(c.X + w, c.Y + h);
        Vector2 bl = new(c.X - w, c.Y + h);
        Vector2 cornerIn = new(c.X + w - fold, c.Y - h + fold);

        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(tl, FigureBegin.Hollow);
            sink.AddLine(trFold);
            sink.AddLine(trEdge);
            sink.AddLine(br);
            sink.AddLine(bl);
            sink.EndFigure(FigureEnd.Closed);

            sink.BeginFigure(trFold, FigureBegin.Hollow);
            sink.AddLine(cornerIn);
            sink.AddLine(trEdge);
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
        ctx.DrawLine(new Vector2(c.X - w * 0.52f, c.Y + h * 0.08f), new Vector2(c.X + w * 0.52f, c.Y + h * 0.08f), brush, sw * 0.85f, style);
        ctx.DrawLine(new Vector2(c.X - w * 0.52f, c.Y + h * 0.44f), new Vector2(c.X + w * 0.25f, c.Y + h * 0.44f), brush, sw * 0.85f, style);
    }

    private static void DrawStreetRoad(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        ctx.DrawLine(new Vector2(c.X - r * 0.28f, c.Y - r * 0.78f), new Vector2(c.X - r * 0.78f, c.Y + r * 0.78f), brush, sw, style);
        ctx.DrawLine(new Vector2(c.X + r * 0.28f, c.Y - r * 0.78f), new Vector2(c.X + r * 0.78f, c.Y + r * 0.78f), brush, sw, style);
        ctx.DrawLine(new Vector2(c.X, c.Y - r * 0.55f), new Vector2(c.X, c.Y - r * 0.18f), brush, sw * 0.85f, style);
        ctx.DrawLine(new Vector2(c.X, c.Y + r * 0.16f), new Vector2(c.X, c.Y + r * 0.64f), brush, sw * 0.85f, style);
    }

    private static void DrawRoadBend(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 start = new(c.X - r * 0.65f, c.Y + r * 0.75f);
            Vector2 end = new(c.X + r * 0.68f, c.Y - r * 0.62f);
            sink.BeginFigure(start, FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.65f, c.Y - r * 0.15f),
                Point2 = new Vector2(c.X + r * 0.62f, c.Y + r * 0.25f),
                Point3 = end
            });
            sink.EndFigure(FigureEnd.Open);

            // Arrowhead at bend exit
            sink.BeginFigure(new Vector2(end.X - r * 0.42f, end.Y - r * 0.04f), FigureBegin.Hollow);
            sink.AddLine(end);
            sink.AddLine(new Vector2(end.X + r * 0.02f, end.Y + r * 0.42f));
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawConvergeMeet(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        ctx.DrawEllipse(new Ellipse(new Vector2(c.X - r * 0.28f, c.Y), r * 0.52f, r * 0.52f), brush, sw, style);
        ctx.DrawEllipse(new Ellipse(new Vector2(c.X + r * 0.28f, c.Y), r * 0.52f, r * 0.52f), brush, sw, style);
    }

    private static void DrawWindowPane(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        float w = r * 0.72f;
        float h = r * 0.78f;
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 bl = new(c.X - w, c.Y + h);
            Vector2 tl = new(c.X - w, c.Y - h * 0.15f);
            Vector2 tr = new(c.X + w, c.Y - h * 0.15f);
            Vector2 br = new(c.X + w, c.Y + h);
            sink.BeginFigure(bl, FigureBegin.Hollow);
            sink.AddLine(tl);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - w, c.Y - h * 1.05f),
                Point2 = new Vector2(c.X + w, c.Y - h * 1.05f),
                Point3 = tr
            });
            sink.AddLine(br);
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
        ctx.DrawLine(new Vector2(c.X, c.Y - h * 0.82f), new Vector2(c.X, c.Y + h), brush, sw * 0.85f, style);
        ctx.DrawLine(new Vector2(c.X - w, c.Y + h * 0.22f), new Vector2(c.X + w, c.Y + h * 0.22f), brush, sw * 0.85f, style);
    }

    private static void DrawWindowSeat(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        // Minimalist modernist lounge chair / window seat profile
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(new Vector2(c.X - r * 0.56f, c.Y - r * 0.78f), FigureBegin.Hollow);
            sink.AddLine(new Vector2(c.X - r * 0.42f, c.Y + r * 0.15f));
            sink.AddLine(new Vector2(c.X + r * 0.62f, c.Y + r * 0.15f));
            sink.EndFigure(FigureEnd.Open);

            sink.BeginFigure(new Vector2(c.X - r * 0.56f, c.Y + r * 0.78f), FigureBegin.Hollow);
            sink.AddLine(new Vector2(c.X - r * 0.36f, c.Y + r * 0.15f));
            sink.EndFigure(FigureEnd.Open);

            sink.BeginFigure(new Vector2(c.X + r * 0.44f, c.Y + r * 0.15f), FigureBegin.Hollow);
            sink.AddLine(new Vector2(c.X + r * 0.58f, c.Y + r * 0.78f));
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawLanternLight(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        float coreR = r * 0.36f;
        ctx.DrawEllipse(new Ellipse(c, coreR, coreR), brush, sw, style);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * (MathF.PI * 0.25f);
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            float inner = r * 0.56f;
            float outer = (i & 1) == 0 ? r * 0.90f : r * 0.76f;
            ctx.DrawLine(new Vector2(c.X + cos * inner, c.Y + sin * inner), new Vector2(c.X + cos * outer, c.Y + sin * outer), brush, sw * 0.9f, style);
        }
    }

    private static void DrawBookmarkSave(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        float w = r * 0.56f;
        float h = r * 0.80f;
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(new Vector2(c.X - w, c.Y - h), FigureBegin.Hollow);
            sink.AddLine(new Vector2(c.X + w, c.Y - h));
            sink.AddLine(new Vector2(c.X + w, c.Y + h));
            sink.AddLine(new Vector2(c.X, c.Y + h * 0.38f));
            sink.AddLine(new Vector2(c.X - w, c.Y + h));
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawCompassNorth(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        ctx.DrawEllipse(new Ellipse(c, r * 0.84f, r * 0.84f), brush, sw * 0.9f, style);
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            sink.BeginFigure(new Vector2(c.X, c.Y - r * 0.58f), FigureBegin.Hollow);
            sink.AddLine(new Vector2(c.X + r * 0.24f, c.Y));
            sink.AddLine(new Vector2(c.X, c.Y + r * 0.58f));
            sink.AddLine(new Vector2(c.X - r * 0.24f, c.Y));
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawOceanWave(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        for (int row = -1; row <= 1; row += 2)
        {
            float y = c.Y + row * r * 0.28f;
            using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
            using (ID2D1GeometrySink sink = geo.Open())
            {
                sink.BeginFigure(new Vector2(c.X - r * 0.78f, y), FigureBegin.Hollow);
                sink.AddBezier(new BezierSegment
                {
                    Point1 = new Vector2(c.X - r * 0.36f, y - r * 0.44f),
                    Point2 = new Vector2(c.X + r * 0.36f, y + r * 0.44f),
                    Point3 = new Vector2(c.X + r * 0.78f, y)
                });
                sink.EndFigure(FigureEnd.Open);
                sink.Close();
            }
            ctx.DrawGeometry(geo, brush, sw, style);
        }
    }

    private static void DrawHeartPulse(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 bottom = new(c.X, c.Y + r * 0.76f);
            Vector2 topDip = new(c.X, c.Y - r * 0.24f);
            sink.BeginFigure(topDip, FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.42f, c.Y - r * 0.86f),
                Point2 = new Vector2(c.X - r * 1.05f, c.Y - r * 0.05f),
                Point3 = bottom
            });
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X + r * 1.05f, c.Y - r * 0.05f),
                Point2 = new Vector2(c.X + r * 0.42f, c.Y - r * 0.86f),
                Point3 = topDip
            });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawFlameSpark(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 tip = new(c.X + r * 0.06f, c.Y - r * 0.86f);
            Vector2 basePt = new(c.X, c.Y + r * 0.82f);
            sink.BeginFigure(tip, FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X + r * 0.78f, c.Y - r * 0.20f),
                Point2 = new Vector2(c.X + r * 0.64f, c.Y + r * 0.76f),
                Point3 = basePt
            });
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.68f, c.Y + r * 0.76f),
                Point2 = new Vector2(c.X - r * 0.64f, c.Y - r * 0.26f),
                Point3 = tip
            });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawRainDrop(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 tip = new(c.X, c.Y - r * 0.84f);
            Vector2 bottom = new(c.X, c.Y + r * 0.80f);
            sink.BeginFigure(tip, FigureBegin.Hollow);
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X + r * 0.68f, c.Y - r * 0.05f),
                Point2 = new Vector2(c.X + r * 0.62f, c.Y + r * 0.78f),
                Point3 = bottom
            });
            sink.AddBezier(new BezierSegment
            {
                Point1 = new Vector2(c.X - r * 0.62f, c.Y + r * 0.78f),
                Point2 = new Vector2(c.X - r * 0.68f, c.Y - r * 0.05f),
                Point3 = tip
            });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static void DrawClockTime(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        ctx.DrawEllipse(new Ellipse(c, r * 0.84f, r * 0.84f), brush, sw, style);
        ctx.DrawLine(c, new Vector2(c.X, c.Y - r * 0.48f), brush, sw, style);
        ctx.DrawLine(c, new Vector2(c.X + r * 0.36f, c.Y + r * 0.20f), brush, sw, style);
    }

    private static void DrawMusicNote(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        Vector2 headL = new(c.X - r * 0.42f, c.Y + r * 0.44f);
        Vector2 headR = new(c.X + r * 0.34f, c.Y + r * 0.28f);
        ctx.DrawEllipse(new Ellipse(headL, r * 0.24f, r * 0.18f), brush, sw, style);
        ctx.DrawEllipse(new Ellipse(headR, r * 0.24f, r * 0.18f), brush, sw, style);
        ctx.DrawLine(new Vector2(headL.X + r * 0.22f, headL.Y), new Vector2(headL.X + r * 0.22f, c.Y - r * 0.56f), brush, sw, style);
        ctx.DrawLine(new Vector2(headR.X + r * 0.22f, headR.Y), new Vector2(headR.X + r * 0.22f, c.Y - r * 0.70f), brush, sw, style);
        ctx.DrawLine(new Vector2(headL.X + r * 0.22f, c.Y - r * 0.56f), new Vector2(headR.X + r * 0.22f, c.Y - r * 0.70f), brush, sw * 1.15f, style);
    }

    private static void DrawTreeBranch(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        ctx.DrawLine(new Vector2(c.X - r * 0.45f, c.Y + r * 0.76f), new Vector2(c.X + r * 0.45f, c.Y - r * 0.68f), brush, sw, style);
        ctx.DrawLine(new Vector2(c.X - r * 0.08f, c.Y + r * 0.18f), new Vector2(c.X - r * 0.56f, c.Y - r * 0.22f), brush, sw, style);
        ctx.DrawLine(new Vector2(c.X + r * 0.14f, c.Y - r * 0.18f), new Vector2(c.X + r * 0.64f, c.Y - r * 0.04f), brush, sw, style);
        ctx.FillEllipse(new Ellipse(new Vector2(c.X + r * 0.48f, c.Y - r * 0.72f), sw * 0.95f, sw * 0.95f), brush);
        ctx.FillEllipse(new Ellipse(new Vector2(c.X - r * 0.58f, c.Y - r * 0.24f), sw * 0.85f, sw * 0.85f), brush);
        ctx.FillEllipse(new Ellipse(new Vector2(c.X + r * 0.66f, c.Y - r * 0.04f), sw * 0.85f, sw * 0.85f), brush);
    }

    private static void DrawSparkStar(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        DrawFourPointDiamond(ctx, brush, style, c, r * 0.86f, sw);
    }

    private static void DrawFourPointDiamond(ID2D1DeviceContext ctx, ID2D1Brush brush, ID2D1StrokeStyle style, Vector2 c, float r, float sw)
    {
        float k = r * 0.26f;
        using ID2D1PathGeometry geo = ctx.Factory.CreatePathGeometry();
        using (ID2D1GeometrySink sink = geo.Open())
        {
            Vector2 top = new(c.X, c.Y - r);
            Vector2 right = new(c.X + r, c.Y);
            Vector2 bottom = new(c.X, c.Y + r);
            Vector2 left = new(c.X - r, c.Y);

            sink.BeginFigure(top, FigureBegin.Hollow);
            sink.AddQuadraticBezier(new QuadraticBezierSegment { Point1 = new Vector2(c.X + k, c.Y - k), Point2 = right });
            sink.AddQuadraticBezier(new QuadraticBezierSegment { Point1 = new Vector2(c.X + k, c.Y + k), Point2 = bottom });
            sink.AddQuadraticBezier(new QuadraticBezierSegment { Point1 = new Vector2(c.X - k, c.Y + k), Point2 = left });
            sink.AddQuadraticBezier(new QuadraticBezierSegment { Point1 = new Vector2(c.X - k, c.Y - k), Point2 = top });
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        ctx.DrawGeometry(geo, brush, sw, style);
    }

    private static string StripPunctuation(string raw)
    {
        int start = 0;
        int end = raw.Length - 1;
        while (start <= end && (char.IsPunctuation(raw[start]) || char.IsWhiteSpace(raw[start]) || char.IsSymbol(raw[start])))
        {
            start++;
        }
        while (end >= start && (char.IsPunctuation(raw[end]) || char.IsWhiteSpace(raw[end]) || char.IsSymbol(raw[end])))
        {
            end--;
        }
        return start <= end ? raw.Substring(start, end - start + 1) : string.Empty;
    }
}
