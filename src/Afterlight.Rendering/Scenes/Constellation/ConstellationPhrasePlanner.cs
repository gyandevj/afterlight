using System.Globalization;
using System.Numerics;
using Afterlight.Core;
using Afterlight.Rendering.Text;
using Vortice.DirectWrite;

namespace Afterlight.Rendering.Scenes.Constellation;

internal readonly record struct ConstellationNodePlan(
    string Text,
    double StartSeconds,
    double EndSeconds,
    Vector2 StarDip,
    float HeroFontSizeDip,
    float SmallFontSizeDip,
    Vector2 HeroTopLeftDip,
    Vector2 HeroCenterDip,
    TextMeasurement HeroMetrics,
    Vector2 SmallTopLeftDip,
    Vector2 SmallCenterDip,
    TextMeasurement SmallMetrics,
    float ActiveRingRadiusDip,
    float ActiveStarRadiusDip,
    float InactiveStarRadiusDip);

internal sealed record ConstellationPhrasePlan(
    int PhraseIndex,
    int SourceLineIndex,
    double StartSeconds,
    double EndSeconds,
    double HoldDimUntilSeconds,
    double DissipateStartSeconds,
    double DissipateEndSeconds,
    IReadOnlyList<ConstellationNodePlan> Nodes);

internal static class ConstellationPhrasePlanner
{
    private const int MaxWordsPerConstellation = 9;

    // Curated 20s demo phrase paths preserving generous ink-black negative space,
    // irregular segment lengths, narrow crossings, and dramatic open-space leaps.
    private static readonly (float X, float Y)[] DemoPhrase0Anchors =
    [
        (0.34f, 0.57f), // "We" (left-middle hook matching reference silhouette)
        (0.45f, 0.43f), // "fold"
        (0.44f, 0.66f), // "the"
        (0.82f, 0.40f), // "midnight"
        (0.80f, 0.60f), // "into"
        (0.68f, 0.41f), // "paper" (crosses "the"->"midnight" cleanly on the right)
        (0.23f, 0.35f), // "moons" (long dramatic hairline across open black to distant left node!)
    ];

    private static readonly (float X, float Y)[] DemoPhrase1Anchors =
    [
        (0.39f, 0.45f), // "Meet" (starts cleanly in open center-left black)
        (0.51f, 0.60f), // "me"
        (0.65f, 0.40f), // "where"
        (0.63f, 0.62f), // "the"
        (0.49f, 0.38f), // "street" (subtle crossing)
        (0.77f, 0.47f), // "bends" (right-hand dramatic perch)
    ];

    private static readonly (float X, float Y)[] DemoPhrase2Anchors =
    [
        (0.74f, 0.39f), // "I"
        (0.62f, 0.58f), // "saved"
        (0.76f, 0.61f), // "you"
        (0.55f, 0.41f), // "a"
        (0.44f, 0.61f), // "window"
        (0.25f, 0.42f), // "seat" (long open-space sweep to left)
    ];

    private static readonly (float X, float Y)[] DemoPhrase3Anchors =
    [
        (0.34f, 0.57f), // "Leave"
        (0.47f, 0.39f), // "the"
        (0.59f, 0.59f), // "little"
        (0.46f, 0.63f), // "light"
        (0.71f, 0.38f), // "on" (rising quiet close)
    ];

    public static IReadOnlyList<ConstellationPhrasePlan> BuildDocumentPlan(
        LyricDocument document,
        TextLayoutCache textCache,
        float widthDip,
        float heightDip,
        float textSizeScale,
        string fontFamilyName,
        uint deterministicSeed,
        bool isCalibrationPreset,
        bool isStaticPlainText)
    {
        if (document.Lines.Count == 0 || document.Precision == TimingPrecision.Instrumental)
        {
            return [];
        }

        float safeW = MathF.Max(160f, widthDip);
        float safeH = MathF.Max(120f, heightDip);
        float safeScale = Math.Clamp(textSizeScale <= 0f ? 1f : textSizeScale, 0.55f, 1.85f);

        bool isCalibrationDoc = isCalibrationPreset ||
            string.Equals(document.TrackId, DemoFixture.CalibrationTrackId, StringComparison.OrdinalIgnoreCase);
        bool isDemoDoc = !isCalibrationDoc &&
            string.Equals(document.TrackId, DemoFixture.DemoTrackId, StringComparison.OrdinalIgnoreCase);

        // 1. Expand lines into subphrases (splitting overly long lines at natural boundaries)
        List<RawSubphrase> rawPhrases = [];
        for (int lineIdx = 0; lineIdx < document.Lines.Count; lineIdx++)
        {
            LyricLine line = document.Lines[lineIdx];
            IReadOnlyList<LyricWord> words = EnsureWordsForLine(line, isStaticPlainText);
            if (words.Count == 0)
            {
                continue;
            }

            if (isCalibrationDoc || isDemoDoc || words.Count <= MaxWordsPerConstellation + 1)
            {
                double start = words[0].StartSeconds;
                double end = Math.Max(line.EndSeconds, words[^1].EndSeconds);
                if (end <= start)
                {
                    end = start + Math.Max(1.5, words.Count * 0.45);
                }
                rawPhrases.Add(new RawSubphrase(line.Index, 0, start, end, words));
            }
            else
            {
                SplitIntoSubphrases(line, words, rawPhrases);
            }
        }

        if (rawPhrases.Count == 0)
        {
            return [];
        }

        // 2. Compute vocal-gap dimming & clean 180-300ms dissipation windows between phrases
        List<ConstellationPhrasePlan> plans = new(rawPhrases.Count);
        for (int pIdx = 0; pIdx < rawPhrases.Count; pIdx++)
        {
            RawSubphrase raw = rawPhrases[pIdx];
            double nextStart = pIdx + 1 < rawPhrases.Count
                ? rawPhrases[pIdx + 1].StartSeconds
                : Math.Max(document.DurationSeconds, raw.EndSeconds + 1.2);

            double gap = nextStart - raw.EndSeconds;
            double holdDimUntil;
            double dissipateStart;
            double dissipateEnd;

            if (isCalibrationDoc && rawPhrases.Count == 1)
            {
                holdDimUntil = raw.EndSeconds + 10.0;
                dissipateStart = raw.EndSeconds + 10.0;
                dissipateEnd = raw.EndSeconds + 10.25;
            }
            else if (gap >= 0.45)
            {
                // Real vocal gap (e.g. 6.8s..8.0s in Demo): shrink final hero word to small label,
                // hold the dimmed constellation map across the silence, then dissipate cleanly in ~250ms
                // so the next phrase starts on an open black screen!
                double maxGapHold = Math.Min(gap - 0.30, 1.05);
                dissipateStart = raw.EndSeconds + Math.Max(0.18, maxGapHold);
                dissipateEnd = Math.Min(nextStart - 0.03, dissipateStart + 0.25);
                if (dissipateEnd <= dissipateStart + 0.12)
                {
                    dissipateStart = Math.Max(raw.EndSeconds, nextStart - 0.26);
                    dissipateEnd = Math.Max(dissipateStart + 0.18, nextStart - 0.02);
                }
                holdDimUntil = dissipateStart;
            }
            else
            {
                // Back-to-back phrases: complete the 200-220ms dissipation AT nextStart
                // so the new phrase begins cleanly in open black with zero hero/halo collision!
                double safeEnd = Math.Min(raw.EndSeconds, nextStart);
                dissipateEnd = safeEnd;
                dissipateStart = Math.Max(raw.StartSeconds + 0.18, dissipateEnd - 0.21);
                if (dissipateEnd <= dissipateStart + 0.05)
                {
                    dissipateStart = Math.Max(raw.StartSeconds, dissipateEnd - 0.12);
                }
                holdDimUntil = dissipateStart;
            }

            IReadOnlyList<ConstellationNodePlan> nodes = PlanPhraseNodes(
                raw,
                textCache,
                safeW,
                safeH,
                safeScale,
                fontFamilyName,
                deterministicSeed,
                document.TrackId,
                isCalibrationDoc,
                isDemoDoc);

            plans.Add(new ConstellationPhrasePlan(
                PhraseIndex: pIdx,
                SourceLineIndex: raw.SourceLineIndex,
                StartSeconds: raw.StartSeconds,
                EndSeconds: raw.EndSeconds,
                HoldDimUntilSeconds: holdDimUntil,
                DissipateStartSeconds: dissipateStart,
                DissipateEndSeconds: dissipateEnd,
                Nodes: nodes));
        }

        return plans;
    }

    private static IReadOnlyList<ConstellationNodePlan> PlanPhraseNodes(
        RawSubphrase phrase,
        TextLayoutCache textCache,
        float widthDip,
        float heightDip,
        float textSizeScale,
        string fontFamilyName,
        uint deterministicSeed,
        string trackId,
        bool isCalibrationDoc,
        bool isDemoDoc)
    {
        int count = phrase.Words.Count;
        (float X, float Y)[] normAnchors = GenerateNormalizedAnchors(
            count,
            deterministicSeed,
            trackId,
            phrase.SourceLineIndex,
            phrase.SubphraseIndex,
            phrase.Words,
            isCalibrationDoc,
            isDemoDoc);

        // Star visual sizes scaled to viewport height (matching 1080p reference measurements)
        float baseSmallStarRadius = Math.Clamp(heightDip * 0.0064f, 3.8f, 9.0f); // ~6.9 DIP tip radius (~12px crisp span) at 1080p
        float baseActiveRingRadius = Math.Clamp(heightDip * 0.0162f, 9.5f, 31f); // ~17.5 DIP radius normal words at 1080p
        float smallFontSize = Math.Clamp(heightDip * 0.0208f * textSizeScale, 12f, 46f); // ~22.5 DIP em (~18-19px glyph height) at 1080p

        float marginX = MathF.Max(28f, widthDip * 0.055f);
        float marginY = MathF.Max(24f, heightDip * 0.075f);
        float maxHeroAllowedWidth = MathF.Max(100f, widthDip - marginX * 2f);

        List<ConstellationNodePlan> planned = new(count);
        List<RectF> occupiedSmallRects = new(count);
        Vector2[] starPositions = new Vector2[count];

        for (int i = 0; i < count; i++)
        {
            starPositions[i] = new Vector2(normAnchors[i].X * widthDip, normAnchors[i].Y * heightDip);
        }

        for (int i = 0; i < count; i++)
        {
            LyricWord word = phrase.Words[i];
            int graphemeCount = CountGraphemes(word.Text);

            // Hero font em-size (~9.4% of H -> ~74-84px actual glyph height at 1080p, ~4.3x small label height,
            // scaling smoothly for longer words like "somebody" or "midnight")
            float lengthFactor = graphemeCount <= 5
                ? 1.0f
                : MathF.Pow(5f / Math.Min(22, graphemeCount), 0.25f);
            float heroFontSize = Math.Clamp(heightDip * 0.094f * lengthFactor * textSizeScale, smallFontSize * 2.6f, heightDip * 0.155f);

            // Measure hero text; shrink font if an ultra-long word exceeds 46% of viewport width
            var (_, heroMeasure) = textCache.GetMeasuredLayout(
                word.Text,
                fontFamilyName,
                heroFontSize,
                maxWidthDip: widthDip * 2f,
                maxHeightDip: heightDip,
                fontWeight: FontWeight.SemiBold,
                wordWrapping: WordWrapping.NoWrap);

            float targetMaxWordW = MathF.Min(maxHeroAllowedWidth, widthDip * 0.46f * MathF.Max(1f, textSizeScale * 0.85f));
            if (heroMeasure.WidthDip > targetMaxWordW && heroMeasure.WidthDip > 1f)
            {
                heroFontSize = MathF.Max(smallFontSize * 2.1f, heroFontSize * (targetMaxWordW / heroMeasure.WidthDip));
                (_, heroMeasure) = textCache.GetMeasuredLayout(
                    word.Text,
                    fontFamilyName,
                    heroFontSize,
                    maxWidthDip: widthDip * 2f,
                    maxHeightDip: heightDip,
                    fontWeight: FontWeight.SemiBold,
                    wordWrapping: WordWrapping.NoWrap);
            }

            var (_, smallMeasure) = textCache.GetMeasuredLayout(
                word.Text,
                fontFamilyName,
                smallFontSize,
                maxWidthDip: widthDip,
                maxHeightDip: heightDip,
                fontWeight: FontWeight.Medium,
                wordWrapping: WordWrapping.NoWrap);

            // Climax / final held words (and calibration hero star) get the ~25 DIP rose halo/ring at 1080p
            double wordDuration = Math.Max(0.15, word.EndSeconds - word.StartSeconds);
            bool isClimaxNode = (isCalibrationDoc && i == count - 1) ||
                                (isDemoDoc && phrase.SourceLineIndex == 0 && i == count - 1) ||
                                (i == count - 1 && wordDuration >= 1.15);

            float activeRingRadius = isClimaxNode
                ? Math.Clamp(heightDip * 0.0232f, 12.5f, 38f)
                : Math.Clamp(baseActiveRingRadius * (wordDuration > 0.85 ? 1.12f : 1.0f), 9.5f, 31f);
            float activeStarRadius = activeRingRadius * 1.05f;

            // Keep star X safe so centered hero/small labels can fit onscreen without clipping
            Vector2 starDip = starPositions[i];
            if (!isCalibrationDoc)
            {
                float halfSmall = smallMeasure.WidthDip * 0.5f + 8f;
                starDip.X = Math.Clamp(starDip.X, MathF.Max(marginX, halfSmall), MathF.Min(widthDip - marginX, widthDip - halfSmall));
                starDip.Y = Math.Clamp(starDip.Y, marginY + baseSmallStarRadius, heightDip - marginY - baseSmallStarRadius);
                starPositions[i] = starDip;
            }

            // Solve Small Annotation Placement:
            // Upper-half stars default to BELOW; lower-half stars default to ABOVE (matching all 8 nodes in ref PNG!),
            // with multi-candidate collision avoidance against all stars, prior small labels, and segments.
            bool preferBelowSmall = normAnchors[i].Y <= 0.53f;
            Vector2 smallTopLeft = SolveSmallLabelTopLeft(
                nodeIndex: i,
                starPositions: starPositions,
                smallMeasure: smallMeasure,
                smallStarRadius: baseSmallStarRadius,
                preferBelow: preferBelowSmall,
                occupiedSmallRects: occupiedSmallRects,
                widthDip: widthDip,
                heightDip: heightDip,
                marginX: marginX * 0.65f,
                marginY: marginY * 0.65f);

            RectF chosenSmallRect = new(
                smallTopLeft.X - 3f,
                smallTopLeft.Y - 2f,
                smallMeasure.WidthDip + 6f,
                smallMeasure.HeightDip + 4f);
            occupiedSmallRects.Add(chosenSmallRect);

            // Solve Hero Word Placement:
            // In calibration / distant climax node (0.23, 0.35), hero center lands right around (0.23, 0.49).
            Vector2 heroTopLeft;
            if (isCalibrationDoc && i == count - 1 && count == DemoFixture.ConstellationCalibrationAnchors.Count)
            {
                (float hx, float hy) = DemoFixture.ConstellationCalibrationHeroLabelCenter;
                Vector2 calCenter = new(hx * widthDip, hy * heightDip);
                heroTopLeft = new Vector2(
                    Math.Clamp(calCenter.X - heroMeasure.WidthDip * 0.5f, marginX * 0.5f, widthDip - marginX * 0.5f - heroMeasure.WidthDip),
                    Math.Clamp(calCenter.Y - heroMeasure.HeightDip * 0.5f, marginY * 0.5f, heightDip - marginY * 0.5f - heroMeasure.HeightDip));
            }
            else
            {
                bool preferBelowHero = normAnchors[i].Y <= 0.56f;
                heroTopLeft = SolveHeroLabelTopLeft(
                    nodeIndex: i,
                    starPositions: starPositions,
                    heroMeasure: heroMeasure,
                    activeRingRadius: activeRingRadius,
                    smallStarRadius: baseSmallStarRadius,
                    preferBelow: preferBelowHero,
                    priorSmallRects: occupiedSmallRects,
                    widthDip: widthDip,
                    heightDip: heightDip,
                    marginX: marginX,
                    marginY: marginY);
            }

            Vector2 heroCenter = new(
                heroTopLeft.X + heroMeasure.WidthDip * 0.5f,
                heroTopLeft.Y + heroMeasure.HeightDip * 0.5f);
            Vector2 smallCenter = new(
                smallTopLeft.X + smallMeasure.WidthDip * 0.5f,
                smallTopLeft.Y + smallMeasure.HeightDip * 0.5f);

            planned.Add(new ConstellationNodePlan(
                Text: word.Text,
                StartSeconds: word.StartSeconds,
                EndSeconds: word.EndSeconds,
                StarDip: starDip,
                HeroFontSizeDip: heroFontSize,
                SmallFontSizeDip: smallFontSize,
                HeroTopLeftDip: heroTopLeft,
                HeroCenterDip: heroCenter,
                HeroMetrics: heroMeasure,
                SmallTopLeftDip: smallTopLeft,
                SmallCenterDip: smallCenter,
                SmallMetrics: smallMeasure,
                ActiveRingRadiusDip: activeRingRadius,
                ActiveStarRadiusDip: activeStarRadius,
                InactiveStarRadiusDip: baseSmallStarRadius));
        }

        return planned;
    }

    private static Vector2 SolveSmallLabelTopLeft(
        int nodeIndex,
        Vector2[] starPositions,
        TextMeasurement smallMeasure,
        float smallStarRadius,
        bool preferBelow,
        List<RectF> occupiedSmallRects,
        float widthDip,
        float heightDip,
        float marginX,
        float marginY)
    {
        Vector2 star = starPositions[nodeIndex];
        float w = smallMeasure.WidthDip;
        float h = smallMeasure.HeightDip;
        float vGap = MathF.Max(4.5f, smallStarRadius * 1.15f);
        float nudgeX = MathF.Max(14f, w * 0.38f);

        Span<Vector2> candidates =
        [
            preferBelow
                ? new Vector2(star.X - w * 0.5f, star.Y + smallStarRadius + vGap)
                : new Vector2(star.X - w * 0.5f, star.Y - smallStarRadius - vGap - h),
            preferBelow
                ? new Vector2(star.X - w * 0.5f, star.Y - smallStarRadius - vGap - h)
                : new Vector2(star.X - w * 0.5f, star.Y + smallStarRadius + vGap),
            new Vector2(star.X - w * 0.5f - nudgeX, star.Y + smallStarRadius + vGap),
            new Vector2(star.X - w * 0.5f + nudgeX, star.Y + smallStarRadius + vGap),
            new Vector2(star.X - w * 0.5f - nudgeX, star.Y - smallStarRadius - vGap - h),
            new Vector2(star.X - w * 0.5f + nudgeX, star.Y - smallStarRadius - vGap - h),
            new Vector2(star.X + smallStarRadius + vGap + 4f, star.Y - h * 0.5f),
            new Vector2(star.X - smallStarRadius - vGap - 4f - w, star.Y - h * 0.5f),
        ];

        Vector2 best = candidates[0];
        float bestPenalty = float.MaxValue;

        for (int c = 0; c < candidates.Length; c++)
        {
            Vector2 pos = new(
                Math.Clamp(candidates[c].X, marginX, MathF.Max(marginX, widthDip - marginX - w)),
                Math.Clamp(candidates[c].Y, marginY, MathF.Max(marginY, heightDip - marginY - h)));

            RectF rect = new(pos.X, pos.Y, w, h);
            float penalty = c * 18f; // strongly prefer centered primary orientation when clear

            // Never collide with ANY star in the phrase
            for (int s = 0; s < starPositions.Length; s++)
            {
                float pad = smallStarRadius + 3.5f;
                RectF starRect = new(starPositions[s].X - pad, starPositions[s].Y - pad, pad * 2f, pad * 2f);
                float overlap = ComputeOverlapArea(rect, starRect);
                if (overlap > 0f)
                {
                    penalty += 5000f + overlap * 20f;
                }
            }

            // Never collide with prior small labels
            for (int r = 0; r < occupiedSmallRects.Count; r++)
            {
                float overlap = ComputeOverlapArea(rect, occupiedSmallRects[r]);
                if (overlap > 0f)
                {
                    penalty += 4000f + overlap * 15f;
                }
            }

            // Mild tie-breaker only when two otherwise equal candidates differ on segment crossing,
            // never overriding the primary inward-facing orientation (matching ref PNG "we" / "close").
            if (nodeIndex > 0 && SegmentIntersectsRect(starPositions[nodeIndex - 1], star, rect.Deflate(3f)))
            {
                penalty += 4f;
            }
            if (nodeIndex + 1 < starPositions.Length && SegmentIntersectsRect(star, starPositions[nodeIndex + 1], rect.Deflate(3f)))
            {
                penalty += 4f;
            }

            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                best = pos;
                if (penalty <= 10f)
                {
                    break;
                }
            }
        }

        return best;
    }

    private static Vector2 SolveHeroLabelTopLeft(
        int nodeIndex,
        Vector2[] starPositions,
        TextMeasurement heroMeasure,
        float activeRingRadius,
        float smallStarRadius,
        bool preferBelow,
        List<RectF> priorSmallRects,
        float widthDip,
        float heightDip,
        float marginX,
        float marginY)
    {
        Vector2 star = starPositions[nodeIndex];
        float w = heroMeasure.WidthDip;
        float h = heroMeasure.HeightDip;
        float heroGap = MathF.Max(activeRingRadius * 1.15f, heightDip * 0.032f);

        Span<Vector2> candidates =
        [
            preferBelow
                ? new Vector2(star.X - w * 0.5f, star.Y + activeRingRadius + heroGap)
                : new Vector2(star.X - w * 0.5f, star.Y - activeRingRadius - heroGap * 0.85f - h),
            preferBelow
                ? new Vector2(star.X - w * 0.5f, star.Y - activeRingRadius - heroGap * 0.85f - h)
                : new Vector2(star.X - w * 0.5f, star.Y + activeRingRadius + heroGap),
            new Vector2(star.X - w * 0.35f, star.Y + activeRingRadius + heroGap),
            new Vector2(star.X - w * 0.65f, star.Y + activeRingRadius + heroGap),
            new Vector2(star.X - w * 0.35f, star.Y - activeRingRadius - heroGap * 0.85f - h),
            new Vector2(star.X - w * 0.65f, star.Y - activeRingRadius - heroGap * 0.85f - h),
        ];

        Vector2 best = candidates[0];
        float bestPenalty = float.MaxValue;

        for (int c = 0; c < candidates.Length; c++)
        {
            Vector2 pos = new(
                Math.Clamp(candidates[c].X, marginX, MathF.Max(marginX, widthDip - marginX - w)),
                Math.Clamp(candidates[c].Y, marginY, MathF.Max(marginY, heightDip - marginY - h)));

            RectF rect = new(pos.X, pos.Y, w, h);
            float penalty = c * 35f;

            // Avoid overlapping the active star + halo ring
            float activePad = activeRingRadius + 4f;
            RectF ownStarRect = new(star.X - activePad, star.Y - activePad, activePad * 2f, activePad * 2f);
            float ownOverlap = ComputeOverlapArea(rect, ownStarRect);
            if (ownOverlap > 0f)
            {
                penalty += 12000f + ownOverlap * 25f;
            }

            // Avoid overlapping already-revealed stars and small labels (indices < nodeIndex)
            for (int prev = 0; prev < nodeIndex; prev++)
            {
                float pad = smallStarRadius + 5f;
                RectF prevStarRect = new(starPositions[prev].X - pad, starPositions[prev].Y - pad, pad * 2f, pad * 2f);
                float starOverlap = ComputeOverlapArea(rect, prevStarRect);
                if (starOverlap > 0f)
                {
                    penalty += 6000f + starOverlap * 15f;
                }

                if (prev < priorSmallRects.Count)
                {
                    float labelOverlap = ComputeOverlapArea(rect, priorSmallRects[prev]);
                    if (labelOverlap > 0f)
                    {
                        penalty += 5000f + labelOverlap * 12f;
                    }
                }
            }

            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                best = pos;
                if (penalty <= 1f)
                {
                    break;
                }
            }
        }

        return best;
    }

    private static (float X, float Y)[] GenerateNormalizedAnchors(
        int count,
        uint deterministicSeed,
        string trackId,
        int lineIndex,
        int subphraseIndex,
        IReadOnlyList<LyricWord> words,
        bool isCalibrationDoc,
        bool isDemoDoc)
    {
        if (count <= 0)
        {
            return [];
        }

        // 1. Visual calibration preset: exact normalized coordinates from prompt & DemoFixture
        if (isCalibrationDoc && lineIndex == 0 && count == DemoFixture.ConstellationCalibrationAnchors.Count)
        {
            return DemoFixture.ConstellationCalibrationAnchors.ToArray();
        }

        // 2. Authored 20s Demo phrases: tailored constellation choreography
        if (isDemoDoc && subphraseIndex == 0)
        {
            if (lineIndex == 0 && count == DemoPhrase0Anchors.Length)
            {
                return DemoPhrase0Anchors;
            }
            if (lineIndex == 1 && count == DemoPhrase1Anchors.Length)
            {
                return DemoPhrase1Anchors;
            }
            if (lineIndex == 2 && count == DemoPhrase2Anchors.Length)
            {
                return DemoPhrase2Anchors;
            }
            if (lineIndex == 3 && count == DemoPhrase3Anchors.Length)
            {
                return DemoPhrase3Anchors;
            }
        }

        // 3. Arbitrary tracks/phrases: deterministic seeded constellation generator
        DeterministicRng rng = new(deterministicSeed, trackId, lineIndex, subphraseIndex * 997 + count);

        if (count == 1)
        {
            return [(rng.NextFloat(0.38f, 0.62f), rng.NextFloat(0.38f, 0.48f))];
        }

        if (count == 2)
        {
            bool leftToRight = rng.NextBool();
            float x0 = leftToRight ? rng.NextFloat(0.30f, 0.42f) : rng.NextFloat(0.58f, 0.72f);
            float x1 = leftToRight ? rng.NextFloat(0.60f, 0.74f) : rng.NextFloat(0.25f, 0.39f);
            float y0 = rng.NextFloat(0.46f, 0.60f);
            float y1 = rng.NextFloat(0.34f, 0.45f);
            return [(x0, y0), (x1, y1)];
        }

        // Select one of 4 astronomical constellation archetypes so consecutive phrases feel freshly composed:
        // 0: Right/middle irregular cluster + dramatic final leap left (classic VERCI silhouette)
        // 1: Left/middle irregular cluster + dramatic final leap right
        // 2: Central-wide zigzag dipper with alternating upper/lower peaks
        // 3: Bow-tie / hourglass cluster with one crisp crossing + open perch
        int archetype = (int)((rng.NextUInt32() + (uint)lineIndex) % 4u);
        (float X, float Y)[] pts = new (float X, float Y)[count];

        if (archetype is 0 or 1)
        {
            bool leapLeft = archetype == 0;
            int clusterCount = count - 1;
            float clusterMinX = leapLeft ? 0.40f : 0.19f;
            float clusterMaxX = leapLeft ? 0.81f : 0.60f;
            bool upperNext = rng.NextBool();

            for (int i = 0; i < clusterCount; i++)
            {
                float progress = clusterCount <= 1 ? 0.5f : (float)i / (clusterCount - 1);
                float baseX = leapLeft
                    ? clusterMinX + (clusterMaxX - clusterMinX) * progress
                    : clusterMaxX - (clusterMaxX - clusterMinX) * progress;

                // Subtle back-step on penultimate node to allow a clean narrow crossing
                if (clusterCount >= 5 && i == clusterCount - 1)
                {
                    baseX += leapLeft ? -0.13f : 0.13f;
                }
                else
                {
                    baseX += rng.NextFloat(-0.045f, 0.045f);
                }

                float y = upperNext
                    ? rng.NextFloat(0.36f, 0.45f)
                    : rng.NextFloat(0.56f, 0.66f);
                upperNext = !upperNext;

                pts[i] = (Math.Clamp(baseX, 0.18f, 0.83f), y);
            }

            // Final word leaps across open negative space!
            float heroX = leapLeft
                ? rng.NextFloat(0.21f, 0.28f)
                : rng.NextFloat(0.72f, 0.80f);
            float heroY = rng.NextFloat(0.34f, 0.45f);
            pts[count - 1] = (heroX, heroY);
        }
        else if (archetype == 2)
        {
            bool leftToRight = rng.NextBool();
            float startX = leftToRight ? rng.NextFloat(0.23f, 0.31f) : rng.NextFloat(0.69f, 0.78f);
            float endX = leftToRight ? rng.NextFloat(0.70f, 0.79f) : rng.NextFloat(0.22f, 0.30f);
            bool upper = rng.NextBool();

            for (int i = 0; i < count; i++)
            {
                float u = (float)i / (count - 1);
                // Uneven rhythm: tighter middle steps, wider final span
                float warpedU = i == count - 1 ? 1f : u * 0.76f + rng.NextFloat(-0.03f, 0.03f);
                float x = Math.Clamp(startX + (endX - startX) * warpedU, 0.19f, 0.82f);
                float y = upper ? rng.NextFloat(0.35f, 0.45f) : rng.NextFloat(0.55f, 0.65f);
                upper = !upper;
                pts[i] = (x, y);
            }
        }
        else
        {
            // Compact asymmetric polygon with generous surrounding negative space
            float cx = rng.NextFloat(0.45f, 0.55f);
            float cy = rng.NextFloat(0.47f, 0.52f);
            float rx = rng.NextFloat(0.22f, 0.28f);
            float ry = rng.NextFloat(0.12f, 0.16f);
            float baseAngle = rng.NextFloat(0f, MathF.PI * 2f);

            for (int i = 0; i < count; i++)
            {
                float step = (i * 2.15f) + rng.NextFloat(-0.22f, 0.22f);
                float rScale = i == count - 1 ? 1.18f : rng.NextFloat(0.68f, 1.0f);
                float x = Math.Clamp(cx + MathF.Cos(baseAngle + step) * rx * rScale, 0.20f, 0.81f);
                float y = Math.Clamp(cy + MathF.Sin(baseAngle + step) * ry * rScale, 0.34f, 0.66f);
                pts[i] = (x, y);
            }
        }

        // Enforce minimum inter-star separation so tiny stars never stack on top of one another
        EnforceMinimumNodeSeparation(pts, minDistX: 0.085f, minDistY: 0.085f);
        return pts;
    }

    private static void EnforceMinimumNodeSeparation((float X, float Y)[] pts, float minDistX, float minDistY)
    {
        for (int pass = 0; pass < 4; pass++)
        {
            for (int i = 1; i < pts.Length; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    float dx = pts[i].X - pts[j].X;
                    float dy = pts[i].Y - pts[j].Y;
                    float nx = dx / minDistX;
                    float ny = dy / minDistY;
                    float distSq = nx * nx + ny * ny;
                    if (distSq < 1f)
                    {
                        float dist = MathF.Sqrt(MathF.Max(0.0001f, distSq));
                        float push = (1f - dist) * 0.55f;
                        float ux = dist > 0.01f ? (nx / dist) : (i % 2 == 0 ? 1f : -1f);
                        float uy = dist > 0.01f ? (ny / dist) : (i % 2 == 0 ? -1f : 1f);
                        pts[i] = (
                            Math.Clamp(pts[i].X + ux * minDistX * push, 0.18f, 0.83f),
                            Math.Clamp(pts[i].Y + uy * minDistY * push, 0.33f, 0.67f));
                    }
                }
            }
        }
    }

    private static IReadOnlyList<LyricWord> EnsureWordsForLine(LyricLine line, bool isStaticPlainText)
    {
        if (line.Words is { Count: > 0 })
        {
            return line.Words;
        }

        if (string.IsNullOrWhiteSpace(line.Text))
        {
            return [];
        }

        string[] tokens = line.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return [];
        }

        double start = line.StartSeconds;
        double end = line.EndSeconds > start ? line.EndSeconds : start + Math.Max(2.0, tokens.Length * 0.42);
        double activeSpan = Math.Max(0.25, (end - start) * 0.88);
        double step = isStaticPlainText ? 0.0 : activeSpan / tokens.Length;

        List<LyricWord> synthesized = new(tokens.Length);
        for (int i = 0; i < tokens.Length; i++)
        {
            double wStart = isStaticPlainText ? start : start + i * step;
            double wEnd = isStaticPlainText ? end : (i == tokens.Length - 1 ? end : start + (i + 1) * step);
            synthesized.Add(new LyricWord(tokens[i], wStart, wEnd, i));
        }
        return synthesized;
    }

    private static void SplitIntoSubphrases(LyricLine line, IReadOnlyList<LyricWord> words, List<RawSubphrase> output)
    {
        int startIdx = 0;
        int subIdx = 0;

        while (startIdx < words.Count)
        {
            int remaining = words.Count - startIdx;
            if (remaining <= MaxWordsPerConstellation)
            {
                double s = words[startIdx].StartSeconds;
                double e = Math.Max(line.EndSeconds, words[^1].EndSeconds);
                output.Add(new RawSubphrase(line.Index, subIdx, s, e, words.Skip(startIdx).ToArray()));
                break;
            }

            int minSplit = startIdx + 4;
            int maxSplit = Math.Min(startIdx + MaxWordsPerConstellation - 1, words.Count - 3);
            int bestSplit = Math.Min(startIdx + 6, maxSplit);
            double bestScore = double.MinValue;

            for (int k = minSplit; k <= maxSplit; k++)
            {
                string txt = words[k].Text;
                double pauseAfter = words[k + 1].StartSeconds - words[k].EndSeconds;
                double score = pauseAfter * 4.0;
                if (txt.Length > 0 && txt[^1] is ',' or ';' or ':' or '.' or '?' or '!' or '—' or '-')
                {
                    score += 2.5;
                }
                score -= Math.Abs((k - startIdx) - 6) * 0.12;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestSplit = k;
                }
            }

            LyricWord[] slice = words.Skip(startIdx).Take(bestSplit - startIdx + 1).ToArray();
            double subStart = slice[0].StartSeconds;
            double subEnd = Math.Max(slice[^1].EndSeconds, Math.Min(words[bestSplit + 1].StartSeconds, slice[^1].EndSeconds + 0.08));
            output.Add(new RawSubphrase(line.Index, subIdx++, subStart, subEnd, slice));
            startIdx = bestSplit + 1;
        }
    }

    private static int CountGraphemes(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        int count = 0;
        TextElementEnumerator enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext())
        {
            count++;
        }
        return count;
    }

    private static float ComputeOverlapArea(RectF a, RectF b)
    {
        float xOverlap = MathF.Min(a.Right, b.Right) - MathF.Max(a.X, b.X);
        if (xOverlap <= 0f)
        {
            return 0f;
        }

        float yOverlap = MathF.Min(a.Bottom, b.Bottom) - MathF.Max(a.Y, b.Y);
        return yOverlap > 0f ? xOverlap * yOverlap : 0f;
    }

    private static bool SegmentIntersectsRect(Vector2 p0, Vector2 p1, RectF r)
    {
        // Liang-Barsky fast segment-AABB intersection check
        float dx = p1.X - p0.X;
        float dy = p1.Y - p0.Y;
        float tMin = 0.12f; // ignore endpoints right at the star itself
        float tMax = 0.88f;

        if (!ClipTest(-dx, p0.X - r.X, ref tMin, ref tMax)) return false;
        if (!ClipTest(dx, r.Right - p0.X, ref tMin, ref tMax)) return false;
        if (!ClipTest(-dy, p0.Y - r.Y, ref tMin, ref tMax)) return false;
        if (!ClipTest(dy, r.Bottom - p0.Y, ref tMin, ref tMax)) return false;

        return tMax >= tMin;
    }

    private static bool ClipTest(float p, float q, ref float tMin, ref float tMax)
    {
        if (MathF.Abs(p) < 1e-5f)
        {
            return q >= 0f;
        }

        float t = q / p;
        if (p < 0f)
        {
            if (t > tMax) return false;
            if (t > tMin) tMin = t;
        }
        else
        {
            if (t < tMin) return false;
            if (t < tMax) tMax = t;
        }
        return true;
    }

    private readonly record struct RawSubphrase(
        int SourceLineIndex,
        int SubphraseIndex,
        double StartSeconds,
        double EndSeconds,
        IReadOnlyList<LyricWord> Words);

    private readonly record struct RectF(float X, float Y, float Width, float Height)
    {
        public float Right => X + Width;
        public float Bottom => Y + Height;

        public RectF Deflate(float pad) =>
            new(X + pad, Y + pad, MathF.Max(1f, Width - pad * 2f), MathF.Max(1f, Height - pad * 2f));
    }
}
