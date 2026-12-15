using System.Numerics;
using Afterlight.Core.Motion;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Text;

public enum WordChoreographyPhase
{
    Future,
    PreRoll,
    Onset,
    Sustain,
    Release,
    Rest
}

public readonly record struct WordChoreographyState(
    WordChoreographyPhase Phase,
    float Scale,
    float OffsetYDip,
    float Opacity,
    float WipeProgress,
    float GlowIntensity,
    FontWeight Weight);

/// <summary>
/// Bible B4 per-word choreography (Pre-roll -> Onset -> Karaoke-wipe Sustain -> Release -> Rest)
/// with safe-width clamping (<= 86%), +-8% scale-reuse bucketing, and PushLayer opacity-gradient wipe.
/// </summary>
public sealed class KineticWordChoreographer : IDisposable
{
    private ID2D1SolidColorBrush? _inkBrush;
    private ID2D1SolidColorBrush? _ghostBrush;
    private ID2D1LinearGradientBrush? _wipeMaskBrush;
    private ID2D1GradientStopCollection? _wipeStops;
    private bool _disposed;

    public static WordChoreographyState Evaluate(double timeSec, double wordStart, double wordEnd)
    {
        double dtStart = timeSec - wordStart;
        double dtEnd = timeSec - wordEnd;

        if (dtStart < -0.12)
        {
            return new(WordChoreographyPhase.Future, 0.92f, 6f, 0.34f, 0f, 0f, FontWeight.Normal);
        }

        if (dtStart < 0.0)
        {
            float u = (float)((dtStart + 0.12) / 0.12);
            return new(WordChoreographyPhase.PreRoll, 0.92f + 0.02f * u, 6f * (1f - u * 0.25f), 0.34f + 0.10f * u, 0f, 0.15f * u, FontWeight.Medium);
        }

        if (dtStart < 0.18)
        {
            float u = (float)(dtStart / 0.18);
            float e = MotionMath.BackOut(u);
            double dur = Math.Max(0.05, wordEnd - wordStart);
            float wipe = (float)Math.Clamp(dtStart / dur, 0.0, 1.0);
            FontWeight w = u > 0.55f ? FontWeight.ExtraBold : FontWeight.SemiBold;
            return new(WordChoreographyPhase.Onset, 0.92f + 0.14f * e, 6f * (1f - MotionMath.Ease(u, EasingKind.ExpoOut)), 0.44f + 0.56f * u, wipe, 0.2f + 0.8f * u, w);
        }

        if (timeSec <= wordEnd)
        {
            double dur = Math.Max(0.05, wordEnd - wordStart);
            float wipe = (float)Math.Clamp(dtStart / dur, 0.0, 1.0);
            return new(WordChoreographyPhase.Sustain, 1.06f, 0f, 1.0f, wipe, 1.0f, FontWeight.ExtraBold);
        }

        if (dtEnd < 0.18)
        {
            float u = (float)(dtEnd / 0.18);
            float e = MotionMath.Ease(u, EasingKind.ExpoOut);
            return new(WordChoreographyPhase.Release, 1.06f - 0.06f * e, 0f, 1.0f - 0.18f * e, 1f, 1.0f - 0.75f * e, FontWeight.Bold);
        }

        return new(WordChoreographyPhase.Rest, 1.0f, 0f, 0.82f, 1f, 0.2f, FontWeight.SemiBold);
    }

    public void DrawWord(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        string text,
        string fontFamily,
        float baseFontSizeDip,
        float centerX,
        float centerY,
        float maxWidthDip,
        in WordChoreographyState state,
        Color4 inkColor,
        Color4 ghostColor)
    {
        if (string.IsNullOrEmpty(text)) return;

        // +-8% scale-reuse rule: quantize scale into 6% buckets so layout stays crisp without re-creating every frame
        float bucketedScale = MathF.Round(state.Scale / 0.06f) * 0.06f;
        float fontSize = MathF.Max(8f, baseFontSizeDip * bucketedScale);

        IDWriteTextLayout layout = textCache.GetOrCreateLayout(
            text: text,
            fontFamilyName: fontFamily,
            fontSizeDip: fontSize,
            maxWidthDip: MathF.Max(40f, maxWidthDip),
            maxHeightDip: fontSize * 2.2f,
            fontWeight: state.Weight,
            wordWrapping: WordWrapping.NoWrap,
            enableOpenTypeFeatures: true);

        TextMeasurement m = TextLayoutCache.Measure(layout);
        float w = m.WidthDip;
        float h = m.HeightDip;
        float safeMax = MathF.Max(40f, maxWidthDip * 0.86f);
        float clampScale = w > safeMax ? (safeMax / w) : 1f;

        EnsureBrushes(context);
        _ghostBrush!.Color = new Color4(ghostColor.R, ghostColor.G, ghostColor.B, ghostColor.A * state.Opacity);
        _inkBrush!.Color = new Color4(inkColor.R, inkColor.G, inkColor.B, inkColor.A * state.Opacity);

        Matrix3x2 prev = context.Transform;
        float drawX = -w * 0.5f;
        float drawY = -h * 0.5f + state.OffsetYDip;
        context.Transform = Matrix3x2.CreateScale(clampScale) * Matrix3x2.CreateTranslation(centerX, centerY) * prev;

        // 1. Draw ghost base
        context.DrawTextLayout(new Vector2(drawX, drawY), layout, _ghostBrush, DrawTextOptions.EnableColorFont);

        // 2. Karaoke wipe via PushLayer + horizontal opacity mask
        if (state.WipeProgress > 0.005f)
        {
            if (state.WipeProgress >= 0.995f)
            {
                context.DrawTextLayout(new Vector2(drawX, drawY), layout, _inkBrush, DrawTextOptions.EnableColorFont);
            }
            else
            {
                float wipeX = drawX + w * state.WipeProgress;
                float feather = MathF.Max(6f, w * 0.08f);
                _wipeMaskBrush!.StartPoint = new Vector2(wipeX - feather * 0.5f, 0f);
                _wipeMaskBrush.EndPoint = new Vector2(wipeX + feather * 0.5f, 0f);

                var layerParams = new LayerParameters1
                {
                    ContentBounds = new Rect(drawX - 4f, drawY - 4f, w + 8f, h + 8f),
                    OpacityBrush = _wipeMaskBrush,
                    Opacity = 1.0f
                };
                context.PushLayer(layerParams, null!);
                context.DrawTextLayout(new Vector2(drawX, drawY), layout, _inkBrush, DrawTextOptions.EnableColorFont);
                context.PopLayer();
            }
        }

        context.Transform = prev;
    }

    private void EnsureBrushes(ID2D1DeviceContext context)
    {
        _inkBrush ??= context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));
        _ghostBrush ??= context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 0.35f));
        if (_wipeMaskBrush is null)
        {
            _wipeStops = context.CreateGradientStopCollection(
            [
                new GradientStop(0f, new Color4(1f, 1f, 1f, 1f)),
                new GradientStop(1f, new Color4(1f, 1f, 1f, 0f))
            ]);
            _wipeMaskBrush = context.CreateLinearGradientBrush(new LinearGradientBrushProperties(), _wipeStops);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _wipeMaskBrush?.Dispose();
        _wipeStops?.Dispose();
        _inkBrush?.Dispose();
        _ghostBrush?.Dispose();
    }
}
