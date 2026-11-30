namespace Afterlight.Core.Color;

public readonly record struct OklchColor(float L, float C, float H, float A = 1f);

public sealed record ScenePalette(
    RgbaColor Bg,
    RgbaColor Ink,
    RgbaColor Accent1,
    RgbaColor Accent2,
    RgbaColor Glow1,
    RgbaColor Glow2,
    RgbaColor Signal,
    OklchColor Accent1Oklch,
    OklchColor Accent2Oklch);

/// <summary>
/// OKLCH perceptual color engine (Bible B5):
/// sRGB <-> Linear <-> OKLab <-> OKLCH, chroma-reduction gamut mapping, album cover extraction,
/// harmony selection, role-band clamping, 900ms OKLCH crossfade, and >= 7:1 contrast enforcement.
/// </summary>
public static class OklchColorEngine
{
    public static float SrgbToLinear(float c)
    {
        c = Math.Clamp(c, 0f, 1f);
        return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    }

    public static float LinearToSrgb(float c)
    {
        c = Math.Clamp(c, 0f, 1f);
        return c <= 0.0031308f ? 12.92f * c : 1.055f * MathF.Pow(c, 1f / 2.4f) - 0.055f;
    }

    public static OklchColor FromRgba(RgbaColor rgba)
    {
        float r = SrgbToLinear(rgba.R);
        float g = SrgbToLinear(rgba.G);
        float b = SrgbToLinear(rgba.B);

        float l = 0.4122214708f * r + 0.5363325363f * g + 0.0514459929f * b;
        float m = 0.2119034982f * r + 0.6806995451f * g + 0.1073969566f * b;
        float s = 0.0883024619f * r + 0.2817188376f * g + 0.6299787005f * b;

        float l_ = MathF.Cbrt(MathF.Max(0f, l));
        float m_ = MathF.Cbrt(MathF.Max(0f, m));
        float s_ = MathF.Cbrt(MathF.Max(0f, s));

        float L = 0.2104542553f * l_ + 0.7936177850f * m_ - 0.0040720468f * s_;
        float a = 1.9779984951f * l_ - 2.4285922050f * m_ + 0.4505937099f * s_;
        float bOk = 0.0259040371f * l_ + 0.7827717662f * m_ - 0.8086757660f * s_;

        float C = MathF.Sqrt(a * a + bOk * bOk);
        float H = C < 1e-5f ? 0f : (MathF.Atan2(bOk, a) * (180f / MathF.PI));
        if (H < 0f) H += 360f;
        return new OklchColor(Math.Clamp(L, 0f, 1f), C, H, rgba.A);
    }

    public static RgbaColor ToRgbaGamutMapped(OklchColor oklch)
    {
        float L = Math.Clamp(oklch.L, 0f, 1f);
        float C = Math.Max(0f, oklch.C);
        float rad = oklch.H * (MathF.PI / 180f);
        float cosH = MathF.Cos(rad);
        float sinH = MathF.Sin(rad);

        // Binary search chroma reduction to stay inside [0, 1] sRGB without hue-distorting channel clips.
        (float r, float g, float b) = OklabToLinearRgb(L, C * cosH, C * sinH);
        if (!InGamut(r, g, b))
        {
            float lo = 0f;
            float hi = C;
            for (int i = 0; i < 12; i++)
            {
                float mid = 0.5f * (lo + hi);
                (r, g, b) = OklabToLinearRgb(L, mid * cosH, mid * sinH);
                if (InGamut(r, g, b)) lo = mid;
                else hi = mid;
            }
            (r, g, b) = OklabToLinearRgb(L, lo * cosH, lo * sinH);
        }

        return new RgbaColor(LinearToSrgb(r), LinearToSrgb(g), LinearToSrgb(b), Math.Clamp(oklch.A, 0f, 1f));
    }

    private static (float r, float g, float b) OklabToLinearRgb(float L, float a, float bOk)
    {
        float l_ = L + 0.3963377774f * a + 0.2158037573f * bOk;
        float m_ = L - 0.1055613458f * a - 0.0638541728f * bOk;
        float s_ = L - 0.0894841775f * a - 1.2914855480f * bOk;

        float l = l_ * l_ * l_;
        float m = m_ * m_ * m_;
        float s = s_ * s_ * s_;

        return (
            +4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s,
            -1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s,
            -0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s);
    }

    private static bool InGamut(float r, float g, float b) =>
        r >= -0.0005f && r <= 1.0005f &&
        g >= -0.0005f && g <= 1.0005f &&
        b >= -0.0005f && b <= 1.0005f;

    public static ScenePalette FromPreset(
        PalettePreset preset,
        StyleId style,
        int phraseIndex = 0,
        uint songSeed = DemoFixture.DefaultDeterministicSeed)
    {
        OklchColor sigAccent1 = FromRgba(preset.Highlight.A > 0.05f ? preset.Highlight : RgbaColor.FromHex("#FFB3C7"));
        OklchColor sigAccent2 = FromRgba(preset.EdgeSecondary.A > 0.05f ? preset.EdgeSecondary : RgbaColor.FromHex("#7B5BFF"));
        return BuildScenePalette(sigAccent1, sigAccent2, style, phraseIndex, songSeed);
    }

    public static ScenePalette ExtractFromCoverPixels(
        ReadOnlySpan<byte> bgraPixels,
        StyleId style,
        float matchAlbum = 0.30f,
        int phraseIndex = 0,
        uint songSeed = DemoFixture.DefaultDeterministicSeed)
    {
        double sumR = 0, sumG = 0, sumB = 0;
        int count = 0;
        for (int i = 0; i + 3 < bgraPixels.Length; i += 16)
        {
            float b = bgraPixels[i] / 255f;
            float g = bgraPixels[i + 1] / 255f;
            float r = bgraPixels[i + 2] / 255f;
            float luma = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            if (luma < 0.06f || luma > 0.94f) continue;
            sumR += r;
            sumG += g;
            sumB += b;
            count++;
        }

        OklchColor albumPrimary = count > 0
            ? FromRgba(new RgbaColor((float)(sumR / count), (float)(sumG / count), (float)(sumB / count)))
            : FromRgba(RgbaColor.FromHex("#FF8FA8"));

        PalettePreset sig = PalettePreset.FromNameOrDefault(null, style);
        OklchColor sigPrimary = FromRgba(sig.Highlight);
        float m = Math.Clamp(matchAlbum, 0f, 1f);
        OklchColor blended1 = LerpOklch(sigPrimary, albumPrimary, m);
        OklchColor blended2 = new(
            Math.Clamp(blended1.L - 0.08f, 0.60f, 0.78f),
            Math.Clamp(blended1.C, 0.10f, 0.20f),
            WrapHue(blended1.H + 34f));

        return BuildScenePalette(blended1, blended2, style, phraseIndex, songSeed);
    }

    private static ScenePalette BuildScenePalette(
        OklchColor base1,
        OklchColor base2,
        StyleId style,
        int phraseIndex,
        uint songSeed)
    {
        var rng = new DeterministicRng(SeedHelper.ComputePhraseSeed(songSeed, phraseIndex, style.ToString()));
        float hueShift = rng.NextFloat(-18f, 18f);

        float c1 = Math.Clamp(base1.C, 0.12f, 0.22f);
        float c2 = Math.Clamp(base2.C, 0.10f, 0.20f);
        // Preserve near-monochrome covers cleanly without inventing garish saturation
        if (base1.C < 0.05f)
        {
            c1 = Math.Clamp(base1.C, 0.01f, 0.05f);
            c2 = Math.Clamp(base2.C, 0.01f, 0.05f);
        }

        var accent1Ok = new OklchColor(Math.Clamp(base1.L, 0.72f, 0.86f), c1, WrapHue(base1.H + hueShift));
        var accent2Ok = new OklchColor(Math.Clamp(base2.L, 0.60f, 0.78f), c2, WrapHue(base2.H + hueShift * 0.7f));
        var bgOk = new OklchColor(0.07f, Math.Min(0.03f, c1 * 0.15f), accent1Ok.H);
        var inkOk = new OklchColor(0.97f, 0.012f, accent1Ok.H);
        var glow1Ok = new OklchColor(Math.Min(0.92f, accent1Ok.L + 0.05f), accent1Ok.C, accent1Ok.H);
        var glow2Ok = new OklchColor(Math.Min(0.86f, accent2Ok.L + 0.05f), accent2Ok.C, accent2Ok.H);
        var signalOk = new OklchColor(0.66f, 0.22f, WrapHue(accent1Ok.H + 150f));

        RgbaColor bg = ToRgbaGamutMapped(bgOk);
        RgbaColor ink = EnsureReadableInk(ToRgbaGamutMapped(inkOk), bg, 7.0f);

        return new ScenePalette(
            Bg: bg,
            Ink: ink,
            Accent1: ToRgbaGamutMapped(accent1Ok),
            Accent2: ToRgbaGamutMapped(accent2Ok),
            Glow1: ToRgbaGamutMapped(glow1Ok),
            Glow2: ToRgbaGamutMapped(glow2Ok),
            Signal: ToRgbaGamutMapped(signalOk),
            Accent1Oklch: accent1Ok,
            Accent2Oklch: accent2Ok);
    }

    public static ScenePalette Crossfade(ScenePalette from, ScenePalette to, double elapsedSeconds, double durationSeconds = 0.90)
    {
        float t = durationSeconds <= 1e-4 ? 1f : Math.Clamp((float)(elapsedSeconds / durationSeconds), 0f, 1f);
        OklchColor a1 = LerpOklch(from.Accent1Oklch, to.Accent1Oklch, t);
        OklchColor a2 = LerpOklch(from.Accent2Oklch, to.Accent2Oklch, t);
        return new ScenePalette(
            Bg: RgbaColor.Lerp(from.Bg, to.Bg, t),
            Ink: RgbaColor.Lerp(from.Ink, to.Ink, t),
            Accent1: ToRgbaGamutMapped(a1),
            Accent2: ToRgbaGamutMapped(a2),
            Glow1: RgbaColor.Lerp(from.Glow1, to.Glow1, t),
            Glow2: RgbaColor.Lerp(from.Glow2, to.Glow2, t),
            Signal: RgbaColor.Lerp(from.Signal, to.Signal, t),
            Accent1Oklch: a1,
            Accent2Oklch: a2);
    }

    public static float ComputeContrastRatio(RgbaColor fg, RgbaColor bg)
    {
        static float RelLum(RgbaColor c) =>
            0.2126f * SrgbToLinear(c.R) + 0.7152f * SrgbToLinear(c.G) + 0.0722f * SrgbToLinear(c.B);
        float l1 = RelLum(fg);
        float l2 = RelLum(bg);
        float hi = MathF.Max(l1, l2);
        float lo = MathF.Min(l1, l2);
        return (hi + 0.05f) / (lo + 0.05f);
    }

    public static RgbaColor EnsureReadableInk(RgbaColor fg, RgbaColor localBg, float minRatio = 7.0f)
    {
        if (ComputeContrastRatio(fg, localBg) >= minRatio) return fg;
        OklchColor ok = FromRgba(fg);
        for (int i = 0; i < 10 && ok.L < 0.99f; i++)
        {
            ok = ok with { L = MathF.Min(0.99f, ok.L + 0.04f), C = ok.C * 0.8f };
            RgbaColor cand = ToRgbaGamutMapped(ok);
            if (ComputeContrastRatio(cand, localBg) >= minRatio) return cand;
        }
        return RgbaColor.White;
    }

    public static byte[] GenerateSyntheticCoverBgra(string kind, int w = 64, int h = 64)
    {
        byte[] buf = new byte[w * h * 4];
        (RgbaColor cA, RgbaColor cB) = kind.ToLowerInvariant() switch
        {
            "teal" => (RgbaColor.FromHex("#1EB8D4"), RgbaColor.FromHex("#244890")),
            "mono" => (RgbaColor.FromHex("#B8BCC6"), RgbaColor.FromHex("#3A3E48")),
            _ => (RgbaColor.FromHex("#FF7A59"), RgbaColor.FromHex("#6B3FA0"))
        };
        for (int y = 0; y < h; y++)
        {
            float v = y / (float)Math.Max(1, h - 1);
            RgbaColor row = RgbaColor.Lerp(cA, cB, v);
            byte r = (byte)(row.R * 255f), g = (byte)(row.G * 255f), b = (byte)(row.B * 255f);
            for (int x = 0; x < w; x++)
            {
                int idx = (y * w + x) * 4;
                buf[idx] = b; buf[idx + 1] = g; buf[idx + 2] = r; buf[idx + 3] = 255;
            }
        }
        return buf;
    }

    private static OklchColor LerpOklch(OklchColor a, OklchColor b, float t)
    {
        float dh = ((b.H - a.H + 540f) % 360f) - 180f;
        return new OklchColor(
            a.L + (b.L - a.L) * t,
            a.C + (b.C - a.C) * t,
            WrapHue(a.H + dh * t),
            a.A + (b.A - a.A) * t);
    }

    private static float WrapHue(float h)
    {
        float m = h % 360f;
        return m < 0f ? m + 360f : m;
    }
}
