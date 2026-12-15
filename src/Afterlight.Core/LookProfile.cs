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
        BloomThreshold: 0.85f,
        BloomIntensity: 0.25f,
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

    public static LookProfile ForStyle(StyleId style) => style switch
    {
        StyleId.Ship => new(0.65f, 0.50f, 0.025f, RgbaColor.Black, 0.0f, 0.030f, 1.2f, 24f, 0.30f, 0.75f, 0.3f,
            ShadowColor: RgbaColor.FromHex("#0A0A10"), ShadowAmount: 0.22f, HighlightColor: RgbaColor.FromHex("#FFF1DD"), HighlightAmount: 0.14f),
        StyleId.Fisheye or StyleId.FisheyeVisual => new(0.60f, 0.70f, 0.028f, RgbaColor.FromHex("#FFB27A"), 0.12f, 0.020f, 1.1f, 24f, 0.25f, 0.70f, 0.8f,
            ShadowColor: RgbaColor.FromHex("#08080C"), ShadowAmount: 0.20f, HighlightColor: RgbaColor.FromHex("#FFF4E8"), HighlightAmount: 0.14f),
        StyleId.Visual => new(0.60f, 0.60f, 0.024f, RgbaColor.FromHex("#FFA0B0"), 0.10f, 0.020f, 1.1f, 24f, 0.15f, 0.80f, 0.3f,
            ShadowColor: RgbaColor.Black, ShadowAmount: 0.0f, HighlightColor: RgbaColor.FromHex("#FFF2EC"), HighlightAmount: 0.12f),
        StyleId.Codestyle => new(0.50f, 0.80f, 0.030f, RgbaColor.FromHex("#7A6BFF"), 0.15f, 0.025f, 1.0f, 24f, 0.30f, 0.75f, 0.2f,
            ShadowColor: RgbaColor.FromHex("#05060C"), ShadowAmount: 0.24f, HighlightColor: RgbaColor.FromHex("#E6F0FF"), HighlightAmount: 0.16f),
        StyleId.CodestyleVisual => new(0.55f, 0.80f, 0.030f, RgbaColor.FromHex("#7A6BFF"), 0.18f, 0.025f, 1.0f, 24f, 0.30f, 0.75f, 0.3f,
            ShadowColor: RgbaColor.FromHex("#05060C"), ShadowAmount: 0.24f, HighlightColor: RgbaColor.FromHex("#E6F0FF"), HighlightAmount: 0.16f),
        StyleId.Branches => new(0.55f, 0.75f, 0.030f, RgbaColor.FromHex("#FFC9DA"), 0.14f, 0.030f, 1.2f, 24f, 0.35f, 0.75f, 0.2f,
            ShadowColor: RgbaColor.FromHex("#08050A"), ShadowAmount: 0.25f, HighlightColor: RgbaColor.FromHex("#FFE8F0"), HighlightAmount: 0.15f),
        StyleId.Web => new(0.55f, 0.70f, 0.028f, RgbaColor.FromHex("#BFD0FF"), 0.10f, 0.030f, 1.1f, 24f, 0.35f, 0.75f, 0.2f,
            ShadowColor: RgbaColor.FromHex("#05070D"), ShadowAmount: 0.25f, HighlightColor: RgbaColor.FromHex("#F2F6FF"), HighlightAmount: 0.16f),
        StyleId.Constellation => new(0.55f, 0.90f, 0.035f, RgbaColor.FromHex("#FF9CB8"), 0.22f, 0.025f, 1.1f, 24f, 0.35f, 0.75f, 0.6f,
            ShadowColor: RgbaColor.FromHex("#070812"), ShadowAmount: 0.25f, HighlightColor: RgbaColor.FromHex("#FFE6F0"), HighlightAmount: 0.18f),
        StyleId.ActionCrimeThriller => new(0.70f, 0.90f, 0.032f, RgbaColor.FromHex("#FF2A2A"), 0.25f, 0.050f, 1.25f, 24f, 0.45f, 0.70f, 1.4f,
            ShadowColor: RgbaColor.FromHex("#000000"), ShadowAmount: 0.25f, HighlightColor: RgbaColor.FromHex("#F0EBDD"), HighlightAmount: 0.16f),
        StyleId.NativeDesign or StyleId.NativeDesignMoney => Clean,
        StyleId.Mixed => new(0.58f, 0.76f, 0.028f, RgbaColor.FromHex("#FF9CB8"), 0.14f, 0.024f, 1.1f, 24f, 0.28f, 0.75f, 0.4f,
            ShadowColor: RgbaColor.FromHex("#06070D"), ShadowAmount: 0.20f, HighlightColor: RgbaColor.FromHex("#F5F6FF"), HighlightAmount: 0.14f),
        _ => new(0.58f, 0.72f, 0.028f, RgbaColor.FromHex("#FF9CB8"), 0.14f, 0.024f, 1.1f, 24f, 0.28f, 0.75f, 0.4f,
            ShadowColor: RgbaColor.FromHex("#06070D"), ShadowAmount: 0.20f, HighlightColor: RgbaColor.FromHex("#F5F6FF"), HighlightAmount: 0.14f)
    };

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
