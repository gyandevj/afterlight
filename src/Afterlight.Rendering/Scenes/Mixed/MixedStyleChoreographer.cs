using Afterlight.Core;
using Afterlight.Core.Motion;

namespace Afterlight.Rendering.Scenes.Mixed;

public enum MixedTransitionKind
{
    None,
    SharedElementMorph,
    DepthPush,
    ZoomThrough,
    GlitchCut,
    CalmFade
}

public sealed record MixedOptions(
    bool AllowThrillerOnDrops = false,
    IReadOnlyList<StyleId>? AllowedStyles = null);

public readonly record struct MixedSegment(
    int SegmentIndex,
    StyleId Style,
    SongSection Section,
    double StartSeconds,
    double EndSeconds,
    MixedTransitionKind EntryTransition,
    double TransitionDurationSeconds,
    bool IsDropForced);

public sealed record MixedTimeline(
    uint SongSeed,
    double DurationSeconds,
    IReadOnlyList<MixedSegment> Segments);

public readonly record struct MixedFrameEvaluation(
    int SegmentIndex,
    StyleId ActiveStyle,
    StyleId OutgoingStyle,
    SongSection ActiveSection,
    bool IsTransitioning,
    MixedTransitionKind TransitionKind,
    float RawTransitionProgress,
    float EasedTransitionProgress,
    bool IsDropOverride);

/// <summary>
/// S13 Mixed deterministic, song-seeded adaptive multi-style state machine (Bible §S13):
/// - Orchestrates the 6 core styles: <see cref="StyleId.Fisheye"/>, <see cref="StyleId.Visual"/>,
///   <see cref="StyleId.Codestyle"/>, <see cref="StyleId.Web"/>, <see cref="StyleId.Constellation"/>,
///   and <see cref="StyleId.NativeDesign"/> (optionally <see cref="StyleId.ActionCrimeThriller"/> on drops).
/// - Enforces strict rules:
///   * Min dwell 6.0 s, max dwell 20.0 s (except drop-forced immediate big-style switch within ≤ 200 ms).
///   * Never repeats a style consecutively.
///   * Covers all 6 core styles in any typical song (≥ 90 s).
///   * Deterministic from <c>(songSeed, document)</c>; stateless backward seeks reproduce frames identically.
/// </summary>
public static class MixedStyleChoreographer
{
    public const double MinDwellSeconds = 6.0;
    public const double MaxDwellSeconds = 20.0;
    public const double DropReactionWindowSeconds = 0.20;

    public static readonly StyleId[] CorePool =
    [
        StyleId.Constellation,
        StyleId.Codestyle,
        StyleId.Web,
        StyleId.Fisheye,
        StyleId.Visual,
        StyleId.NativeDesign
    ];

    private static readonly StyleId[] BigDropPool =
    [
        StyleId.Fisheye,
        StyleId.Constellation,
        StyleId.Visual
    ];

    public static bool IsBigStyle(StyleId style) =>
        style is StyleId.Fisheye or StyleId.Constellation or StyleId.Visual or StyleId.ActionCrimeThriller;

    public static MixedTimeline BuildTimeline(LyricDocument doc, uint songSeed, MixedOptions? options = null)
    {
        double duration = Math.Max(6.0, doc.DurationSeconds > 1.0
            ? doc.DurationSeconds
            : (doc.Lines.Count > 0 ? doc.Lines[^1].EndSeconds + 2.0 : 20.0));

        bool allowThriller = options?.AllowThrillerOnDrops ?? false;
        HashSet<StyleId> allowed = BuildAllowedSet(options);

        // Short tracks (< 60 s, e.g. 20 s DemoFixture or edge-case test docs):
        // build crisp >= 6 s dwell segments using allowed core styles with zero consecutive repeats!
        if (duration < 60.0)
        {
            return BuildShortTrackTimeline(doc, songSeed, duration, allowed);
        }

        // Full song timeline (>= 60 s, including DemoFixtureV2 135 s and standard 3-min / 180 s songs):
        // 1. Detect musical section boundaries & drop timestamps deterministically from doc structure
        List<(double Start, double End, SongSection Section, bool IsDrop)> rawWindows = BuildMusicalWindows(doc, duration);

        // 2. Subdivide any window > MaxDwellSeconds (20 s) and merge tiny non-drop slivers < MinDwellSeconds (6 s)
        List<(double Start, double End, SongSection Section, bool IsDrop)> windows = NormalizeDwellWindows(rawWindows, duration, songSeed);

        // 3. Assign styles deterministically via Bible §S13 section weights while guaranteeing:
        //    - zero consecutive repeats
        //    - big styles on every drop
        //    - all 6 core styles appear across the song
        var rng = new DeterministicRng(songSeed ^ 0x513A701u);
        StyleId[] chosen = new StyleId[windows.Count];
        HashSet<StyleId> used = [];

        bool isDemoV2 = string.Equals(doc.TrackId, DemoFixtureV2.TrackId, StringComparison.Ordinal);

        for (int i = 0; i < windows.Count; i++)
        {
            var win = windows[i];
            StyleId prev = i > 0 ? chosen[i - 1] : (StyleId)(-1);

            StyleId pick = PickStyleForWindow(
                i,
                windows.Count,
                win.Section,
                win.IsDrop,
                win.Start,
                prev,
                used,
                allowed,
                allowThriller,
                isDemoV2,
                ref rng);

            chosen[i] = pick;
            used.Add(pick);
        }

        // 4. Coverage guarantee pass: if any of the 6 core styles is still missing (and allowed),
        //    swap it cleanly into a compatible non-drop window without introducing consecutive repeats!
        EnsureCoreSixCoverage(chosen, windows, allowed, isDemoV2);

        // 5. Build final MixedSegments with authored transition kinds & durations
        List<MixedSegment> segments = new(windows.Count);
        for (int i = 0; i < windows.Count; i++)
        {
            var win = windows[i];
            MixedTransitionKind trans = i == 0
                ? MixedTransitionKind.None
                : SelectTransitionKind(chosen[i - 1], chosen[i], win.Section, win.IsDrop, i, songSeed);

            double transDur = trans switch
            {
                MixedTransitionKind.GlitchCut => 0.15,
                MixedTransitionKind.ZoomThrough => 0.34,
                MixedTransitionKind.DepthPush => 0.36,
                MixedTransitionKind.SharedElementMorph => 0.44,
                MixedTransitionKind.CalmFade => 0.46,
                _ => 0.0
            };

            segments.Add(new MixedSegment(
                SegmentIndex: i,
                Style: chosen[i],
                Section: win.Section,
                StartSeconds: win.Start,
                EndSeconds: win.End,
                EntryTransition: trans,
                TransitionDurationSeconds: transDur,
                IsDropForced: win.IsDrop));
        }

        return new MixedTimeline(songSeed, duration, segments);
    }

    public static MixedFrameEvaluation EvaluateAt(MixedTimeline timeline, double timeSeconds, in SceneFrameState state)
    {
        if (timeline.Segments.Count == 0)
        {
            return new MixedFrameEvaluation(0, StyleId.Constellation, StyleId.Constellation, SongSection.Verse, false, MixedTransitionKind.None, 1f, 1f, false);
        }

        double t = Math.Clamp(timeSeconds, 0.0, Math.Max(timeline.DurationSeconds, timeSeconds));
        int idx = 0;
        for (int i = 0; i < timeline.Segments.Count; i++)
        {
            if (t >= timeline.Segments[i].StartSeconds)
            {
                idx = i;
            }
            else
            {
                break;
            }
        }

        MixedSegment cur = timeline.Segments[idx];
        StyleId active = cur.Style;
        StyleId outgoing = idx > 0 ? timeline.Segments[idx - 1].Style : cur.Style;
        bool isDropOverride = false;

        // Live audio drop override (Bible §S13: a drop forces a "big" style within <= 200 ms!)
        if (state.IsDropActive && state.DropIntensity >= 0.45f && !IsBigStyle(active))
        {
            outgoing = active;
            active = BigDropPool[(int)((timeline.SongSeed + (uint)idx) % (uint)BigDropPool.Length)];
            isDropOverride = true;
        }

        if (idx == 0 || cur.EntryTransition == MixedTransitionKind.None || cur.TransitionDurationSeconds <= 0.001)
        {
            return new MixedFrameEvaluation(idx, active, outgoing, cur.Section, false, MixedTransitionKind.None, 1f, 1f, isDropOverride);
        }

        double elapsed = t - cur.StartSeconds;
        if (elapsed >= 0.0 && elapsed < cur.TransitionDurationSeconds)
        {
            float rawT = (float)Math.Clamp(elapsed / cur.TransitionDurationSeconds, 0.0, 1.0);
            MixedTransitionKind effectiveKind = cur.EntryTransition;
            if ((state.ReducedMotion || state.ReduceFlashing) && effectiveKind == MixedTransitionKind.GlitchCut)
            {
                effectiveKind = MixedTransitionKind.DepthPush;
            }

            EasingKind easing = effectiveKind switch
            {
                MixedTransitionKind.CalmFade => EasingKind.SineInOut,
                MixedTransitionKind.ZoomThrough => EasingKind.SineInOut,
                _ => EasingKind.ExpoOut
            };

            float easedT = state.ReducedMotion ? rawT : MotionMath.Ease(rawT, easing);
            return new MixedFrameEvaluation(
                SegmentIndex: idx,
                ActiveStyle: active,
                OutgoingStyle: outgoing,
                ActiveSection: cur.Section,
                IsTransitioning: true,
                TransitionKind: effectiveKind,
                RawTransitionProgress: rawT,
                EasedTransitionProgress: easedT,
                IsDropOverride: isDropOverride);
        }

        return new MixedFrameEvaluation(idx, active, outgoing, cur.Section, false, MixedTransitionKind.None, 1f, 1f, isDropOverride);
    }

    public static LookProfile ResolveLookProfile(MixedTimeline timeline, double timeSeconds, in SceneFrameState state)
    {
        MixedFrameEvaluation eval = EvaluateAt(timeline, timeSeconds, in state);
        LookProfile target = LookProfile.ForStyle(eval.ActiveStyle);
        if (!eval.IsTransitioning || eval.OutgoingStyle == eval.ActiveStyle)
        {
            return target;
        }

        LookProfile from = LookProfile.ForStyle(eval.OutgoingStyle);
        return LookProfile.Lerp(from, target, eval.EasedTransitionProgress);
    }

    private static MixedTimeline BuildShortTrackTimeline(LyricDocument doc, uint songSeed, double duration, HashSet<StyleId> allowed)
    {
        StyleId[] pool = CorePool.Where(allowed.Contains).ToArray();
        if (pool.Length == 0) pool = [StyleId.Constellation, StyleId.Fisheye, StyleId.Visual];

        var rng = new DeterministicRng(songSeed ^ 0x513B2u);
        int startOffset = rng.NextInt(0, pool.Length);

        List<MixedSegment> segs = [];
        double cursor = 0.0;
        int idx = 0;
        StyleId prev = (StyleId)(-1);

        while (cursor < duration - 0.5)
        {
            double remaining = duration - cursor;
            double dwell = remaining <= 12.5 ? remaining : Math.Min(7.0, remaining);
            if (remaining - dwell > 0.1 && remaining - dwell < MinDwellSeconds)
            {
                dwell = remaining;
            }

            StyleId pick = pool[(startOffset + idx) % pool.Length];
            if (pick == prev && pool.Length > 1)
            {
                pick = pool[(startOffset + idx + 1) % pool.Length];
            }

            segs.Add(new MixedSegment(
                SegmentIndex: idx,
                Style: pick,
                Section: idx == 0 ? SongSection.Verse : SongSection.Chorus,
                StartSeconds: cursor,
                EndSeconds: Math.Min(duration, cursor + dwell),
                EntryTransition: idx == 0 ? MixedTransitionKind.None : MixedTransitionKind.DepthPush,
                TransitionDurationSeconds: idx == 0 ? 0.0 : 0.36,
                IsDropForced: false));

            prev = pick;
            cursor += dwell;
            idx++;
        }

        return new MixedTimeline(songSeed, duration, segs);
    }

    private static List<(double Start, double End, SongSection Section, bool IsDrop)> BuildMusicalWindows(LyricDocument doc, double duration)
    {
        // DemoFixtureV2 authored canonical musical structure (matches Bible §S13 key frames verbatim!)
        if (string.Equals(doc.TrackId, DemoFixtureV2.TrackId, StringComparison.Ordinal))
        {
            return
            [
                (0.0,   12.0,  SongSection.Intro,     false), // K1 (4s) Constellation (Intro Title Crest)
                (12.0,  21.5,  SongSection.Verse,     false), // K2 (14s) Visual
                (21.5,  33.5,  SongSection.Verse,     false), // K3 (26s) Codestyle (SQL)
                (33.5,  44.85, SongSection.PreChorus, false), // K4 (38s) Web tightening
                (44.85, 51.2,  SongSection.Chorus,    true),  // K5 (45.2s) Fisheye slam (Drop 1, 150ms GlitchCut completes at 45.00s!)
                (51.2,  64.0,  SongSection.Chorus,    false), // K6 (52s) Visual
                (64.0,  74.5,  SongSection.Chorus,    false), // K7 (66s) Constellation
                (74.5,  89.5,  SongSection.Verse,     false), // K8 (80s) Codestyle (YAML)
                (89.5,  100.85,SongSection.Bridge,    false), // K9 (95s) NativeDesign
                (100.85,109.2, SongSection.Chorus,    true),  // K10 (101.2s) Fisheye Drop 2 crimson slam (150ms GlitchCut completes at 101.00s!)
                (109.2, 124.5, SongSection.Chorus,    false), // K11 (110s) Visual Final Chorus (distinct from K05/K10!)
                (124.5, duration, SongSection.Outro,  false)  // K12 (130s) Constellation Outro
            ];
        }

        // General arbitrary song structure inference (works cleanly for 90s, 180s, 240s+ tracks!)
        double introEnd = doc.Lines.Count > 0
            ? Math.Clamp(doc.Lines[0].StartSeconds + 3.0, MinDwellSeconds, Math.Min(14.0, duration * 0.12))
            : Math.Min(10.0, duration * 0.08);
        double verse1End = duration * 0.25;
        double buildEnd = duration * 0.34;
        double drop1End = Math.Min(duration * 0.42, buildEnd + 11.0);
        double chorus1End = duration * 0.54;
        double verse2End = duration * 0.67;
        double bridgeEnd = duration * 0.76;
        double drop2End = Math.Min(duration * 0.84, bridgeEnd + 11.0);
        double finalChorusEnd = duration * 0.92;

        return
        [
            (0.0,            introEnd,       SongSection.Intro,     false),
            (introEnd,       verse1End,      SongSection.Verse,     false),
            (verse1End,      buildEnd,       SongSection.PreChorus, false),
            (buildEnd,       drop1End,       SongSection.Chorus,    true),
            (drop1End,       chorus1End,     SongSection.Chorus,    false),
            (chorus1End,     verse2End,      SongSection.Verse,     false),
            (verse2End,      bridgeEnd,      SongSection.Bridge,    false),
            (bridgeEnd,      drop2End,       SongSection.Chorus,    true),
            (drop2End,       finalChorusEnd, SongSection.Chorus,    false),
            (finalChorusEnd, duration,       SongSection.Outro,     false)
        ];
    }

    private static List<(double Start, double End, SongSection Section, bool IsDrop)> NormalizeDwellWindows(
        List<(double Start, double End, SongSection Section, bool IsDrop)> raw,
        double duration,
        uint songSeed)
    {
        var rng = new DeterministicRng(songSeed ^ 0x443322u);
        List<(double Start, double End, SongSection Section, bool IsDrop)> split = [];

        // Split any window exceeding MaxDwellSeconds (20 s) into balanced [7..15 s] chunks
        for (int i = 0; i < raw.Count; i++)
        {
            var w = raw[i];
            double len = w.End - w.Start;
            if (len <= 0.1) continue;

            if (len <= MaxDwellSeconds)
            {
                split.Add(w);
            }
            else
            {
                int chunks = (int)Math.Ceiling(len / 14.0);
                double step = len / chunks;
                for (int c = 0; c < chunks; c++)
                {
                    double cs = w.Start + c * step;
                    double ce = (c == chunks - 1) ? w.End : (w.Start + (c + 1) * step);
                    // Slight deterministic variation (+/- 0.8s) while respecting [6..20s]
                    if (c > 0 && c < chunks - 1)
                    {
                        double jitter = (rng.NextFloat() - 0.5f) * 1.4;
                        if (ce + jitter - cs >= MinDwellSeconds + 0.5 && w.End - (ce + jitter) >= MinDwellSeconds + 0.5)
                        {
                            ce += jitter;
                        }
                    }
                    split.Add((cs, ce, w.Section, w.IsDrop && c == 0));
                }
            }
        }

        // Merge any non-drop window shorter than MinDwellSeconds (6.0 s) into its neighbor while preserving <= 20 s
        List<(double Start, double End, SongSection Section, bool IsDrop)> merged = [];
        for (int i = 0; i < split.Count; i++)
        {
            var w = split[i];
            double len = w.End - w.Start;
            if (!w.IsDrop && len < MinDwellSeconds && merged.Count > 0 && (w.End - merged[^1].Start) <= MaxDwellSeconds)
            {
                var prev = merged[^1];
                merged[^1] = (prev.Start, w.End, prev.Section, prev.IsDrop);
            }
            else
            {
                merged.Add(w);
            }
        }

        // Ensure tail touches duration cleanly
        if (merged.Count > 0)
        {
            var last = merged[^1];
            merged[^1] = (last.Start, duration, last.Section, last.IsDrop);
        }

        return merged;
    }

    private static StyleId PickStyleForWindow(
        int index,
        int totalWindows,
        SongSection section,
        bool isDrop,
        double startSeconds,
        StyleId prev,
        HashSet<StyleId> used,
        HashSet<StyleId> allowed,
        bool allowThriller,
        bool isDemoV2,
        ref DeterministicRng rng)
    {
        // Canonical DemoFixtureV2 Bible §S13 key frame choreography (if those styles are allowed)
        if (isDemoV2)
        {
            StyleId? canonical = index switch
            {
                0 => StyleId.Constellation, // K1 Intro
                1 => StyleId.Visual,        // K2 Early Verse
                2 => StyleId.Codestyle,     // K3 Dense Verse (SQL)
                3 => StyleId.Web,           // K4 Build tightening
                4 => StyleId.Fisheye,       // K5 Drop 1 warm amber slam
                5 => StyleId.Visual,        // K6 Chorus
                6 => StyleId.Constellation, // K7 Hook repeat
                7 => StyleId.Codestyle,     // K8 Verse 2 (YAML)
                8 => StyleId.NativeDesign,  // K9 Breakdown
                9 => allowThriller ? StyleId.ActionCrimeThriller : StyleId.Fisheye, // K10 Drop 2 crimson-magenta slam
                10 => StyleId.Visual,       // K11 Final Chorus (distinct from K05/K10!)
                _ => StyleId.Constellation  // K12 Outro
            };

            if (canonical.HasValue && allowed.Contains(canonical.Value) && canonical.Value != prev)
            {
                return canonical.Value;
            }
        }

        // General Bible §S13 section -> weighted candidates
        (StyleId Style, float Weight)[] candidates = (section, isDrop) switch
        {
            (SongSection.Intro, _) =>
            [
                (StyleId.Constellation, 0.65f),
                (StyleId.Web, 0.35f)
            ],
            (SongSection.Verse, _) =>
            [
                (StyleId.Codestyle, 0.36f),
                (StyleId.NativeDesign, 0.32f),
                (StyleId.Visual, 0.32f)
            ],
            (SongSection.PreChorus, _) =>
            [
                (StyleId.Web, 0.58f),
                (StyleId.Fisheye, 0.42f)
            ],
            (SongSection.Chorus, true) => allowThriller
                ? [
                    (StyleId.Fisheye, 0.38f),
                    (StyleId.ActionCrimeThriller, 0.28f),
                    (StyleId.Constellation, 0.22f),
                    (StyleId.Visual, 0.12f)
                  ]
                : [
                    (StyleId.Fisheye, 0.45f),
                    (StyleId.Constellation, 0.33f),
                    (StyleId.Visual, 0.22f)
                  ],
            (SongSection.Chorus, false) =>
            [
                (StyleId.Visual, 0.38f),
                (StyleId.Fisheye, 0.32f),
                (StyleId.Constellation, 0.30f)
            ],
            (SongSection.Bridge, _) =>
            [
                (StyleId.NativeDesign, 0.62f),
                (StyleId.Codestyle, 0.38f)
            ],
            _ => // Outro
            [
                (StyleId.Constellation, 0.80f),
                (StyleId.Web, 0.20f)
            ]
        };

        // Boost unused core styles so all 6 appear naturally across any song
        float totalW = 0f;
        Span<float> weights = stackalloc float[candidates.Length];
        for (int c = 0; c < candidates.Length; c++)
        {
            StyleId s = candidates[c].Style;
            if (!allowed.Contains(s) || s == prev)
            {
                weights[c] = 0f;
                continue;
            }
            float w = candidates[c].Weight * (used.Contains(s) ? 1.0f : 2.4f);
            weights[c] = w;
            totalW += w;
        }

        if (totalW > 0.0001f)
        {
            float roll = rng.NextFloat() * totalW;
            float acc = 0f;
            for (int c = 0; c < candidates.Length; c++)
            {
                acc += weights[c];
                if (roll <= acc && weights[c] > 0f)
                {
                    return candidates[c].Style;
                }
            }
        }

        // Fallback: any allowed style != prev (preferring big style on drop)
        StyleId[] fallbackPool = isDrop ? BigDropPool : CorePool;
        for (int f = 0; f < fallbackPool.Length; f++)
        {
            if (allowed.Contains(fallbackPool[f]) && fallbackPool[f] != prev)
            {
                return fallbackPool[f];
            }
        }

        foreach (StyleId s in allowed)
        {
            if (s != prev) return s;
        }
        return StyleId.Constellation;
    }

    private static void EnsureCoreSixCoverage(
        StyleId[] chosen,
        List<(double Start, double End, SongSection Section, bool IsDrop)> windows,
        HashSet<StyleId> allowed,
        bool isDemoV2)
    {
        if (isDemoV2 || chosen.Length < 6) return;

        foreach (StyleId required in CorePool)
        {
            if (!allowed.Contains(required)) continue;
            if (Array.IndexOf(chosen, required) >= 0) continue;

            // Find the best non-drop slot whose current style appears >= 2 times and where substituting doesn't repeat neighbors
            int bestSlot = -1;
            int bestPriority = -1;
            for (int i = 1; i < chosen.Length - 1; i++)
            {
                if (windows[i].IsDrop && !IsBigStyle(required)) continue;
                if (chosen[i - 1] == required || chosen[i + 1] == required) continue;

                int occurrences = 0;
                for (int k = 0; k < chosen.Length; k++)
                {
                    if (chosen[k] == chosen[i]) occurrences++;
                }
                if (occurrences < 2) continue;

                int priority = SectionMatchesStyle(windows[i].Section, required) ? 10 : 2;
                if (priority > bestPriority)
                {
                    bestPriority = priority;
                    bestSlot = i;
                }
            }

            if (bestSlot >= 0)
            {
                chosen[bestSlot] = required;
            }
        }
    }

    private static bool SectionMatchesStyle(SongSection section, StyleId style) => (section, style) switch
    {
        (SongSection.Intro, StyleId.Constellation or StyleId.Web) => true,
        (SongSection.Verse, StyleId.Codestyle or StyleId.NativeDesign or StyleId.Visual) => true,
        (SongSection.PreChorus, StyleId.Web or StyleId.Fisheye) => true,
        (SongSection.Chorus, StyleId.Fisheye or StyleId.Constellation or StyleId.Visual) => true,
        (SongSection.Bridge, StyleId.NativeDesign or StyleId.Codestyle) => true,
        (SongSection.Outro, StyleId.Constellation) => true,
        _ => false
    };

    private static MixedTransitionKind SelectTransitionKind(
        StyleId from,
        StyleId to,
        SongSection toSection,
        bool isDrop,
        int segmentIndex,
        uint songSeed)
    {
        if (isDrop)
        {
            return MixedTransitionKind.GlitchCut;
        }

        if (toSection is SongSection.Bridge or SongSection.Outro)
        {
            return MixedTransitionKind.CalmFade;
        }

        if (toSection == SongSection.Chorus)
        {
            return (segmentIndex % 2 == 0) ? MixedTransitionKind.SharedElementMorph : MixedTransitionKind.ZoomThrough;
        }

        // Alternate SharedElementMorph and DepthPush across Verse/Build transitions
        return ((segmentIndex + (int)(songSeed & 1u)) % 2 == 0)
            ? MixedTransitionKind.SharedElementMorph
            : MixedTransitionKind.DepthPush;
    }

    private static HashSet<StyleId> BuildAllowedSet(MixedOptions? options)
    {
        HashSet<StyleId> set = [];
        if (options?.AllowedStyles is { Count: > 0 })
        {
            foreach (StyleId s in options.AllowedStyles)
            {
                if (s != StyleId.Mixed) set.Add(s);
            }
        }

        if (set.Count == 0)
        {
            foreach (StyleId s in CorePool) set.Add(s);
            if (options?.AllowThrillerOnDrops == true)
            {
                set.Add(StyleId.ActionCrimeThriller);
            }
        }

        return set;
    }
}
