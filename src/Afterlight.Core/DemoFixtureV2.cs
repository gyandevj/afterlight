namespace Afterlight.Core;

/// <summary>
/// Stage 2A Demo Fixture v2: 135-second original showcase song with authored audio-metrics curve,
/// builds, Drop 1 (45.0s), Drop 2 (101.0s), >=14-word dense line, 1-word lines, >=3 repeated hooks,
/// parenthetical backing vocals, sustained words >=1.2s, place names, emoji nouns, literal emoji,
/// and a non-Latin line.
/// </summary>
public static class DemoFixtureV2
{
    public const string TrackId = "afterlight-demo-v2";
    public const double DurationSeconds = 135.0;
    public const double Drop1TimeSeconds = 45.0;
    public const double Drop2TimeSeconds = 101.0;

    public static readonly double[] CanonicalTimestamps =
    [
        4.0,   // K1 Intro
        14.0,  // K2 Early Verse 1
        26.0,  // K3 Dense Verse 1 (>=14-word line)
        38.0,  // K4 Build
        45.2,  // K5 Drop 1 impact
        52.0,  // K6 Chorus start
        66.0,  // K7 Hook repeat
        80.0,  // K8 Verse 2 (places + emoji nouns)
        95.0,  // K9 Breakdown (quiet single sustained word)
        101.2, // K10 Drop 2 impact
        110.0, // K11 Final Chorus
        130.0  // K12 Outro
    ];

    public static LyricDocument CreateDocument()
    {
        List<LyricLine> lines =
        [
            // 8..32s: Verse 1 (medium energy; includes 1-word lines and a >=14-word dense line around 26s)
            BuildEvenLine(0, SpeakerRole.Incoming, 8.2, 11.4, null, "Static", "hums", "across", "the", "silver", "glass"),
            BuildEvenLine(1, SpeakerRole.Incoming, 11.8, 15.2, null, "We", "trace", "every", "neon", "signal", "home"),
            BuildEvenLine(2, SpeakerRole.Incoming, 15.6, 17.0, null, "Wait"),
            BuildEvenLine(3, SpeakerRole.Incoming, 17.4, 21.8, null, "Footsteps", "echo", "down", "the", "quiet", "avenue", "tonight"),
            BuildEvenLine(4, SpeakerRole.Incoming, 22.2, 23.5, null, "Breathe"),
            BuildEvenLine(5, SpeakerRole.Incoming, 23.8, 31.8, null,
                "When", "the", "midnight", "skyline", "opens", "wide", "above", "the", "harbor", "we", "remember", "every", "promise", "burning", "bright"),

            // 32..44.8s: Build (rising tension into Drop 1 @ 45.0s)
            BuildEvenLine(6, SpeakerRole.Incoming, 32.2, 36.2, null, "Hold", "the", "breath", "before", "the", "thunder"),
            BuildEvenLine(7, SpeakerRole.Incoming, 36.6, 40.6, null, "Every", "shadow", "pulls", "us", "closer", "now"),
            BuildEvenLine(8, SpeakerRole.Incoming, 41.0, 44.6, null, "Higher", "until", "the", "walls", "ignite"),

            // 45.0s Drop 1 + 46..70s Chorus (>=3 hook repeats, parenthetical backing vocals, sustained word >=1.2s)
            BuildTimedLine(9, SpeakerRole.Incoming, 47.4, null,
                ("Afterlight", 45.05, 46.55), ("falls", 46.55, 47.4)),
            BuildEvenLine(10, SpeakerRole.Incoming, 47.8, 52.8, null, "Spin", "the", "horizon", "into", "gold", "tonight"),
            BuildEvenLine(11, SpeakerRole.Outgoing, 53.0, 56.0, null, "(stay", "with", "the", "light)"),
            BuildTimedLine(12, SpeakerRole.Incoming, 59.5, null,
                ("Afterlight", 56.3, 57.9), ("burns", 57.9, 58.7), ("through", 58.7, 59.5)),
            BuildEvenLine(13, SpeakerRole.Outgoing, 59.7, 63.0, null, "(never", "let", "go)"),
            BuildTimedLine(14, SpeakerRole.Incoming, 69.5, null,
                ("Afterlight", 63.5, 65.2), ("shines", 65.2, 66.8), ("forever", 66.8, 69.5)),

            // 70..90s: Verse 2 (place names, emoji nouns, literal emoji, non-Latin script)
            BuildEvenLine(15, SpeakerRole.Incoming, 70.2, 75.5,
                new LyricAttachment(AttachmentKind.LocationMap, "Shibuya Crossing, Tokyo", 35.6595, 139.7004, 81),
                "Rain", "on", "Shibuya", "Crossing", "under", "moon", "and", "fire"),
            BuildEvenLine(16, SpeakerRole.Incoming, 76.0, 81.2,
                new LyricAttachment(AttachmentKind.LocationMap, "Times Square, New York", 40.7580, -73.9855, 212),
                "Heart", "on", "the", "ocean", "road", "through", "Times", "Square"),
            BuildEvenLine(17, SpeakerRole.Outgoing, 81.6, 85.4, null, "Phone", "glows", "like", "a", "crown", "✨"),
            BuildEvenLine(18, SpeakerRole.Incoming, 85.8, 89.6, null, "夜明けの星が揺れている"),

            // 90..100s: Breakdown (near silence, single sustained word)
            BuildTimedLine(19, SpeakerRole.Incoming, 99.2, null,
                ("Silence", 92.0, 99.2)),

            // 101.0s Drop 2 + 101..125s Final Chorus
            BuildTimedLine(20, SpeakerRole.Incoming, 103.8, null,
                ("Afterlight", 101.05, 102.65), ("rising", 102.65, 103.8)),
            BuildEvenLine(21, SpeakerRole.Incoming, 104.2, 109.5, null, "Break", "every", "frame", "across", "the", "sky"),
            BuildTimedLine(22, SpeakerRole.Incoming, 114.8, null,
                ("Afterlight", 110.0, 111.8), ("echos", 111.8, 113.2), ("wild", 113.2, 114.8)),
            BuildEvenLine(23, SpeakerRole.Outgoing, 115.2, 119.0, null, "(hold", "on", "tonight)"),
            BuildEvenLine(24, SpeakerRole.Incoming, 119.4, 124.8, null, "We", "own", "the", "stars", "until", "dawn"),

            // 125..135s: Outro
            BuildEvenLine(25, SpeakerRole.Incoming, 125.5, 133.5, null, "Fade", "slowly", "into", "night")
        ];

        return new LyricDocument(
            TrackId: TrackId,
            Title: "Afterlight (Showcase)",
            Artist: "Afterlight Ensemble",
            Album: "Neon Horizons",
            DurationSeconds: DurationSeconds,
            Precision: TimingPrecision.WordVerified,
            Lines: lines);
    }

    public static AudioFrameMetrics EvaluateAudioMetrics(
        double timeSeconds,
        float dropEmphasis = 1.0f,
        double dropOffsetSeconds = 0.0)
    {
        double t = timeSeconds % DurationSeconds;
        if (t < 0.0) t += DurationSeconds;
        double td = Math.Clamp(t - dropOffsetSeconds, 0.0, DurationSeconds);
        float emphasis = Math.Clamp(dropEmphasis, 0f, 2f);

        (SongSection section, float sectionProgress) = t switch
        {
            < 8.0 => (SongSection.Intro, (float)(t / 8.0)),
            < 32.0 => (SongSection.Verse, (float)((t - 8.0) / 24.0)),
            < 45.0 => (SongSection.PreChorus, (float)((t - 32.0) / 13.0)),
            < 70.0 => (SongSection.Chorus, (float)((t - 45.0) / 25.0)),
            < 90.0 => (SongSection.Verse, (float)((t - 70.0) / 20.0)),
            < 101.0 => (SongSection.Bridge, (float)((t - 90.0) / 11.0)),
            < 125.0 => (SongSection.Chorus, (float)((t - 101.0) / 24.0)),
            _ => (SongSection.Outro, (float)((t - 125.0) / 10.0))
        };

        float baseRms = section switch
        {
            SongSection.Intro => 0.14f + 0.08f * sectionProgress,
            SongSection.Verse => 0.44f,
            SongSection.PreChorus => 0.46f + 0.36f * sectionProgress,
            SongSection.Chorus => t >= 101.0 ? 0.88f : 0.78f,
            SongSection.Bridge => 0.12f,
            _ => 0.28f * (1f - sectionProgress)
        };

        // 120 BPM beat grid (0.5s per beat)
        double beatPhase = (t * 2.0) % 1.0;
        float beat = MathF.Exp(-(float)(beatPhase * 6.5)) * (section == SongSection.Bridge || section == SongSection.Intro ? 0.20f : 0.95f);

        float buildAmount = section == SongSection.PreChorus
            ? MathF.Pow(Math.Clamp((float)((t - 32.0) / 12.8), 0f, 1f), 1.3f)
            : (t >= 98.0 && t < 101.0 ? (float)((t - 98.0) / 3.0) * 0.65f : 0f);

        float drop1 = EvaluateDropPulse(td - Drop1TimeSeconds);
        float drop2 = EvaluateDropPulse(td - Drop2TimeSeconds);
        float dropIntensity = Math.Clamp(MathF.Max(drop1, drop2) * emphasis, 0f, 1f);
        bool isDropActive = dropIntensity > 0.12f;

        float bass = Math.Clamp(baseRms * 0.72f + beat * 0.35f + dropIntensity * 0.45f, 0f, 1f);
        float mid = Math.Clamp(baseRms * 0.80f + 0.10f * MathF.Sin((float)t * 3.1f), 0f, 1f);
        float high = Math.Clamp(baseRms * 0.55f + buildAmount * 0.45f + dropIntensity * 0.25f, 0f, 1f);
        float env = Math.Clamp(baseRms * 0.75f + beat * 0.25f + dropIntensity * 0.25f, 0f, 1f);
        float trans = Math.Clamp(MathF.Max(beat * 0.75f, dropIntensity), 0f, 1f);

        return new AudioFrameMetrics(
            Bass: bass,
            Mid: mid,
            High: high,
            Rms: Math.Clamp(baseRms + dropIntensity * 0.15f, 0f, 1f),
            Beat: beat,
            BuildAmount: buildAmount,
            DropIntensity: dropIntensity,
            IsDropActive: isDropActive,
            Section: section,
            SectionProgress: Math.Clamp(sectionProgress, 0f, 1f),
            Envelope: env,
            Transient: trans);
    }

    private static float EvaluateDropPulse(double dt)
    {
        if (dt < 0.0 || dt > 1.8)
        {
            return 0f;
        }

        // Fast ~30ms attack, ~500ms exponential release
        float attack = dt < 0.03 ? (float)(dt / 0.03) : 1f;
        float release = MathF.Exp(-(float)Math.Max(0.0, dt - 0.03) / 0.42f);
        return Math.Clamp(attack * release, 0f, 1f);
    }

    private static LyricLine BuildEvenLine(
        int index,
        SpeakerRole speaker,
        double startSec,
        double endSec,
        LyricAttachment? attachment,
        params string[] texts)
    {
        double dur = Math.Max(0.2, endSec - startSec);
        double step = dur / Math.Max(1, texts.Length);
        var words = new LyricWord[texts.Length];
        for (int i = 0; i < texts.Length; i++)
        {
            double w0 = startSec + i * step;
            double w1 = (i == texts.Length - 1) ? endSec : startSec + (i + 1) * step;
            words[i] = new LyricWord(texts[i], w0, w1, i);
        }

        return new LyricLine(index, string.Join(" ", texts), startSec, endSec, words, speaker, attachment);
    }

    private static LyricLine BuildTimedLine(
        int index,
        SpeakerRole speaker,
        double lineEndSec,
        LyricAttachment? attachment,
        params (string Text, double Start, double End)[] specs)
    {
        var words = new LyricWord[specs.Length];
        for (int i = 0; i < specs.Length; i++)
        {
            words[i] = new LyricWord(specs[i].Text, specs[i].Start, specs[i].End, i);
        }

        return new LyricLine(
            index,
            string.Join(" ", specs.Select(static s => s.Text)),
            specs[0].Start,
            lineEndSec,
            words,
            speaker,
            attachment);
    }
}
