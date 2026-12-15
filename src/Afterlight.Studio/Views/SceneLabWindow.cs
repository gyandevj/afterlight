using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Rendering;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Studio.Controls;

namespace Afterlight.Studio.Views;

/// <summary>
/// Stage 3A Scene Lab (--lab): interactive developer preview for any style or diagnostic scene
/// with time scrubber, palette/LookProfile controls, QualityGovernor tier, and live perf HUD.
/// </summary>
public sealed class SceneLabWindow : Window
{
    private readonly GpuRenderDevice _gpu;
    private readonly Direct2DPreviewRenderer _preview;
    private readonly LyricDocument _doc;
    private readonly Image _stageImage;
    private readonly TextBlock _perfHud;
    private readonly Slider _timeSlider;
    private readonly ComboBox _styleBox;
    private readonly ComboBox _paletteBox;
    private readonly ComboBox _qualityBox;
    private readonly CheckBox _playingBox;
    private readonly DispatcherTimer _timer;
    private double _timeSeconds = 45.2;

    public SceneLabWindow()
    {
        Title = "Afterlight Scene Lab (--lab)";
        Width = 1180;
        Height = 760;
        Background = new SolidColorBrush(Color.FromRgb(10, 11, 15));
        Foreground = Brushes.White;

        _gpu = new GpuRenderDevice();
        _preview = new Direct2DPreviewRenderer(_gpu, new SceneRegistry());
        _doc = DemoFixtureV2.CreateDocument();

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        _styleBox = new ComboBox { Width = 180, Margin = new Thickness(0, 0, 10, 0) };
        foreach (string name in new[] { "foundations", "palettesampler", "constellation", "ship", "fisheye", "visual", "codestyle", "branches", "web", "nativedesign", "nativedesignmoney" })
        {
            _styleBox.Items.Add(name);
        }
        _styleBox.SelectedIndex = 0;
        _styleBox.SelectionChanged += (_, _) => RenderNow();

        _paletteBox = new ComboBox { Width = 140, Margin = new Thickness(0, 0, 10, 0) };
        foreach (string p in new[] { "MidnightEmber", "Sunset", "Teal", "Mono" }) _paletteBox.Items.Add(p);
        _paletteBox.SelectedIndex = 1;
        _paletteBox.SelectionChanged += (_, _) => RenderNow();

        _qualityBox = new ComboBox { Width = 120, Margin = new Thickness(0, 0, 10, 0) };
        foreach (QualityTier q in Enum.GetValues<QualityTier>()) _qualityBox.Items.Add(q);
        _qualityBox.SelectedItem = QualityTier.High;
        _qualityBox.SelectionChanged += (_, _) => RenderNow();

        _playingBox = new CheckBox { Content = "Play", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        _perfHud = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(160, 220, 190)), VerticalAlignment = VerticalAlignment.Center, FontFamily = new FontFamily("Consolas") };

        top.Children.Add(_styleBox);
        top.Children.Add(_paletteBox);
        top.Children.Add(_qualityBox);
        top.Children.Add(_playingBox);
        top.Children.Add(_perfHud);
        Grid.SetRow(top, 0);
        root.Children.Add(top);

        _stageImage = new Image { Stretch = Stretch.Uniform };
        Grid.SetRow(_stageImage, 1);
        root.Children.Add(_stageImage);

        _timeSlider = new Slider { Minimum = 0, Maximum = DemoFixtureV2.DurationSeconds, Value = _timeSeconds, Margin = new Thickness(0, 10, 0, 0) };
        _timeSlider.ValueChanged += (_, e) => { _timeSeconds = e.NewValue; RenderNow(); };
        Grid.SetRow(_timeSlider, 2);
        root.Children.Add(_timeSlider);

        Content = root;

        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33.3) };
        _timer.Tick += (_, _) =>
        {
            if (_playingBox.IsChecked == true)
            {
                _timeSeconds = (_timeSeconds + 0.033) % DemoFixtureV2.DurationSeconds;
                _timeSlider.Value = _timeSeconds;
            }
        };
        _timer.Start();
        Closed += (_, _) => { _timer.Stop(); _preview.Dispose(); _gpu.Dispose(); };
        RenderNow();
    }

    private void RenderNow()
    {
        string styleName = _styleBox.SelectedItem?.ToString() ?? "foundations";
        string palName = _paletteBox.SelectedItem?.ToString() ?? "Sunset";
        QualityTier tier = _qualityBox.SelectedItem is QualityTier q ? q : QualityTier.High;

        if (!_preview.Registry.TryGetByName(styleName, out ISceneRenderer renderer))
        {
            _preview.Registry.TryGet(StyleId.Constellation, out renderer!);
        }

        PalettePreset pal = PalettePreset.FromNameOrDefault(palName, renderer.StyleId);
        AudioFrameMetrics m = DemoFixtureV2.EvaluateAudioMetrics(_timeSeconds);
        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        long t0 = Stopwatch.GetTimestamp();

        _stageImage.Source = _preview.RenderPreviewFrame(
            renderer.StyleId,
            _doc,
            _timeSeconds,
            _playingBox.IsChecked != true,
            960,
            540,
            1.0f,
            1.0f,
            "Inter Tight",
            pal,
            false,
            StageLayerMode.Together,
            PerimeterLightOptions.Standard,
            m.Envelope,
            m.Transient);

        double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        long allocDelta = GC.GetAllocatedBytesForCurrentThread() - allocBefore;
        _perfHud.Text = $"t={_timeSeconds:0.0}s | {ms:0.1} ms | alloc={allocDelta} B | {tier}";
    }
}
