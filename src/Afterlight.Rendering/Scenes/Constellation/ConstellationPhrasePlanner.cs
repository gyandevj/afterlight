using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Typography;
using Afterlight.Rendering.Text;
using Vortice.DirectWrite;

namespace Afterlight.Rendering.Scenes.Constellation;

public enum ConstellationShapeArchetype
{
    ZigZag = 0,
    CelestialArc = 1,
    CassioW = 2,
    SpiralArm = 3,
    NorthernCross = 4,
    StarFan = 5
}

public readonly record struct ConstellationNodePlan(
    string Text,
    double StartSeconds,
    double EndSeconds,
    Vector2 StarDip,
    float HeroFontSizeDip,
    float SmallFontSizeDip,
    Vector2 HeroTopLeftDip,
    Vector2 SmallTopLeftDip,
    float ActiveStarRadiusDip,
    float InactiveStarRadiusDip,
    bool IsItalicAccent,
    TypeTier Tier);

public sealed record ConstellationPhrasePlan(
    int PhraseIndex,
    int SourceLineIndex,
    ConstellationShapeArchetype Shape,
    double StartSeconds,
    double EndSeconds,
    double HoldDimUntilSeconds,
    double DissipateStartSeconds,
    double DissipateEndSeconds,
    IReadOnlyList<ConstellationNodePlan> Nodes);

public static class ConstellationPhrasePlanner
{
    private const int MaxWordsPerConstellation = 9;

    public static IReadOnlyList<ConstellationPhrasePlan> BuildDocumentPlan(
        LyricDocument document,
        TextLayoutCache textCache,
        float widthDip,
        float heightDip,
        float textSizeScale,
        string fontFamilyName,
        uint deterministicSeed,
        bool isCalibrationPreset)
    {
        var plans = new List<ConstellationPhrasePlan>();
        if (document.Lines.Count == 0 || widthDip <= 8f || heightDip <= 8f)
        {
            return plans;
        }

        uint songSeed = SeedHelper.ComputeSongSeed(document.TrackId, deterministicSeed);
        int prevShape = -1;
        int phraseCounter = 0;

        for (int lineIdx = 0; lineIdx < document.Lines.Count; lineIdx++)
        {
            LyricLine line = document.Lines[lineIdx];
            if (string.IsNullOrWhiteSpace(line.Text) && line.Words.Count == 0) continue;

            IReadOnlyList<LyricWord> words = line.Words.Count > 0
                ? line.Words
                : SynthesizeWords(line);

            int offset = 0;
            while (offset < words.Count)
            {
                int count = Math.Min(MaxWordsPerConstellation, words.Count - offset);
                var slice = new LyricWord[count];
                for (int k = 0; k < count; k++) slice[k] = words[offset + k];

                ulong pSeed = SeedHelper.ComputePhraseSeed(songSeed, phraseCounter, line.Text);
                var rng = new DeterministicRng(pSeed);

                int shapeIdx = rng.NextInt(0, 6);
                if (shapeIdx == prevShape) shapeIdx = (shapeIdx + 1) % 6;
                prevShape = shapeIdx;
                var shape = (ConstellationShapeArchetype)shapeIdx;

                TypeTier[] tiers = WordImportanceScorer.AssignPhraseTiers(slice, audioEnergy: 0.6f);
                Vector2[] anchors = GenerateShapeAnchors(shape, count, ref rng, widthDip, heightDip);

                var nodes = new List<ConstellationNodePlan>(count);
                for (int i = 0; i < count; i++)
                {
                    LyricWord w = slice[i];
                    Vector2 star = anchors[i];
                    bool isHero = tiers[i] == TypeTier.T4_Hero;
                    bool isSustained = (w.EndSeconds - w.StartSeconds) > 0.95;

                    float heroFrac = isHero ? 0.165f : (tiers[i] == TypeTier.T3_Large ? 0.105f : 0.082f);
                    float heroSize = Math.Clamp(heightDip * heroFrac * textSizeScale, 26f, heightDip * 0.21f);
                    float smallSize = Math.Clamp(heightDip * 0.0195f * textSizeScale, 11f, 24f);

                    string heroFont = isSustained ? "Instrument Serif" : "Inter Tight";
                    IDWriteTextLayout heroLayout = textCache.GetOrCreateLayout(
                        w.Text, heroFont, heroSize, widthDip * 0.84f, heightDip * 0.35f,
                        isSustained ? FontWeight.SemiBold : FontWeight.ExtraBold,
                        isSustained ? FontStyle.Italic : FontStyle.Normal,
                        wordWrapping: WordWrapping.NoWrap);
                    TextMeasurement hm = TextLayoutCache.Measure(heroLayout);

                    // Place hero label with directional box projection so wide words never overlap star
                    Vector2 dirOut = i > 0 ? Vector2.Normalize(star - anchors[i - 1]) : new Vector2(0f, 1f);
                    if (float.IsNaN(dirOut.X) || dirOut.LengthSquared() < 0.01f) dirOut = new Vector2(0f, 1f);
                    float starClear = Math.Clamp(heightDip * 0.016f, 9f, 20f) * 2.1f;
                    float boxProj = MathF.Abs(dirOut.X) * (hm.WidthDip * 0.5f) + MathF.Abs(dirOut.Y) * (hm.HeightDip * 0.5f);
                    Vector2 heroCenter = star + dirOut * (boxProj + starClear);
                    float marginX = widthDip * 0.06f;
                    float marginY = heightDip * 0.08f;
                    float hx = Math.Clamp(heroCenter.X - hm.WidthDip * 0.5f, marginX, MathF.Max(marginX, widthDip - marginX - hm.WidthDip));
                    float hy = Math.Clamp(heroCenter.Y - hm.HeightDip * 0.5f, marginY, MathF.Max(marginY, heightDip - marginY - hm.HeightDip));

                    IDWriteTextLayout smallLayout = textCache.GetOrCreateLayout(
                        w.Text, "Inter Tight", smallSize, widthDip * 0.4f, heightDip * 0.1f,
                        FontWeight.Medium, wordWrapping: WordWrapping.NoWrap);
                    TextMeasurement sm = TextLayoutCache.Measure(smallLayout);
                    float sx = Math.Clamp(star.X - sm.WidthDip * 0.5f, marginX, widthDip - marginX - sm.WidthDip);
                    float sy = Math.Clamp(star.Y + 10f, marginY, heightDip - marginY - sm.HeightDip);

                    nodes.Add(new ConstellationNodePlan(
                        Text: w.Text,
                        StartSeconds: w.StartSeconds,
                        EndSeconds: w.EndSeconds,
                        StarDip: star,
                        HeroFontSizeDip: heroSize,
                        SmallFontSizeDip: smallSize,
                        HeroTopLeftDip: new Vector2(hx, hy),
                        SmallTopLeftDip: new Vector2(sx, sy),
                        ActiveStarRadiusDip: Math.Clamp(heightDip * 0.016f, 9f, 20f),
                        InactiveStarRadiusDip: Math.Clamp(heightDip * 0.005f, 3.5f, 6.5f),
                        IsItalicAccent: isSustained,
                        Tier: tiers[i]));
                }

                double pStart = slice[0].StartSeconds;
                double pEnd = slice[^1].EndSeconds;
                double nextStart = (lineIdx + 1 < document.Lines.Count) ? document.Lines[lineIdx + 1].StartSeconds : pEnd + 1.5;
                double holdUntil = Math.Min(pEnd + 0.60, Math.Max(pEnd, nextStart - 0.15));

                plans.Add(new ConstellationPhrasePlan(
                    PhraseIndex: phraseCounter,
                    SourceLineIndex: lineIdx,
                    Shape: shape,
                    StartSeconds: pStart,
                    EndSeconds: pEnd,
                    HoldDimUntilSeconds: holdUntil,
                    DissipateStartSeconds: holdUntil,
                    DissipateEndSeconds: holdUntil + 0.35,
                    Nodes: nodes));

                phraseCounter++;
                offset += count;
            }
        }

        return plans;
    }

    private static Vector2[] GenerateShapeAnchors(ConstellationShapeArchetype shape, int count, ref DeterministicRng rng, float w, float h)
    {
        var pts = new Vector2[count];
        float minX = w * 0.15f, maxX = w * 0.85f;
        float minY = h * 0.20f, maxY = h * 0.78f;
        float cx = (minX + maxX) * 0.5f + rng.NextFloat(-w * 0.06f, w * 0.06f);
        float cy = (minY + maxY) * 0.5f + rng.NextFloat(-h * 0.05f, h * 0.05f);

        for (int i = 0; i < count; i++)
        {
            float u = count <= 1 ? 0.5f : i / (float)(count - 1);
            Vector2 p = shape switch
            {
                ConstellationShapeArchetype.CelestialArc => new(
                    MathHelperExtensions.Lerp(minX, maxX, u),
                    cy - MathF.Sin(u * MathF.PI) * h * 0.24f + rng.NextFloat(-h * 0.03f, h * 0.03f)),
                ConstellationShapeArchetype.CassioW => new(
                    MathHelperExtensions.Lerp(minX, maxX, u),
                    cy + ((i % 2 == 0) ? -1f : 1f) * h * 0.16f + rng.NextFloat(-h * 0.03f, h * 0.03f)),
                ConstellationShapeArchetype.SpiralArm => new(
                    cx + MathF.Cos(u * 4.2f) * (w * 0.08f + u * w * 0.22f),
                    cy + MathF.Sin(u * 4.2f) * (h * 0.06f + u * h * 0.20f)),
                ConstellationShapeArchetype.NorthernCross => (i % 2 == 0)
                    ? new(cx + rng.NextFloat(-w * 0.04f, w * 0.04f), MathHelperExtensions.Lerp(minY, maxY, u))
                    : new(MathHelperExtensions.Lerp(minX, maxX, u), cy + rng.NextFloat(-h * 0.05f, h * 0.05f)),
                ConstellationShapeArchetype.StarFan => new(
                    cx + MathF.Cos((u - 0.5f) * 2.4f) * w * (0.14f + 0.18f * ((i % 2 == 0) ? 1f : 0.6f)),
                    cy + MathF.Sin((u - 0.5f) * 2.4f) * h * 0.22f),
                _ => new(
                    MathHelperExtensions.Lerp(minX, maxX, u),
                    cy + rng.NextFloat(-h * 0.22f, h * 0.22f))
            };
            pts[i] = new Vector2(Math.Clamp(p.X, minX, maxX), Math.Clamp(p.Y, minY, maxY));
        }

        return pts;
    }

    private static IReadOnlyList<LyricWord> SynthesizeWords(LyricLine line)
    {
        string[] parts = line.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return [];
        double dur = Math.Max(0.4, line.EndSeconds - line.StartSeconds);
        double step = dur / parts.Length;
        var list = new LyricWord[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            list[i] = new LyricWord(parts[i], line.StartSeconds + i * step, line.StartSeconds + (i + 1) * step, i);
        }
        return list;
    }
}

internal static class MathHelperExtensions
{
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
