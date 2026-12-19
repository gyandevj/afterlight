namespace Afterlight.Core;

/// <summary>
/// Per-style cinematic color-grade and post-processing profile (Bible B3).
/// Applied in linear light by PostChainRenderer.
/// </summary>
public sealed record LookProfile(
    float BloomThreshold,
    float BloomIntensity,
    float BloomRadiusPct,
    RgbaColor HalationColor,
    float HalationAmount,
    float GrainAmount,
    float GrainSizePx,
    float GrainHz,
    float VignetteAmount,
    float VignetteRoundness,
    float ChromaticAberrationPx,
    float Exposure = 1.0f,
    float Knee = 0.85f,
    RgbaColor ShadowColor = default,
    float ShadowAmount = 0.0f,
    RgbaColor HighlightColor = default,
    float HighlightAmount = 0.0f,
    float Contrast = 1.0f,
    float Saturation = 1.0f,
    float BlackLift = 0.0f,
    float Sharpen = 0.0f)
{
    public static LookProfile Clean { get; } = new(
        BloomThreshold: 0.98f,
        BloomIntensity: 0.0f,
        BloomRadiusPct: 0.015f,
        HalationColor: RgbaColor.Black,
        HalationAmount: 0.0f,
        GrainAmount: 0.0f,
        GrainSizePx: 1.0f,
        GrainHz: 24f,
        VignetteAmount: 0.0f,
        VignetteRoundness: 0.75f,
        ChromaticAberrationPx: 0.0f,
        ShadowColor: RgbaColor.Black,
        ShadowAmount: 0.0f,
        HighlightColor: RgbaColor.White,
        HighlightAmount: 0.0f);

    /// <summary>
    /// Crisp non-glowing editorial defaults across all 13 canonical styles:
    /// BloomIntensity and HalationAmount default to 0.0 so white lyrics stay razor-sharp
    /// without fuzzy glowing halos; users can opt into bloom via <see cref="WithTextGlow"/>.
    /// </summary>
    public static LookProfile ForStyle(StyleId style) => style switch
    {
        StyleId.Ship => new(0.96f, 0.0f, 0.022f, RgbaColor.Black, 0.0f, 0.026f, 1.2f, 24f, 0.28f, 0.75f, 0.2f,
            ShadowColor: RgbaColor.FromHex("#0A0A10"), ShadowAmount: 0.22f, HighlightColor: RgbaColor.FromHex("#FFF1DD"), HighlightAmount: 0.14f),
        StyleId.Fisheye or StyleId.FisheyeVisual => new(0.96f, 0.0f, 0.024f, RgbaColor.FromHex("#FFB27A"), 0.0f, 0.018f, 1.1f, 24f, 0.24f, 0.70f, 0.5f,
            ShadowColor: RgbaColor.FromHex("#08080C"), ShadowAmount: 0.20f, HighlightColor: RgbaColor.FromHex("#FFF4E8"), HighlightAmount: 0.12f),
        StyleId.Visual => new(0.96f, 0.0f, 0.022f, RgbaColor.FromHex("#FFA0B0"), 0.0f, 0.016f, 1.1f, 24f, 0.14f, 0.80f, 0.2f,
            ShadowColor: RgbaColor.Black, ShadowAmount: 0.0f, HighlightColor: RgbaColor.FromHex("#FFF2EC"), HighlightAmount: 0.10f),
        StyleId.Codestyle => new(0.96f, 0.0f, 0.024f, RgbaColor.FromHex("#7A6BFF"), 0.0f, 0.020f, 1.0f, 24f, 0.28f, 0.75f, 0.15f,
            ShadowColor: RgbaColor.FromHex("#05060C"), ShadowAmount: 0.22f, HighlightColor: RgbaColor.FromHex("#E6F0FF"), HighlightAmount: 0.14f),
        StyleId.CodestyleVisual => new(0.96f, 0.0f, 0.024f, RgbaColor.FromHex("#7A6BFF"), 0.0f, 0.020f, 1.0f, 24f, 0.28f, 0.75f, 0.2f,
            ShadowColor: RgbaColor.FromHex("#05060C"), ShadowAmount: 0.22f, HighlightColor: RgbaColor.FromHex("#E6F0FF"), HighlightAmount: 0.14f),
        StyleId.Branches => new(0.96f, 0.0f, 0.024f, RgbaColor.FromHex("#FFC9DA"), 0.0f, 0.024f, 1.2f, 24f, 0.32f, 0.75f, 0.15f,
            ShadowColor: RgbaColor.FromHex("#08050A"), ShadowAmount: 0.24f, HighlightColor: RgbaColor.FromHex("#FFE8F0"), HighlightAmount: 0.14f),
        StyleId.Web => new(0.96f, 0.0f, 0.024f, RgbaColor.FromHex("#BFD0FF"), 0.0f, 0.024f, 1.1f, 24f, 0.32f, 0.75f, 0.15f,
            ShadowColor: RgbaColor.FromHex("#05070D"), ShadowAmount: 0.24f, HighlightColor: RgbaColor.FromHex("#F2F6FF"), HighlightAmount: 0.14f),
        StyleId.Constellation => new(0.96f, 0.0f, 0.028f, RgbaColor.FromHex("#FF9CB8"), 0.0f, 0.018f, 1.1f, 24f, 0.28f, 0.75f, 0.25f,
            ShadowColor: RgbaColor.FromHex("#070812"), ShadowAmount: 0.18f, HighlightColor: RgbaColor.FromHex("#FFE6F0"), HighlightAmount: 0.12f),
        StyleId.ActionCrimeThriller => new(0.95f, 0.0f, 0.028f, RgbaColor.FromHex("#FF2A2A"), 0.0f, 0.042f, 1.25f, 24f, 0.42f, 0.70f, 1.0f,
            ShadowColor: RgbaColor.FromHex("#000000"), ShadowAmount: 0.24f, HighlightColor: RgbaColor.FromHex("#F0EBDD"), HighlightAmount: 0.14f),
        StyleId.NativeDesign or StyleId.NativeDesignMoney => Clean,
        StyleId.Mixed => new(0.96f, 0.0f, 0.024f, RgbaColor.FromHex("#FF9CB8"), 0.0f, 0.020f, 1.1f, 24f, 0.26f, 0.75f, 0.25f,
            ShadowColor: RgbaColor.FromHex("#06070D"), ShadowAmount: 0.18f, HighlightColor: RgbaColor.FromHex("#F5F6FF"), HighlightAmount: 0.12f),
        _ => new(0.96f, 0.0f, 0.024f, RgbaColor.FromHex("#FF9CB8"), 0.0f, 0.020f, 1.1f, 24f, 0.26f, 0.75f, 0.25f,
            ShadowColor: RgbaColor.FromHex("#06070D"), ShadowAmount: 0.18f, HighlightColor: RgbaColor.FromHex("#F5F6FF"), HighlightAmount: 0.12f)
    };

    /// <summary>
    /// Applies opt-in user TextGlowIntensity (0.0 = crisp zero bloom, 1.0 = lush cinematic bloom).
    /// </summary>
    public LookProfile WithTextGlow(float textGlowIntensity)
    {
        float g = Math.Clamp(textGlowIntensity, 0f, 1f);
        if (g <= 0.001f)
        {
            return this;
        }

        float threshold = MathF.Min(BloomThreshold, 0.92f - g * 0.34f);
        float bloom = MathF.Max(BloomIntensity, g * 0.78f);
        float halation = MathF.Max(HalationAmount, g * 0.16f);
        return this with
        {
            BloomThreshold = threshold,
            BloomIntensity = bloom,
            HalationAmount = halation
        };
    }

    public bool IsNoOp =>
        BloomIntensity <= 0.001f &&
        HalationAmount <= 0.001f &&
        GrainAmount <= 0.001f &&
        VignetteAmount <= 0.001f &&
        ChromaticAberrationPx <= 0.01f &&
        ShadowAmount <= 0.001f &&
        HighlightAmount <= 0.001f &&
        MathF.Abs(Contrast - 1f) <= 0.001f &&
        MathF.Abs(Saturation - 1f) <= 0.001f &&
        MathF.Abs(BlackLift) <= 0.001f;

    public static LookProfile Lerp(LookProfile a, LookProfile b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        static float L(float x, float y, float k) => x + (y - x) * k;
        return new LookProfile(
            BloomThreshold: L(a.BloomThreshold, b.BloomThreshold, t),
            BloomIntensity: L(a.BloomIntensity, b.BloomIntensity, t),
            BloomRadiusPct: L(a.BloomRadiusPct, b.BloomRadiusPct, t),
            HalationColor: RgbaColor.Lerp(a.HalationColor, b.HalationColor, t),
            HalationAmount: L(a.HalationAmount, b.HalationAmount, t),
            GrainAmount: L(a.GrainAmount, b.GrainAmount, t),
            GrainSizePx: L(a.GrainSizePx, b.GrainSizePx, t),
            GrainHz: L(a.GrainHz, b.GrainHz, t),
            VignetteAmount: L(a.VignetteAmount, b.VignetteAmount, t),
            VignetteRoundness: L(a.VignetteRoundness, b.VignetteRoundness, t),
            ChromaticAberrationPx: L(a.ChromaticAberrationPx, b.ChromaticAberrationPx, t),
            Exposure: L(a.Exposure, b.Exposure, t),
            Knee: L(a.Knee, b.Knee, t),
            ShadowColor: RgbaColor.Lerp(a.ShadowColor, b.ShadowColor, t),
            ShadowAmount: L(a.ShadowAmount, b.ShadowAmount, t),
            HighlightColor: RgbaColor.Lerp(a.HighlightColor, b.HighlightColor, t),
            HighlightAmount: L(a.HighlightAmount, b.HighlightAmount, t),
            Contrast: L(a.Contrast, b.Contrast, t),
            Saturation: L(a.Saturation, b.Saturation, t),
            BlackLift: L(a.BlackLift, b.BlackLift, t),
            Sharpen: L(a.Sharpen, b.Sharpen, t));
    }
}
