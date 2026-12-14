using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Afterlight.Core;

namespace Afterlight.Studio.Views;

/// <summary>
/// Shared Lumn/Verci atmospheric dark glass design tokens loaded from <c>Themes/Tokens.xaml</c>
/// (Bible Part III U1), frozen brushes, accessible 2 px offset focus rings, bundled Inter /
/// Instrument Serif font resolution, and zero-BlurEffect pre-rendered ambient spill bitmaps.
/// </summary>
public static class StudioTheme
{
    private static ResourceDictionary? s_tokens;

    // U1 Core Palette (all frozen for zero per-frame allocations & high WPF perf)
    public static readonly SolidColorBrush Bg0 = FrozenBrush(5, 6, 8);          // #050608
    public static readonly SolidColorBrush Bg1 = FrozenBrush(10, 11, 15);       // #0A0B0F
    public static readonly SolidColorBrush Bg2 = FrozenBrush(16, 18, 26);       // #10121A
    public static readonly SolidColorBrush Glass = FrozenBrush(255, 255, 255, 12);     // rgba(255,255,255,.045)
    public static readonly SolidColorBrush GlassHi = FrozenBrush(255, 255, 255, 19);   // rgba(255,255,255,.075)
    public static readonly SolidColorBrush GlassPressed = FrozenBrush(255, 255, 255, 28);
    public static readonly SolidColorBrush GlassPop = FrozenBrush(18, 19, 26, 224);    // rgba(18,19,26,.88)
    public static readonly SolidColorBrush GlassCard = FrozenBrush(15, 17, 24, 212);
    public static readonly SolidColorBrush Stroke = FrozenBrush(255, 255, 255, 20);    // rgba(255,255,255,.08)
    public static readonly SolidColorBrush StrokeHi = FrozenBrush(255, 255, 255, 42);  // rgba(255,255,255,.16)
    public static readonly SolidColorBrush InnerTopHighlight = FrozenBrush(255, 255, 255, 18); // rgba(255,255,255,.07)

    public static readonly SolidColorBrush Text1 = FrozenBrush(255, 255, 255, 240);    // rgba(255,255,255,.94)
    public static readonly SolidColorBrush Text2 = FrozenBrush(255, 255, 255, 172);    // >= 4.5:1 over Bg1/Bg2
    public static readonly SolidColorBrush Text3 = FrozenBrush(255, 255, 255, 128);    // >= 4.5:1 calm metadata over Bg0
    public static readonly SolidColorBrush TextDarkOnLight = FrozenBrush(7, 8, 12);

    public static readonly SolidColorBrush Accent = FrozenBrush(255, 143, 168);        // #FF8FA8
    public static readonly SolidColorBrush AccentEnd = FrozenBrush(138, 123, 255);     // #8A7BFF
    public static readonly LinearGradientBrush AccentGradient = CreateFrozenGradient(
        Color.FromRgb(255, 143, 168), Color.FromRgb(138, 123, 255), new Point(0, 0.5), new Point(1, 0.5));

    public static readonly SolidColorBrush Ok = FrozenBrush(91, 227, 161);             // #5BE3A1
    public static readonly SolidColorBrush Warn = FrozenBrush(255, 200, 87);           // #FFC857
    public static readonly SolidColorBrush Err = FrozenBrush(255, 107, 107);           // #FF6B6B
    public static readonly SolidColorBrush DangerBg = FrozenBrush(255, 107, 107, 36);
    public static readonly SolidColorBrush DangerStroke = FrozenBrush(255, 107, 107, 110);

    // Back-compat aliases used across existing Studio/Capture/AlbumPlayer files
    public static SolidColorBrush WindowBg => Bg0;
    public static SolidColorBrush SurfaceDark => Bg1;
    public static SolidColorBrush SurfaceElevated => Bg2;
    public static SolidColorBrush SurfacePill => Glass;
    public static SolidColorBrush SurfacePillHover => GlassHi;
    public static SolidColorBrush SurfaceAccentActive => FrozenBrush(244, 245, 250);
    public static SolidColorBrush BorderSubtle => Stroke;
    public static SolidColorBrush BorderStrong => StrokeHi;
    public static SolidColorBrush FocusRingBrush => Accent;
    public static SolidColorBrush TextPrimary => Text1;
    public static SolidColorBrush TextSecondary => Text2;
    public static SolidColorBrush TextMuted => Text3;
    public static SolidColorBrush AccentCoral => Accent;
    public static SolidColorBrush AccentBlue => AccentEnd;
    public static SolidColorBrush AccentSpotify => Ok;

    public static readonly FontFamily UiSansFont = ResolveBundledOrSystemFont("Inter", "Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily WordmarkSerifFont = ResolveBundledOrSystemFont("Instrument Serif", "Georgia, Cambria");
    public static readonly FontFamily MonoFont = ResolveBundledOrSystemFont("JetBrains Mono", "Cascadia Code, Consolas");

    public static ResourceDictionary GetTokensDictionary()
    {
        if (s_tokens is not null)
        {
            return s_tokens;
        }

        try
        {
            var uri = new Uri("pack://application:,,,/Afterlight.Studio;component/Themes/Tokens.xaml", UriKind.Absolute);
            s_tokens = new ResourceDictionary { Source = uri };
            return s_tokens;
        }
        catch
        {
            s_tokens = CreateMinimalScrollViewerResources();
            return s_tokens;
        }
    }

    public static void AttachTokens(FrameworkElement root)
    {
        ResourceDictionary dict = GetTokensDictionary();
        if (!root.Resources.MergedDictionaries.Contains(dict))
        {
            root.Resources.MergedDictionaries.Add(dict);
        }
    }

    public static SolidColorBrush FrozenBrush(byte r, byte g, byte b, byte a = 255)
    {
        SolidColorBrush brush = new(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    public static LinearGradientBrush CreateFrozenGradient(Color c0, Color c1, Point p0, Point p1)
    {
        var g = new LinearGradientBrush(c0, c1, p0, p1);
        g.Freeze();
        return g;
    }

    public static SolidColorBrush ToWpfBrush(RgbaColor c, float alphaMultiplier = 1f)
    {
        SolidColorBrush b = new(Color.FromArgb(
            (byte)Math.Clamp(c.A * alphaMultiplier * 255f, 0f, 255f),
            (byte)Math.Clamp(c.R * 255f, 0f, 255f),
            (byte)Math.Clamp(c.G * 255f, 0f, 255f),
            (byte)Math.Clamp(c.B * 255f, 0f, 255f)));
        b.Freeze();
        return b;
    }

    public static Color ToWpfColor(RgbaColor c, byte? alphaOverride = null) =>
        Color.FromArgb(
            alphaOverride ?? (byte)Math.Clamp(c.A * 255f, 0f, 255f),
            (byte)Math.Clamp(c.R * 255f, 0f, 255f),
            (byte)Math.Clamp(c.G * 255f, 0f, 255f),
            (byte)Math.Clamp(c.B * 255f, 0f, 255f));

    public static string ToHex(RgbaColor c) =>
        $"#{(byte)Math.Clamp(c.R * 255f, 0f, 255f):X2}{(byte)Math.Clamp(c.G * 255f, 0f, 255f):X2}{(byte)Math.Clamp(c.B * 255f, 0f, 255f):X2}";

    public static bool IsHighContrastEnabled => SystemParameters.HighContrast;

    public static Style CreateFocusVisualStyle(double cornerRadius = 10.0)
    {
        Style focusStyle = new(typeof(Control));
        FrameworkElementFactory border = new(typeof(Border));
        border.SetValue(Border.BorderBrushProperty, IsHighContrastEnabled ? SystemColors.HighlightBrush : Accent);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius + 2));
        border.SetValue(Border.MarginProperty, new Thickness(-3));
        border.SetValue(UIElement.IsHitTestVisibleProperty, false);

        ControlTemplate template = new(typeof(Control)) { VisualTree = border };
        focusStyle.Setters.Add(new Setter(Control.TemplateProperty, template));
        return focusStyle;
    }

    /// <summary>
    /// Pre-renders a soft, low-res (160x96) album-tinted ambient spill bitmap using smooth Gaussian
    /// falloff math directly on CPU (ZERO live WPF BlurEffect, near-zero RAM, silky 60 fps compositing!).
    /// </summary>
    public static BitmapSource RenderAmbientSpillBitmap(RgbaColor primary, RgbaColor secondary, int width = 160, int height = 96)
    {
        byte[] pixels = new byte[width * height * 4];
        float p1x = 0.24f, p1y = 0.28f;
        float p2x = 0.72f, p2y = 0.22f;
        float p3x = 0.50f, p3y = 0.78f;

        RgbaColor c1 = primary.A > 0.05f ? primary : RgbaColor.FromHex("#FF8FA8");
        RgbaColor c2 = secondary.A > 0.05f ? secondary : RgbaColor.FromHex("#8A7BFF");

        for (int y = 0; y < height; y++)
        {
            float ny = (y + 0.5f) / height;
            for (int x = 0; x < width; x++)
            {
                float nx = (x + 0.5f) / width;

                float d1 = ((nx - p1x) * (nx - p1x)) / 0.14f + ((ny - p1y) * (ny - p1y)) / 0.22f;
                float d2 = ((nx - p2x) * (nx - p2x)) / 0.18f + ((ny - p2y) * (ny - p2y)) / 0.26f;
                float d3 = ((nx - p3x) * (nx - p3x)) / 0.24f + ((ny - p3y) * (ny - p3y)) / 0.22f;

                float w1 = MathF.Exp(-d1 * 1.45f) * 0.24f;
                float w2 = MathF.Exp(-d2 * 1.35f) * 0.20f;
                float w3 = MathF.Exp(-d3 * 1.65f) * 0.10f;

                float r = Math.Clamp(c1.R * (w1 + w3 * 0.45f) + c2.R * (w2 + w3 * 0.55f), 0f, 1f);
                float g = Math.Clamp(c1.G * (w1 + w3 * 0.45f) + c2.G * (w2 + w3 * 0.55f), 0f, 1f);
                float b = Math.Clamp(c1.B * (w1 + w3 * 0.45f) + c2.B * (w2 + w3 * 0.55f), 0f, 1f);
                float a = Math.Clamp((w1 + w2 + w3) * 1.15f, 0f, 0.58f);

                // Premultiplied BGRA
                int idx = (y * width + x) * 4;
                pixels[idx + 0] = (byte)Math.Clamp(b * a * 255f, 0f, 255f);
                pixels[idx + 1] = (byte)Math.Clamp(g * a * 255f, 0f, 255f);
                pixels[idx + 2] = (byte)Math.Clamp(r * a * 255f, 0f, 255f);
                pixels[idx + 3] = (byte)Math.Clamp(a * 255f, 0f, 255f);
            }
        }

        WriteableBitmap wb = new(width, height, 96, 96, PixelFormats.Pbgra32, null);
        wb.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
        wb.Freeze();
        return wb;
    }

    public static Button CreatePillButton(
        string text,
        string accessibleName,
        ICommand? command = null,
        object? commandParameter = null,
        bool isPrimaryLight = false,
        double cornerRadius = 16,
        Thickness? padding = null,
        double fontSize = 12.0)
    {
        Button btn = new()
        {
            Content = text,
            Command = command,
            CommandParameter = commandParameter,
            FontFamily = UiSansFont,
            FontSize = fontSize,
            FontWeight = isPrimaryLight ? FontWeights.SemiBold : FontWeights.Medium,
            Foreground = isPrimaryLight ? TextDarkOnLight : Text1,
            Background = isPrimaryLight ? SurfaceAccentActive : Glass,
            BorderBrush = isPrimaryLight ? SurfaceAccentActive : Stroke,
            BorderThickness = new Thickness(1),
            Padding = padding ?? new Thickness(12, 6, 12, 6),
            Cursor = Cursors.Hand,
            FocusVisualStyle = CreateFocusVisualStyle(cornerRadius),
        };
        AutomationProperties.SetName(btn, accessibleName);

        FrameworkElementFactory bd = new(typeof(Border), "pillBd");
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

        FrameworkElementFactory cp = new(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);

        ControlTemplate tmpl = new(typeof(Button)) { VisualTree = bd };
        Trigger hover = new() { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BackgroundProperty, isPrimaryLight ? FrozenBrush(255, 255, 255) : GlassHi));
        hover.Setters.Add(new Setter(Control.BorderBrushProperty, isPrimaryLight ? FrozenBrush(255, 255, 255) : StrokeHi));
        tmpl.Triggers.Add(hover);

        Trigger disabled = new() { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42));
        tmpl.Triggers.Add(disabled);

        btn.Template = tmpl;
        return btn;
    }

    public static CheckBox CreateToggleSwitch(string label, string accessibleName, bool initialChecked, Action<bool> onToggled)
    {
        CheckBox cb = new()
        {
            IsChecked = initialChecked,
            Content = label,
            FontFamily = UiSansFont,
            FontSize = 12.5,
            Foreground = Text1,
            Cursor = Cursors.Hand,
            FocusVisualStyle = CreateFocusVisualStyle(10),
            Margin = new Thickness(0, 4, 0, 4)
        };
        AutomationProperties.SetName(cb, accessibleName);

        FrameworkElementFactory grid = new(typeof(DockPanel));
        grid.SetValue(DockPanel.LastChildFillProperty, true);

        FrameworkElementFactory track = new(typeof(Border), "SwitchTrack");
        track.SetValue(DockPanel.DockProperty, Dock.Right);
        track.SetValue(FrameworkElement.WidthProperty, 44.0);
        track.SetValue(FrameworkElement.HeightProperty, 26.0);
        track.SetValue(Border.CornerRadiusProperty, new CornerRadius(13));
        track.SetValue(Border.BackgroundProperty, FrozenBrush(255, 255, 255, 22));
        track.SetValue(Border.BorderBrushProperty, Stroke);
        track.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        track.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        track.SetValue(FrameworkElement.MarginProperty, new Thickness(12, 0, 0, 0));

        FrameworkElementFactory knob = new(typeof(Border), "SwitchKnob");
        knob.SetValue(FrameworkElement.WidthProperty, 20.0);
        knob.SetValue(FrameworkElement.HeightProperty, 20.0);
        knob.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        knob.SetValue(Border.BackgroundProperty, FrozenBrush(245, 246, 250));
        knob.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        knob.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        knob.SetValue(FrameworkElement.MarginProperty, new Thickness(2.5, 0, 2.5, 0));
        track.AppendChild(knob);

        FrameworkElementFactory cp = new(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        grid.AppendChild(track);
        grid.AppendChild(cp);

        ControlTemplate tmpl = new(typeof(CheckBox)) { VisualTree = grid };
        Trigger checkedTrigger = new() { Property = ToggleButton.IsCheckedProperty, Value = true };
        checkedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, AccentEnd, "SwitchTrack"));
        checkedTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, AccentEnd, "SwitchTrack"));
        checkedTrigger.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "SwitchKnob"));
        tmpl.Triggers.Add(checkedTrigger);

        cb.Template = tmpl;
        cb.Checked += (_, _) => onToggled(true);
        cb.Unchecked += (_, _) => onToggled(false);
        return cb;
    }

    public static TextBlock CreateSectionHeader(string title) => new()
    {
        Text = title.ToUpperInvariant(),
        FontFamily = UiSansFont,
        FontSize = 11.0,
        FontWeight = FontWeights.SemiBold,
        Foreground = Text3,
        Margin = new Thickness(0, 8, 0, 6)
    };

    public static Border CreateDivider() => new()
    {
        Height = 1,
        Background = Stroke,
        Margin = new Thickness(0, 8, 0, 8)
    };

    private static ControlTemplate? s_sleekSliderTemplate;
    private static ControlTemplate? s_minimalScrollBarTemplate;

    public static Slider CreateSleekSlider(double min, double max, double value, string accessibleName)
    {
        s_sleekSliderTemplate ??= (ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Slider">
              <Grid Height="22" Background="Transparent">
                <Border Height="3" CornerRadius="1.5" Background="#28FFFFFF" VerticalAlignment="Center" />
                <Track Name="PART_Track">
                  <Track.DecreaseRepeatButton>
                    <RepeatButton Command="Slider.DecreaseLarge" Focusable="False">
                      <RepeatButton.Template>
                        <ControlTemplate TargetType="RepeatButton">
                          <Border Height="3" CornerRadius="1.5" Background="#FF8FA8" VerticalAlignment="Center" />
                        </ControlTemplate>
                      </RepeatButton.Template>
                    </RepeatButton>
                  </Track.DecreaseRepeatButton>
                  <Track.IncreaseRepeatButton>
                    <RepeatButton Command="Slider.IncreaseLarge" Opacity="0" Focusable="False" />
                  </Track.IncreaseRepeatButton>
                  <Track.Thumb>
                    <Thumb Width="18" Height="18">
                      <Thumb.Template>
                        <ControlTemplate TargetType="Thumb">
                          <Border CornerRadius="9" Background="#F4F5FA" BorderBrush="#33FFFFFF" BorderThickness="1.5" />
                        </ControlTemplate>
                      </Thumb.Template>
                    </Thumb>
                  </Track.Thumb>
                </Track>
              </Grid>
            </ControlTemplate>
            """);

        Slider slider = new()
        {
            Minimum = min,
            Maximum = max,
            Value = value,
            Height = 22,
            Cursor = Cursors.Hand,
            FocusVisualStyle = CreateFocusVisualStyle(8),
            IsMoveToPointEnabled = true,
            Template = s_sleekSliderTemplate
        };
        AutomationProperties.SetName(slider, accessibleName);
        return slider;
    }

    public static ResourceDictionary CreateMinimalScrollViewerResources()
    {
        s_minimalScrollBarTemplate ??= (ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ScrollBar">
              <Grid Background="Transparent" Width="6">
                <Track Name="PART_Track" IsDirectionReversed="True">
                  <Track.Thumb>
                    <Thumb>
                      <Thumb.Template>
                        <ControlTemplate TargetType="Thumb">
                          <Border CornerRadius="3" Background="#36FFFFFF" Margin="1,2" />
                        </ControlTemplate>
                      </Thumb.Template>
                    </Thumb>
                  </Track.Thumb>
                </Track>
              </Grid>
            </ControlTemplate>
            """);

        ResourceDictionary rd = new();
        Style sbStyle = new(typeof(ScrollBar));
        sbStyle.Setters.Add(new Setter(FrameworkElement.WidthProperty, 6.0));
        sbStyle.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 6.0));
        sbStyle.Setters.Add(new Setter(Control.TemplateProperty, s_minimalScrollBarTemplate));
        rd.Add(typeof(ScrollBar), sbStyle);
        return rd;
    }

    private static FontFamily ResolveBundledOrSystemFont(string preferredFamily, string fallbackChain)
    {
        try
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");
            if (Directory.Exists(fontsDir))
            {
                Uri baseUri = new(fontsDir.EndsWith(Path.DirectorySeparatorChar) ? fontsDir : fontsDir + Path.DirectorySeparatorChar);
                return new FontFamily(baseUri, $"./#{preferredFamily}, {fallbackChain}");
            }
        }
        catch
        {
            // Fallback cleanly to installed/system font stack.
        }
        return new FontFamily($"{preferredFamily}, {fallbackChain}");
    }
}
