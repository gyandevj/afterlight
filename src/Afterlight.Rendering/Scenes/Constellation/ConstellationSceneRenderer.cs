using System.Numerics;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Core.Motion;
using Afterlight.Rendering.Scenes.Classic;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Scenes.Constellation;

/// <summary>
/// S9 Constellation (Bible S9, P-10):
/// - Multi-stop dusty-rose fairy aura (NO hard ring, NO opaque disc) + razor 4-point star + drifting stardust.
/// - Hairline connectors with ExpoOut drawing and fading rose-tinted afterglow trails.
/// - 6 deterministic constellation shapes, >= 6:1 hero:body ratio, Inter Tight 800 + Instrument Serif Italic.
/// </summary>
public sealed class ConstellationSceneRenderer : ISceneRenderer, IDisposable
{
    private ID2D1SolidColorBrush? _brush;
    private ID2D1RadialGradientBrush? _fairyAuraBrush;
    private ID2D1GradientStopCollection? _fairyAuraStops;
    private ID2D1PathGeometry? _starGeom;
    private float _starGeomRadius;
    private bool _disposed;

    public StyleId StyleId => StyleId.Constellation;
    public string DisplayName => "Constellation";
    public string FamilyName => "Constellation";
    public string Description => "Luminous 4-point stars, rose fairy aura, afterglow trails, and poetic scale contrast.";
    public bool PreservesCuratedPalette => false;
    public LookProfile? DefaultLookProfile => LookProfile.ForStyle(StyleId.Constellation);

    public void Render(
        ID2D1DeviceContext context,
        IDWriteFactory writeFactory,
        TextLayoutCache textCache,
        in SceneFrameState state)
    {
        if (ClassicSceneTimingHelper.ShouldSkipRender(in state))
        {
            return;
        }

        IReadOnlyList<ConstellationPhrasePlan> plans = ConstellationPhrasePlanner.BuildDocumentPlan(
            state.Document,
            textCache,
            state.WidthDip,
            state.HeightDip,
            state.TextSizeScale,
            state.FontFamilyName,
            state.DeterministicSeed,
            isCalibrationPreset: false);

        if (plans.Count == 0) return;

        double t = state.TimeSeconds;
        ConstellationPhrasePlan? activePhrase = null;
        for (int i = plans.Count - 1; i >= 0; i--)
        {
            if (t >= plans[i].StartSeconds - 0.15 && t <= plans[i].DissipateEndSeconds)
            {
                activePhrase = plans[i];
                break;
            }
        }

        if (activePhrase is null)
        {
            if (state.Document.Precision == TimingPrecision.PlainText)
            {
                activePhrase = plans[0];
            }
            else
            {
                uint introSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);
                ScenePalette pal0 = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, StyleId.Constellation, 0, introSeed);
                CameraState cam0 = CameraRig.Evaluate(introSeed, 0, in state);
                _brush ??= context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));
                DrawBackgroundDust(context, introSeed, t, state.WidthDip, state.HeightDip, in cam0, pal0, 0.75f);
                return;
            }
        }

        float w = state.WidthDip;
        float h = state.HeightDip;
        uint songSeed = SeedHelper.ComputeSongSeed(state.Document.TrackId, state.DeterministicSeed);
        ScenePalette pal = state.ResolvedPalette ?? OklchColorEngine.FromPreset(state.Palette, StyleId.Constellation, activePhrase.PhraseIndex, songSeed);
        CameraState cam = CameraRig.Evaluate(songSeed, activePhrase.PhraseIndex, in state);

        _brush ??= context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));

        float phraseAlpha = 1f;
        if (state.Document.Precision != TimingPrecision.PlainText && t > activePhrase.DissipateStartSeconds)
        {
            float d = (float)Math.Clamp((t - activePhrase.DissipateStartSeconds) / Math.Max(0.05, activePhrase.DissipateEndSeconds - activePhrase.DissipateStartSeconds), 0.0, 1.0);
            phraseAlpha = 1f - MotionMath.Ease(d, EasingKind.ExpoOut);
        }
        if (phraseAlpha <= 0.01f) return;

        // 1. Subtle 2.5% centered nebula wash + 2 parallax layers of twinkling stardust (inset from border)
        DrawBackgroundDust(context, songSeed, t, w, h, in cam, pal, phraseAlpha);

        // Find active node
        int activeIdx = -1;
        for (int i = 0; i < activePhrase.Nodes.Count; i++)
        {
            if (t >= activePhrase.Nodes[i].StartSeconds && t <= activePhrase.Nodes[i].EndSeconds)
            {
                activeIdx = i;
                break;
            }
        }
        if (activeIdx < 0)
        {
            for (int i = activePhrase.Nodes.Count - 1; i >= 0; i--)
            {
                if (t >= activePhrase.Nodes[i].StartSeconds) { activeIdx = i; break; }
            }
        }
        if (activeIdx < 0) activeIdx = 0;

        // 2. Hairline connectors + rose afterglow trail
        for (int i = 1; i <= activeIdx && i < activePhrase.Nodes.Count; i++)
        {
            Vector2 p0 = activePhrase.Nodes[i - 1].StarDip;
            Vector2 p1 = activePhrase.Nodes[i].StarDip;
            double segStart = activePhrase.Nodes[i].StartSeconds - 0.16;
            double segEnd = activePhrase.Nodes[i].StartSeconds + 0.08;
            float u = (float)Math.Clamp((t - segStart) / Math.Max(0.05, segEnd - segStart), 0.0, 1.0);
            float easeU = MotionMath.Ease(u, EasingKind.ExpoOut);
            Vector2 head = Vector2.Lerp(p0, p1, easeU);

            float dropBoost = state.IsDropActive ? (1f + 0.65f * state.DropIntensity) : 1f;
            _brush.Color = new Color4(0.92f, 0.94f, 0.99f, 0.34f * phraseAlpha * dropBoost);
            context.DrawLine(p0, head, _brush, 1.1f);

            // Rose-tinted fading afterglow trail (~400ms decay)
            double trailAge = Math.Max(0.0, t - segEnd);
            if (trailAge < 0.45)
            {
                float trailAlpha = (1f - (float)(trailAge / 0.45)) * phraseAlpha;
                Vector2 tailStart = Vector2.Lerp(p0, head, Math.Max(0f, easeU - 0.45f));
                _brush.Color = new Color4(1.0f, 0.68f, 0.80f, 0.14f * trailAlpha * dropBoost);
                context.DrawLine(tailStart, head, _brush, 7.5f);
                _brush.Color = new Color4(1.0f, 0.85f, 0.92f, 0.55f * trailAlpha * dropBoost);
                context.DrawLine(Vector2.Lerp(tailStart, head, 0.65f), head, _brush, 2.2f);
            }
        }

        // 3. Past nodes (small 4-point silver stars + T0 labels)
        for (int i = 0; i < activeIdx && i < activePhrase.Nodes.Count; i++)
        {
            ConstellationNodePlan node = activePhrase.Nodes[i];
            float starFlare = state.IsDropActive ? (1f + 0.45f * state.DropIntensity) : 1f;
            DrawFourPointStar(context, node.StarDip, node.InactiveStarRadiusDip * starFlare, new Color4(0.88f, 0.90f, 0.96f, 0.72f * phraseAlpha));

            IDWriteTextLayout smallLayout = textCache.GetOrCreateLayout(
                node.Text, "Inter Tight", node.SmallFontSizeDip, w * 0.4f, h * 0.1f,
                FontWeight.Medium, wordWrapping: WordWrapping.NoWrap);
            // Crisp dark micro-shadow (no glow!) so past words read effortlessly over liquid-glass album covers
            _brush.Color = new Color4(0f, 0f, 0f, 0.36f * phraseAlpha);
            context.DrawTextLayout(node.SmallTopLeftDip + new Vector2(0f, 1.2f), smallLayout, _brush, DrawTextOptions.EnableColorFont);
            _brush.Color = new Color4(pal.Ink.R, pal.Ink.G, pal.Ink.B, 0.84f * phraseAlpha);
            context.DrawTextLayout(node.SmallTopLeftDip, smallLayout, _brush, DrawTextOptions.EnableColorFont);
        }

        // 4. Active node: refined 4-point star + delicate aura + orbiting stardust + crisp non-glowing hero type
        ConstellationNodePlan active = activePhrase.Nodes[activeIdx];
        float breath = 1f + 0.06f * MathF.Sin((float)(t * Math.PI * 2.0 / 2.6));
        float dropSwell = state.IsDropActive ? (1f + 0.45f * state.DropIntensity) : 1f;
        float auraRadius = active.ActiveStarRadiusDip * (2.2f + state.TextGlowIntensity * 1.4f) * breath * dropSwell;

        EnsureFairyAuraBrush(context);
        _fairyAuraBrush!.Center = active.StarDip;
        _fairyAuraBrush.RadiusX = auraRadius;
        _fairyAuraBrush.RadiusY = auraRadius;
        _fairyAuraBrush.Opacity = phraseAlpha * (0.48f + 0.45f * state.TextGlowIntensity);
        context.FillEllipse(new Ellipse(active.StarDip, auraRadius, auraRadius), _fairyAuraBrush);

        // Orbiting fairy stardust around active star
        for (int p = 0; p < 10; p++)
        {
            float ang = (float)(t * (0.6 + p * 0.07) + p * 0.628);
            float rad = active.ActiveStarRadiusDip * (1.2f + (p % 4) * 0.55f);
            Vector2 sp = active.StarDip + new Vector2(MathF.Cos(ang) * rad, MathF.Sin(ang) * rad - (float)((t * 8.0 + p * 3.0) % 14.0));
            _brush.Color = new Color4(1.0f, 0.84f, 0.91f, (0.35f + 0.25f * MathF.Sin((float)t * 3f + p)) * phraseAlpha);
            context.FillEllipse(new Ellipse(sp, 1.4f, 1.4f), _brush);
        }

        DrawFourPointStar(context, active.StarDip, active.ActiveStarRadiusDip * breath * dropSwell, new Color4(1f, 1f, 1f, phraseAlpha));

        // Crisp editorial hero word (no blurry neon glow; subtle dark lift shadow for legibility over liquid-glass album art)
        double onsetU = Math.Clamp((t - active.StartSeconds) / 0.18, 0.0, 1.0);
        float scale = 0.94f + 0.06f * MotionMath.BackOut((float)onsetU);
        string heroFont = active.IsItalicAccent ? "Instrument Serif" : "Inter Tight";
        IDWriteTextLayout heroLayout = textCache.GetOrCreateLayout(
            active.Text, heroFont, active.HeroFontSizeDip, w * 0.84f, h * 0.35f,
            active.IsItalicAccent ? FontWeight.SemiBold : FontWeight.ExtraBold,
            active.IsItalicAccent ? FontStyle.Italic : FontStyle.Normal,
            wordWrapping: WordWrapping.NoWrap);
        TextMeasurement hm = TextLayoutCache.Measure(heroLayout);
        Vector2 heroCenter = active.HeroTopLeftDip + new Vector2(hm.WidthDip * 0.5f, hm.HeightDip * 0.5f);

        Matrix3x2 prev = context.Transform;
        context.Transform = Matrix3x2.CreateScale(scale, scale, heroCenter) * prev;
        _brush.Color = new Color4(0f, 0f, 0f, 0.42f * phraseAlpha);
        context.DrawTextLayout(active.HeroTopLeftDip + new Vector2(0f, 2.0f), heroLayout, _brush, DrawTextOptions.EnableColorFont);
        _brush.Color = new Color4(pal.Ink.R, pal.Ink.G, pal.Ink.B, phraseAlpha);
        context.DrawTextLayout(active.HeroTopLeftDip, heroLayout, _brush, DrawTextOptions.EnableColorFont);
        context.Transform = prev;
    }

    private void DrawBackgroundDust(ID2D1DeviceContext context, uint songSeed, double t, float w, float h, in CameraState cam, ScenePalette pal, float alpha)
    {
        var rng = new DeterministicRng(songSeed ^ 0x4D55);
        for (int i = 0; i < 40; i++)
        {
            float px = rng.NextFloat(0.05f, 0.95f) * w + cam.PanXDip * (i % 2 == 0 ? 0.15f : 0.35f);
            float py = rng.NextFloat(0.05f, 0.95f) * h + cam.PanYDip * (i % 2 == 0 ? 0.15f : 0.35f);
            float tw = 0.06f + 0.14f * (0.5f + 0.5f * MathF.Sin((float)t * rng.NextFloat(0.8f, 2.4f) + i));
            float r = rng.NextFloat(0.7f, 1.7f);
            _brush!.Color = new Color4(pal.Ink.R, pal.Ink.G, pal.Ink.B, tw * alpha);
            context.FillEllipse(new Ellipse(new Vector2(px, py), r, r), _brush);
        }
    }

    private void DrawFourPointStar(ID2D1DeviceContext context, Vector2 center, float radius, Color4 color)
    {
        if (_starGeom is null || MathF.Abs(_starGeomRadius - radius) > 0.5f)
        {
            _starGeom?.Dispose();
            ID2D1PathGeometry geom = context.Factory.CreatePathGeometry();
            using (ID2D1GeometrySink sink = geom.Open())
            {
                float d = radius * 0.22f;
                sink.BeginFigure(new Vector2(0f, -radius), FigureBegin.Filled);
                sink.AddLine(new Vector2(d, -d));
                sink.AddLine(new Vector2(radius, 0f));
                sink.AddLine(new Vector2(d, d));
                sink.AddLine(new Vector2(0f, radius));
                sink.AddLine(new Vector2(-d, d));
                sink.AddLine(new Vector2(-radius, 0f));
                sink.AddLine(new Vector2(-d, -d));
                sink.EndFigure(FigureEnd.Closed);
                sink.Close();
            }
            _starGeom = geom;
            _starGeomRadius = radius;
        }

        Matrix3x2 prev = context.Transform;
        context.Transform = Matrix3x2.CreateTranslation(center) * prev;
        _brush!.Color = color;
        context.FillGeometry(_starGeom, _brush);
        context.Transform = prev;
    }

    private void EnsureFairyAuraBrush(ID2D1DeviceContext context)
    {
        if (_fairyAuraBrush is not null) return;
        _fairyAuraStops = context.CreateGradientStopCollection(
        [
            new GradientStop(0.00f, new Color4(1.00f, 1.00f, 1.00f, 0.92f)),
            new GradientStop(0.16f, new Color4(1.00f, 0.84f, 0.89f, 0.72f)),
            new GradientStop(0.36f, new Color4(1.00f, 0.70f, 0.78f, 0.45f)),
            new GradientStop(0.65f, new Color4(0.91f, 0.53f, 0.62f, 0.16f)),
            new GradientStop(1.00f, new Color4(0.91f, 0.53f, 0.62f, 0.00f))
        ]);
        _fairyAuraBrush = context.CreateRadialGradientBrush(new RadialGradientBrushProperties(), _fairyAuraStops);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _starGeom?.Dispose();
        _fairyAuraBrush?.Dispose();
        _fairyAuraStops?.Dispose();
        _brush?.Dispose();
    }
}
