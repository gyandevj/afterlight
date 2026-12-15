using Vortice.DirectWrite;

namespace Afterlight.Rendering.Text;

public readonly record struct TextMeasurement(
    float WidthDip,
    float WidthIncludingTrailingWhitespaceDip,
    float HeightDip,
    float TopDip,
    float LeftDip,
    float BaselineDip,
    int LineCount);

public readonly record struct TextSpanBounds(
    float XDip,
    float YDip,
    float WidthDip,
    float HeightDip,
    bool IsText);

/// <summary>
/// Caches <see cref="IDWriteTextFormat"/> and <see cref="IDWriteTextLayout"/> instances with
/// OpenType ligatures/kerning, full DirectWrite Unicode shaping, bidi (RTL), combining marks,
/// CJK, and color emoji fallback. Invalidates cleanly on DPI scale change, font family reset, or Dispose.
/// </summary>
public sealed class TextLayoutCache : IDisposable
{
    public const string DefaultFontFamily = "Segoe UI Variable Text";
    public const string FallbackFontFamily = "Segoe UI";
    private const int MaxCachedLayouts = 2048;
    private const int MaxCachedFormats = 256;

    private readonly IDWriteFactory _writeFactory;
    private readonly BundledFontRegistry _bundledFonts;
    private readonly Dictionary<FormatKey, IDWriteTextFormat> _formats = [];
    private readonly Dictionary<LayoutKey, CachedLayoutEntry> _layouts = [];
    private readonly LinkedList<LayoutKey> _lru = new();
    private IDWriteTypography? _defaultTypography;
    private float _lastDpiScale = 1f;
    private string _lastPrimaryFontFamily = string.Empty;
    private bool _disposed;

    public TextLayoutCache(IDWriteFactory writeFactory)
    {
        _writeFactory = writeFactory ?? throw new ArgumentNullException(nameof(writeFactory));
        _bundledFonts = new BundledFontRegistry(writeFactory);
    }

    public IDWriteFactory WriteFactory => _writeFactory;
    public BundledFontRegistry BundledFonts => _bundledFonts;

    /// <summary>
    /// Tracks active frame DPI scale and primary font family; automatically invalidates cached
    /// layouts when DPI scale changes so glyph snapping/metrics stay crisp across mixed-DPI monitors.
    /// </summary>
    public void SyncFrameContext(float dpiScale, string? primaryFontFamily = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        float sanitizedDpi = dpiScale > 0.05f ? dpiScale : 1f;
        if (MathF.Abs(sanitizedDpi - _lastDpiScale) > 0.002f)
        {
            InvalidateLayouts();
            _lastDpiScale = sanitizedDpi;
        }

        if (!string.IsNullOrEmpty(primaryFontFamily) &&
            !string.Equals(primaryFontFamily, _lastPrimaryFontFamily, StringComparison.OrdinalIgnoreCase))
        {
            _lastPrimaryFontFamily = primaryFontFamily;
        }
    }

    public IDWriteTextFormat GetOrCreateFormat(
        string? fontFamilyName,
        float fontSizeDip,
        FontWeight fontWeight = FontWeight.Normal,
        FontStyle fontStyle = FontStyle.Normal,
        FontStretch fontStretch = FontStretch.Normal,
        TextAlignment textAlignment = TextAlignment.Leading,
        ParagraphAlignment paragraphAlignment = ParagraphAlignment.Near,
        WordWrapping wordWrapping = WordWrapping.Wrap,
        float lineSpacingDip = 0f,
        float baselineDip = 0f,
        string localeName = "en-us")
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        string resolvedFamily = ResolveFontFamily(fontFamilyName);
        int sizeKey = Math.Max(1, (int)MathF.Round(fontSizeDip * 20f));
        int lineSpacingKey = lineSpacingDip > 0f ? (int)MathF.Round(lineSpacingDip * 20f) : 0;
        int baselineKey = baselineDip > 0f ? (int)MathF.Round(baselineDip * 20f) : 0;

        FormatKey key = new(
            resolvedFamily,
            sizeKey,
            fontWeight,
            fontStyle,
            fontStretch,
            textAlignment,
            paragraphAlignment,
            wordWrapping,
            lineSpacingKey,
            baselineKey,
            localeName);

        if (_formats.TryGetValue(key, out IDWriteTextFormat? existing))
        {
            return existing;
        }

        if (_formats.Count >= MaxCachedFormats)
        {
            InvalidateAll();
        }

        float effectiveSize = Math.Max(1f, sizeKey / 20f);
        IDWriteFontCollection? fontCollection = _bundledFonts.ResolveCollectionForFamily(resolvedFamily);
        IDWriteTextFormat format = _writeFactory.CreateTextFormat(
            resolvedFamily,
            fontCollection: fontCollection,
            fontWeight,
            fontStyle,
            fontStretch,
            effectiveSize,
            localeName);

        format.TextAlignment = textAlignment;
        format.ParagraphAlignment = paragraphAlignment;
        format.WordWrapping = wordWrapping;

        if (lineSpacingKey > 0)
        {
            float spacing = lineSpacingKey / 20f;
            float basePos = baselineKey > 0 ? baselineKey / 20f : spacing * 0.8f;
            format.SetLineSpacing(LineSpacingMethod.Uniform, spacing, basePos);
        }

        _formats[key] = format;
        return format;
    }

    public IDWriteTextLayout GetOrCreateLayout(
        string text,
        string? fontFamilyName,
        float fontSizeDip,
        float maxWidthDip = 4096f,
        float maxHeightDip = 4096f,
        FontWeight fontWeight = FontWeight.Normal,
        FontStyle fontStyle = FontStyle.Normal,
        FontStretch fontStretch = FontStretch.Normal,
        TextAlignment textAlignment = TextAlignment.Leading,
        ParagraphAlignment paragraphAlignment = ParagraphAlignment.Near,
        WordWrapping wordWrapping = WordWrapping.Wrap,
        bool enableOpenTypeFeatures = true,
        float lineSpacingDip = 0f,
        float baselineDip = 0f,
        ReadingDirection? readingDirectionOverride = null,
        string localeName = "en-us")
    {
        return GetOrCreateLayoutEntry(
            text,
            fontFamilyName,
            fontSizeDip,
            maxWidthDip,
            maxHeightDip,
            fontWeight,
            fontStyle,
            fontStretch,
            textAlignment,
            paragraphAlignment,
            wordWrapping,
            enableOpenTypeFeatures,
            lineSpacingDip,
            baselineDip,
            readingDirectionOverride,
            localeName).Layout;
    }

    public (IDWriteTextLayout Layout, TextMeasurement Metrics) GetMeasuredLayout(
        string text,
        string? fontFamilyName,
        float fontSizeDip,
        float maxWidthDip = 4096f,
        float maxHeightDip = 4096f,
        FontWeight fontWeight = FontWeight.Normal,
        FontStyle fontStyle = FontStyle.Normal,
        FontStretch fontStretch = FontStretch.Normal,
        TextAlignment textAlignment = TextAlignment.Leading,
        ParagraphAlignment paragraphAlignment = ParagraphAlignment.Near,
        WordWrapping wordWrapping = WordWrapping.Wrap,
        bool enableOpenTypeFeatures = true,
        float lineSpacingDip = 0f,
        float baselineDip = 0f,
        ReadingDirection? readingDirectionOverride = null,
        string localeName = "en-us")
    {
        CachedLayoutEntry entry = GetOrCreateLayoutEntry(
            text,
            fontFamilyName,
            fontSizeDip,
            maxWidthDip,
            maxHeightDip,
            fontWeight,
            fontStyle,
            fontStretch,
            textAlignment,
            paragraphAlignment,
            wordWrapping,
            enableOpenTypeFeatures,
            lineSpacingDip,
            baselineDip,
            readingDirectionOverride,
            localeName);

        return (entry.Layout, entry.Measurement);
    }

    public static TextMeasurement Measure(IDWriteTextLayout layout)
    {
        TextMetrics tm = layout.Metrics;
        float baseline = tm.Height * 0.8f;
        if (tm.LineCount > 0)
        {
            LineMetrics[] lines = new LineMetrics[tm.LineCount];
            layout.GetLineMetrics(lines, out uint actualCount);
            if (actualCount > 0)
            {
                baseline = lines[0].Baseline;
            }
        }

        return new TextMeasurement(
            WidthDip: tm.Width,
            WidthIncludingTrailingWhitespaceDip: tm.WidthIncludingTrailingWhitespace,
            HeightDip: tm.Height,
            TopDip: tm.Top,
            LeftDip: tm.Left,
            BaselineDip: baseline,
            LineCount: (int)tm.LineCount);
    }

    public static IReadOnlyList<TextSpanBounds> HitTestRange(IDWriteTextLayout layout, int utf16Start, int utf16Length)
    {
        if (utf16Length <= 0 || utf16Start < 0)
        {
            return [];
        }

        HitTestMetrics[] raw = layout.HitTestTextRange((uint)utf16Start, (uint)utf16Length, 0f, 0f);
        if (raw.Length == 0)
        {
            return [];
        }

        TextSpanBounds[] result = new TextSpanBounds[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            HitTestMetrics m = raw[i];
            result[i] = new TextSpanBounds(m.Left, m.Top, m.Width, m.Height, m.IsText);
        }
        return result;
    }

    public void InvalidateLayouts()
    {
        foreach (CachedLayoutEntry entry in _layouts.Values)
        {
            entry.Layout.Dispose();
        }
        _layouts.Clear();
        _lru.Clear();
    }

    public void InvalidateAll()
    {
        InvalidateLayouts();
        foreach (IDWriteTextFormat format in _formats.Values)
        {
            format.Dispose();
        }
        _formats.Clear();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        InvalidateAll();
        _defaultTypography?.Dispose();
        _defaultTypography = null;
    }

    private CachedLayoutEntry GetOrCreateLayoutEntry(
        string text,
        string? fontFamilyName,
        float fontSizeDip,
        float maxWidthDip,
        float maxHeightDip,
        FontWeight fontWeight,
        FontStyle fontStyle,
        FontStretch fontStretch,
        TextAlignment textAlignment,
        ParagraphAlignment paragraphAlignment,
        WordWrapping wordWrapping,
        bool enableOpenTypeFeatures,
        float lineSpacingDip,
        float baselineDip,
        ReadingDirection? readingDirectionOverride,
        string localeName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        string safeText = text ?? string.Empty;
        string resolvedFamily = ResolveFontFamily(fontFamilyName);
        int sizeKey = Math.Max(1, (int)MathF.Round(fontSizeDip * 20f));
        int widthKey = Math.Max(1, (int)MathF.Round(Math.Clamp(maxWidthDip, 1f, 16384f) * 4f));
        int heightKey = Math.Max(1, (int)MathF.Round(Math.Clamp(maxHeightDip, 1f, 16384f) * 4f));
        int lineSpacingKey = lineSpacingDip > 0f ? (int)MathF.Round(lineSpacingDip * 20f) : 0;
        int baselineKey = baselineDip > 0f ? (int)MathF.Round(baselineDip * 20f) : 0;
        ReadingDirection resolvedDir = readingDirectionOverride ?? DetectReadingDirection(safeText);

        FormatKey formatKey = new(
            resolvedFamily,
            sizeKey,
            fontWeight,
            fontStyle,
            fontStretch,
            textAlignment,
            paragraphAlignment,
            wordWrapping,
            lineSpacingKey,
            baselineKey,
            localeName);

        LayoutKey layoutKey = new(
            safeText,
            formatKey,
            widthKey,
            heightKey,
            enableOpenTypeFeatures,
            resolvedDir);

        if (_layouts.TryGetValue(layoutKey, out CachedLayoutEntry? cached))
        {
            _lru.Remove(cached.LruNode);
            _lru.AddFirst(cached.LruNode);
            return cached;
        }

        if (_layouts.Count >= MaxCachedLayouts && _lru.Last is { } oldestNode)
        {
            if (_layouts.Remove(oldestNode.Value, out CachedLayoutEntry? evicted))
            {
                evicted.Layout.Dispose();
            }
            _lru.RemoveLast();
        }

        IDWriteTextFormat format = GetOrCreateFormat(
            resolvedFamily,
            sizeKey / 20f,
            fontWeight,
            fontStyle,
            fontStretch,
            textAlignment,
            paragraphAlignment,
            wordWrapping,
            lineSpacingDip,
            baselineDip,
            localeName);

        IDWriteTextLayout layout = _writeFactory.CreateTextLayout(
            safeText,
            format,
            widthKey / 4f,
            heightKey / 4f);

        layout.ReadingDirection = resolvedDir;

        if (enableOpenTypeFeatures && safeText.Length > 0)
        {
            IDWriteTypography typography = GetOrCreateDefaultTypography();
            layout.SetTypography(typography, new TextRange(0, (uint)safeText.Length));
        }

        TextMeasurement measurement = Measure(layout);
        LinkedListNode<LayoutKey> node = _lru.AddFirst(layoutKey);
        CachedLayoutEntry created = new(layout, measurement, node);
        _layouts[layoutKey] = created;
        return created;
    }

    private IDWriteTypography GetOrCreateDefaultTypography()
    {
        if (_defaultTypography is not null)
        {
            return _defaultTypography;
        }

        IDWriteTypography typography = _writeFactory.CreateTypography();
        typography.AddFontFeature(new FontFeature { NameTag = FontFeatureTag.StandardLigatures, Parameter = 1 });
        typography.AddFontFeature(new FontFeature { NameTag = FontFeatureTag.ContextualAlternates, Parameter = 1 });
        typography.AddFontFeature(new FontFeature { NameTag = FontFeatureTag.Kerning, Parameter = 1 });
        _defaultTypography = typography;
        return typography;
    }

    private static string ResolveFontFamily(string? fontFamilyName)
    {
        if (string.IsNullOrWhiteSpace(fontFamilyName))
        {
            return DefaultFontFamily;
        }
        return fontFamilyName.Trim();
    }

    private static ReadingDirection DetectReadingDirection(string text)
    {
        foreach (char c in text)
        {
            if (char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsDigit(c))
            {
                continue;
            }

            // Hebrew, Arabic, Syriac, Thaana strong RTL blocks
            if ((c >= '\u0590' && c <= '\u08FF') || (c >= '\uFB1D' && c <= '\uFEFC'))
            {
                return ReadingDirection.RightToLeft;
            }

            if (char.IsLetter(c))
            {
                return ReadingDirection.LeftToRight;
            }
        }
        return ReadingDirection.LeftToRight;
    }

    private readonly record struct FormatKey(
        string FontFamily,
        int SizeTwentieths,
        FontWeight Weight,
        FontStyle Style,
        FontStretch Stretch,
        TextAlignment TextAlign,
        ParagraphAlignment ParagraphAlign,
        WordWrapping Wrapping,
        int LineSpacingTwentieths,
        int BaselineTwentieths,
        string Locale);

    private readonly record struct LayoutKey(
        string Text,
        FormatKey Format,
        int WidthQuarters,
        int HeightQuarters,
        bool OpenType,
        ReadingDirection ReadingDirection);

    private sealed record CachedLayoutEntry(
        IDWriteTextLayout Layout,
        TextMeasurement Measurement,
        LinkedListNode<LayoutKey> LruNode);
}
