using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Typography;

namespace Afterlight.Rendering.Scenes.Classic;

public readonly record struct WebSpokePlan(
    int SpokeIndex,
    float AngleRad,
    Vector2 Direction,
    float LengthDip,
    Vector2 AnchorEndpoint,
    float PhaseSeed,
    float SagBias);

public readonly record struct WebWordBinding(
    int WordIndex,
    int SpokeIndex,
    float RadialFraction,
    TypeTier Tier,
    float LabelAngleRad,
    float PhaseSeed);

public readonly record struct WebDewDropPlan(
    int SpokeIndex,
    float RadialFraction,
    float RadiusDip,
    float PhaseSeed,
    bool IsWordNode);

public readonly record struct WebBackgroundThread(
    Vector2 P0,
    Vector2 P1,
    Vector2 P2,
    float WidthDip,
    float PhaseSeed);

public readonly record struct WebPhrasePlan(
    Vector2 HubDip,
    int SpokeCount,
    bool IsLoneStrandBreakdown,
    float SpiralTurns,
    float SpiralSagFactor,
    float MaxRadiusDip,
    IReadOnlyList<WebSpokePlan> Spokes,
    IReadOnlyList<WebWordBinding> WordBindings,
    IReadOnlyList<WebDewDropPlan> DewDrops,
    IReadOnlyList<WebBackgroundThread> BackgroundThreads);

public static class WebPhysicsPlanner
{
    internal static WebPhrasePlan Build(
        in ClassicPhraseView phrase,
        uint songSeed,
        float w,
        float h,
        SongSection section)
    {
        int wordCount = phrase.Words.Count;
        ulong phraseSeed = SeedHelper.ComputePhraseSeed(songSeed, phrase.LineIndex, phrase.FullText);
        var rng = new DeterministicRng((uint)(phraseSeed ^ (phraseSeed >> 32)) ^ ((uint)(phrase.LineIndex + 43) * 929u));

        float minDim = MathF.Min(w, h);
        bool isBreakdown = section == SongSection.Bridge;

        // Bible S8: K9 a lone strand with one dew drop; K2 a 6-spoke web; K3 larger irregular web (5-11 spokes)
        int spokeCount;
        if (isBreakdown)
        {
            spokeCount = 1;
        }
        else if (phrase.LineIndex <= 1)
        {
            spokeCount = 6;
        }
        else
        {
            int minSpokes = Math.Clamp(Math.Max(5, wordCount + 1), 5, 11);
            int maxSpokes = Math.Clamp(Math.Max(minSpokes + 2, 11), 6, 11);
            spokeCount = rng.NextInt(minSpokes, maxSpokes + 1);
        }

        // Irregular off-center hub offset (never dead-center identical webs!)
        Vector2 hub = isBreakdown
            ? new Vector2(w * 0.12f, h * 0.52f)
            : new Vector2(
                w * (0.50f + rng.NextFloat(-0.12f, 0.12f)),
                h * (0.50f + rng.NextFloat(-0.08f, 0.08f)));

        float maxRadius = minDim * (isBreakdown ? 0.85f : rng.NextFloat(0.42f, 0.50f));
        float spiralTurns = isBreakdown ? 0f : rng.NextFloat(3.4f, 5.2f);
        float spiralSag = rng.NextFloat(0.14f, 0.28f);

        var spokes = new List<WebSpokePlan>(spokeCount);
        if (isBreakdown)
        {
            // Lone graceful diagonal silk strand across the moonlit void
            Vector2 end = new(w * 0.88f, h * 0.44f);
            Vector2 delta = end - hub;
            float len = delta.Length();
            Vector2 dir = len > 0.001f ? delta / len : Vector2.UnitX;
            spokes.Add(new WebSpokePlan(0, MathF.Atan2(dir.Y, dir.X), dir, len, end, rng.NextFloat(0f, 6.28f), 0.18f));
        }
        else
        {
            // Strongly irregular angular gaps (guaranteed non-symmetric, never perfect 2pi/N!)
            float[] rawWeights = new float[spokeCount];
            float weightSum = 0f;
            for (int s = 0; s < spokeCount; s++)
            {
                rawWeights[s] = rng.NextFloat(0.52f, 1.68f);
                weightSum += rawWeights[s];
            }

            float curAng = rng.NextFloat(-MathF.PI, MathF.PI);
            for (int s = 0; s < spokeCount; s++)
            {
                Vector2 dir = new(MathF.Cos(curAng), MathF.Sin(curAng));
                // Stretch gently for 16:9 widescreen framing while keeping irregular radii
                float radius = maxRadius * rng.NextFloat(0.72f, 1.18f);
                Vector2 end = new(
                    hub.X + dir.X * radius * 1.24f,
                    hub.Y + dir.Y * radius * 0.94f);

                Vector2 actual = end - hub;
                float actualLen = actual.Length();
                Vector2 actualDir = actualLen > 0.001f ? actual / actualLen : dir;
                spokes.Add(new WebSpokePlan(
                    SpokeIndex: s,
                    AngleRad: MathF.Atan2(actualDir.Y, actualDir.X),
                    Direction: actualDir,
                    LengthDip: actualLen,
                    AnchorEndpoint: end,
                    PhaseSeed: rng.NextFloat(0f, 6.28318f),
                    SagBias: rng.NextFloat(0.78f, 1.42f)));

                curAng += (rawWeights[s] / weightSum) * (MathF.PI * 2f);
            }
        }

        // Importance-driven type tiers (T1-T4)
        var lyricWords = new LyricWord[wordCount];
        for (int i = 0; i < wordCount; i++)
        {
            ClassicWordCue wCue = phrase.Words[i];
            lyricWords[i] = new LyricWord(wCue.Text, wCue.StartSeconds, wCue.EndSeconds, i);
        }
        float sectionEnergy = section == SongSection.Chorus ? 0.85f : (section == SongSection.Bridge ? 0.2f : 0.55f);
        TypeTier[] tiers = WordImportanceScorer.AssignPhraseTiers(lyricWords, sectionEnergy, section == SongSection.Chorus);

        // Enforce clear T1_Small (Inter Tight 500) on short stopwords so Instrument Serif heroes pop 3.5x-4.5x larger!
        for (int i = 0; i < wordCount; i++)
        {
            string lower = lyricWords[i].Text.Trim().Trim('.', ',', '!', '?', ';', ':').ToLowerInvariant();
            if (lower is "the" or "on" or "in" or "to" or "a" or "an" or "of" or "we" or "and" or "for" or "at" or "by")
            {
                if (tiers[i] != TypeTier.T4_Hero)
                {
                    tiers[i] = TypeTier.T1_Small;
                }
            }
        }

        var bindings = new List<WebWordBinding>(wordCount);
        var dewDrops = new List<WebDewDropPlan>(spokeCount * 3);

        if (isBreakdown)
        {
            for (int i = 0; i < wordCount; i++)
            {
                float frac = wordCount <= 1 ? 0.50f : 0.32f + ((float)i / (wordCount - 1)) * 0.36f;
                bindings.Add(new WebWordBinding(i, 0, frac, tiers[i], spokes[0].AngleRad, rng.NextFloat(0f, 6.28f)));
            }
            // Bible S8 K9: ONE luminous dew drop on the lone strand
            dewDrops.Add(new WebDewDropPlan(0, 0.52f, Math.Clamp(h * 0.010f, 6.5f, 12f), 0.7f, true));
        }
        else
        {
            // Distribute words evenly across the full 360-degree web (never clumped in one quadrant!)
            int startSpoke = rng.NextInt(0, spokeCount);
            float spokeStep = Math.Max(1f, (float)spokeCount / Math.Max(1, wordCount));
            for (int i = 0; i < wordCount; i++)
            {
                int spIdx = (startSpoke + (int)MathF.Round(i * spokeStep)) % spokeCount;
                WebSpokePlan sp = spokes[spIdx];
                TypeTier tier = tiers[i];

                // Keep word anchors strictly at r >= 0.46 so NO word ever sits on top of the central hub!
                float radFrac = tier switch
                {
                    TypeTier.T4_Hero => rng.NextFloat(0.54f, 0.70f),
                    TypeTier.T3_Large => rng.NextFloat(0.58f, 0.76f),
                    _ => rng.NextFloat(0.48f, 0.78f)
                };
                if (i >= spokeCount)
                {
                    radFrac = Math.Clamp(radFrac - 0.14f, 0.46f, 0.66f);
                }

                // Follow strand angle subtly, strictly clamped to [-18 deg, +18 deg] for effortless legibility!
                float rawAng = sp.AngleRad;
                if (rawAng > MathF.PI * 0.5f) rawAng -= MathF.PI;
                else if (rawAng < -MathF.PI * 0.5f) rawAng += MathF.PI;
                float clampedAng = Math.Clamp(rawAng * 0.38f, -0.31f, 0.31f);

                bindings.Add(new WebWordBinding(i, spIdx, radFrac, tier, clampedAng, rng.NextFloat(0f, 6.28f)));
                dewDrops.Add(new WebDewDropPlan(
                    SpokeIndex: spIdx,
                    RadialFraction: radFrac,
                    RadiusDip: Math.Clamp(h * (tier >= TypeTier.T3_Large ? 0.0072f : 0.0052f), 4.2f, 9.5f),
                    PhaseSeed: rng.NextFloat(0f, 6.28f),
                    IsWordNode: true));
            }

            // Additional delicate dew drops clinging to spiral intersections
            for (int s = 0; s < spokeCount; s++)
            {
                int extras = rng.NextInt(1, 3);
                for (int e = 0; e < extras; e++)
                {
                    float rf = rng.NextFloat(0.24f, 0.88f);
                    dewDrops.Add(new WebDewDropPlan(
                        SpokeIndex: s,
                        RadialFraction: rf,
                        RadiusDip: Math.Clamp(h * rng.NextFloat(0.0032f, 0.0055f), 2.8f, 6.5f),
                        PhaseSeed: rng.NextFloat(0f, 6.28f),
                        IsWordNode: false));
                }
            }
        }

        // P0 out-of-focus background gossamer silk threads
        var bgThreads = new List<WebBackgroundThread>(4);
        int bgCount = isBreakdown ? 2 : 4;
        for (int b = 0; b < bgCount; b++)
        {
            Vector2 p0 = new(w * rng.NextFloat(-0.05f, 0.25f), h * rng.NextFloat(0.08f, 0.88f));
            Vector2 p2 = new(w * rng.NextFloat(0.75f, 1.05f), h * rng.NextFloat(0.08f, 0.88f));
            Vector2 p1 = (p0 + p2) * 0.5f + new Vector2(0f, h * rng.NextFloat(0.08f, 0.20f));
            bgThreads.Add(new WebBackgroundThread(p0, p1, p2, Math.Clamp(h * 0.0018f, 1.2f, 2.4f), rng.NextFloat(0f, 6.28f)));
        }

        return new WebPhrasePlan(
            HubDip: hub,
            SpokeCount: spokeCount,
            IsLoneStrandBreakdown: isBreakdown,
            SpiralTurns: spiralTurns,
            SpiralSagFactor: spiralSag,
            MaxRadiusDip: maxRadius,
            Spokes: spokes,
            WordBindings: bindings,
            DewDrops: dewDrops,
            BackgroundThreads: bgThreads);
    }

    /// <summary>
    /// Evaluates a Verlet-style flexible silk spoke point at normalized position u in [0,1],
    /// combining catenary gravity sag, gentle moonlight wind sway, plucked damped-sine vibration,
    /// and radial drop shockwave ripple.
    /// </summary>
    public static Vector2 EvaluateSilkSpokePoint(
        Vector2 hub,
        in WebSpokePlan spoke,
        float u,
        double timeSeconds,
        float pluckAgeSeconds,
        float slackFactor,
        float shockwaveProgress,
        float dropIntensity,
        bool reducedMotion,
        float heightDip)
    {
        Vector2 basePt = Vector2.Lerp(hub, spoke.AnchorEndpoint, u);
        if (reducedMotion)
        {
            // Static gentle catenary sag only
            float cat = 4f * u * (1f - u) * heightDip * 0.018f * spoke.SagBias * (1f + slackFactor);
            return basePt + new Vector2(0f, cat);
        }

        float t = (float)timeSeconds;
        Vector2 normal = new(-spoke.Direction.Y, spoke.Direction.X);

        // 1. Catenary gravity sag (peaks at mid-strand, increases as phrase ends / slackens)
        float bell = 4f * u * (1f - u);
        float sag = bell * heightDip * 0.022f * spoke.SagBias * (1f + slackFactor * 1.85f);

        // 2. Gentle moonlight wind sway
        float sway = bell * heightDip * 0.010f * MathF.Sin(t * 1.25f + spoke.PhaseSeed + u * 2.1f);

        // 3. Plucked-string damped-sine vibration when word is sung (pulls tight -> oscillates -> settles)
        float pluckDisp = 0f;
        if (pluckAgeSeconds >= 0f && pluckAgeSeconds < 1.8f)
        {
            float env = MathF.Exp(-pluckAgeSeconds * 4.2f);
            pluckDisp = MathF.Sin(u * MathF.PI) * MathF.Sin(pluckAgeSeconds * 28f) * env * heightDip * 0.016f;
            // Pulling tight momentarily reduces gravity sag
            sag *= (1f - 0.65f * env);
        }

        // 4. Radial drop shockwave ripple traveling outward along the web
        float rippleDisp = 0f;
        if (dropIntensity > 0.05f)
        {
            float distFromWave = u - shockwaveProgress;
            float waveEnv = MathF.Exp(-distFromWave * distFromWave * 28f);
            rippleDisp = waveEnv * MathF.Sin(distFromWave * 18f) * heightDip * 0.024f * dropIntensity;
        }

        return basePt + new Vector2(0f, sag) + normal * (sway + pluckDisp) + spoke.Direction * rippleDisp;
    }
}
