using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Display;
using Afterlight.Rendering.Lighting;
using Afterlight.Studio.Views;

namespace Afterlight.Studio.Controls;

public enum PillButtonVariant
{
    Primary,
    Glass,
    Ghost,
    Danger
}

public enum PillButtonSize
{
    Sm28 = 28,
    Md36 = 36,
    Lg44 = 44
}

/// <summary>
/// U3 GlassPanel: GlassPop fill, hairline Stroke, 1 px inner top highlight, radius 16–20,
/// optional soft elevation shadow strictly for floating panels.
/// </summary>
public sealed class GlassPanel : Border
{
    private readonly Border _topHighlight;
    private readonly ContentPresenter _contentHost;

    public GlassPanel(double cornerRadius = 16, Thickness? padding = null, bool isFloating = false, Brush? background = null)
    {
        CornerRadius = new CornerRadius(cornerRadius);
        Background = background ?? StudioTheme.GlassPop;
        BorderBrush = StudioTheme.Stroke;
        BorderThickness = new Thickness(1);
        SnapsToDevicePixels = true;

        if (isFloating)
        {
            Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 36,
                ShadowDepth = 12,
                Opacity = 0.55,
                Direction = 270
            };
        }

        Grid inner = new();
        _topHighlight = new Border
        {
            Height = 1,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(cornerRadius * 0.55, 0, cornerRadius * 0.55, 0),
            Background = StudioTheme.InnerTopHighlight,
            IsHitTestVisible = false
        };
        _contentHost = new ContentPresenter
        {
            Margin = padding ?? new Thickness(16)
        };

        inner.Children.Add(_contentHost);
        inner.Children.Add(_topHighlight);
        base.Child = inner;
    }

    public object? PanelContent
    {
        get => _contentHost.Content;
        set => _contentHost.Content = value;
    }
}

/// <summary>
/// U3 PillButton: heights 28/36/44; Primary (white fill / black text), Glass, Ghost, Danger;
/// optional icon + label + non-shifting loading indicator.
/// </summary>
public sealed class PillButton : Button
{
    private readonly TextBlock _iconText;
    private readonly TextBlock _labelText;
    private readonly Ellipse _spinnerDot;
    private PillButtonVariant _variant;
    private bool _isLoading;
    private bool _isActive;

    public PillButton(
        string label,
        string accessibleName,
        PillButtonVariant variant = PillButtonVariant.Glass,
        PillButtonSize size = PillButtonSize.Md36,
        string? iconGlyph = null,
        ICommand? command = null,
        object? commandParameter = null)
    {
        _variant = variant;
        Command = command;
        CommandParameter = commandParameter;
        Height = (double)size;
        MinHeight = (double)size;
        FontFamily = StudioTheme.UiSansFont;
        FontSize = size == PillButtonSize.Sm28 ? 11.5 : (size == PillButtonSize.Lg44 ? 13.5 : 12.5);
        FontWeight = variant == PillButtonVariant.Primary ? FontWeights.SemiBold : FontWeights.Medium;
        Padding = size == PillButtonSize.Sm28
            ? new Thickness(11, 0, 11, 0)
            : (size == PillButtonSize.Lg44 ? new Thickness(18, 0, 18, 0) : new Thickness(14, 0, 14, 0));
        Cursor = Cursors.Hand;
        BorderThickness = new Thickness(1);
        FocusVisualStyle = StudioTheme.CreateFocusVisualStyle((double)size * 0.5);
        AutomationProperties.SetName(this, accessibleName);

        Grid contentGrid = new();
        StackPanel row = new()
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        _iconText = new TextBlock
        {
            Text = iconGlyph ?? string.Empty,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = FontSize + 0.5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = string.IsNullOrEmpty(iconGlyph) ? new Thickness(0) : new Thickness(0, 0, 6, 0),
            Visibility = string.IsNullOrEmpty(iconGlyph) ? Visibility.Collapsed : Visibility.Visible
        };
        _labelText = new TextBlock
        {
            Text = label,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = FontSize,
            FontWeight = FontWeight,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(_iconText);
        row.Children.Add(_labelText);

        _spinnerDot = new Ellipse
        {
            Width = 10,
            Height = 10,
            StrokeThickness = 2,
            StrokeDashArray = new DoubleCollection([2.5, 1.5]),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };

        contentGrid.Children.Add(row);
        contentGrid.Children.Add(_spinnerDot);
        Content = contentGrid;

        BuildTemplate((double)size * 0.5);
        ApplyPalette();
    }

    public string Label
    {
        get => _labelText.Text;
        set => _labelText.Text = value;
    }

    public string IconGlyph
    {
        get => _iconText.Text;
        set
        {
            _iconText.Text = value;
            bool has = !string.IsNullOrEmpty(value);
            _iconText.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            _iconText.Margin = has ? new Thickness(0, 0, 6, 0) : new Thickness(0);
        }
    }

    public PillButtonVariant Variant
    {
        get => _variant;
        set { _variant = value; ApplyPalette(); }
    }

    public bool IsActive
    {
        get => _isActive;
        set { _isActive = value; ApplyPalette(); }
    }

    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            _isLoading = value;
            _iconText.Opacity = value ? 0 : 1;
            _labelText.Opacity = value ? 0 : 1;
            _spinnerDot.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            IsHitTestVisible = !value;
        }
    }

    private void BuildTemplate(double radius)
    {
        FrameworkElementFactory bd = new(typeof(Border), "bd");
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(BorderBrushProperty));
        bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(BorderThicknessProperty));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));

        FrameworkElementFactory cp = new(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty, new TemplateBindingExtension(HorizontalContentAlignmentProperty));
        cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);

        ControlTemplate tmpl = new(typeof(Button)) { VisualTree = bd };
        Trigger hover = new() { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(OpacityProperty, 0.96));
        hover.Setters.Add(new Setter(Border.BorderBrushProperty, StudioTheme.StrokeHi, "bd"));
        tmpl.Triggers.Add(hover);

        Trigger pressed = new() { Property = IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(OpacityProperty, 0.84));
        tmpl.Triggers.Add(pressed);

        Trigger disabled = new() { Property = IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(OpacityProperty, 0.40));
        tmpl.Triggers.Add(disabled);

        Template = tmpl;
    }

    private void ApplyPalette()
    {
        if (_isActive && _variant == PillButtonVariant.Glass)
        {
            Background = StudioTheme.FrozenBrush(255, 143, 168, 34);
            BorderBrush = StudioTheme.Accent;
            Foreground = StudioTheme.Text1;
            _spinnerDot.Stroke = StudioTheme.Text1;
            return;
        }

        switch (_variant)
        {
            case PillButtonVariant.Primary:
                Background = StudioTheme.FrozenBrush(244, 245, 250);
                BorderBrush = StudioTheme.FrozenBrush(244, 245, 250);
                Foreground = StudioTheme.TextDarkOnLight;
                _spinnerDot.Stroke = StudioTheme.TextDarkOnLight;
                break;
            case PillButtonVariant.Ghost:
                Background = Brushes.Transparent;
                BorderBrush = Brushes.Transparent;
                Foreground = StudioTheme.Text2;
                _spinnerDot.Stroke = StudioTheme.Text2;
                break;
            case PillButtonVariant.Danger:
                Background = StudioTheme.DangerBg;
                BorderBrush = StudioTheme.DangerStroke;
                Foreground = StudioTheme.Err;
                _spinnerDot.Stroke = StudioTheme.Err;
                break;
            default:
                Background = StudioTheme.Glass;
                BorderBrush = StudioTheme.Stroke;
                Foreground = StudioTheme.Text1;
                _spinnerDot.Stroke = StudioTheme.Text1;
                break;
        }
    }
}

/// <summary>
/// U3 IconButton: 36 px circle, Glass fill, active accent ring, tooltip with optional shortcut key chip.
/// </summary>
public sealed class IconButton : Button
{
    private bool _isActive;

    public IconButton(
        string glyph,
        string accessibleName,
        string? tooltipText = null,
        string? shortcutKey = null,
        double diameter = 36,
        ICommand? command = null,
        object? commandParameter = null)
    {
        Width = diameter;
        Height = diameter;
        Command = command;
        CommandParameter = commandParameter;
        Content = new TextBlock
        {
            Text = glyph,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = diameter >= 48 ? 19 : 15,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        Foreground = StudioTheme.Text1;
        Background = StudioTheme.Glass;
        BorderBrush = StudioTheme.Stroke;
        BorderThickness = new Thickness(1);
        Cursor = Cursors.Hand;
        FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(diameter * 0.5);
        AutomationProperties.SetName(this, accessibleName);

        if (!string.IsNullOrWhiteSpace(tooltipText))
        {
            StackPanel tip = new() { Orientation = Orientation.Horizontal };
            tip.Children.Add(new TextBlock { Text = tooltipText, VerticalAlignment = VerticalAlignment.Center });
            if (!string.IsNullOrWhiteSpace(shortcutKey))
            {
                KbdChip kbd = new(shortcutKey) { Margin = new Thickness(8, 0, 0, 0) };
                tip.Children.Add(kbd);
            }
            ToolTip = tip;
        }

        FrameworkElementFactory bd = new(typeof(Border), "bd");
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(BorderBrushProperty));
        bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(BorderThicknessProperty));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(diameter * 0.5));

        FrameworkElementFactory cp = new(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty, new TemplateBindingExtension(HorizontalContentAlignmentProperty));
        cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);

        ControlTemplate tmpl = new(typeof(Button)) { VisualTree = bd };
        Trigger hover = new() { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, StudioTheme.GlassHi, "bd"));
        hover.Setters.Add(new Setter(Border.BorderBrushProperty, StudioTheme.StrokeHi, "bd"));
        tmpl.Triggers.Add(hover);

        Trigger disabled = new() { Property = IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(OpacityProperty, 0.40));
        tmpl.Triggers.Add(disabled);

        Template = tmpl;
    }

    public bool IsActive
    {
        get => _isActive;
        set
        {
            _isActive = value;
            Background = value ? StudioTheme.FrozenBrush(255, 143, 168, 36) : StudioTheme.Glass;
            BorderBrush = value ? StudioTheme.Accent : StudioTheme.Stroke;
        }
    }
}

/// <summary>
/// U3 FullscreenButton: pill with fullscreen glyph + "Fullscreen", tooltip "F11".
/// </summary>
public sealed class FullscreenButton : ContentControl
{
    public PillButton Button { get; }

    public FullscreenButton(ICommand? command = null)
    {
        Button = new PillButton("Fullscreen", "Toggle Fullscreen stage (F11)", PillButtonVariant.Glass, PillButtonSize.Sm28, iconGlyph: "⛶", command: command);
        StackPanel tip = new() { Orientation = Orientation.Horizontal };
        tip.Children.Add(new TextBlock { Text = "Enter or exit Fullscreen stage", VerticalAlignment = VerticalAlignment.Center });
        tip.Children.Add(new KbdChip("F11") { Margin = new Thickness(8, 0, 0, 0) });
        Button.ToolTip = tip;
        Content = Button;
    }

    public void SetActive(bool active)
    {
        Button.IsActive = active;
        Button.Label = active ? "Exit Fullscreen" : "Fullscreen";
    }
}

/// <summary>
/// U3 ToggleSwitch (44x26, 22 px glass thumb, spring slide honoring reduced-motion) + ToggleRow.
/// </summary>
public sealed class ToggleSwitch : Border
{
    private readonly Border _thumb;
    private readonly TranslateTransform _thumbTransform;
    private bool _isChecked;
    private bool _suppressEvent;

    public ToggleSwitch(string accessibleName, bool initialChecked = false, bool useAccentRose = false)
    {
        UseAccentRose = useAccentRose;
        Width = 44;
        Height = 26;
        CornerRadius = new CornerRadius(13);
        BorderThickness = new Thickness(1);
        Cursor = Cursors.Hand;
        Focusable = true;
        FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(13);
        AutomationProperties.SetName(this, accessibleName);

        _thumbTransform = new TranslateTransform();
        _thumb = new Border
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(10),
            Background = StudioTheme.FrozenBrush(248, 249, 252),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 0, 0),
            RenderTransform = _thumbTransform
        };
        Child = _thumb;

        MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            SetChecked(!_isChecked, raiseEvent: true, animate: true);
        };
        KeyDown += (_, e) =>
        {
            if (e.Key is Key.Space or Key.Enter)
            {
                e.Handled = true;
                SetChecked(!_isChecked, raiseEvent: true, animate: true);
            }
        };

        SetChecked(initialChecked, raiseEvent: false, animate: false);
    }

    public event Action<bool>? Toggled;

    public bool UseAccentRose { get; set; }
    public bool ReducedMotion { get; set; }

    public bool IsChecked
    {
        get => _isChecked;
        set => SetChecked(value, raiseEvent: false, animate: true);
    }

    private void SetChecked(bool value, bool raiseEvent, bool animate)
    {
        bool changed = _isChecked != value;
        _isChecked = value;

        Brush onBrush = UseAccentRose ? StudioTheme.Accent : StudioTheme.AccentEnd;
        Background = value ? onBrush : StudioTheme.FrozenBrush(255, 255, 255, 22);
        BorderBrush = value ? onBrush : StudioTheme.Stroke;

        double targetX = value ? 18.0 : 0.0;
        if (animate && !ReducedMotion && IsLoaded)
        {
            var anim = new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new ExponentialEase { Exponent = 4.5, EasingMode = EasingMode.EaseOut }
            };
            _thumbTransform.BeginAnimation(TranslateTransform.XProperty, anim);
        }
        else
        {
            _thumbTransform.BeginAnimation(TranslateTransform.XProperty, null);
            _thumbTransform.X = targetX;
        }

        if (changed && raiseEvent && !_suppressEvent)
        {
            Toggled?.Invoke(_isChecked);
        }
    }

    public void SetCheckedSilently(bool value)
    {
        _suppressEvent = true;
        SetChecked(value, raiseEvent: false, animate: false);
        _suppressEvent = false;
    }
}

public sealed class ToggleRow : Grid
{
    public ToggleSwitch Switch { get; }

    public ToggleRow(string label, string? description, bool initialChecked, Action<bool> onToggled, bool useAccentRose = false)
    {
        Margin = new Thickness(0, 4, 0, 4);
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel textCol = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        textCol.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            Foreground = StudioTheme.Text1,
            TextWrapping = TextWrapping.Wrap
        });
        if (!string.IsNullOrWhiteSpace(description))
        {
            textCol.Children.Add(new TextBlock
            {
                Text = description,
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 11.0,
                Foreground = StudioTheme.Text3,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            });
        }

        Switch = new ToggleSwitch(label, initialChecked, useAccentRose);
        Switch.Toggled += onToggled;
        SetColumn(Switch, 1);

        Children.Add(textCol);
        Children.Add(Switch);
    }
}

/// <summary>
/// U3 SliderPlus: 3 px track, 18 px glass thumb, filled accent track, live value readout,
/// optional end icons, double-click to reset, and optional logarithmic scale (for 3–60 s).
/// </summary>
public sealed class SliderPlus : StackPanel
{
    private readonly Slider _slider;
    private readonly TextBlock _valueBadge;
    private readonly double _min;
    private readonly double _max;
    private readonly double _defaultValue;
    private readonly bool _logScale;
    private readonly Func<double, string> _formatter;
    private bool _suppress;

    public SliderPlus(
        string label,
        double min,
        double max,
        double value,
        double defaultValue,
        Func<double, string> formatter,
        Action<double> onChanged,
        bool logScale = false,
        string? leftIcon = null,
        string? rightIcon = null,
        string? hint = null)
    {
        _min = min;
        _max = max;
        _defaultValue = defaultValue;
        _logScale = logScale && min > 0 && max > min;
        _formatter = formatter;
        Margin = new Thickness(0, 5, 0, 6);

        DockPanel header = new() { Margin = new Thickness(0, 0, 0, 3) };
        _valueBadge = new TextBlock
        {
            Text = formatter(value),
            FontFamily = StudioTheme.MonoFont,
            FontSize = 11.5,
            Foreground = StudioTheme.Text2,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(_valueBadge, Dock.Right);
        header.Children.Add(_valueBadge);
        header.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.0,
            FontWeight = FontWeights.Medium,
            Foreground = StudioTheme.Text1,
            VerticalAlignment = VerticalAlignment.Center
        });
        Children.Add(header);

        Grid trackRow = new();
        trackRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        trackRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        trackRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        if (!string.IsNullOrEmpty(leftIcon))
        {
            TextBlock li = new()
            {
                Text = leftIcon,
                FontSize = 11,
                Foreground = StudioTheme.Text3,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            trackRow.Children.Add(li);
        }

        double sliderMin = _logScale ? 0.0 : min;
        double sliderMax = _logScale ? 1.0 : max;
        double sliderVal = _logScale ? ValueToNormalizedLog(value) : Math.Clamp(value, min, max);
        _slider = StudioTheme.CreateSleekSlider(sliderMin, sliderMax, sliderVal, label);
        Grid.SetColumn(_slider, 1);
        trackRow.Children.Add(_slider);

        if (!string.IsNullOrEmpty(rightIcon))
        {
            TextBlock ri = new()
            {
                Text = rightIcon,
                FontSize = 13,
                Foreground = StudioTheme.Text2,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0)
            };
            Grid.SetColumn(ri, 2);
            trackRow.Children.Add(ri);
        }

        Children.Add(trackRow);

        if (!string.IsNullOrWhiteSpace(hint))
        {
            Children.Add(new TextBlock
            {
                Text = hint,
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 11.0,
                Foreground = StudioTheme.Text3,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            });
        }

        _slider.ValueChanged += (_, _) =>
        {
            if (_suppress) return;
            double v = _logScale ? NormalizedLogToValue(_slider.Value) : _slider.Value;
            _valueBadge.Text = _formatter(v);
            onChanged(v);
        };

        _slider.MouseDoubleClick += (_, _) =>
        {
            SetValueSilently(_defaultValue);
            onChanged(_defaultValue);
        };
    }

    public void SetValueSilently(double value)
    {
        _suppress = true;
        double clamped = Math.Clamp(value, _min, _max);
        _slider.Value = _logScale ? ValueToNormalizedLog(clamped) : clamped;
        _valueBadge.Text = _formatter(clamped);
        _suppress = false;
    }

    private double ValueToNormalizedLog(double v)
    {
        double clamped = Math.Clamp(v, _min, _max);
        return Math.Log(clamped / _min) / Math.Log(_max / _min);
    }

    private double NormalizedLogToValue(double u) =>
        _min * Math.Pow(_max / _min, Math.Clamp(u, 0.0, 1.0));
}

/// <summary>
/// U3 Stepper: − value + with 28 px dark circular buttons and clamping.
/// </summary>
public sealed class Stepper : DockPanel
{
    private readonly TextBlock _valueText;
    private readonly int _min;
    private readonly int _max;
    private int _value;

    public Stepper(string label, int min, int max, int initialValue, Action<int> onChanged, string suffix = "")
    {
        _min = min;
        _max = max;
        _value = Math.Clamp(initialValue, min, max);
        Margin = new Thickness(0, 4, 0, 4);

        StackPanel controls = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        SetDock(controls, Dock.Right);

        IconButton minus = new("−", $"Decrease {label}", diameter: 28);
        _valueText = new TextBlock
        {
            Text = $"{_value}{suffix}",
            FontFamily = StudioTheme.MonoFont,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = StudioTheme.Text1,
            MinWidth = 34,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        IconButton plus = new("+", $"Increase {label}", diameter: 28);

        minus.Click += (_, _) =>
        {
            if (_value > _min)
            {
                _value--;
                _valueText.Text = $"{_value}{suffix}";
                onChanged(_value);
            }
        };
        plus.Click += (_, _) =>
        {
            if (_value < _max)
            {
                _value++;
                _valueText.Text = $"{_value}{suffix}";
                onChanged(_value);
            }
        };

        controls.Children.Add(minus);
        controls.Children.Add(_valueText);
        controls.Children.Add(plus);
        Children.Add(controls);

        Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            Foreground = StudioTheme.Text1,
            VerticalAlignment = VerticalAlignment.Center
        });
    }

    public void SetValueSilently(int value, string suffix = "")
    {
        _value = Math.Clamp(value, _min, _max);
        _valueText.Text = $"{_value}{suffix}";
    }
}

/// <summary>
/// U3 GlassDropdown: pill showing active value + chevron, glass popup list with checkmark, Esc to close.
/// </summary>
public sealed class GlassDropdown : Grid
{
    private readonly Button _triggerBtn;
    private readonly TextBlock _selectedText;
    private readonly Popup _popup;
    private readonly StackPanel _listPanel;
    private readonly IReadOnlyList<string> _items;
    private readonly Action<int> _onSelected;
    private int _selectedIndex;

    public GlassDropdown(string accessibleName, IReadOnlyList<string> items, int selectedIndex, Action<int> onSelected)
    {
        _items = items;
        _selectedIndex = Math.Clamp(selectedIndex, 0, Math.Max(0, items.Count - 1));
        _onSelected = onSelected;

        _selectedText = new TextBlock
        {
            Text = items.Count > 0 ? items[_selectedIndex] : string.Empty,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.0,
            FontWeight = FontWeights.Medium,
            Foreground = StudioTheme.Text1,
            VerticalAlignment = VerticalAlignment.Center
        };

        DockPanel triggerInner = new() { LastChildFill = true };
        TextBlock chevron = new()
        {
            Text = "⌄",
            FontSize = 12,
            Foreground = StudioTheme.Text2,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 2)
        };
        DockPanel.SetDock(chevron, Dock.Right);
        triggerInner.Children.Add(chevron);
        triggerInner.Children.Add(_selectedText);

        _triggerBtn = new Button
        {
            Content = triggerInner,
            Height = 32,
            Background = StudioTheme.Glass,
            BorderBrush = StudioTheme.Stroke,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 0, 10, 0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Cursor = Cursors.Hand,
            FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(12)
        };
        AutomationProperties.SetName(_triggerBtn, accessibleName);

        FrameworkElementFactory bd = new(typeof(Border));
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        FrameworkElementFactory cp = new(typeof(ContentPresenter));
        cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        _triggerBtn.Template = new ControlTemplate(typeof(Button)) { VisualTree = bd };

        _listPanel = new StackPanel();
        GlassPanel popupCard = new(14, new Thickness(6), isFloating: true) { MinWidth = 170, PanelContent = _listPanel };
        _popup = new Popup
        {
            PlacementTarget = _triggerBtn,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 4,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = popupCard
        };

        _triggerBtn.Click += (_, _) =>
        {
            RebuildList();
            _popup.IsOpen = !_popup.IsOpen;
        };
        _popup.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                _popup.IsOpen = false;
                e.Handled = true;
            }
        };

        Children.Add(_triggerBtn);
        Children.Add(_popup);
    }

    public void SetSelectedIndexSilently(int index)
    {
        if (_items.Count == 0) return;
        _selectedIndex = Math.Clamp(index, 0, _items.Count - 1);
        _selectedText.Text = _items[_selectedIndex];
    }

    private void RebuildList()
    {
        _listPanel.Children.Clear();
        for (int i = 0; i < _items.Count; i++)
        {
            int idx = i;
            bool isSel = idx == _selectedIndex;
            PillButton row = new(
                isSel ? $"✓  {_items[idx]}" : $"    {_items[idx]}",
                _items[idx],
                isSel ? PillButtonVariant.Glass : PillButtonVariant.Ghost,
                PillButtonSize.Sm28)
            {
                HorizontalContentAlignment = HorizontalAlignment.Left,
                IsActive = isSel,
                Margin = new Thickness(0, 1, 0, 1)
            };
            row.Click += (_, _) =>
            {
                _selectedIndex = idx;
                _selectedText.Text = _items[idx];
                _popup.IsOpen = false;
                _onSelected(idx);
            };
            _listPanel.Children.Add(row);
        }
    }
}

/// <summary>
/// U3 SegmentedControl: glass track with crisp highlighted active segment pill.
/// </summary>
public sealed class SegmentedControl : Border
{
    private readonly List<Button> _buttons = [];
    private int _selectedIndex;

    public SegmentedControl(string accessibleName, IReadOnlyList<string> options, int initialIndex, Action<int> onChanged)
    {
        Background = StudioTheme.Glass;
        BorderBrush = StudioTheme.Stroke;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(12);
        Padding = new Thickness(3);
        AutomationProperties.SetName(this, accessibleName);

        UniformGrid grid = new() { Rows = 1, Columns = Math.Max(1, options.Count) };
        _selectedIndex = Math.Clamp(initialIndex, 0, Math.Max(0, options.Count - 1));

        for (int i = 0; i < options.Count; i++)
        {
            int idx = i;
            Button btn = new()
            {
                Content = options[idx],
                Height = 26,
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 11.5,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(0),
                FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(9)
            };
            AutomationProperties.SetName(btn, $"{accessibleName}: {options[idx]}");

            FrameworkElementFactory bd = new(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            FrameworkElementFactory cp = new(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            btn.Template = new ControlTemplate(typeof(Button)) { VisualTree = bd };

            btn.Click += (_, _) =>
            {
                if (_selectedIndex != idx)
                {
                    _selectedIndex = idx;
                    RefreshVisuals();
                    onChanged(idx);
                }
            };
            _buttons.Add(btn);
            grid.Children.Add(btn);
        }

        Child = grid;
        RefreshVisuals();
    }

    public void SetSelectedIndexSilently(int index)
    {
        if (_buttons.Count == 0) return;
        _selectedIndex = Math.Clamp(index, 0, _buttons.Count - 1);
        RefreshVisuals();
    }

    private void RefreshVisuals()
    {
        for (int i = 0; i < _buttons.Count; i++)
        {
            bool active = i == _selectedIndex;
            _buttons[i].Background = active ? StudioTheme.GlassHi : Brushes.Transparent;
            _buttons[i].Foreground = active ? StudioTheme.Text1 : StudioTheme.Text3;
            _buttons[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
        }
    }
}

/// <summary>
/// U3 TabStrip: 6 Inspector tabs with sliding accent pill/underline indicator (260 ms) and Ctrl+1..6 tooltips.
/// </summary>
public sealed class TabStrip : Grid
{
    private readonly List<Button> _tabs = [];
    private readonly Border _indicator;
    private readonly TranslateTransform _indicatorX = new();
    private int _selectedIndex;

    public TabStrip(IReadOnlyList<string> labels, int initialIndex, Action<int> onSelected)
    {
        Height = 36;
        Margin = new Thickness(0, 0, 0, 8);

        Border bg = new()
        {
            Background = StudioTheme.Glass,
            BorderBrush = StudioTheme.Stroke,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12)
        };
        Children.Add(bg);

        UniformGrid grid = new() { Rows = 1, Columns = Math.Max(1, labels.Count), Margin = new Thickness(3) };
        _selectedIndex = Math.Clamp(initialIndex, 0, Math.Max(0, labels.Count - 1));

        for (int i = 0; i < labels.Count; i++)
        {
            int idx = i;
            Button btn = new()
            {
                Content = labels[idx],
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 11.5,
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                ToolTip = $"{labels[idx]} (Ctrl+{idx + 1})",
                FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(9)
            };
            AutomationProperties.SetName(btn, $"{labels[idx]} inspector tab");

            FrameworkElementFactory bd = new(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            FrameworkElementFactory cp = new(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            btn.Template = new ControlTemplate(typeof(Button)) { VisualTree = bd };

            btn.Click += (_, _) =>
            {
                SelectIndex(idx, animate: true);
                onSelected(idx);
            };
            _tabs.Add(btn);
            grid.Children.Add(btn);
        }

        _indicator = new Border
        {
            Height = 2.5,
            CornerRadius = new CornerRadius(1.25),
            Background = StudioTheme.AccentGradient,
            VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(8, 0, 8, 2),
            RenderTransform = _indicatorX,
            IsHitTestVisible = false
        };

        Children.Add(grid);
        Children.Add(_indicator);

        SizeChanged += (_, _) => PositionIndicator(animate: false);
        SelectIndex(_selectedIndex, animate: false);
    }

    public bool ReducedMotion { get; set; }

    public void SelectIndex(int index, bool animate = true)
    {
        if (_tabs.Count == 0) return;
        _selectedIndex = Math.Clamp(index, 0, _tabs.Count - 1);
        for (int i = 0; i < _tabs.Count; i++)
        {
            bool active = i == _selectedIndex;
            _tabs[i].Background = active ? StudioTheme.GlassHi : Brushes.Transparent;
            _tabs[i].Foreground = active ? StudioTheme.Text1 : StudioTheme.Text3;
            _tabs[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
        }
        PositionIndicator(animate);
    }

    private void PositionIndicator(bool animate)
    {
        if (_tabs.Count == 0 || ActualWidth <= 16) return;
        double slotW = (ActualWidth - 6) / _tabs.Count;
        _indicator.Width = Math.Max(14, slotW - 14);
        double targetX = _selectedIndex * slotW;
        if (animate && !ReducedMotion && IsLoaded)
        {
            var anim = new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(260))
            {
                EasingFunction = new ExponentialEase { Exponent = 4.5, EasingMode = EasingMode.EaseOut }
            };
            _indicatorX.BeginAnimation(TranslateTransform.XProperty, anim);
        }
        else
        {
            _indicatorX.BeginAnimation(TranslateTransform.XProperty, null);
            _indicatorX.X = targetX;
        }
    }
}

/// <summary>
/// U3 PaletteStrip: Seven live OKLCH role swatches (bg, ink, accent1, accent2, glow1, glow2, signal) with tooltips.
/// </summary>
public sealed class PaletteStrip : Border
{
    private static readonly string[] RoleNames = ["bg", "ink", "accent1", "accent2", "glow1", "glow2", "signal"];
    private readonly Border[] _swatches = new Border[7];

    public PaletteStrip()
    {
        Background = StudioTheme.Glass;
        BorderBrush = StudioTheme.Stroke;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(12);
        Padding = new Thickness(6);
        AutomationProperties.SetName(this, "Live song color palette strip");

        UniformGrid grid = new() { Rows = 1, Columns = 7 };
        for (int i = 0; i < 7; i++)
        {
            StackPanel cell = new() { Margin = new Thickness(2, 0, 2, 0) };
            Border sw = new()
            {
                Height = 22,
                CornerRadius = new CornerRadius(6),
                BorderBrush = StudioTheme.Stroke,
                BorderThickness = new Thickness(1)
            };
            TextBlock lbl = new()
            {
                Text = RoleNames[i],
                FontFamily = StudioTheme.MonoFont,
                FontSize = 9.0,
                Foreground = StudioTheme.Text3,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 3, 0, 0)
            };
            _swatches[i] = sw;
            cell.Children.Add(sw);
            cell.Children.Add(lbl);
            grid.Children.Add(cell);
        }
        Child = grid;
    }

    public void UpdatePalette(ScenePalette pal)
    {
        RgbaColor[] colors = [pal.Bg, pal.Ink, pal.Accent1, pal.Accent2, pal.Glow1, pal.Glow2, pal.Signal];
        for (int i = 0; i < 7; i++)
        {
            _swatches[i].Background = StudioTheme.ToWpfBrush(colors[i]);
            _swatches[i].ToolTip = $"{RoleNames[i]} · {StudioTheme.ToHex(colors[i])}";
        }
    }
}

/// <summary>
/// U3 LightPresetCard: visual mini-orbit thumbnail + preset name + selected accent ring.
/// </summary>
public sealed class LightPresetCard : Button
{
    private readonly Border _frame;

    public LightPresetCard(PerimeterLightPreset preset, RgbaColor c1, RgbaColor c2, bool isSelected, Action<PerimeterLightPreset> onClick)
    {
        Preset = preset;
        Height = 56;
        Margin = new Thickness(3);
        Cursor = Cursors.Hand;
        Background = Brushes.Transparent;
        BorderThickness = new Thickness(0);
        FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(12);
        AutomationProperties.SetName(this, $"{preset} lighting preset");

        _frame = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = StudioTheme.Bg1,
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(8, 6, 8, 6)
        };

        StackPanel stack = new() { VerticalAlignment = VerticalAlignment.Center };

        // Mini perimeter ring swatch previewing the 2-color orbit palette
        Border miniOrbit = new()
        {
            Height = 20,
            CornerRadius = new CornerRadius(6),
            Background = StudioTheme.Bg0,
            BorderThickness = new Thickness(2.2),
            BorderBrush = StudioTheme.CreateFrozenGradient(
                StudioTheme.ToWpfColor(c1),
                StudioTheme.ToWpfColor(c2),
                new Point(0, 0),
                new Point(1, 1)),
            Margin = new Thickness(0, 0, 0, 4)
        };
        TextBlock nameText = new()
        {
            Text = preset.ToString(),
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.0,
            FontWeight = FontWeights.Medium,
            Foreground = StudioTheme.Text1,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        stack.Children.Add(miniOrbit);
        stack.Children.Add(nameText);
        _frame.Child = stack;

        Content = _frame;
        Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
        Click += (_, _) => onClick(preset);
        SetSelected(isSelected);
    }

    public PerimeterLightPreset Preset { get; }

    public void SetSelected(bool selected)
    {
        _frame.BorderBrush = selected ? StudioTheme.Accent : StudioTheme.Stroke;
        _frame.Background = selected ? StudioTheme.GlassHi : StudioTheme.Bg1;
    }
}

/// <summary>
/// U3 WeightSplit: Two-ended bar with draggable divider and live percentages (Primary vs Secondary mix).
/// </summary>
public sealed class WeightSplit : StackPanel
{
    private readonly Grid _bar;
    private readonly ColumnDefinition _leftCol;
    private readonly ColumnDefinition _rightCol;
    private readonly TextBlock _pctText;
    private readonly Border _leftFill;
    private readonly Border _rightFill;
    private double _ratio;
    private bool _dragging;

    public WeightSplit(string leftLabel, string rightLabel, double initialRatio, Action<double> onChanged, RgbaColor? leftColor = null, RgbaColor? rightColor = null)
    {
        _ratio = Math.Clamp(initialRatio, 0.15, 0.85);
        Margin = new Thickness(0, 5, 0, 6);

        DockPanel header = new() { Margin = new Thickness(0, 0, 0, 4) };
        _pctText = new TextBlock
        {
            FontFamily = StudioTheme.MonoFont,
            FontSize = 11.0,
            Foreground = StudioTheme.Text2
        };
        DockPanel.SetDock(_pctText, Dock.Right);
        header.Children.Add(_pctText);
        header.Children.Add(new TextBlock
        {
            Text = $"{leftLabel} / {rightLabel}",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.0,
            FontWeight = FontWeights.Medium,
            Foreground = StudioTheme.Text1
        });
        Children.Add(header);

        _bar = new Grid { Height = 18, Cursor = Cursors.SizeWE };
        _leftCol = new ColumnDefinition();
        _rightCol = new ColumnDefinition();
        _bar.ColumnDefinitions.Add(_leftCol);
        _bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        _bar.ColumnDefinitions.Add(_rightCol);

        _leftFill = new Border
        {
            Height = 8,
            CornerRadius = new CornerRadius(4, 0, 0, 4),
            Background = StudioTheme.ToWpfBrush(leftColor ?? RgbaColor.FromHex("#FF8FA8")),
            VerticalAlignment = VerticalAlignment.Center
        };
        Border handle = new()
        {
            Width = 6,
            Height = 16,
            CornerRadius = new CornerRadius(3),
            Background = StudioTheme.FrozenBrush(245, 246, 250),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(handle, 1);

        _rightFill = new Border
        {
            Height = 8,
            CornerRadius = new CornerRadius(0, 4, 4, 0),
            Background = StudioTheme.ToWpfBrush(rightColor ?? RgbaColor.FromHex("#8A7BFF")),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_rightFill, 2);

        _bar.Children.Add(_leftFill);
        _bar.Children.Add(handle);
        _bar.Children.Add(_rightFill);
        Children.Add(_bar);

        void UpdateFromPoint(Point pt)
        {
            if (_bar.ActualWidth <= 10) return;
            _ratio = Math.Clamp(pt.X / _bar.ActualWidth, 0.15, 0.85);
            ApplyRatio();
            onChanged(_ratio);
        }

        _bar.MouseLeftButtonDown += (_, e) => { _dragging = true; _bar.CaptureMouse(); UpdateFromPoint(e.GetPosition(_bar)); };
        _bar.MouseMove += (_, e) => { if (_dragging) UpdateFromPoint(e.GetPosition(_bar)); };
        _bar.MouseLeftButtonUp += (_, _) => { _dragging = false; _bar.ReleaseMouseCapture(); };

        ApplyRatio();
    }

    public void UpdateColors(RgbaColor left, RgbaColor right)
    {
        _leftFill.Background = StudioTheme.ToWpfBrush(left);
        _rightFill.Background = StudioTheme.ToWpfBrush(right);
    }

    private void ApplyRatio()
    {
        _leftCol.Width = new GridLength(_ratio, GridUnitType.Star);
        _rightCol.Width = new GridLength(1.0 - _ratio, GridUnitType.Star);
        int l = (int)Math.Round(_ratio * 100);
        _pctText.Text = $"{l}% · {100 - l}%";
    }
}

/// <summary>
/// U3 MonitorMap: Scaled diagram of real displays with number badges, Primary tag, click routing toggle, and Identify.
/// </summary>
public sealed class MonitorMap : Border
{
    private readonly Canvas _canvas;

    public MonitorMap()
    {
        Height = 128;
        Background = StudioTheme.Bg1;
        BorderBrush = StudioTheme.Stroke;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(14);
        ClipToBounds = true;
        AutomationProperties.SetName(this, "Display topology monitor map");

        _canvas = new Canvas();
        Child = _canvas;
        SizeChanged += (_, _) => RenderDisplays(_lastDisplays, _onToggleLyrics, _onIdentify);
    }

    private IReadOnlyList<DisplaySelectionItem> _lastDisplays = [];
    private Action<string>? _onToggleLyrics;
    private Action<string>? _onIdentify;

    public void RenderDisplays(
        IReadOnlyList<DisplaySelectionItem> displays,
        Action<string>? onToggleLyrics,
        Action<string>? onIdentify)
    {
        _lastDisplays = displays;
        _onToggleLyrics = onToggleLyrics;
        _onIdentify = onIdentify;
        _canvas.Children.Clear();

        double cw = ActualWidth > 40 ? ActualWidth : 300;
        double ch = ActualHeight > 40 ? ActualHeight : 124;

        if (displays.Count == 0)
        {
            TextBlock empty = new()
            {
                Text = "No active displays detected",
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 11.5,
                Foreground = StudioTheme.Text3
            };
            Canvas.SetLeft(empty, 16);
            Canvas.SetTop(empty, ch * 0.42);
            _canvas.Children.Add(empty);
            return;
        }

        // Compute normalized virtual bounding box across displays
        double minX = 0, minY = 0, maxX = 0, maxY = 0;
        for (int i = 0; i < displays.Count; i++)
        {
            double x0 = i * 1920.0;
            double x1 = x0 + 1800.0;
            if (i == 0) { minX = x0; maxX = x1; minY = 0; maxY = 1080; }
            else { minX = Math.Min(minX, x0); maxX = Math.Max(maxX, x1); }
        }

        double spanW = Math.Max(1.0, maxX - minX);
        double spanH = Math.Max(1.0, maxY - minY);
        double pad = 14;
        double scale = Math.Min((cw - pad * 2) / spanW, (ch - pad * 2) / spanH);
        double offsetX = (cw - spanW * scale) * 0.5;
        double offsetY = (ch - spanH * scale) * 0.5;

        for (int i = 0; i < displays.Count; i++)
        {
            DisplaySelectionItem d = displays[i];
            double rx = offsetX + (i * 1920.0 - minX) * scale;
            double ry = offsetY;
            double rw = Math.Max(78, 1740.0 * scale);
            double rh = Math.Max(56, 1040.0 * scale);

            bool active = d.LyricsEnabled || d.EdgeLightEnabled;
            Border mon = new()
            {
                Width = rw,
                Height = rh,
                CornerRadius = new CornerRadius(10),
                Background = active ? StudioTheme.FrozenBrush(138, 123, 255, 34) : StudioTheme.Bg2,
                BorderBrush = d.LyricsEnabled ? StudioTheme.Accent : (d.EdgeLightEnabled ? StudioTheme.AccentEnd : StudioTheme.StrokeHi),
                BorderThickness = new Thickness(active ? 1.5 : 1),
                Cursor = Cursors.Hand,
                Padding = new Thickness(8, 6, 8, 6),
                ToolTip = $"{d.FriendlyName} · Click to toggle Lyrics"
            };
            AutomationProperties.SetName(mon, $"Monitor {d.DisplayNumber}: {d.FriendlyName}");

            Grid card = new();
            StackPanel top = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            top.Children.Add(new BadgeChip(d.DisplayNumber.ToString(CultureInfo.InvariantCulture), isAccent: active));
            if (d.IsPrimary)
            {
                top.Children.Add(new BadgeChip("Primary") { Margin = new Thickness(4, 0, 0, 0) });
            }
            card.Children.Add(top);

            StackPanel bottom = new() { VerticalAlignment = VerticalAlignment.Bottom };
            bottom.Children.Add(new TextBlock
            {
                Text = d.LyricsEnabled ? "Lyrics + Light" : (d.EdgeLightEnabled ? "Light only" : "Off"),
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 10.5,
                Foreground = active ? StudioTheme.Text1 : StudioTheme.Text3,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            card.Children.Add(bottom);

            PillButton idBtn = new("ID", $"Identify monitor {d.DisplayNumber}", PillButtonVariant.Ghost, PillButtonSize.Sm28)
            {
                Height = 18,
                MinHeight = 18,
                Padding = new Thickness(5, 0, 5, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            idBtn.Click += (_, e) => { e.Handled = true; onIdentify?.Invoke(d.StableId); };
            card.Children.Add(idBtn);

            mon.Child = card;
            mon.MouseLeftButtonUp += (_, _) => onToggleLyrics?.Invoke(d.StableId);

            Canvas.SetLeft(mon, rx);
            Canvas.SetTop(mon, ry);
            _canvas.Children.Add(mon);
        }
    }
}

/// <summary>
/// U3 LevelMeter + DropLamp: Live FFT bar meter + drop indicator lamp for tuning Drop Emphasis.
/// </summary>
public sealed class LevelMeterWithDropLamp : Border
{
    private readonly Rectangle[] _bars = new Rectangle[14];
    private readonly Ellipse _lamp;
    private readonly TextBlock _dropLabel;

    public LevelMeterWithDropLamp()
    {
        Height = 44;
        Background = StudioTheme.Bg1;
        BorderBrush = StudioTheme.Stroke;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(12);
        Padding = new Thickness(10, 6, 10, 6);
        AutomationProperties.SetName(this, "Live audio level meter and drop detector lamp");

        DockPanel dock = new();
        StackPanel lampBox = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        DockPanel.SetDock(lampBox, Dock.Right);

        _lamp = new Ellipse
        {
            Width = 10,
            Height = 10,
            Fill = StudioTheme.FrozenBrush(255, 255, 255, 30),
            Margin = new Thickness(0, 0, 6, 0)
        };
        _dropLabel = new TextBlock
        {
            Text = "Drop",
            FontFamily = StudioTheme.MonoFont,
            FontSize = 10.5,
            Foreground = StudioTheme.Text3,
            VerticalAlignment = VerticalAlignment.Center
        };
        lampBox.Children.Add(_lamp);
        lampBox.Children.Add(_dropLabel);
        dock.Children.Add(lampBox);

        UniformGrid barsGrid = new() { Rows = 1, Columns = _bars.Length };
        for (int i = 0; i < _bars.Length; i++)
        {
            Rectangle r = new()
            {
                Width = 6,
                Height = 6,
                RadiusX = 3,
                RadiusY = 3,
                VerticalAlignment = VerticalAlignment.Bottom,
                Fill = i < 5 ? StudioTheme.Accent : (i < 10 ? StudioTheme.AccentEnd : StudioTheme.Ok),
                Opacity = 0.35
            };
            _bars[i] = r;
            barsGrid.Children.Add(r);
        }
        dock.Children.Add(barsGrid);
        Child = dock;
    }

    public void UpdateLevels(float bass, float mid, float high, float rms, bool isDrop, float dropIntensity)
    {
        for (int i = 0; i < _bars.Length; i++)
        {
            float frac = i / (float)(_bars.Length - 1);
            float band = frac < 0.35f ? bass : (frac < 0.72f ? mid : high);
            float wave = 0.75f + 0.25f * MathF.Sin(i * 1.15f + rms * 8f);
            float level = Math.Clamp(band * wave + rms * 0.35f, 0.08f, 1.0f);
            _bars[i].Height = 4 + level * 26;
            _bars[i].Opacity = 0.35 + level * 0.65;
        }

        bool lit = isDrop || dropIntensity > 0.38f;
        _lamp.Fill = lit ? StudioTheme.Accent : StudioTheme.FrozenBrush(255, 255, 255, 28);
        _dropLabel.Foreground = lit ? StudioTheme.Accent : StudioTheme.Text3;
        _dropLabel.Text = lit ? "DROP" : "Drop";
    }
}

/// <summary>
/// U3 SeekBar: 4 px bar growing to 6 px on hover, accent thumb on hover, live hover time bubble, click-to-seek.
/// </summary>
public sealed class SeekBar : Grid
{
    private readonly Border _trackBg;
    private readonly Border _trackFill;
    private readonly Ellipse _thumb;
    private readonly Border _hoverBubble;
    private readonly TextBlock _hoverTimeText;
    private double _progress;
    private double _durationSec = 135.0;
    private bool _dragging;

    public SeekBar(Action<double> onSeekSeconds)
    {
        Height = 22;
        Cursor = Cursors.Hand;
        Background = Brushes.Transparent;
        AutomationProperties.SetName(this, "Playback seek bar");

        _trackBg = new Border
        {
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Background = StudioTheme.FrozenBrush(255, 255, 255, 34),
            VerticalAlignment = VerticalAlignment.Center
        };
        _trackFill = new Border
        {
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Background = StudioTheme.AccentGradient,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };
        _thumb = new Ellipse
        {
            Width = 12,
            Height = 12,
            Fill = Brushes.White,
            Stroke = StudioTheme.Accent,
            StrokeThickness = 2,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0
        };

        _hoverTimeText = new TextBlock
        {
            Text = "0:00",
            FontFamily = StudioTheme.MonoFont,
            FontSize = 10.0,
            Foreground = StudioTheme.Text1
        };
        _hoverBubble = new Border
        {
            Background = StudioTheme.GlassPop,
            BorderBrush = StudioTheme.StrokeHi,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6, 2, 6, 2),
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, -24, 0, 0),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
            Child = _hoverTimeText
        };

        Children.Add(_trackBg);
        Children.Add(_trackFill);
        Children.Add(_thumb);
        Children.Add(_hoverBubble);

        MouseEnter += (_, _) =>
        {
            _trackBg.Height = 6;
            _trackFill.Height = 6;
            _thumb.Opacity = 1;
            _hoverBubble.Visibility = Visibility.Visible;
        };
        MouseLeave += (_, _) =>
        {
            if (!_dragging)
            {
                _trackBg.Height = 4;
                _trackFill.Height = 4;
                _thumb.Opacity = 0;
                _hoverBubble.Visibility = Visibility.Collapsed;
            }
        };
        MouseMove += (_, e) =>
        {
            if (ActualWidth <= 4) return;
            double u = Math.Clamp(e.GetPosition(this).X / ActualWidth, 0.0, 1.0);
            _hoverTimeText.Text = FormatClock(u * _durationSec);
            _hoverBubble.Margin = new Thickness(Math.Clamp(u * ActualWidth - 20, 0, Math.Max(0, ActualWidth - 44)), -24, 0, 0);
            if (_dragging)
            {
                _progress = u;
                LayoutFill();
                onSeekSeconds(_progress * _durationSec);
            }
        };
        MouseLeftButtonDown += (_, e) =>
        {
            if (ActualWidth <= 4) return;
            _dragging = true;
            CaptureMouse();
            _progress = Math.Clamp(e.GetPosition(this).X / ActualWidth, 0.0, 1.0);
            LayoutFill();
            onSeekSeconds(_progress * _durationSec);
        };
        MouseLeftButtonUp += (_, _) =>
        {
            _dragging = false;
            ReleaseMouseCapture();
        };
        SizeChanged += (_, _) => LayoutFill();
    }

    public void UpdatePosition(double positionSeconds, double durationSeconds)
    {
        if (_dragging) return;
        _durationSec = Math.Max(1.0, durationSeconds);
        _progress = Math.Clamp(positionSeconds / _durationSec, 0.0, 1.0);
        LayoutFill();
    }

    private void LayoutFill()
    {
        double w = ActualWidth > 0 ? ActualWidth : 240;
        double fillW = Math.Max(0, w * _progress);
        _trackFill.Width = fillW;
        _thumb.Margin = new Thickness(Math.Clamp(fillW - 6, 0, Math.Max(0, w - 12)), 0, 0, 0);
    }

    public static string FormatClock(double seconds)
    {
        int total = Math.Max(0, (int)Math.Floor(seconds));
        return $"{total / 60}:{total % 60:00}";
    }
}

/// <summary>
/// U3 TransportControls: ⏮ · −15s · ⏯ · +15s · ⏭.
/// </summary>
public sealed class TransportControls : StackPanel
{
    public IconButton PlayPauseButton { get; }

    public TransportControls(
        ICommand prevCmd,
        ICommand rewind15Cmd,
        ICommand playPauseCmd,
        ICommand forward15Cmd,
        ICommand nextCmd,
        double playButtonDiameter = 42)
    {
        Orientation = Orientation.Horizontal;
        VerticalAlignment = VerticalAlignment.Center;

        IconButton prev = new("⏮", "Previous track", "Previous track", command: prevCmd, diameter: 32) { Margin = new Thickness(0, 0, 4, 0) };
        PillButton rew = new("−15s", "Rewind 15 seconds", PillButtonVariant.Ghost, PillButtonSize.Sm28, command: rewind15Cmd) { Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(0, 0, 6, 0) };
        PlayPauseButton = new IconButton("⏸", "Play or pause", "Play / Pause", "Space", diameter: playButtonDiameter, command: playPauseCmd)
        {
            Background = StudioTheme.FrozenBrush(244, 245, 250),
            BorderBrush = StudioTheme.FrozenBrush(244, 245, 250),
            Foreground = StudioTheme.TextDarkOnLight
        };
        PillButton fwd = new("+15s", "Forward 15 seconds", PillButtonVariant.Ghost, PillButtonSize.Sm28, command: forward15Cmd) { Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(6, 0, 4, 0) };
        IconButton next = new("⏭", "Next track", "Next track", command: nextCmd, diameter: 32);

        Children.Add(prev);
        Children.Add(rew);
        Children.Add(PlayPauseButton);
        Children.Add(fwd);
        Children.Add(next);
    }

    public void SetPaused(bool isPaused)
    {
        if (PlayPauseButton.Content is TextBlock tb)
        {
            tb.Text = isPaused ? "▶" : "⏸";
        }
    }
}

/// <summary>
/// U3 StatusDot / BadgeChip / KbdChip / ToastBanner / EmptyStateView / SkeletonShimmer.
/// </summary>
public sealed class StatusDot : Border
{
    public StatusDot(Brush? color = null, double size = 7)
    {
        Width = size;
        Height = size;
        CornerRadius = new CornerRadius(size * 0.5);
        Background = color ?? StudioTheme.Ok;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public Brush? Fill
    {
        get => Background;
        set => Background = value;
    }
}

public sealed class BadgeChip : Border
{
    private readonly TextBlock _text;

    public BadgeChip(string text, bool isAccent = false, bool isOk = false)
    {
        CornerRadius = new CornerRadius(9);
        Padding = new Thickness(8, 2.5, 8, 2.5);
        BorderThickness = new Thickness(1);
        Background = isAccent
            ? StudioTheme.FrozenBrush(255, 143, 168, 36)
            : (isOk ? StudioTheme.FrozenBrush(91, 227, 161, 32) : StudioTheme.Glass);
        BorderBrush = isAccent
            ? StudioTheme.Accent
            : (isOk ? StudioTheme.Ok : StudioTheme.Stroke);

        _text = new TextBlock
        {
            Text = text,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 10.0,
            FontWeight = FontWeights.SemiBold,
            Foreground = isAccent ? StudioTheme.Accent : (isOk ? StudioTheme.Ok : StudioTheme.Text2)
        };
        Child = _text;
    }

    public string Text
    {
        get => _text.Text;
        set => _text.Text = value;
    }
}

public sealed class KbdChip : Border
{
    public KbdChip(string keys)
    {
        CornerRadius = new CornerRadius(5);
        Background = StudioTheme.FrozenBrush(255, 255, 255, 18);
        BorderBrush = StudioTheme.StrokeHi;
        BorderThickness = new Thickness(1);
        Padding = new Thickness(5, 1, 5, 1);
        Child = new TextBlock
        {
            Text = keys,
            FontFamily = StudioTheme.MonoFont,
            FontSize = 10.0,
            Foreground = StudioTheme.Text2
        };
    }
}

public sealed class ToastBanner : Border
{
    private readonly TextBlock _text;
    private readonly TranslateTransform _slideY = new(0, 12);

    public ToastBanner()
    {
        Background = StudioTheme.GlassPop;
        BorderBrush = StudioTheme.StrokeHi;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(16);
        Padding = new Thickness(14, 7, 14, 7);
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Bottom;
        Margin = new Thickness(0, 0, 0, 14);
        Opacity = 0;
        IsHitTestVisible = false;
        RenderTransform = _slideY;

        _text = new TextBlock
        {
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.0,
            FontWeight = FontWeights.Medium,
            Foreground = StudioTheme.Text1
        };
        Child = _text;
    }

    public void ShowMessage(string message, bool reducedMotion = false)
    {
        _text.Text = message;
        if (reducedMotion || !IsLoaded)
        {
            Opacity = 1;
            _slideY.Y = 0;
            return;
        }

        var fadeIn = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180));
        var rise = new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new ExponentialEase { Exponent = 4, EasingMode = EasingMode.EaseOut }
        };
        BeginAnimation(OpacityProperty, fadeIn);
        _slideY.BeginAnimation(TranslateTransform.YProperty, rise);
    }

    public void Hide(bool reducedMotion = false)
    {
        if (reducedMotion || !IsLoaded)
        {
            Opacity = 0;
            return;
        }
        BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(220)));
    }
}

public sealed class EmptyStateView : StackPanel
{
    public EmptyStateView(string headline, string subcopy)
    {
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Margin = new Thickness(16);

        Canvas dots = new() { Width = 72, Height = 36, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) };
        (double x, double y, double r, double a)[] pts = [(12, 22, 3, 0.45), (34, 10, 5, 0.92), (56, 20, 3.5, 0.58)];
        for (int i = 0; i < pts.Length; i++)
        {
            Ellipse e = new() { Width = pts[i].r * 2, Height = pts[i].r * 2, Fill = StudioTheme.Accent, Opacity = pts[i].a };
            Canvas.SetLeft(e, pts[i].x);
            Canvas.SetTop(e, pts[i].y);
            dots.Children.Add(e);
        }
        Children.Add(dots);
        Children.Add(new TextBlock
        {
            Text = headline,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 13.0,
            FontWeight = FontWeights.SemiBold,
            Foreground = StudioTheme.Text1,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        Children.Add(new TextBlock
        {
            Text = subcopy,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            Foreground = StudioTheme.Text3,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0)
        });
    }
}

public sealed class SkeletonShimmer : Border
{
    public SkeletonShimmer(double width = 140, double height = 14, double radius = 7)
    {
        Width = width;
        Height = height;
        CornerRadius = new CornerRadius(radius);
        Background = StudioTheme.CreateFrozenGradient(
            Color.FromArgb(20, 255, 255, 255),
            Color.FromArgb(46, 255, 255, 255),
            new Point(0, 0.5),
            new Point(1, 0.5));
    }
}

/// <summary>
/// U2 Ambient light spill layer: pre-rendered 160x96 album-tinted bitmap crossfading over 900 ms
/// (ZERO live BlurEffect, negligible RAM/GPU cost).
/// </summary>
public sealed class AmbientSpillCanvas : Grid
{
    private readonly Image _layerA;
    private readonly Image _layerB;
    private bool _showingA = true;
    private RgbaColor _lastPrimary;
    private RgbaColor _lastSecondary;
    private bool _initialized;

    public AmbientSpillCanvas()
    {
        IsHitTestVisible = false;
        _layerA = new Image { Stretch = Stretch.Fill, Opacity = 1 };
        _layerB = new Image { Stretch = Stretch.Fill, Opacity = 0 };
        RenderOptions.SetBitmapScalingMode(_layerA, BitmapScalingMode.LowQuality);
        RenderOptions.SetBitmapScalingMode(_layerB, BitmapScalingMode.LowQuality);
        Children.Add(_layerA);
        Children.Add(_layerB);
    }

    public void UpdateColors(RgbaColor primary, RgbaColor secondary, bool animate = true)
    {
        if (_initialized &&
            MathF.Abs(primary.R - _lastPrimary.R) < 0.03f &&
            MathF.Abs(primary.G - _lastPrimary.G) < 0.03f &&
            MathF.Abs(primary.B - _lastPrimary.B) < 0.03f &&
            MathF.Abs(secondary.R - _lastSecondary.R) < 0.03f &&
            MathF.Abs(secondary.G - _lastSecondary.G) < 0.03f &&
            MathF.Abs(secondary.B - _lastSecondary.B) < 0.03f)
        {
            return;
        }

        _initialized = true;
        _lastPrimary = primary;
        _lastSecondary = secondary;

        BitmapSource bmp = StudioTheme.RenderAmbientSpillBitmap(primary, secondary);
        if (!animate || !IsLoaded)
        {
            _layerA.Source = bmp;
            _layerA.Opacity = 1;
            _layerB.Opacity = 0;
            _showingA = true;
            return;
        }

        Image incoming = _showingA ? _layerB : _layerA;
        Image outgoing = _showingA ? _layerA : _layerB;
        _showingA = !_showingA;

        incoming.Source = bmp;
        incoming.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(900)));
        outgoing.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(900)));
    }
}
