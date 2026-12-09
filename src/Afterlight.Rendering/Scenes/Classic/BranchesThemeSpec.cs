using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Motion;
using Afterlight.Core.Typography;

namespace Afterlight.Rendering.Scenes.Classic;

public enum BranchesTheme
{
    Auto = 0,
    Sakura = 1,
    WhiteRainforest = 2,
    MagicalGlowy = 3,
    Golden = 4,
    OnFire = 5,
    MoonlitSilver = 6
}

public enum BranchesParticleKind
{
    SakuraPetals,
    RainforestPollenAndShafts,
    BioluminescentSpores,
    GoldenDustMotes,
    RisingEmbers,
    MoonlitFireflies
}

public readonly record struct BranchesThemeSpec(
    BranchesTheme Theme,
    string Name,
    RgbaColor BackdropTint,
    RgbaColor BarkDark,
    RgbaColor BarkLight,
    RgbaColor BarkRim,
    RgbaColor BlossomPrimary,
    RgbaColor BlossomSecondary,
    RgbaColor BlossomCore,
    RgbaColor ParticlePrimary,
    RgbaColor ParticleSecondary,
    RgbaColor MistColor,
    RgbaColor TextPrimary,
    RgbaColor TextSecondary,
    BranchesParticleKind ParticleKind)
{
    public static readonly BranchesTheme[] ConcreteThemes =
    [
        BranchesTheme.Sakura,
        BranchesTheme.WhiteRainforest,
        BranchesTheme.MagicalGlowy,
        BranchesTheme.Golden,
        BranchesTheme.OnFire,
        BranchesTheme.MoonlitSilver
    ];

    public static BranchesTheme ResolveConcreteTheme(BranchesTheme requested, uint songSeed, SongSection section)
    {
        if (requested != BranchesTheme.Auto)
        {
            return requested;
        }

        if (section == SongSection.Bridge)
        {
            return BranchesTheme.MoonlitSilver;
        }

        int baseIdx = (int)(songSeed % (uint)ConcreteThemes.Length);
        return ConcreteThemes[baseIdx];
    }

    public static BranchesThemeSpec GetSpec(BranchesTheme concreteTheme) => concreteTheme switch
    {
        BranchesTheme.Sakura => new(
            Theme: BranchesTheme.Sakura,
            Name: "Sakura",
            BackdropTint: RgbaColor.FromHex("#08050A"),
            BarkDark: RgbaColor.FromHex("#2E1C22"),
            BarkLight: RgbaColor.FromHex("#6B3D4A"),
            BarkRim: RgbaColor.FromHex("#FFB5CC"),
            BlossomPrimary: RgbaColor.FromHex("#FFC9DA"),
            BlossomSecondary: RgbaColor.FromHex("#FF9DBB"),
            BlossomCore: RgbaColor.FromHex("#FFE8F0"),
            ParticlePrimary: RgbaColor.FromHex("#FFC9DA"),
            ParticleSecondary: RgbaColor.FromHex("#FF9DBB"),
            MistColor: RgbaColor.FromHex("#3A1A2C"),
            TextPrimary: RgbaColor.FromHex("#FFF6F9"),
            TextSecondary: RgbaColor.FromHex("#D6B6C4"),
            ParticleKind: BranchesParticleKind.SakuraPetals),

        BranchesTheme.WhiteRainforest => new(
            Theme: BranchesTheme.WhiteRainforest,
            Name: "White Rainforest",
            BackdropTint: RgbaColor.FromHex("#05080A"),
            BarkDark: RgbaColor.FromHex("#2C3834"),
            BarkLight: RgbaColor.FromHex("#C9CFC8"),
            BarkRim: RgbaColor.FromHex("#5FE3B0"),
            BlossomPrimary: RgbaColor.FromHex("#F2F4EE"),
            BlossomSecondary: RgbaColor.FromHex("#5FE3B0"),
            BlossomCore: RgbaColor.FromHex("#FFFFFF"),
            ParticlePrimary: RgbaColor.FromHex("#E6F7EE"),
            ParticleSecondary: RgbaColor.FromHex("#5FE3B0"),
            MistColor: RgbaColor.FromHex("#1A3A33"),
            TextPrimary: RgbaColor.FromHex("#F4F8F4"),
            TextSecondary: RgbaColor.FromHex("#B5C9C0"),
            ParticleKind: BranchesParticleKind.RainforestPollenAndShafts),

        BranchesTheme.MagicalGlowy => new(
            Theme: BranchesTheme.MagicalGlowy,
            Name: "Magical Glowy",
            BackdropTint: RgbaColor.FromHex("#04030C"),
            BarkDark: RgbaColor.FromHex("#1C183A"),
            BarkLight: RgbaColor.FromHex("#4E3D8A"),
            BarkRim: RgbaColor.FromHex("#6AE9FF"),
            BlossomPrimary: RgbaColor.FromHex("#6AE9FF"),
            BlossomSecondary: RgbaColor.FromHex("#9B6BFF"),
            BlossomCore: RgbaColor.FromHex("#E8FDFF"),
            ParticlePrimary: RgbaColor.FromHex("#6AE9FF"),
            ParticleSecondary: RgbaColor.FromHex("#9B6BFF"),
            MistColor: RgbaColor.FromHex("#1E174E"),
            TextPrimary: RgbaColor.FromHex("#F2FBFF"),
            TextSecondary: RgbaColor.FromHex("#B4BAE8"),
            ParticleKind: BranchesParticleKind.BioluminescentSpores),

        BranchesTheme.Golden => new(
            Theme: BranchesTheme.Golden,
            Name: "Golden",
            BackdropTint: RgbaColor.FromHex("#0A0703"),
            BarkDark: RgbaColor.FromHex("#422D0B"),
            BarkLight: RgbaColor.FromHex("#9B6F20"),
            BarkRim: RgbaColor.FromHex("#FFD27A"),
            BlossomPrimary: RgbaColor.FromHex("#FFD27A"),
            BlossomSecondary: RgbaColor.FromHex("#FFB347"),
            BlossomCore: RgbaColor.FromHex("#FFF4D4"),
            ParticlePrimary: RgbaColor.FromHex("#FFD27A"),
            ParticleSecondary: RgbaColor.FromHex("#FFB347"),
            MistColor: RgbaColor.FromHex("#3D2A0C"),
            TextPrimary: RgbaColor.FromHex("#FFF9EB"),
            TextSecondary: RgbaColor.FromHex("#D8C094"),
            ParticleKind: BranchesParticleKind.GoldenDustMotes),

        BranchesTheme.OnFire => new(
            Theme: BranchesTheme.OnFire,
            Name: "On Fire",
            BackdropTint: RgbaColor.FromHex("#0A0503"),
            BarkDark: RgbaColor.FromHex("#24120D"),
            BarkLight: RgbaColor.FromHex("#642A18"),
            BarkRim: RgbaColor.FromHex("#FF8A3D"),
            BlossomPrimary: RgbaColor.FromHex("#FFB347"),
            BlossomSecondary: RgbaColor.FromHex("#FF5A1F"),
            BlossomCore: RgbaColor.FromHex("#FFF2CC"),
            ParticlePrimary: RgbaColor.FromHex("#FFB347"),
            ParticleSecondary: RgbaColor.FromHex("#FF5A1F"),
            MistColor: RgbaColor.FromHex("#3E170B"),
            TextPrimary: RgbaColor.FromHex("#FFF6EE"),
            TextSecondary: RgbaColor.FromHex("#D6AC96"),
            ParticleKind: BranchesParticleKind.RisingEmbers),

        _ => new(
            Theme: BranchesTheme.MoonlitSilver,
            Name: "Moonlit Silver",
            BackdropTint: RgbaColor.FromHex("#03060D"),
            BarkDark: RgbaColor.FromHex("#222C42"),
            BarkLight: RgbaColor.FromHex("#607496"),
            BarkRim: RgbaColor.FromHex("#DDE6F5"),
            BlossomPrimary: RgbaColor.FromHex("#DDE6F5"),
            BlossomSecondary: RgbaColor.FromHex("#8FA3C4"),
            BlossomCore: RgbaColor.FromHex("#FFFFFF"),
            ParticlePrimary: RgbaColor.FromHex("#DDE6F5"),
            ParticleSecondary: RgbaColor.FromHex("#8FA3C4"),
            MistColor: RgbaColor.FromHex("#142442"),
            TextPrimary: RgbaColor.FromHex("#F4F8FF"),
            TextSecondary: RgbaColor.FromHex("#A8BAD8"),
            ParticleKind: BranchesParticleKind.MoonlitFireflies)
    };
}

public readonly record struct TaperedBranchSegment(
    Vector2 P0,
    Vector2 P1,
    Vector2 P2,
    float StartWidthDip,
    float EndWidthDip,
    int WordIndex,
    int DepthLevel,
    float SwayWeight,
    float PhaseSeed);

public readonly record struct BranchWordAnchor(
    int WordIndex,
    Vector2 Position,
    float Side,
    TypeTier Tier,
    float Importance,
    float SwayWeight,
    float PhaseSeed,
    float BlossomScale);

public readonly record struct BranchesTreePlan(
    Vector2 RootPoint,
    float TrunkBaseWidthDip,
    float MinTwigWidthDip,
    IReadOnlyList<TaperedBranchSegment> MainSegments,
    IReadOnlyList<TaperedBranchSegment> DecorativeTwigs,
    IReadOnlyList<BranchWordAnchor> WordAnchors,
    IReadOnlyList<TaperedBranchSegment> BackgroundTrees,
    IReadOnlyList<TaperedBranchSegment> ForegroundBranches);

public static class BranchesTreePlanner
{
    internal static BranchesTreePlan Build(
        in ClassicPhraseView phrase,
        uint songSeed,
        float widthDip,
        float heightDip,
        SongSection section)
    {
        int wordCount = phrase.Words.Count;
        ulong phraseSeed = SeedHelper.ComputePhraseSeed(songSeed, phrase.LineIndex, phrase.FullText);
        var rng = new DeterministicRng((uint)(phraseSeed ^ (phraseSeed >> 32)) ^ ((uint)(phrase.LineIndex + 17) * 719u));

        // Bible S7: tapering thickness from trunk 3% -> twig 0.15% of display height
        float trunkBaseW = Math.Clamp(heightDip * 0.030f, 16f, 36f);
        float minTwigW = Math.Clamp(heightDip * 0.0015f, 1.1f, 2.4f);

        bool isBreakdown = section == SongSection.Bridge;
        bool isOutro = section == SongSection.Outro;
        bool isSingleOrShort = wordCount <= 2;

        // Vary root anchor & lean direction per phrase so no two trees are ever identical
        float rootOffsetNorm = isBreakdown || isSingleOrShort
            ? rng.NextFloat(-0.06f, 0.06f)
            : rng.NextFloat(-0.18f, 0.18f);
        Vector2 root = new(widthDip * (0.50f + rootOffsetNorm), heightDip * 1.03f);

        float leanDir = rootOffsetNorm >= 0f ? -1f : 1f;
        float canopySpreadX = widthDip * (isBreakdown ? 0.34f : 0.36f);
        float trunkTopY = heightDip * (isBreakdown ? 0.28f : 0.16f);
        float trunkStartY = isBreakdown || isSingleOrShort ? heightDip * 0.56f : heightDip * 0.72f;

        // Assign importance-driven type tiers (T1-T4)
        var lyricWords = new LyricWord[wordCount];
        for (int i = 0; i < wordCount; i++)
        {
            ClassicWordCue wCue = phrase.Words[i];
            lyricWords[i] = new LyricWord(wCue.Text, wCue.StartSeconds, wCue.EndSeconds, i);
        }
        float sectionEnergy = section == SongSection.Chorus ? 0.85f : (section == SongSection.Bridge ? 0.2f : 0.55f);
        TypeTier[] tiers = WordImportanceScorer.AssignPhraseTiers(lyricWords, sectionEnergy, section == SongSection.Chorus);

        // Ensure multi-word lines (>= 3 words) always have >= 3 distinct tiers (including T4 Hero + T1 Small)
        if (wordCount >= 3)
        {
            EnsureTierSpread(tiers, lyricWords);
        }

        var mainSegments = new List<TaperedBranchSegment>(Math.Max(10, wordCount * 3));
        var decorativeTwigs = new List<TaperedBranchSegment>(Math.Max(20, wordCount * 6));
        var wordAnchors = new List<BranchWordAnchor>(wordCount);

        // Graceful S-curved base trunk climbing smoothly from bottom edge up to first fork (never a straight pillar!)
        float firstForkY = trunkStartY;
        float baseCurveBend = leanDir * widthDip * (isBreakdown ? 0.095f : rng.NextFloat(0.055f, 0.088f));
        Vector2 firstFork = new(
            root.X + baseCurveBend * 0.72f,
            firstForkY);
        Vector2 baseCtrl = new(
            root.X - baseCurveBend * 0.65f,
            (root.Y + firstFork.Y) * 0.52f);

        float rootSegmentEndW = trunkBaseW * 0.68f;
        mainSegments.Add(new TaperedBranchSegment(
            P0: root,
            P1: baseCtrl,
            P2: firstFork,
            StartWidthDip: trunkBaseW,
            EndWidthDip: rootSegmentEndW,
            WordIndex: 0,
            DepthLevel: 0,
            SwayWeight: 0.18f,
            PhaseSeed: rng.NextFloat(0f, 6.28318f)));

        float waveFreq = rng.NextFloat(1.05f, 1.85f);
        float wavePhase = rng.NextFloat(0f, 6.28318f);
        float waveAmp = widthDip * rng.NextFloat(0.035f, 0.075f);
        float firstSide = rng.NextFloat(0f, 1f) < 0.5f ? -1f : 1f;

        Vector2 prevFork = firstFork;
        float prevTrunkW = rootSegmentEndW;

        for (int i = 0; i < wordCount; i++)
        {
            float tNorm = wordCount <= 1 ? 0.55f : (float)i / (wordCount - 1);
            float forkY = wordCount <= 1
                ? heightDip * 0.52f
                : trunkStartY - tNorm * (trunkStartY - trunkTopY);
            float noiseX = MathF.Sin(tNorm * MathF.PI * waveFreq + wavePhase) * waveAmp
                         + leanDir * tNorm * widthDip * 0.055f;
            float forkX = Math.Clamp(root.X + noiseX, widthDip * 0.28f, widthDip * 0.72f);
            Vector2 fork = (i == 0) ? firstFork : new Vector2(forkX, forkY);

            float nextTrunkW = Math.Max(minTwigW * 2.5f, trunkBaseW * (0.66f * MathF.Pow(1f - tNorm * 0.74f, 1.15f)));
            float swayW = 0.22f + tNorm * 0.65f;
            float phase = rng.NextFloat(0f, 6.28318f);

            if (i > 0)
            {
                // Tangent-smooth S-curve control point along the master trunk wave (eliminates sharp 60-deg bends!)
                float tMid = (i - 0.5f) / Math.Max(1, wordCount - 1);
                float midX = Math.Clamp(
                    root.X + MathF.Sin(tMid * MathF.PI * waveFreq + wavePhase) * waveAmp + leanDir * tMid * widthDip * 0.055f,
                    widthDip * 0.26f, widthDip * 0.74f);
                Vector2 tCtrl = new(midX, (prevFork.Y + fork.Y) * 0.5f);
                mainSegments.Add(new TaperedBranchSegment(
                    P0: prevFork,
                    P1: tCtrl,
                    P2: fork,
                    StartWidthDip: prevTrunkW,
                    EndWidthDip: nextTrunkW,
                    WordIndex: i,
                    DepthLevel: 0,
                    SwayWeight: swayW,
                    PhaseSeed: phase));
            }

            // Primary sweeping bough for word i
            float side = (i % 2 == 0) ? firstSide : -firstSide;
            TypeTier tier = tiers[i];
            float importance = WordImportanceScorer.ScoreWord(
                phrase.Words[i].Text,
                isLineEnd: i == wordCount - 1,
                hasIcon: false,
                isRepeatedHook: false,
                durationSeconds: phrase.Words[i].EndSeconds - phrase.Words[i].StartSeconds,
                audioEnergyAtWord: sectionEnergy);

            float boughLen = canopySpreadX * rng.NextFloat(0.46f, 0.72f);
            float boughRise = heightDip * rng.NextFloat(0.065f, 0.145f);

            // For single-word / breakdown / drop word-0, arch gracefully upward into mid-upper frame
            Vector2 tip;
            if (isBreakdown || wordCount == 1)
            {
                tip = new Vector2(
                    Math.Clamp(fork.X + side * widthDip * 0.14f, widthDip * 0.26f, widthDip * 0.74f),
                    heightDip * 0.36f);
            }
            else
            {
                tip = new Vector2(
                    Math.Clamp(fork.X + side * boughLen, widthDip * 0.16f, widthDip * 0.84f),
                    Math.Clamp(fork.Y - boughRise, heightDip * 0.14f, heightDip * 0.78f));
            }

            Vector2 bCtrl = new(
                fork.X + (tip.X - fork.X) * rng.NextFloat(0.38f, 0.58f),
                Math.Min(fork.Y, tip.Y) - heightDip * rng.NextFloat(0.022f, 0.055f));

            float boughStartW = Math.Max(minTwigW * 2.0f, nextTrunkW * rng.NextFloat(0.58f, 0.76f));
            float boughEndW = Math.Max(minTwigW * 1.15f, boughStartW * 0.20f);

            mainSegments.Add(new TaperedBranchSegment(
                P0: fork,
                P1: bCtrl,
                P2: tip,
                StartWidthDip: boughStartW,
                EndWidthDip: boughEndW,
                WordIndex: i,
                DepthLevel: 1,
                SwayWeight: swayW + 0.25f,
                PhaseSeed: phase + 0.8f));

            // Lush recursive canopy boughs & fine twigs (gives K05, K09, K10, K11 full fantasy-tree crown!)
            int subCount = (isBreakdown || wordCount == 1) ? 4 : (tier >= TypeTier.T3_Large ? 3 : 2);
            for (int s = 0; s < subCount; s++)
            {
                float u = 0.28f + s * (0.58f / Math.Max(1, subCount)) + rng.NextFloat(-0.05f, 0.05f);
                u = Math.Clamp(u, 0.20f, 0.88f);
                Vector2 subStart = (isBreakdown && s >= 2) ? fork : EvalQuad(fork, bCtrl, tip, u);
                Vector2 tangent = Vector2.Normalize(EvalQuadTangent(fork, bCtrl, tip, u));
                float subAngle = (s % 2 == 0 ? -1f : 1f) * rng.NextFloat(0.35f, 0.82f);
                Vector2 subDir = (isBreakdown && s >= 2)
                    ? Vector2.Normalize(new Vector2(-side * (0.7f + (s - 2) * 0.25f), -0.65f))
                    : Vector2.Normalize(Rotate(tangent, subAngle) + new Vector2(0f, -0.42f));

                float subLen = (isBreakdown || wordCount == 1 ? widthDip * 0.22f : boughLen) * rng.NextFloat(0.32f, 0.56f);
                Vector2 subEnd = subStart + subDir * subLen;
                Vector2 subCtrl = (subStart + subEnd) * 0.5f + new Vector2(0f, -subLen * 0.22f);
                float subStartW = Math.Max(minTwigW * 1.3f, Lerp(boughStartW, boughEndW, u) * 0.62f);
                float subEndW = minTwigW;

                decorativeTwigs.Add(new TaperedBranchSegment(
                    P0: subStart,
                    P1: subCtrl,
                    P2: subEnd,
                    StartWidthDip: subStartW,
                    EndWidthDip: subEndW,
                    WordIndex: i,
                    DepthLevel: 2,
                    SwayWeight: swayW + 0.45f,
                    PhaseSeed: phase + 1.5f + s * 0.8f));

                // Fine level-3 twig fork down to 0.15% height
                if (!isOutro && s < 2)
                {
                    Vector2 twigStart = EvalQuad(subStart, subCtrl, subEnd, 0.52f);
                    Vector2 twigDir = Vector2.Normalize(Rotate(subDir, -subAngle * 0.8f) + new Vector2(0f, -0.32f));
                    float twigLen = subLen * rng.NextFloat(0.38f, 0.60f);
                    Vector2 twigEnd = twigStart + twigDir * twigLen;
                    Vector2 twigCtrl = (twigStart + twigEnd) * 0.5f + new Vector2(0f, -twigLen * 0.16f);

                    decorativeTwigs.Add(new TaperedBranchSegment(
                        P0: twigStart,
                        P1: twigCtrl,
                        P2: twigEnd,
                        StartWidthDip: Math.Max(minTwigW, subStartW * 0.52f),
                        EndWidthDip: minTwigW * 0.85f,
                        WordIndex: i,
                        DepthLevel: 3,
                        SwayWeight: swayW + 0.65f,
                        PhaseSeed: phase + 2.6f + s));
                }
            }

            // On word 0, add full graceful canopy boughs (left, right, and arching upper crown) so early-phrase / drop / K09 / K11 trees always have a complete fantasy canopy!
            if (i == 0)
            {
                Vector2 oppTip = new(
                    Math.Clamp(fork.X - side * widthDip * rng.NextFloat(0.22f, 0.30f), widthDip * 0.14f, widthDip * 0.86f),
                    Math.Clamp(fork.Y - heightDip * rng.NextFloat(0.14f, 0.24f), heightDip * 0.18f, heightDip * 0.68f));
                Vector2 oppCtrl = new(
                    fork.X + (oppTip.X - fork.X) * 0.45f,
                    Math.Min(fork.Y, oppTip.Y) - heightDip * 0.05f);
                decorativeTwigs.Add(new TaperedBranchSegment(
                    P0: fork,
                    P1: oppCtrl,
                    P2: oppTip,
                    StartWidthDip: boughStartW * 0.86f,
                    EndWidthDip: minTwigW,
                    WordIndex: 0,
                    DepthLevel: 1,
                    SwayWeight: swayW + 0.30f,
                    PhaseSeed: phase + 3.1f));

                // Upper sweeping left-crown & right-crown branches
                Vector2 crownTip = new(
                    Math.Clamp(fork.X + leanDir * widthDip * 0.12f, widthDip * 0.22f, widthDip * 0.78f),
                    Math.Clamp(fork.Y - heightDip * 0.30f, heightDip * 0.14f, heightDip * 0.44f));
                Vector2 crownCtrl = new(fork.X - leanDir * widthDip * 0.04f, (fork.Y + crownTip.Y) * 0.5f);
                decorativeTwigs.Add(new TaperedBranchSegment(
                    P0: fork,
                    P1: crownCtrl,
                    P2: crownTip,
                    StartWidthDip: boughStartW * 0.78f,
                    EndWidthDip: minTwigW,
                    WordIndex: 0,
                    DepthLevel: 2,
                    SwayWeight: swayW + 0.40f,
                    PhaseSeed: phase + 4.2f));

                Vector2 crownTip2 = new(
                    Math.Clamp(fork.X - leanDir * widthDip * 0.16f, widthDip * 0.18f, widthDip * 0.82f),
                    Math.Clamp(fork.Y - heightDip * 0.26f, heightDip * 0.16f, heightDip * 0.48f));
                Vector2 crownCtrl2 = new(fork.X - leanDir * widthDip * 0.06f, (fork.Y + crownTip2.Y) * 0.46f);
                decorativeTwigs.Add(new TaperedBranchSegment(
                    P0: fork,
                    P1: crownCtrl2,
                    P2: crownTip2,
                    StartWidthDip: boughStartW * 0.72f,
                    EndWidthDip: minTwigW,
                    WordIndex: 0,
                    DepthLevel: 2,
                    SwayWeight: swayW + 0.42f,
                    PhaseSeed: phase + 5.1f));
            }

            float blossomScale = tier switch
            {
                TypeTier.T4_Hero => 1.45f,
                TypeTier.T3_Large => 1.18f,
                TypeTier.T2_Medium => 0.92f,
                _ => 0.74f
            };

            wordAnchors.Add(new BranchWordAnchor(
                WordIndex: i,
                Position: tip,
                Side: side,
                Tier: tier,
                Importance: importance,
                SwayWeight: swayW + 0.25f,
                PhaseSeed: phase + 0.8f,
                BlossomScale: blossomScale));

            prevFork = fork;
            prevTrunkW = nextTrunkW;
        }

        var bgTrees = BuildBackgroundTrees(widthDip, heightDip, songSeed, phrase.LineIndex, isBreakdown);
        var fgBranches = BuildForegroundFramingBranches(widthDip, heightDip, songSeed, phrase.LineIndex, isBreakdown);

        return new BranchesTreePlan(
            RootPoint: root,
            TrunkBaseWidthDip: trunkBaseW,
            MinTwigWidthDip: minTwigW,
            MainSegments: mainSegments,
            DecorativeTwigs: decorativeTwigs,
            WordAnchors: wordAnchors,
            BackgroundTrees: bgTrees,
            ForegroundBranches: fgBranches);
    }

    private static void EnsureTierSpread(TypeTier[] tiers, LyricWord[] words)
    {
        int heroIdx = 0;
        for (int i = 0; i < tiers.Length; i++)
        {
            if (tiers[i] == TypeTier.T4_Hero) { heroIdx = i; break; }
        }
        bool hasSmall = false, hasMidOrLarge = false;
        for (int i = 0; i < tiers.Length; i++)
        {
            if (tiers[i] <= TypeTier.T1_Small) hasSmall = true;
            if (tiers[i] == TypeTier.T2_Medium || tiers[i] == TypeTier.T3_Large) hasMidOrLarge = true;
        }
        if (!hasSmall)
        {
            int shortest = -1, bestLen = int.MaxValue;
            for (int i = 0; i < words.Length; i++)
            {
                if (i != heroIdx && words[i].Text.Length < bestLen) { bestLen = words[i].Text.Length; shortest = i; }
            }
            if (shortest >= 0) tiers[shortest] = TypeTier.T1_Small;
        }
        if (!hasMidOrLarge)
        {
            for (int i = 0; i < tiers.Length; i++)
            {
                if (i != heroIdx && tiers[i] != TypeTier.T1_Small) { tiers[i] = TypeTier.T3_Large; break; }
            }
        }
    }

    private static List<TaperedBranchSegment> BuildBackgroundTrees(
        float w,
        float h,
        uint songSeed,
        int lineIndex,
        bool isBreakdown)
    {
        var rng = new DeterministicRng(songSeed ^ ((uint)(lineIndex + 101) * 823u));
        var segs = new List<TaperedBranchSegment>(22);
        int treeCount = isBreakdown ? 3 : 4;

        for (int t = 0; t < treeCount; t++)
        {
            float baseX = t switch
            {
                0 => w * rng.NextFloat(0.08f, 0.20f),
                1 => w * rng.NextFloat(0.80f, 0.92f),
                2 => w * rng.NextFloat(0.26f, 0.38f),
                _ => w * rng.NextFloat(0.62f, 0.74f)
            };
            float baseY = h * 1.04f;
            float topY = h * rng.NextFloat(0.10f, 0.30f);
            float lean = rng.NextFloat(-0.06f, 0.06f) * w;
            float trunkW = h * rng.NextFloat(0.018f, 0.028f);
            float phase = rng.NextFloat(0f, 6.28318f);

            Vector2 p0 = new(baseX, baseY);
            Vector2 p2 = new(baseX + lean, topY);
            Vector2 p1 = new(baseX + lean * 0.4f + rng.NextFloat(-0.03f, 0.03f) * w, (baseY + topY) * 0.5f);

            segs.Add(new TaperedBranchSegment(p0, p1, p2, trunkW, trunkW * 0.20f, -1, 0, 0.10f, phase));

            for (int b = 0; b < 3; b++)
            {
                float u = 0.32f + b * 0.24f;
                Vector2 bp0 = EvalQuad(p0, p1, p2, u);
                float side = b % 2 == 0 ? -1f : 1f;
                float len = w * rng.NextFloat(0.09f, 0.17f);
                Vector2 bp2 = new(bp0.X + side * len, bp0.Y - h * rng.NextFloat(0.08f, 0.16f));
                Vector2 bp1 = new(bp0.X + side * len * 0.45f, bp0.Y - h * rng.NextFloat(0.05f, 0.10f));
                segs.Add(new TaperedBranchSegment(bp0, bp1, bp2, trunkW * 0.38f, trunkW * 0.08f, -1, 1, 0.20f, phase + b));
            }
        }

        return segs;
    }

    private static List<TaperedBranchSegment> BuildForegroundFramingBranches(
        float w,
        float h,
        uint songSeed,
        int lineIndex,
        bool isBreakdown)
    {
        var rng = new DeterministicRng(songSeed ^ ((uint)(lineIndex + 211) * 941u));
        var segs = new List<TaperedBranchSegment>(10);

        // Top-left overhanging silhouette bough + offshoot (unmistakable P3 depth framing!)
        float lw = h * 0.044f;
        Vector2 tl0 = new(-w * 0.04f, h * rng.NextFloat(-0.02f, 0.06f));
        Vector2 tl2 = new(w * rng.NextFloat(0.22f, 0.30f), h * rng.NextFloat(0.16f, 0.25f));
        Vector2 tl1 = new(w * 0.10f, tl0.Y + h * 0.04f);
        segs.Add(new TaperedBranchSegment(tl0, tl1, tl2, lw, lw * 0.16f, -1, 0, 0.9f, rng.NextFloat(0f, 6.28f)));

        Vector2 sub0 = EvalQuad(tl0, tl1, tl2, 0.48f);
        Vector2 sub2 = new(sub0.X + w * 0.08f, sub0.Y + h * 0.11f);
        Vector2 sub1 = new(sub0.X + w * 0.03f, sub0.Y + h * 0.02f);
        segs.Add(new TaperedBranchSegment(sub0, sub1, sub2, lw * 0.48f, lw * 0.10f, -1, 1, 1.1f, rng.NextFloat(0f, 6.28f)));

        if (!isBreakdown)
        {
            // Bottom-right framing silhouette bough
            Vector2 br0 = new(w * 1.04f, h * rng.NextFloat(0.74f, 0.90f));
            Vector2 br2 = new(w * rng.NextFloat(0.74f, 0.84f), h * rng.NextFloat(0.60f, 0.74f));
            Vector2 br1 = new(w * 0.90f, br0.Y - h * 0.04f);
            segs.Add(new TaperedBranchSegment(br0, br1, br2, lw * 1.10f, lw * 0.16f, -1, 0, 0.85f, rng.NextFloat(0f, 6.28f)));

            Vector2 brSub0 = EvalQuad(br0, br1, br2, 0.50f);
            Vector2 brSub2 = new(brSub0.X - w * 0.07f, brSub0.Y - h * 0.11f);
            Vector2 brSub1 = new(brSub0.X - w * 0.02f, brSub0.Y - h * 0.03f);
            segs.Add(new TaperedBranchSegment(brSub0, brSub1, brSub2, lw * 0.46f, lw * 0.10f, -1, 1, 1.05f, rng.NextFloat(0f, 6.28f)));
        }

        return segs;
    }

    internal static Vector2 EvalQuad(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        float u = 1f - t;
        return u * u * p0 + 2f * u * t * p1 + t * t * p2;
    }

    internal static Vector2 EvalQuadTangent(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        return 2f * (1f - t) * (p1 - p0) + 2f * t * (p2 - p1);
    }

    private static Vector2 Rotate(Vector2 v, float rad)
    {
        float c = MathF.Cos(rad);
        float s = MathF.Sin(rad);
        return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
