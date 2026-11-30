using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Afterlight.Core;

namespace Afterlight.Studio.Views;

/// <summary>
/// Shared dark ink-black design tokens, accessible focus rings, segmented buttons, switches,
/// and low-contrast 1px border factories so Studio looks finished even with OS transparency disabled.
/// </summary>
internal static class StudioTheme
{
    public static readonly SolidColorBrush WindowBg = FrozenBrush(6, 7, 10);
    public static readonly SolidColorBrush SurfaceDark = FrozenBrush(14, 16, 23);
    public static readonly SolidColorBrush SurfaceElevated = FrozenBrush(19, 22, 31);
    public static readonly SolidColorBrush SurfacePill = FrozenBrush(24, 28, 39);
    public static readonly SolidColorBrush SurfacePillHover = FrozenBrush(34, 40, 56);
    public static readonly SolidColorBrush SurfaceAccentActive = FrozenBrush(234, 231, 240);
    public static readonly SolidColorBrush BorderSubtle = FrozenBrush(38, 43, 58);
    public static readonly SolidColorBrush BorderStrong = FrozenBrush(66, 75, 100);
    public static readonly SolidColorBrush FocusRingBrush = FrozenBrush(126, 174, 255);
    public static readonly SolidColorBrush TextPrimary = FrozenBrush(238, 236, 244);
    public static readonly SolidColorBrush TextSecondary = FrozenBrush(162, 164, 180);
    public static readonly SolidColorBrush TextMuted = FrozenBrush(112, 115, 132);
    public static readonly SolidColorBrush TextDarkOnLight = FrozenBrush(12, 14, 20);
    public static readonly SolidColorBrush AccentCoral = FrozenBrush(242, 114, 88);
    public static readonly SolidColorBrush AccentBlue = FrozenBrush(92, 136, 246);
    public static readonly SolidColorBrush AccentSpotify = FrozenBrush(46, 204, 113);

    public static readonly FontFamily UiSansFont = new("Segoe UI Variable Text, Segoe UI");

    public static SolidColorBrush FrozenBrush(byte r, byte g, byte b, byte a = 255)
    {
        SolidColorBrush brush = new(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    public static SolidColorBrush ToWpfBrush(RgbaColor c)
    {
        SolidColorBrush b = new(Color.FromArgb(
            (byte)Math.Clamp(c.A * 255f, 0f, 255f),
            (byte)Math.Clamp(c.R * 255f, 0f, 255f),
            (byte)Math.Clamp(c.G * 255f, 0f, 255f),
            (byte)Math.Clamp(c.B * 255f, 0f, 255f)));
        b.Freeze();
        return b;
    }

    public static Style CreateFocusVisualStyle(double cornerRadius = 8.0)
    {
        Style focusStyle = new(typeof(Control));
        FrameworkElementFactory border = new(typeof(Border));
        border.SetValue(Border.BorderBrushProperty, FocusRingBrush);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
        border.SetValue(Border.MarginProperty, new Thickness(-2));
        border.SetValue(UIElement.IsHitTestVisibleProperty, false);

        ControlTemplate template = new(typeof(Control)) { VisualTree = border };
        focusStyle.Setters.Add(new Setter(Control.TemplateProperty, template));
        return focusStyle;
    }

    public static Button CreatePillButton(
        string text,
        string accessibleName,
        ICommand? command = null,
        object? commandParameter = null,
        bool isPrimaryLight = false,
        double cornerRadius = 14,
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
            Foreground = isPrimaryLight ? TextDarkOnLight : TextPrimary,
            Background = isPrimaryLight ? SurfaceAccentActive : SurfacePill,
            BorderBrush = isPrimaryLight ? SurfaceAccentActive : BorderSubtle,
            BorderThickness = new Thickness(1),
            Padding = padding ?? new Thickness(12, 5, 12, 5),
            Cursor = Cursors.Hand,
            FocusVisualStyle = CreateFocusVisualStyle(cornerRadius),
        };
        AutomationProperties.SetName(btn, accessibleName);

        FrameworkElementFactory bd = new(typeof(Border), " pillBd");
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
        hover.Setters.Add(new Setter(Control.BackgroundProperty, isPrimaryLight ? FrozenBrush(255, 255, 255) : SurfacePillHover));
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
            FontSize = 12.0,
            Foreground = TextPrimary,
            Cursor = Cursors.Hand,
            FocusVisualStyle = CreateFocusVisualStyle(8),
            Margin = new Thickness(0, 3, 0, 3)
        };
        AutomationProperties.SetName(cb, accessibleName);

        // Sleek compact pill switch right-aligned opposite label
        FrameworkElementFactory grid = new(typeof(DockPanel));
        grid.SetValue(DockPanel.LastChildFillProperty, true);

        FrameworkElementFactory track = new(typeof(Border), "SwitchTrack");
        track.SetValue(DockPanel.DockProperty, Dock.Right);
        track.SetValue(FrameworkElement.WidthProperty, 34.0);
        track.SetValue(FrameworkElement.HeightProperty, 19.0);
        track.SetValue(Border.CornerRadiusProperty, new CornerRadius(9.5));
        track.SetValue(Border.BackgroundProperty, FrozenBrush(42, 47, 62));
        track.SetValue(Border.BorderBrushProperty, BorderSubtle);
        track.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        track.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        track.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 0, 0, 0));

        FrameworkElementFactory knob = new(typeof(Border), "SwitchKnob");
        knob.SetValue(FrameworkElement.WidthProperty, 13.0);
        knob.SetValue(FrameworkElement.HeightProperty, 13.0);
        knob.SetValue(Border.CornerRadiusProperty, new CornerRadius(6.5));
        knob.SetValue(Border.BackgroundProperty, Brushes.White);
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
        checkedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, AccentBlue, "SwitchTrack"));
        checkedTrigger.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "SwitchKnob"));
        tmpl.Triggers.Add(checkedTrigger);

        cb.Template = tmpl;
        cb.Checked += (_, _) => onToggled(true);
        cb.Unchecked += (_, _) => onToggled(false);
        return cb;
    }

    public static TextBlock CreateSectionHeader(string title) => new()
    {
        Text = title,
        FontFamily = UiSansFont,
        FontSize = 11.0,
        FontWeight = FontWeights.SemiBold,
        Foreground = TextMuted,
        Margin = new Thickness(0, 6, 0, 4)
    };

    public static Border CreateDivider() => new()
    {
        Height = 1,
        Background = BorderSubtle,
        Margin = new Thickness(0, 6, 0, 6)
    };

    private static ControlTemplate? s_sleekSliderTemplate;
    private static ControlTemplate? s_minimalScrollBarTemplate;

    public static Slider CreateSleekSlider(double min, double max, double value, string accessibleName)
    {
        s_sleekSliderTemplate ??= (ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Slider">
              <Grid Height="18" Background="Transparent">
                <Border Height="4" CornerRadius="2" Background="#343A4C" VerticalAlignment="Center" />
                <Track Name="PART_Track">
                  <Track.DecreaseRepeatButton>
                    <RepeatButton Command="Slider.DecreaseLarge" Opacity="0" Focusable="False" />
                  </Track.DecreaseRepeatButton>
                  <Track.IncreaseRepeatButton>
                    <RepeatButton Command="Slider.IncreaseLarge" Opacity="0" Focusable="False" />
                  </Track.IncreaseRepeatButton>
                  <Track.Thumb>
                    <Thumb Width="13" Height="13">
                      <Thumb.Template>
                        <ControlTemplate TargetType="Thumb">
                          <Border CornerRadius="6.5" Background="#FFFFFF" BorderBrush="#141822" BorderThickness="1" />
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
            Height = 18,
            Cursor = Cursors.Hand,
            FocusVisualStyle = CreateFocusVisualStyle(6),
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
                          <Border CornerRadius="3" Background="#90525A74" Margin="1,2,1,2" />
                        </ControlTemplate>
                      </Thumb.Template>
                    </Thumb>
                  </Track.Thumb>
                </Track>
              </Grid>
            </ControlTemplate>
            """);

        ResourceDictionary dict = new();
        Style sbStyle = new(typeof(ScrollBar));
        sbStyle.Setters.Add(new Setter(FrameworkElement.WidthProperty, 6.0));
        sbStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        sbStyle.Setters.Add(new Setter(Control.TemplateProperty, s_minimalScrollBarTemplate));
        dict.Add(typeof(ScrollBar), sbStyle);
        return dict;
    }
}
