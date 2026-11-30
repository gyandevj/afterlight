using System.Buffers.Binary;

namespace Afterlight.Core;

/// <summary>
/// Original offline 20.0-second art-direction demo sequence, Constellation visual-calibration fixture,
/// deterministic audio-reactive envelope curves, and procedural 44.1kHz stereo WAV generator.
/// Contains 100% original text and audio with zero commercial or third-party assets.
/// </summary>
public static class DemoFixture
{
    public const string DemoTrackId = "afterlight-demo-01";
    public const string CalibrationTrackId = "afterlight-calibration-constellation";
    public const double DemoDurationSeconds = 20.0;
    public const uint DefaultDeterministicSeed = 0xAF7E2026u;

    /// <summary>
    /// Normalized anchor coordinates from Afterlight_Windows_Build_Prompt.md lines 66-67
    /// matching the 8-word Constellation calibration reference composition:
    /// 7 small anchors tracing an irregular path on the right with a narrow crossing,
    /// followed by a long horizontal segment to the active left-hand star at (0.23, 0.35).
    /// </summary>
    public static IReadOnlyList<(float X, float Y)> ConstellationCalibrationAnchors { get; } =
    [
        (0.33f, 0.58f), // 0: "as"
        (0.45f, 0.43f), // 1: "we"
        (0.44f, 0.66f), // 2: "kept"
        (0.68f, 0.63f), // 3: "far"
        (0.82f, 0.40f), // 4: "north"
        (0.80f, 0.60f), // 5: "of"
        (0.68f, 0.41f), // 6: "the" (crosses 3->4 segment cleanly!)
        (0.23f, 0.35f), // 7: "coast" (active left-hand star; large word centered near (0.23, 0.49))
    ];

    public static (float X, float Y) ConstellationCalibrationHeroLabelCenter => (0.23f, 0.49f);

    /// <summary>
    /// Authored 20.0-second reproducible art-direction demo:
    /// - 0.0..1.2s: near-black with selective ember patch along bottom edge
    /// - 1.2..6.8s: "We fold the midnight into paper moons" (distant left-hand "moons" active at t=5.9s)
    /// - 6.8..8.0s: vocal gap (previous phrase dims, edge stays alive)
    /// - 8.0..12.5s: "Meet me where the street bends" + LocationMap attachment ("Telegraph Hill, San Francisco")
    /// - 12.5..16.0s: Outgoing reply "I saved you a window seat"
    /// - 16.0..20.0s: Incoming reply "Leave the little light on" fading gently to loop
    /// </summary>
    public static LyricDocument CreateDemoDocument()
    {
        LyricLine line0 = BuildLine(
            index: 0,
            speaker: SpeakerRole.Incoming,
            attachment: null,
            lineEndSeconds: 6.80,
            words:
            [
                ("We", 1.20, 1.85),
                ("fold", 1.85, 2.55),
                ("the", 2.55, 3.10),
                ("midnight", 3.10, 3.95),
                ("into", 3.95, 4.65),
                ("paper", 4.65, 5.45),
                ("moons", 5.45, 6.80)
            ]);

        LyricLine line1 = BuildLine(
            index: 1,
            speaker: SpeakerRole.Incoming,
            attachment: new LyricAttachment(
                Kind: AttachmentKind.LocationMap,
                PlaceCaption: "Telegraph Hill, San Francisco",
                Latitude: 37.8024,
                Longitude: -122.4058,
                RouteSeed: 415),
            lineEndSeconds: 12.50,
            words:
            [
                ("Meet", 8.00, 8.50),
                ("me", 8.50, 8.95),
                ("where", 8.95, 9.45),
                ("the", 9.45, 9.85),
                ("street", 9.85, 10.45),
                ("bends", 10.45, 12.50)
            ]);

        LyricLine line2 = BuildLine(
            index: 2,
            speaker: SpeakerRole.Outgoing,
            attachment: null,
            lineEndSeconds: 16.00,
            words:
            [
                ("I", 12.50, 12.90),
                ("saved", 12.90, 13.40),
                ("you", 13.40, 13.80),
                ("a", 13.80, 14.10),
                ("window", 14.10, 14.60),
                ("seat", 14.60, 16.00)
            ]);

        LyricLine line3 = BuildLine(
            index: 3,
            speaker: SpeakerRole.Incoming,
            attachment: null,
            lineEndSeconds: 19.70,
            words:
            [
                ("Leave", 16.00, 16.55),
                ("the", 16.55, 16.95),
                ("little", 16.95, 17.45),
                ("light", 17.45, 17.95),
                ("on", 17.95, 19.70)
            ]);

        return new LyricDocument(
            TrackId: DemoTrackId,
            Title: "Paper Moons",
            Artist: "Afterlight Ensemble",
            Album: "Midnight Ember",
            DurationSeconds: DemoDurationSeconds,
            Precision: TimingPrecision.WordVerified,
            Lines: [line0, line1, line2, line3]);
    }

    /// <summary>
    /// Visual-calibration fixture for Constellation matching the 8-anchor layout in lines 66-67
    /// using original words with matching syllable/character weights. At t >= 5.6s (e.g. t = 6.3s),
    /// all 7 right/center anchors are small annotations and "coast" is the active left-hand hero word.
    /// </summary>
    public static LyricDocument CreateCalibrationDocument()
    {
        LyricLine line = BuildLine(
            index: 0,
            speaker: SpeakerRole.Default,
            attachment: null,
            lineEndSeconds: 8.00,
            words:
            [
                ("as", 0.60, 1.25),
                ("we", 1.25, 1.90),
                ("kept", 1.90, 2.65),
                ("far", 2.65, 3.35),
                ("north", 3.35, 4.15),
                ("of", 4.15, 4.80),
                ("the", 4.80, 5.45),
                ("coast", 5.45, 8.00)
            ]);

        return new LyricDocument(
            TrackId: CalibrationTrackId,
            Title: "North of the Coast (Calibration)",
            Artist: "Afterlight Calibration",
            Album: "Calibration Suite",
            DurationSeconds: 8.50,
            Precision: TimingPrecision.WordVerified,
            Lines: [line]);
    }

    /// <summary>
    /// Deterministic smooth audio envelope [0..1] synchronized to the procedural 20s demo audio track.
    /// </summary>
    public static (float Envelope, float Transient) EvaluateDemoAudioMetrics(double timeSeconds)
    {
        double t = timeSeconds % DemoDurationSeconds;
        if (t < 0.0)
        {
            t += DemoDurationSeconds;
        }

        // Phrase cue strikes matching the generated ambient chord strikes
        ReadOnlySpan<double> cueTimes = [0.35, 1.20, 3.10, 5.45, 8.00, 10.45, 12.50, 14.60, 16.00, 17.95];
        float transient = 0f;
        foreach (double cue in cueTimes)
        {
            double dt = t - cue;
            if (dt >= 0.0 && dt < 0.85)
            {
                float attack = (float)Math.Min(1.0, dt / 0.045);
                float decay = (float)Math.Exp(-dt * 4.8);
                transient = Math.Max(transient, attack * decay);
            }
        }

        // Underlying warm pad swell with gentle fade at loop boundaries
        float loopFade = 1f;
        if (t < 0.8)
        {
            loopFade = (float)(t / 0.8);
        }
        else if (t > 19.0)
        {
            loopFade = (float)Math.Clamp((20.0 - t) / 1.0, 0.0, 1.0);
        }

        float pad = 0.24f + 0.16f * (float)(0.5 + 0.5 * Math.Sin(t * Math.PI * 0.35));
        float envelope = Math.Clamp((pad + transient * 0.52f) * loopFade, 0f, 1f);
        return (envelope, Math.Clamp(transient * loopFade, 0f, 1f));
    }

    /// <summary>
    /// Generates an original 20.0-second 44.1 kHz 16-bit stereo WAV ambient pad + soft bell cues
    /// so offline playback and live testing require zero bundled binary audio assets or network calls.
    /// </summary>
    public static byte[] GenerateProceduralDemoWavBytes(int sampleRate = 44100)
    {
        const int channels = 2;
        const int bitsPerSample = 16;
        int totalFrames = (int)(DemoDurationSeconds * sampleRate);
        int bytesPerFrame = channels * (bitsPerSample / 8);
        int dataSize = totalFrames * bytesPerFrame;

        byte[] wav = new byte[44 + dataSize];
        Span<byte> header = wav.AsSpan(0, 44);

        // RIFF WAVE header
        "RIFF"u8.CopyTo(header[..4]);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(4, 4), 36 + dataSize);
        "WAVE"u8.CopyTo(header.Slice(8, 4));
        "fmt "u8.CopyTo(header.Slice(12, 4));
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(16, 4), 16);
        BinaryPrimitives.WriteInt16LittleEndian(header.Slice(20, 2), 1); // PCM
        BinaryPrimitives.WriteInt16LittleEndian(header.Slice(22, 2), channels);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(24, 4), sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(28, 4), sampleRate * bytesPerFrame);
        BinaryPrimitives.WriteInt16LittleEndian(header.Slice(32, 2), (short)bytesPerFrame);
        BinaryPrimitives.WriteInt16LittleEndian(header.Slice(34, 2), bitsPerSample);
        "data"u8.CopyTo(header.Slice(36, 4));
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(40, 4), dataSize);

        // Warm Fmaj9 -> Dm9 -> Bbmaj7 -> C6 ambient progression + bell cues on phrase starts
        (double Start, double End, double[] Freqs)[] chords =
        [
            (0.0, 6.8, [174.61, 220.00, 261.63, 329.63, 392.00]),   // Fmaj9
            (6.8, 12.5, [146.83, 220.00, 261.63, 329.63, 440.00]),  // Dm9
            (12.5, 16.0, [116.54, 174.61, 220.00, 293.66, 392.00]), // Bbmaj7(6)
            (16.0, 20.0, [130.81, 196.00, 220.00, 261.63, 329.63])  // C6
        ];

        (double Time, double Freq, double Pan)[] bells =
        [
            (1.20, 523.25, -0.25),
            (3.10, 659.25, 0.15),
            (5.45, 587.33, -0.35),
            (8.00, 523.25, 0.25),
            (10.45, 440.00, -0.15),
            (12.50, 587.33, 0.30),
            (16.00, 523.25, -0.20),
            (17.95, 392.00, 0.05)
        ];

        Span<byte> pcm = wav.AsSpan(44);
        for (int i = 0; i < totalFrames; i++)
        {
            double t = (double)i / sampleRate;
            double left = 0.0;
            double right = 0.0;

            foreach (var chord in chords)
            {
                if (t < chord.Start - 0.6 || t > chord.End + 0.8)
                {
                    continue;
                }

                double fadeIn = Math.Clamp((t - (chord.Start - 0.6)) / 1.1, 0.0, 1.0);
                double fadeOut = Math.Clamp(((chord.End + 0.8) - t) / 1.2, 0.0, 1.0);
                double env = SmoothStep(fadeIn) * SmoothStep(fadeOut) * 0.055;

                for (int v = 0; v < chord.Freqs.Length; v++)
                {
                    double f = chord.Freqs[v];
                    double detune = (v - 2) * 0.18;
                    double lOsc = Math.Sin(2.0 * Math.PI * (f - detune) * t);
                    double rOsc = Math.Sin(2.0 * Math.PI * (f + detune) * t + 0.35 * v);
                    left += lOsc * env;
                    right += rOsc * env;
                }
            }

            foreach (var bell in bells)
            {
                double dt = t - bell.Time;
                if (dt >= 0.0 && dt < 2.2)
                {
                    double attack = Math.Min(1.0, dt / 0.018);
                    double decay = Math.Exp(-dt * 2.4);
                    double tone = Math.Sin(2.0 * Math.PI * bell.Freq * dt) +
                                  0.25 * Math.Sin(2.0 * Math.PI * bell.Freq * 2.0 * dt) * Math.Exp(-dt * 5.0);
                    double amp = attack * decay * 0.095 * tone;
                    left += amp * (0.5 - 0.35 * bell.Pan);
                    right += amp * (0.5 + 0.35 * bell.Pan);
                }
            }

            // Seamless loop crossfade envelope at 0s and 20s
            double masterEnv = 1.0;
            if (t < 0.65)
            {
                masterEnv = SmoothStep(t / 0.65);
            }
            else if (t > DemoDurationSeconds - 0.85)
            {
                masterEnv = SmoothStep((DemoDurationSeconds - t) / 0.85);
            }

            short sL = (short)Math.Clamp(left * masterEnv * 32767.0, -32000.0, 32000.0);
            short sR = (short)Math.Clamp(right * masterEnv * 32767.0, -32000.0, 32000.0);

            int offset = i * 4;
            BinaryPrimitives.WriteInt16LittleEndian(pcm.Slice(offset, 2), sL);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.Slice(offset + 2, 2), sR);
        }

        return wav;
    }

    public static void EnsureDemoWavFile(string path)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        if (!File.Exists(path))
        {
            File.WriteAllBytes(path, GenerateProceduralDemoWavBytes());
        }
    }

    private static double SmoothStep(double x)
    {
        x = Math.Clamp(x, 0.0, 1.0);
        return x * x * (3.0 - 2.0 * x);
    }

    private static LyricLine BuildLine(
        int index,
        SpeakerRole speaker,
        LyricAttachment? attachment,
        double lineEndSeconds,
        (string Text, double Start, double End)[] words)
    {
        List<LyricWord> wordList = new(words.Length);
        for (int i = 0; i < words.Length; i++)
        {
            wordList.Add(new LyricWord(words[i].Text, words[i].Start, words[i].End, i));
        }

        string joined = string.Join(' ', words.Select(w => w.Text));
        return new LyricLine(
            Index: index,
            Text: joined,
            StartSeconds: words[0].Start,
            EndSeconds: lineEndSeconds,
            Words: wordList,
            Speaker: speaker,
            Attachment: attachment);
    }
}
