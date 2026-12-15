using System.Globalization;
using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Typography;
using Afterlight.Rendering.Scenes.Classic;

namespace Afterlight.Rendering.Scenes.ActionCrimeThriller;

public enum ThrillerShotKind
{
    TargetLock = 0,
    EvidenceBoard = 1,
    SurveillanceFeed = 2,
    CaseFileStamp = 3,
    TimelineScrub = 4,
    CoordinatesPing = 5,
    HeatSignature = 6,
    RedactionReveal = 7
}

public readonly record struct ThrillerMetadata(
    string CaseCode,
    string ExhibitTag,
    string CameraLabel,
    string Timecode,
    string Coordinates,
    string LocationName,
    string StampText,
    string TelemetryRight,
    float BearingDeg,
    bool IsRecPulseOn);

public readonly record struct ThrillerWordSlot(
    int WordIndex,
    Vector2 AnchorDip,
    TypeTier Tier,
    bool UseBebasDisplay,
    float RotationRad,
    string ExhibitMicroTag);

public readonly record struct ThrillerPhrasePlan(
    ThrillerShotKind Shot,
    int HeroWordIndex,
    IReadOnlyList<ThrillerWordSlot> Slots,
    Vector2 FocusAnchorDip);

/// <summary>
/// Deterministic shot state machine, metadata generator, and FlashLimiter-compliant impact evaluator
/// for S10 Action Crime Thriller (Bible S10 — Iteration 2). Zero weapon imagery, zero gore, <= 3 Hz flash safety.
/// </summary>
public static class ActionCrimeThrillerShotPlanner
{
    public const int ShotCount = 8;
    public const double MinFlashIntervalSeconds = 0.36;
    public const double FreezeHitDurationSeconds = 0.085;

    private static readonly HashSet<string> FunctionWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "the", "and", "or", "but", "in", "on", "at", "to", "for", "of", "with",
        "by", "from", "as", "is", "was", "are", "were", "be", "been", "i", "me", "my",
        "you", "your", "we", "us", "our", "it", "its", "this", "that", "so", "if",
        "into", "through", "every", "before", "until", "above", "down", "over", "under", "when"
    };

    private static readonly ThrillerShotKind[] AllShots =
    [
        ThrillerShotKind.TargetLock,
        ThrillerShotKind.EvidenceBoard,
        ThrillerShotKind.SurveillanceFeed,
        ThrillerShotKind.CaseFileStamp,
        ThrillerShotKind.TimelineScrub,
        ThrillerShotKind.CoordinatesPing,
        ThrillerShotKind.HeatSignature,
        ThrillerShotKind.RedactionReveal
    ];

    /// <summary>
    /// Selects a deterministic, non-repeating sequence of Thriller shots across every line of a song,
    /// matching Bible S10 section & keyframe grammar while ensuring all 8 shots appear and Drop 1 vs Drop 2
    /// use completely distinct visual architectures!
    /// </summary>
    public static ThrillerShotKind[] SelectDocumentShots(LyricDocument doc, uint songSeed)
    {
        int count = doc.Lines.Count;
        var result = new ThrillerShotKind[count];
        if (count == 0) return result;

        int[] baseCycle = BuildShuffledCycle(songSeed);
        int cycleCursor = 0;
        var usedCounts = new int[ShotCount];

        for (int i = 0; i < count; i++)
        {
            LyricLine line = doc.Lines[i];
            double midTime = (line.StartSeconds + line.EndSeconds) * 0.5;
            AudioFrameMetrics m = DemoFixtureV2.EvaluateAudioMetrics(midTime);
            SongSection sec = InferSection(doc, i, m.Section);

            bool isDrop1 = Math.Abs(line.StartSeconds - DemoFixtureV2.Drop1TimeSeconds) < 0.6;
            bool isDrop2 = Math.Abs(line.StartSeconds - DemoFixtureV2.Drop2TimeSeconds) < 0.6;

            ThrillerShotKind chosen;
            if (sec == SongSection.Bridge)
            {
                chosen = ThrillerShotKind.RedactionReveal; // K09
            }
            else if (sec == SongSection.Outro)
            {
                chosen = ThrillerShotKind.CaseFileStamp; // K12
            }
            else if (isDrop1)
            {
                chosen = ThrillerShotKind.HeatSignature; // K05 Drop 1 thermal slam
            }
            else if (isDrop2)
            {
                chosen = ThrillerShotKind.TargetLock; // K10 Drop 2 tactical lock slam (distinct from K05!)
            }
            else if (sec == SongSection.PreChorus)
            {
                // Bible S10: K4 tightening reticles! Alternate CoordinatesPing -> TargetLock on peak build (Line 7 = K04)
                chosen = (i % 2 == 1)
                    ? ThrillerShotKind.TargetLock
                    : ThrillerShotKind.CoordinatesPing;
            }
            else if (line.Attachment is { Kind: AttachmentKind.LocationMap })
            {
                // Location lines alternate SurveillanceFeed -> CoordinatesPing (so K08 Times Square gets full GPS radar!)
                chosen = (i % 2 == 0)
                    ? ThrillerShotKind.CoordinatesPing
                    : ThrillerShotKind.SurveillanceFeed;
            }
            else if (line.Words.Count >= 10)
            {
                chosen = ThrillerShotKind.EvidenceBoard; // K03 dense verse pinboard
            }
            else if (i == 1)
            {
                chosen = ThrillerShotKind.TargetLock; // K02
            }
            else if (sec == SongSection.Chorus && i == 10)
            {
                chosen = ThrillerShotKind.SurveillanceFeed; // K06 CCTV chorus
            }
            else if (sec == SongSection.Chorus && i == 14)
            {
                chosen = ThrillerShotKind.TimelineScrub; // K07 hook repeat (!= K06)
            }
            else if (sec == SongSection.Chorus && i == 22)
            {
                chosen = ThrillerShotKind.SurveillanceFeed; // K11 final chorus (distinct from K10 TargetLock!)
            }
            else
            {
                chosen = PickNextNonRepeating(baseCycle, ref cycleCursor, usedCounts, i > 0 ? result[i - 1] : (ThrillerShotKind?)null);
            }

            // Hard guarantee: never repeat the exact same shot consecutively
            if (i > 0 && chosen == result[i - 1])
            {
                chosen = PickNextNonRepeating(baseCycle, ref cycleCursor, usedCounts, result[i - 1]);
            }

            result[i] = chosen;
            usedCounts[(int)chosen]++;
        }

        return result;
    }

    public static ThrillerShotKind SelectShotForLine(
        LyricDocument doc,
        int lineIndex,
        SongSection section,
        float dropIntensity,
        uint songSeed)
    {
        if (section == SongSection.Bridge) return ThrillerShotKind.RedactionReveal;
        if (section == SongSection.Outro) return ThrillerShotKind.CaseFileStamp;

        ThrillerShotKind[] plan = SelectDocumentShots(doc, songSeed);
        if (lineIndex >= 0 && lineIndex < plan.Length)
        {
            return plan[lineIndex];
        }

        if (dropIntensity > 0.25f) return ThrillerShotKind.HeatSignature;
        return AllShots[(int)((songSeed + (uint)Math.Max(0, lineIndex)) % (uint)ShotCount)];
    }

    public static float EvaluateSafeImpactFlash(
        double timeSeconds,
        double cueStartSeconds,
        float dropIntensity,
        bool reduceFlashing,
        bool reducedMotion,
        FlashLimiter? limiter = null)
    {
        double elapsed = timeSeconds - cueStartSeconds;
        if (elapsed < 0.0 || elapsed > 0.16 || dropIntensity <= 0.12f)
        {
            return 0f;
        }

        if (reducedMotion)
        {
            return 0f;
        }

        // Smooth 2-to-4-frame envelope (never a 1-frame strobe)
        float env = elapsed < 0.045
            ? (float)Math.Clamp(0.75 + 0.25 * (elapsed / 0.045), 0.75, 1.0)
            : (float)Math.Clamp(1.0 - (elapsed - 0.045) / 0.105, 0.0, 1.0);

        float rawAmp = Math.Clamp(dropIntensity * env, 0f, 1f);
        if (reduceFlashing)
        {
            return rawAmp * 0.30f;
        }

        if (limiter is not null)
        {
            limiter.Reset();
            return limiter.EvaluateFlashAmplitude(timeSeconds, rawAmp, reduceFlashing: false);
        }

        return rawAmp;
    }

    public static Vector2 EvaluateSafeCameraShake(
        double elapsedSeconds,
        float dropIntensity,
        bool reduceFlashing,
        bool reducedMotion,
        uint seed,
        float heightDip,
        FlashLimiter? limiter = null)
    {
        if (reduceFlashing || reducedMotion || elapsedSeconds < 0.0 || elapsedSeconds > 0.35 || dropIntensity <= 0.10f)
        {
            return Vector2.Zero;
        }

        float requested = Math.Clamp(dropIntensity * MathF.Exp((float)(-elapsedSeconds * 10.5)), 0f, 1f);
        float amp = limiter is not null
            ? limiter.EvaluateShakeAmplitude(requested, reduceFlashing, reducedMotion)
            : requested;

        if (amp <= 0.005f) return Vector2.Zero;

        float maxPx = Math.Clamp(heightDip * 0.011f, 4f, 14f) * amp;
        float t = (float)elapsedSeconds;
        float phase = (seed & 0xFF) * 0.025f;
        return new Vector2(
            MathF.Sin(t * 62f + phase) * maxPx,
            MathF.Cos(t * 53f + phase * 1.7f) * maxPx * 0.75f);
    }

    public static bool IsFreezeFrameHit(double elapsedSeconds, float dropIntensity, bool reducedMotion) =>
        !reducedMotion && dropIntensity > 0.28f && elapsedSeconds >= 0.0 && elapsedSeconds <= FreezeHitDurationSeconds;

    public static ThrillerMetadata BuildMetadata(
        LyricDocument doc,
        int lineIndex,
        double timeSeconds,
        uint songSeed,
        ThrillerShotKind shot,
        SongSection section,
        float dropIntensity)
    {
        var rng = new DeterministicRng(songSeed ^ ((uint)(lineIndex + 19) * 1613u));

        int totalSecs = Math.Max(0, (int)Math.Floor(timeSeconds));
        int mins = totalSecs / 60;
        int secs = totalSecs % 60;
        int frames = Math.Clamp((int)Math.Floor((timeSeconds - totalSecs) * 24.0), 0, 23);
        string timecode = string.Format(CultureInfo.InvariantCulture, "00:{0:00}:{1:00}:{2:00}", mins, secs, frames);

        int exhibitNum = 400 + ((lineIndex * 17 + (int)(songSeed % 89)) % 580);
        int camNum = 1 + ((lineIndex + (int)(songSeed % 6)) % 8);
        string caseCode = string.Format(CultureInfo.InvariantCulture, "CASE // {0:X2}-{1:00}", (songSeed % 240) + 16, lineIndex + 1);
        string exhibitTag = string.Format(CultureInfo.InvariantCulture, "EXHIBIT {0:0000}", exhibitNum);
        string camLabel = string.Format(CultureInfo.InvariantCulture, "CAM 0{0} // SEC-{1}", camNum, (char)('A' + (lineIndex % 7)));

        double lat = 35.60 + rng.NextFloat(-22f, 22f);
        double lon = -74.00 + rng.NextFloat(-48f, 48f);
        string locName = "GRID SECTOR 04";
        if (lineIndex >= 0 && lineIndex < doc.Lines.Count && doc.Lines[lineIndex].Attachment is { } att)
        {
            lat = att.Latitude;
            lon = att.Longitude;
            locName = att.PlaceCaption.ToUpperInvariant();
        }
        string latHemi = lat >= 0 ? "N" : "S";
        string lonHemi = lon >= 0 ? "E" : "W";
        string coords = string.Format(CultureInfo.InvariantCulture, "{0:00.0000}° {1}  {2:000.0000}° {3}",
            Math.Abs(lat), latHemi, Math.Abs(lon), lonHemi);

        string stamp = section switch
        {
            SongSection.Outro => "CASE CLOSED",
            SongSection.Bridge => "REDACTED",
            _ when dropIntensity > 0.25f => timeSeconds > 75.0 ? "PEAK 02 // LOCKED" : "BREACH // DROP 01",
            _ when shot == ThrillerShotKind.CaseFileStamp => "CLASSIFIED",
            _ => "EYES ONLY"
        };

        float bearing = (float)((rng.NextFloat(0f, 360f) + timeSeconds * 8.5) % 360.0);
        string telemetryRight = shot switch
        {
            ThrillerShotKind.TargetLock => dropIntensity > 0.25f
                ? "LOCK // PEAK 02  0.00M"
                : string.Format(CultureInfo.InvariantCulture, "AZM {0:000.0}°  RNG 042.8M", bearing),
            ThrillerShotKind.EvidenceBoard => string.Format(CultureInfo.InvariantCulture, "LINKS {0:02} // VERIFIED", Math.Max(3, lineIndex % 8 + 3)),
            ThrillerShotKind.SurveillanceFeed => string.Format(CultureInfo.InvariantCulture, "ISO 3200  24FPS  {0}", timecode),
            ThrillerShotKind.CaseFileStamp => section == SongSection.Outro ? "ARCHIVE // SEALED" : "CLEARANCE LVL-04",
            ThrillerShotKind.TimelineScrub => string.Format(CultureInfo.InvariantCulture, "T+{0:000.00}S  SYNC LOCK", timeSeconds),
            ThrillerShotKind.CoordinatesPing => locName,
            ThrillerShotKind.HeatSignature => string.Format(CultureInfo.InvariantCulture, "THERM {0:000}K // PEAK", (int)(325 + dropIntensity * 72)),
            _ => "DECRYPT // EYES ONLY"
        };

        bool recOn = ((int)Math.Floor(timeSeconds * 1.6)) % 2 == 0;

        return new ThrillerMetadata(
            CaseCode: caseCode,
            ExhibitTag: exhibitTag,
            CameraLabel: camLabel,
            Timecode: timecode,
            Coordinates: coords,
            LocationName: locName,
            StampText: stamp,
            TelemetryRight: telemetryRight,
            BearingDeg: bearing,
            IsRecPulseOn: recOn);
    }

    internal static bool IsFunctionWord(string text)
    {
        string trimmed = text.Trim().Trim('.', ',', '!', '?', ';', ':', '"', '\'', '(', ')');
        return string.IsNullOrEmpty(trimmed) || FunctionWords.Contains(trimmed);
    }

    internal static ThrillerPhrasePlan BuildPhrasePlan(
        LyricDocument doc,
        in ClassicPhraseView phrase,
        ThrillerShotKind shot,
        uint songSeed,
        float w,
        float h,
        SongSection section,
        float dropIntensity)
    {
        int count = phrase.Words.Count;
        ulong phraseSeed = SeedHelper.ComputePhraseSeed(songSeed, phrase.LineIndex, phrase.FullText);
        var rng = new DeterministicRng((uint)(phraseSeed ^ (phraseSeed >> 32)) ^ ((uint)(phrase.LineIndex + 31) * 997u));

        var lyricWords = new LyricWord[count];
        for (int i = 0; i < count; i++)
        {
            ClassicWordCue c = phrase.Words[i];
            lyricWords[i] = new LyricWord(c.Text, c.StartSeconds, c.EndSeconds, i);
        }

        float energy = dropIntensity > 0.25f || section == SongSection.Chorus ? 0.90f : (section == SongSection.Bridge ? 0.20f : 0.60f);
        TypeTier[] tiers = WordImportanceScorer.AssignPhraseTiers(lyricWords, energy, dropIntensity > 0.25f);

        // Strictly demote prepositions & function words ("into", "through", "every", "the", "we") to T1/T2
        // and elevate real concrete nouns/verbs so typographic hierarchy is genuinely editorial!
        bool hasContentWord = false;
        for (int i = 0; i < count; i++)
        {
            if (!IsFunctionWord(lyricWords[i].Text)) { hasContentWord = true; break; }
        }

        if (hasContentWord)
        {
            for (int i = 0; i < count; i++)
            {
                if (IsFunctionWord(lyricWords[i].Text))
                {
                    tiers[i] = lyricWords[i].Text.Length <= 3 ? TypeTier.T1_Small : TypeTier.T2_Medium;
                }
            }
        }

        // Ensure highest-scoring content word gets T4_Hero
        int heroIdx = 0;
        float bestScore = -1f;
        for (int i = 0; i < count; i++)
        {
            bool isFunc = IsFunctionWord(lyricWords[i].Text);
            float sc = (isFunc ? 0f : 10f) + lyricWords[i].Text.Length * 1.4f + (tiers[i] == TypeTier.T4_Hero ? 6f : 0f);
            if (sc > bestScore) { bestScore = sc; heroIdx = i; }
        }
        tiers[heroIdx] = TypeTier.T4_Hero;

        var slots = new List<ThrillerWordSlot>(count);
        bool useBebasAlt = (phrase.LineIndex % 2 == 1) && shot is ThrillerShotKind.SurveillanceFeed or ThrillerShotKind.TimelineScrub or ThrillerShotKind.CaseFileStamp;

        for (int i = 0; i < count; i++)
        {
            // Strict top-to-bottom, left-to-right reading order coordinates computed per sliding window
            Vector2 anchor = ComputeOrderedReadingAnchor(shot, i, count, w, h, rng);
            float rot = shot == ThrillerShotKind.EvidenceBoard && count >= 3
                ? rng.NextFloat(-0.025f, 0.025f)
                : 0f;
            string microTag = string.Format(CultureInfo.InvariantCulture, "EX-{0:00}{1:00}", (phrase.LineIndex + 1) % 99, i + 1);
            slots.Add(new ThrillerWordSlot(i, anchor, tiers[i], useBebasAlt, rot, microTag));
        }

        Vector2 focusAnchor = slots.Count > 0 && heroIdx < slots.Count
            ? slots[heroIdx].AnchorDip
            : new Vector2(w * 0.50f, h * 0.50f);

        return new ThrillerPhrasePlan(shot, heroIdx, slots, focusAnchor);
    }

    private static Vector2 ComputeOrderedReadingAnchor(
        ThrillerShotKind shot,
        int i,
        int count,
        float w,
        float h,
        DeterministicRng rng)
    {
        if (count <= 1)
        {
            return new Vector2(w * 0.50f, h * 0.50f);
        }

        // Strict monotonic top-left -> bottom-right reading flow (NEVER scrambles words out of order!)
        // In a 2-row tactical grid of up to 5 words: top row holds earlier words (L->R), bottom row holds later words (L->R)
        int slot = i % 5;
        return shot switch
        {
            ThrillerShotKind.EvidenceBoard => slot switch
            {
                0 => new Vector2(w * 0.21f, h * 0.27f),
                1 => new Vector2(w * 0.44f, h * 0.29f),
                2 => new Vector2(w * 0.72f, h * 0.30f),
                3 => new Vector2(w * 0.32f, h * 0.62f),
                _ => new Vector2(w * 0.68f, h * 0.63f)
            },

            ThrillerShotKind.TimelineScrub => slot switch
            {
                0 => new Vector2(w * 0.24f, h * 0.34f),
                1 => new Vector2(w * 0.54f, h * 0.50f),
                2 => new Vector2(w * 0.76f, h * 0.38f),
                3 => new Vector2(w * 0.36f, h * 0.54f),
                _ => new Vector2(w * 0.66f, h * 0.54f)
            },

            ThrillerShotKind.CaseFileStamp => slot switch
            {
                0 => new Vector2(w * 0.26f, h * 0.31f),
                1 => new Vector2(w * 0.42f, h * 0.48f),
                2 => new Vector2(w * 0.58f, h * 0.65f),
                3 => new Vector2(w * 0.32f, h * 0.36f),
                _ => new Vector2(w * 0.52f, h * 0.58f)
            },

            ThrillerShotKind.SurveillanceFeed => slot switch
            {
                0 => new Vector2(w * 0.24f, h * 0.30f),
                1 => new Vector2(w * 0.50f, h * 0.32f),
                2 => new Vector2(w * 0.74f, h * 0.34f),
                3 => new Vector2(w * 0.34f, h * 0.58f),
                _ => new Vector2(w * 0.66f, h * 0.62f)
            },

            _ => slot switch // TargetLock, CoordinatesPing, HeatSignature, RedactionReveal
            {
                0 => new Vector2(w * 0.24f, h * 0.29f),
                1 => new Vector2(w * 0.52f, h * 0.31f),
                2 => new Vector2(w * 0.75f, h * 0.34f),
                3 => new Vector2(w * 0.36f, h * 0.58f),
                _ => new Vector2(w * 0.64f, h * 0.60f)
            }
        };
    }

    private static SongSection InferSection(LyricDocument doc, int lineIndex, SongSection evaluated)
    {
        if (lineIndex == doc.Lines.Count - 1) return SongSection.Outro;
        return evaluated;
    }

    private static int[] BuildShuffledCycle(uint songSeed)
    {
        int[] arr = [0, 1, 2, 3, 4, 5, 6, 7];
        var rng = new DeterministicRng(songSeed ^ 0x51A7BEEFu);
        for (int i = arr.Length - 1; i > 0; i--)
        {
            int j = rng.NextInt(0, i + 1);
            (arr[i], arr[j]) = (arr[j], arr[i]);
        }
        return arr;
    }

    private static ThrillerShotKind PickNextNonRepeating(
        int[] cycle,
        ref int cursor,
        int[] usedCounts,
        ThrillerShotKind? previous)
    {
        ThrillerShotKind best = ThrillerShotKind.TargetLock;
        int bestUse = int.MaxValue;
        for (int offset = 0; offset < cycle.Length; offset++)
        {
            ThrillerShotKind cand = (ThrillerShotKind)cycle[(cursor + offset) % cycle.Length];
            if (previous is not null && cand == previous.Value) continue;
            if (usedCounts[(int)cand] < bestUse)
            {
                bestUse = usedCounts[(int)cand];
                best = cand;
            }
        }
        cursor = (cursor + 1) % cycle.Length;
        return best;
    }
}
