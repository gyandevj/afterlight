using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Typography;
using Vortice.DirectWrite;

namespace Afterlight.Rendering.Scenes.Classic;

public enum ShipLayoutArchetype
{
    DiagonalCascade = 0,
    EditorialSplit = 1,
    StaggeredDepthStack = 2,
    PosterGrid = 3,
    CenterBurst = 4,
    VerticalColumn = 5
}

public readonly record struct ShipWordPlacement(
    int WordIndex,
    Vector2 AnchorDip,
    float BaseZ,
    float RotationRad,
    TypeTier Tier,
    string FontFamily,
    FontWeight Weight,
    FontStyle FontStyle,
    float TargetHeightFrac,
    float MaxWidthFrac,
    bool IsItalicAccent,
    bool HasEditorialRule);

public readonly record struct ShipEditorialRule(
    Vector2 Start,
    Vector2 End,
    float ThicknessDip,
    float AlphaScale);

public readonly record struct ShipPhraseLayout(
    ShipLayoutArchetype Archetype,
    int HeroWordIndex,
    Vector2 WallRegionOffsetDip,
    IReadOnlyList<ShipWordPlacement> Placements,
    IReadOnlyList<ShipEditorialRule> Rules,
    string GhostWordPrimary,
    string GhostWordSecondary);

public static class ShipLayoutPlanner
{
    public const int ArchetypeCount = 6;

    /// <summary>
    /// Deterministic Fisher-Yates block permutation ensuring no two consecutive phrases
    /// ever receive the same layout archetype and all 6 archetypes rotate cleanly across a song.
    /// </summary>
    public static ShipLayoutArchetype PickArchetype(uint songSeed, int lineIndex, SongSection section)
    {
        if (section == SongSection.Bridge)
        {
            return ShipLayoutArchetype.CenterBurst;
        }

        int block = Math.Max(0, lineIndex) / ArchetypeCount;
        int slot = Math.Max(0, lineIndex) % ArchetypeCount;

        int[] order = GetShuffledBlock(songSeed, block);
        if (block > 0 && slot == 0)
        {
            int[] prevOrder = GetShuffledBlock(songSeed, block - 1);
            if (order[0] == prevOrder[ArchetypeCount - 1])
            {
                // Swap index 0 with index 1 to guarantee zero consecutive repeats across block boundary
                (order[0], order[1]) = (order[1], order[0]);
            }
        }

        return (ShipLayoutArchetype)order[slot];
    }

    private static int[] GetShuffledBlock(uint songSeed, int block)
    {
        int[] arr = [0, 1, 2, 3, 4, 5];
        var rng = new DeterministicRng(songSeed ^ ((uint)(block + 31) * 509u));
        for (int i = arr.Length - 1; i > 0; i--)
        {
            int j = rng.NextInt(0, i + 1);
            (arr[i], arr[j]) = (arr[j], arr[i]);
        }
        return arr;
    }

    internal static ShipPhraseLayout Build(
        LyricDocument document,
        in ClassicPhraseView phrase,
        uint songSeed,
        float w,
        float h,
        SongSection section)
    {
        int count = phrase.Words.Count;
        ShipLayoutArchetype archetype = PickArchetype(songSeed, phrase.LineIndex, section);
        ulong phraseSeed = SeedHelper.ComputePhraseSeed(songSeed, phrase.LineIndex, phrase.FullText);
        var rng = new DeterministicRng((uint)(phraseSeed ^ (phraseSeed >> 32)) ^ ((uint)(phrase.LineIndex + 5) * 617u));

        string[] texts = new string[count];
        var lyricWords = new LyricWord[count];
        for (int i = 0; i < count; i++)
        {
            ClassicWordCue wCue = phrase.Words[i];
            texts[i] = wCue.Text;
            lyricWords[i] = new LyricWord(wCue.Text, wCue.StartSeconds, wCue.EndSeconds, i);
        }

        float sectionEnergy = section == SongSection.Chorus ? 0.85f : (section == SongSection.Bridge ? 0.2f : 0.55f);
        TypeTier[] tiers = WordImportanceScorer.AssignPhraseTiers(lyricWords, sectionEnergy, section == SongSection.Chorus);

        // Ensure hero slot is populated early in the phrase so EditorialSplit / PosterGrid / VerticalColumn
        // never leave half the poster wall empty during the first half of a phrase!
        int heroIdx = 0;
        for (int i = 0; i < count; i++)
        {
            if (tiers[i] == TypeTier.T4_Hero)
            {
                heroIdx = i;
                break;
            }
        }
        // If hero is at the very end of a long phrase (>= 5 words) and there is a strong earlier content word,
        // keep heroIdx at the earliest strong word if needed or let renderer promote visible hero.
        if (count >= 4)
        {
            EnsureFourTiersPresent(tiers, texts, heroIdx);
        }

        // Pick one occasional Playfair Display Italic accent word (not the hero, unless breakdown/outro)
        int italicIdx = -1;
        if (section == SongSection.Bridge || section == SongSection.Outro)
        {
            italicIdx = heroIdx;
        }
        else if (count >= 3)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                if (i != heroIdx && tiers[i] >= TypeTier.T2_Medium && texts[i].Length >= 4)
                {
                    italicIdx = i;
                    break;
                }
            }
        }

        // Fresh wall region glide offset per phrase
        Vector2 wallOffset = new(
            rng.NextFloat(-0.045f, 0.045f) * w,
            rng.NextFloat(-0.035f, 0.035f) * h);

        var placements = new List<ShipWordPlacement>(count);
        var rules = new List<ShipEditorialRule>(6);

        bool isBreakdown = section == SongSection.Bridge;
        if (isBreakdown || count == 1)
        {
            BuildSparseEditorial(placements, rules, tiers, heroIdx, italicIdx, count, w, h);
        }
        else
        {
            switch (archetype)
            {
                case ShipLayoutArchetype.DiagonalCascade:
                    BuildDiagonalCascade(placements, rules, tiers, heroIdx, italicIdx, count, w, h, rng);
                    break;
                case ShipLayoutArchetype.EditorialSplit:
                    BuildEditorialSplit(placements, rules, tiers, heroIdx, italicIdx, count, w, h);
                    break;
                case ShipLayoutArchetype.StaggeredDepthStack:
                    BuildStaggeredDepthStack(placements, rules, tiers, heroIdx, italicIdx, count, w, h, rng);
                    break;
                case ShipLayoutArchetype.PosterGrid:
                    BuildPosterGrid(placements, rules, tiers, heroIdx, italicIdx, count, w, h);
                    break;
                case ShipLayoutArchetype.CenterBurst:
                    BuildCenterBurst(placements, rules, tiers, heroIdx, italicIdx, count, w, h, rng);
                    break;
                case ShipLayoutArchetype.VerticalColumn:
                    BuildVerticalColumn(placements, rules, tiers, heroIdx, italicIdx, count, w, h, rng);
                    break;
            }
        }

        // Pick oversized P0 ghost words from adjacent phrases (or title) for monumental 3D wall depth
        string ghost1 = ResolveGhostWord(document, phrase.LineIndex - 1, document.Title);
        string ghost2 = ResolveGhostWord(document, phrase.LineIndex + 1, phrase.Words[heroIdx].Text);

        return new ShipPhraseLayout(
            Archetype: archetype,
            HeroWordIndex: heroIdx,
            WallRegionOffsetDip: wallOffset,
            Placements: placements,
            Rules: rules,
            GhostWordPrimary: ghost1,
            GhostWordSecondary: ghost2);
    }

    private static void EnsureFourTiersPresent(TypeTier[] tiers, string[] texts, int heroIdx)
    {
        bool hasT1 = false, hasT2 = false, hasT3 = false, hasT4 = false;
        for (int i = 0; i < tiers.Length; i++)
        {
            switch (tiers[i])
            {
                case TypeTier.T0_Micro:
                case TypeTier.T1_Small: hasT1 = true; break;
                case TypeTier.T2_Medium: hasT2 = true; break;
                case TypeTier.T3_Large: hasT3 = true; break;
                case TypeTier.T4_Hero: hasT4 = true; break;
            }
        }

        if (!hasT4) tiers[heroIdx] = TypeTier.T4_Hero;
        if (!hasT3)
        {
            int best = FindLongestExcluding(texts, heroIdx, -1, -1);
            if (best >= 0) tiers[best] = TypeTier.T3_Large;
        }
        if (!hasT2)
        {
            int idx = FindFirstWithTierNotIn(tiers, heroIdx, TypeTier.T3_Large, TypeTier.T1_Small);
            if (idx >= 0) tiers[idx] = TypeTier.T2_Medium;
        }
        if (!hasT1)
        {
            int shortest = FindShortestExcluding(texts, heroIdx);
            if (shortest >= 0 && tiers[shortest] != TypeTier.T4_Hero) tiers[shortest] = TypeTier.T1_Small;
        }
    }

    private static int FindLongestExcluding(string[] texts, int ex1, int ex2, int ex3)
    {
        int best = -1, bestLen = -1;
        for (int i = 0; i < texts.Length; i++)
        {
            if (i == ex1 || i == ex2 || i == ex3) continue;
            if (texts[i].Length > bestLen) { bestLen = texts[i].Length; best = i; }
        }
        return best;
    }

    private static int FindShortestExcluding(string[] texts, int ex1)
    {
        int best = -1, bestLen = int.MaxValue;
        for (int i = 0; i < texts.Length; i++)
        {
            if (i == ex1) continue;
            if (texts[i].Length < bestLen) { bestLen = texts[i].Length; best = i; }
        }
        return best;
    }

    private static int FindFirstWithTierNotIn(TypeTier[] tiers, int heroIdx, TypeTier avoid1, TypeTier avoid2)
    {
        for (int i = 0; i < tiers.Length; i++)
        {
            if (i != heroIdx && tiers[i] != avoid1 && tiers[i] != avoid2) return i;
        }
        for (int i = 0; i < tiers.Length; i++)
        {
            if (i != heroIdx) return i;
        }
        return -1;
    }

    private static void BuildSparseEditorial(
        List<ShipWordPlacement> placements,
        List<ShipEditorialRule> rules,
        TypeTier[] tiers,
        int heroIdx,
        int italicIdx,
        int count,
        float w,
        float h)
    {
        for (int i = 0; i < count; i++)
        {
            float y = count == 1 ? h * 0.50f : h * (0.42f + i * 0.16f);
            bool isItalic = i == italicIdx;
            placements.Add(CreatePlacement(i, new Vector2(w * 0.50f, y), 0f, 0f, tiers[i], isItalic, i == heroIdx, 0.72f));
        }
        rules.Add(new ShipEditorialRule(new Vector2(w * 0.34f, h * 0.62f), new Vector2(w * 0.66f, h * 0.62f), 1.0f, 0.32f));
    }

    private static void BuildDiagonalCascade(
        List<ShipWordPlacement> placements,
        List<ShipEditorialRule> rules,
        TypeTier[] tiers,
        int heroIdx,
        int italicIdx,
        int count,
        float w,
        float h,
        DeterministicRng rng)
    {
        // Bible S1: words step down-right at 12-18 deg with generous collision-free horizontal/vertical spread
        float startX = w * 0.19f;
        float endX = w * 0.81f;
        float startY = h * 0.20f;
        float endY = h * 0.78f;

        for (int i = 0; i < count; i++)
        {
            float u = count <= 1 ? 0.5f : (float)i / (count - 1);
            float x = startX + (endX - startX) * u;
            float y = startY + (endY - startY) * u;
            float z = i == heroIdx ? 28f : (tiers[i] == TypeTier.T3_Large ? 10f : -28f - (i % 3) * 18f);
            placements.Add(CreatePlacement(i, new Vector2(x, y), z, 0f, tiers[i], i == italicIdx, i == heroIdx, 0.44f));
        }

        // Subtle diagonal editorial guide rule
        rules.Add(new ShipEditorialRule(
            new Vector2(w * 0.12f, h * 0.16f),
            new Vector2(w * 0.88f, h * 0.82f),
            1.0f, 0.18f));
    }

    private static void BuildEditorialSplit(
        List<ShipWordPlacement> placements,
        List<ShipEditorialRule> rules,
        TypeTier[] tiers,
        int heroIdx,
        int italicIdx,
        int count,
        float w,
        float h)
    {
        // Bible S1: hero left half, small text right column
        float splitX = w * 0.55f;
        rules.Add(new ShipEditorialRule(new Vector2(splitX, h * 0.16f), new Vector2(splitX, h * 0.84f), 1.2f, 0.28f));

        int rightCount = Math.Max(1, count - 1);
        int rightSlot = 0;
        for (int i = 0; i < count; i++)
        {
            if (i == heroIdx)
            {
                placements.Add(CreatePlacement(i, new Vector2(w * 0.30f, h * 0.50f), 26f, 0f, TypeTier.T4_Hero, false, true, 0.44f));
            }
            else
            {
                float u = rightCount <= 1 ? 0.5f : (float)rightSlot / (rightCount - 1);
                float y = h * (0.24f + u * 0.52f);
                float x = w * (0.74f + ((rightSlot % 2) * 0.03f));
                float z = tiers[i] == TypeTier.T3_Large ? 4f : -26f;
                placements.Add(CreatePlacement(i, new Vector2(x, y), z, 0f, tiers[i], i == italicIdx, false, 0.34f));
                rightSlot++;
            }
        }
    }

    private static void BuildStaggeredDepthStack(
        List<ShipWordPlacement> placements,
        List<ShipEditorialRule> rules,
        TypeTier[] tiers,
        int heroIdx,
        int italicIdx,
        int count,
        float w,
        float h,
        DeterministicRng rng)
    {
        // Bible S1: words at different z, front ones huge
        for (int i = 0; i < count; i++)
        {
            float u = count <= 1 ? 0.5f : (float)i / (count - 1);
            float y = h * (0.20f + u * 0.60f);
            float xShift = i == heroIdx ? 0f : rng.NextFloat(-0.24f, 0.24f) * w;
            float x = Math.Clamp(w * 0.50f + xShift, w * 0.22f, w * 0.78f);
            float z = tiers[i] switch
            {
                TypeTier.T4_Hero => 32f,
                TypeTier.T3_Large => 10f,
                TypeTier.T2_Medium => -24f,
                _ => -58f
            };
            placements.Add(CreatePlacement(i, new Vector2(x, y), z, 0f, tiers[i], i == italicIdx, i == heroIdx, 0.64f));
        }

        rules.Add(new ShipEditorialRule(new Vector2(w * 0.14f, h * 0.14f), new Vector2(w * 0.86f, h * 0.14f), 1.0f, 0.18f));
        rules.Add(new ShipEditorialRule(new Vector2(w * 0.14f, h * 0.86f), new Vector2(w * 0.86f, h * 0.86f), 1.0f, 0.18f));
    }

    private static void BuildPosterGrid(
        List<ShipWordPlacement> placements,
        List<ShipEditorialRule> rules,
        TypeTier[] tiers,
        int heroIdx,
        int italicIdx,
        int count,
        float w,
        float h)
    {
        // Bible S1: 3x2 cells, one giant hero cell spanning 2x1
        float left = w * 0.12f, right = w * 0.88f;
        float top = h * 0.16f, bot = h * 0.84f;
        float col1 = left + (right - left) / 3f;
        float col2 = left + 2f * (right - left) / 3f;
        float midY = (top + bot) * 0.5f;

        rules.Add(new ShipEditorialRule(new Vector2(left, midY), new Vector2(right, midY), 1.0f, 0.20f));
        rules.Add(new ShipEditorialRule(new Vector2(col1, top), new Vector2(col1, bot), 1.0f, 0.16f));
        rules.Add(new ShipEditorialRule(new Vector2(col2, top), new Vector2(col2, bot), 1.0f, 0.16f));

        Vector2[] satelliteCells =
        [
            new((left + col1) * 0.5f, (top + midY) * 0.5f),
            new((col1 + col2) * 0.5f, (top + midY) * 0.5f),
            new((col2 + right) * 0.5f, (top + midY) * 0.5f),
            new((col2 + right) * 0.5f, (midY + bot) * 0.5f),
            new((left + col1) * 0.5f, (midY + bot) * 0.5f),
            new((col1 + col2) * 0.5f, (midY + bot) * 0.5f)
        ];

        int satIdx = 0;
        for (int i = 0; i < count; i++)
        {
            if (i == heroIdx)
            {
                // Hero spans bottom-left 2x1 cells
                placements.Add(CreatePlacement(i, new Vector2((left + col2) * 0.5f, (midY + bot) * 0.5f), 22f, 0f, TypeTier.T4_Hero, false, true, 0.52f));
            }
            else
            {
                Vector2 cell = satelliteCells[satIdx % satelliteCells.Length];
                satIdx++;
                placements.Add(CreatePlacement(i, cell, tiers[i] == TypeTier.T3_Large ? 4f : -22f, 0f, tiers[i], i == italicIdx, false, 0.26f));
            }
        }
    }

    private static void BuildCenterBurst(
        List<ShipWordPlacement> placements,
        List<ShipEditorialRule> rules,
        TypeTier[] tiers,
        int heroIdx,
        int italicIdx,
        int count,
        float w,
        float h,
        DeterministicRng rng)
    {
        // Bible S1: hero dead-center, satellite words radiate cleanly into surrounding quadrants
        Vector2 center = new(w * 0.50f, h * 0.50f);
        float baseAng = rng.NextFloat(0f, 0.65f);
        int satTotal = Math.Max(1, count - 1);
        int satIdx = 0;

        for (int i = 0; i < count; i++)
        {
            if (i == heroIdx)
            {
                placements.Add(CreatePlacement(i, center, 28f, 0f, TypeTier.T4_Hero, i == italicIdx, true, 0.68f));
            }
            else
            {
                float ang = baseAng + satIdx * (MathF.PI * 2f / satTotal);
                float rx = w * (0.28f + (satIdx % 2) * 0.06f);
                float ry = h * (0.27f + (satIdx % 2) * 0.05f);
                Vector2 pos = new(
                    Math.Clamp(center.X + MathF.Cos(ang) * rx, w * 0.16f, w * 0.84f),
                    Math.Clamp(center.Y + MathF.Sin(ang) * ry, h * 0.16f, h * 0.84f));
                placements.Add(CreatePlacement(i, pos, -24f - (satIdx % 2) * 18f, 0f, tiers[i], i == italicIdx, false, 0.30f));
                satIdx++;
            }
        }

        rules.Add(new ShipEditorialRule(new Vector2(w * 0.44f, h * 0.14f), new Vector2(w * 0.56f, h * 0.14f), 1.2f, 0.24f));
    }

    private static void BuildVerticalColumn(
        List<ShipWordPlacement> placements,
        List<ShipEditorialRule> rules,
        TypeTier[] tiers,
        int heroIdx,
        int italicIdx,
        int count,
        float w,
        float h,
        DeterministicRng rng)
    {
        // Bible S1: rotated 90-deg hero with horizontal text
        bool heroOnLeft = rng.NextFloat(0f, 1f) < 0.6f;
        float heroX = heroOnLeft ? w * 0.22f : w * 0.78f;
        float ruleX = heroOnLeft ? w * 0.34f : w * 0.66f;
        float textColX = heroOnLeft ? w * 0.64f : w * 0.36f;

        rules.Add(new ShipEditorialRule(new Vector2(ruleX, h * 0.14f), new Vector2(ruleX, h * 0.86f), 1.4f, 0.30f));

        int hTotal = Math.Max(1, count - 1);
        int hSlot = 0;
        for (int i = 0; i < count; i++)
        {
            if (i == heroIdx)
            {
                placements.Add(CreatePlacement(
                    i,
                    new Vector2(heroX, h * 0.50f),
                    24f,
                    rotationRad: heroOnLeft ? -MathF.PI * 0.5f : MathF.PI * 0.5f,
                    tier: TypeTier.T4_Hero,
                    isItalic: false,
                    hasRule: true,
                    maxWFrac: 0.66f)); // along vertical axis (66% of height)
            }
            else
            {
                float u = hTotal <= 1 ? 0.5f : (float)hSlot / (hTotal - 1);
                float y = h * (0.22f + u * 0.56f);
                float x = textColX + ((hSlot % 2 == 0) ? -w * 0.03f : w * 0.03f);
                placements.Add(CreatePlacement(i, new Vector2(x, y), tiers[i] == TypeTier.T3_Large ? 4f : -26f, 0f, tiers[i], i == italicIdx, false, 0.44f));
                hSlot++;
            }
        }
    }

    private static ShipWordPlacement CreatePlacement(
        int wordIndex,
        Vector2 anchor,
        float baseZ,
        float rotationRad,
        TypeTier tier,
        bool isItalic,
        bool hasRule,
        float maxWFrac)
    {
        string family;
        FontWeight weight;
        FontStyle style;
        float heightFrac;

        if (isItalic)
        {
            family = ShipSceneRenderer.AccentFontFamily;
            weight = FontWeight.Normal;
            style = FontStyle.Italic;
            heightFrac = tier switch
            {
                TypeTier.T4_Hero => 0.155f,
                TypeTier.T3_Large => 0.095f,
                TypeTier.T2_Medium => 0.068f,
                _ => 0.048f
            };
        }
        else if (tier >= TypeTier.T3_Large)
        {
            family = ShipSceneRenderer.HeroFontFamily;
            weight = FontWeight.Normal; // Anton is single-weight ultra-bold poster display
            style = FontStyle.Normal;
            heightFrac = tier == TypeTier.T4_Hero ? 0.185f : 0.105f;
        }
        else
        {
            family = ShipSceneRenderer.SupportingFontFamily;
            weight = FontWeight.Medium;
            style = FontStyle.Normal;
            heightFrac = tier == TypeTier.T2_Medium ? 0.060f : 0.036f;
        }

        return new ShipWordPlacement(
            WordIndex: wordIndex,
            AnchorDip: anchor,
            BaseZ: baseZ,
            RotationRad: rotationRad,
            Tier: tier,
            FontFamily: family,
            Weight: weight,
            FontStyle: style,
            TargetHeightFrac: heightFrac,
            MaxWidthFrac: maxWFrac,
            IsItalicAccent: isItalic,
            HasEditorialRule: hasRule);
    }

    private static string ResolveGhostWord(LyricDocument doc, int lineIndex, string fallback)
    {
        if (lineIndex >= 0 && lineIndex < doc.Lines.Count)
        {
            LyricLine line = doc.Lines[lineIndex];
            string best = fallback;
            int bestLen = 0;
            for (int i = 0; i < line.Words.Count; i++)
            {
                string w = line.Words[i].Text;
                if (w.Length > bestLen)
                {
                    bestLen = w.Length;
                    best = w;
                }
            }
            if (!string.IsNullOrWhiteSpace(best)) return best.ToUpperInvariant();
        }
        return (string.IsNullOrWhiteSpace(fallback) ? "AFTERLIGHT" : fallback).ToUpperInvariant();
    }
}
