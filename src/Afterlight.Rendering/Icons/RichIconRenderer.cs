using System.Globalization;
using System.IO;
using System.Numerics;
using Afterlight.Rendering.Scenes.Shared;
using Afterlight.Rendering.Text;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using Vortice.WIC;

namespace Afterlight.Rendering.Icons;

public enum IconVisualStyle
{
    Fluent3D = 0,
    ColorEmoji = 1,
    CuteVector = 2
}

public enum EmojiSkinTone
{
    Default = 0,
    Light = 1,
    MediumLight = 2,
    Medium = 3,
    MediumDark = 4,
    Dark = 5
}

/// <summary>
/// 3-mode icon renderer (P-11, P-29):
/// - Fluent3D (default): preloaded MIT Microsoft Fluent Emoji 3D PNGs via WIC -> ID2D1Bitmap.
/// - ColorEmoji: DirectWrite Segoe UI Emoji with DrawTextOptions.EnableColorFont.
/// - CuteVector: original Direct2D rounded gradient icons with top-left specular highlight.
/// Zero per-frame heap allocations after warmup.
/// </summary>
public sealed class RichIconRenderer : IDisposable
{
    private readonly Dictionary<string, ID2D1Bitmap> _fluentBitmaps = new(StringComparer.OrdinalIgnoreCase);
    private bool _preloaded;
    private ID2D1SolidColorBrush? _brush;
    private ID2D1SolidColorBrush? _highlightBrush;
    private bool _disposed;

    public void EnsurePreloaded(ID2D1DeviceContext context, IWICImagingFactory? wicFactory)
    {
        if (_preloaded) return;
        _preloaded = true;

        string dir = Path.Combine(AppContext.BaseDirectory, "Assets", "FluentEmoji3D");
        if (!Directory.Exists(dir)) return;

        using IWICImagingFactory? ownedWic = wicFactory is null ? new IWICImagingFactory() : null;
        IWICImagingFactory wf = wicFactory ?? ownedWic!;

        foreach (string path in Directory.GetFiles(dir, "*.png"))
        {
            string slug = Path.GetFileNameWithoutExtension(path);
            try
            {
                using IWICBitmapDecoder decoder = wf.CreateDecoderFromFileName(path, FileAccess.Read, DecodeOptions.CacheOnLoad);
                using IWICBitmapFrameDecode frame = decoder.GetFrame(0);
                using IWICFormatConverter converter = wicFactory.CreateFormatConverter();
                converter.Initialize(frame, PixelFormat.Format32bppPBGRA, BitmapDitherType.None, null, 0.0, BitmapPaletteType.MedianCut);
                ID2D1Bitmap bmp = context.CreateBitmapFromWicBitmap(converter);
                _fluentBitmaps[slug] = bmp;
            }
            catch
            {
                // Skip unreadable icon cleanly; ColorEmoji/CuteVector fallback handles it.
            }
        }
    }

    public void DrawIcon(
        ID2D1DeviceContext context,
        TextLayoutCache textCache,
        IWICImagingFactory? wicFactory,
        SemanticIconKind kind,
        string? literalEmoji,
        IconVisualStyle style,
        Vector2 centerDip,
        float sizeDip,
        float opacity,
        float rotationRadians = 0f,
        Color4? accentTint = null)
    {
        if (sizeDip <= 2f || opacity <= 0.01f) return;
        if (kind == SemanticIconKind.None && string.IsNullOrEmpty(literalEmoji)) return;

        Matrix3x2 prev = context.Transform;
        if (MathF.Abs(rotationRadians) > 0.001f)
        {
            context.Transform = Matrix3x2.CreateRotation(rotationRadians, centerDip) * prev;
        }

        if (style == IconVisualStyle.Fluent3D)
        {
            EnsurePreloaded(context, wicFactory);
            string? slug = IconDictionary.GetPngSlug(kind);
            if (slug is not null && _fluentBitmaps.TryGetValue(slug, out ID2D1Bitmap? bmp))
            {
                float half = sizeDip * 0.5f;
                var dest = new Vortice.Mathematics.Rect(centerDip.X - half, centerDip.Y - half, sizeDip, sizeDip);
                context.DrawBitmap(bmp, dest, Math.Clamp(opacity, 0f, 1f), Vortice.Direct2D1.BitmapInterpolationMode.Linear, null);
                context.Transform = prev;
                return;
            }
            // Fallback to ColorEmoji for unbundled literal Unicode emojis
            style = IconVisualStyle.ColorEmoji;
        }

        if (style == IconVisualStyle.ColorEmoji)
        {
            string glyph = !string.IsNullOrEmpty(literalEmoji) ? literalEmoji : IconDictionary.GetUnicodeEmoji(kind);
            if (!string.IsNullOrEmpty(glyph))
            {
                _brush ??= context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));
                float clampedAlpha = Math.Clamp(opacity, 0f, 1f);
                _brush.Color = new Color4(1f, 1f, 1f, 1f);
                IDWriteTextLayout layout = textCache.GetOrCreateLayout(
                    glyph, "Segoe UI Emoji", sizeDip * 0.88f, sizeDip * 1.6f, sizeDip * 1.6f,
                    FontWeight.Normal, wordWrapping: WordWrapping.NoWrap, enableOpenTypeFeatures: false);
                TextMeasurement m = TextLayoutCache.Measure(layout);
                Vector2 topLeft = new(centerDip.X - m.WidthDip * 0.5f, centerDip.Y - m.HeightDip * 0.5f);
                if (clampedAlpha < 0.99f)
                {
                    var layerParams = new LayerParameters1
                    {
                        ContentBounds = new Vortice.Mathematics.Rect(centerDip.X - sizeDip, centerDip.Y - sizeDip, sizeDip * 2f, sizeDip * 2f),
                        Opacity = clampedAlpha
                    };
                    context.PushLayer(layerParams, null!);
                    context.DrawTextLayout(topLeft, layout, _brush, DrawTextOptions.EnableColorFont);
                    context.PopLayer();
                }
                else
                {
                    context.DrawTextLayout(topLeft, layout, _brush, DrawTextOptions.EnableColorFont);
                }
                context.Transform = prev;
                return;
            }
        }

        // CuteVector (original rounded D2D icon with soft highlight)
        DrawCuteVector(context, kind, centerDip, sizeDip, opacity, accentTint ?? new Color4(1f, 0.72f, 0.82f, 1f));
        context.Transform = prev;
    }

    private void DrawCuteVector(ID2D1DeviceContext context, SemanticIconKind kind, Vector2 center, float size, float opacity, Color4 tint)
    {
        _brush ??= context.CreateSolidColorBrush(tint);
        _highlightBrush ??= context.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 0.45f));

        float r = size * 0.44f;
        _brush.Color = new Color4(tint.R * 0.85f + 0.12f, tint.G * 0.85f + 0.12f, tint.B * 0.85f + 0.12f, opacity * 0.24f);
        context.FillEllipse(new Ellipse(center, r, r), _brush);

        // Specular pill highlight
        _highlightBrush.Color = new Color4(1f, 1f, 1f, opacity * 0.35f);
        context.FillEllipse(new Ellipse(new Vector2(center.X - r * 0.28f, center.Y - r * 0.32f), r * 0.28f, r * 0.14f), _highlightBrush);

        IconDictionary.DrawIcon(context, kind, center, size * 0.78f, new Color4(tint.R, tint.G, tint.B, opacity));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (ID2D1Bitmap bmp in _fluentBitmaps.Values) bmp.Dispose();
        _fluentBitmaps.Clear();
        _brush?.Dispose();
        _highlightBrush?.Dispose();
    }
}
