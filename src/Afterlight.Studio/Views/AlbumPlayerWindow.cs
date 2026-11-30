using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Afterlight.Core;
using Afterlight.Media;
using Afterlight.Studio.Controls;
using Afterlight.Studio.Models;
using Afterlight.Studio.ViewModels;

namespace Afterlight.Studio.Views;

/// <summary>
/// Compact &amp; Motion-Art Album Player window matching lumn-hero.mp4 (00:00 compact square beveled
/// artwork view, 00:02 expanded full-canvas Motion Art view with masked slow push &amp; parallax,
/// transport controls reflecting session capabilities, scrub/volume with explicit scope labels,
/// and secondary control row). Also supports unlocked-desktop Idle Stage presentation.
/// </summary>
public sealed class AlbumPlayerWindow : Window
{
    private readonly StudioViewModel _vm;
    private readonly DispatcherTimer _motionTimer;
    private bool _allowPermanentClose;
    private bool _isDraggingScrub;

    private readonly Grid _compactCoverHost;
    private readonly Image _compactCoverImage;
    private readonly Border _motionArtHost;
    private readonly Image _motionArtImage;
    private readonly ScaleTransform _motionScale = new(1.06, 1.06);
    private readonly TranslateTransform _motionTranslate = new(0, 0);
    private readonly TextBlock _motionBadge;
    private readonly TextBlock _titleText;
    private readonly TextBlock _artistText;
    private readonly Slider _scrubSlider;
    private readonly TextBlock _timeReadout;
    private readonly TextBlock _scopeLabel;
    private readonly Button _playPauseBtn;
    private readonly Button _prevBtn;
    private readonly Button _nextBtn;
    private readonly Button _back15Btn;
    private readonly Button _fwd15Btn;

    public AlbumPlayerWindow(StudioViewModel viewModel)
    {
        _vm = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = _vm;

        Title = "Afterlight Player";
        Width = 460;
        Height = 520;
        MinWidth = 380;
        MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = StudioTheme.WindowBg;
        Foreground = StudioTheme.TextPrimary;
        UseLayoutRounding = true;

        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 30,
            ResizeBorderThickness = new Thickness(5),
            GlassFrameThickness = new Thickness(1),
            UseAeroCaptionButtons = false
        });

        Grid root = new() { Background = StudioTheme.WindowBg, ClipToBounds = true };

        // Layer 0: Expanded Motion Art full-bleed kinetic canvas (visible when IsMotionArtExpanded == true)
        _motionArtImage = new Image
        {
            Stretch = Stretch.UniformToFill,
            RenderTransformOrigin = new Point(0.5, 0.45),
            RenderTransform = new TransformGroup { Children = { _motionScale, _motionTranslate } }
        };
        RenderOptions.SetBitmapScalingMode(_motionArtImage, BitmapScalingMode.HighQuality);

        Grid motionLayers = new();
        motionLayers.Children.Add(_motionArtImage);

        // Soft peripheral mask + bottom fade so transport & title float cleanly over Motion Art (matching lumn-hero 00:02)
        motionLayers.Children.Add(new Border
        {
            Background = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.42),
                GradientOrigin = new Point(0.5, 0.42),
                RadiusX = 0.62,
                RadiusY = 0.56,
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0, 6, 7, 10), 0.45),
                    new GradientStop(Color.FromArgb(215, 6, 7, 10), 0.88),
                    new GradientStop(Color.FromArgb(252, 6, 7, 10), 1.00)
                }
            }
        });

        _motionBadge = new TextBlock
        {
            Text = "Generated motion art · Click artwork to collapse",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 10.5,
            Foreground = StudioTheme.TextMuted,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(16, 36, 0, 0)
        };
        motionLayers.Children.Add(_motionBadge);

        _motionArtHost = new Border
        {
            Child = motionLayers,
            Cursor = Cursors.Hand,
            Visibility = _vm.IsMotionArtExpanded ? Visibility.Visible : Visibility.Collapsed
        };
        _motionArtHost.MouseLeftButtonDown += (_, e) =>
        {
            _vm.IsMotionArtExpanded = false;
            e.Handled = true;
        };
        root.Children.Add(_motionArtHost);

        // Layer 1: Foreground player layout
        Grid fg = new();
        fg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
        fg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        fg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Top caption strip with Close button
        DockPanel topCaption = new() { Margin = new Thickness(14, 0, 6, 0) };
        Button closeBtn = StudioTheme.CreatePillButton("✕", "Close Album Player", new RelayCommand(_ => HidePlayer()),
            cornerRadius: 6, padding: new Thickness(8, 2, 8, 2), fontSize: 11);
        DockPanel.SetDock(closeBtn, Dock.Right);
        WindowChrome.SetIsHitTestVisibleInChrome(closeBtn, true);
        topCaption.Children.Add(closeBtn);
        topCaption.Children.Add(new TextBlock
        {
            Text = "Afterlight Player",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            Foreground = StudioTheme.TextMuted,
            VerticalAlignment = VerticalAlignment.Center
        });
        fg.Children.Add(topCaption);

        // Row 1: Centered beveled square artwork tile (in compact mode)
        _compactCoverHost = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = _vm.IsMotionArtExpanded ? Visibility.Hidden : Visibility.Visible
        };

        Border coverBevelOuter = new()
        {
            Width = 188,
            Height = 188,
            CornerRadius = new CornerRadius(24),
            BorderBrush = StudioTheme.FrozenBrush(78, 86, 112),
            BorderThickness = new Thickness(1.2),
            Background = StudioTheme.SurfaceDark,
            ClipToBounds = true,
            Cursor = Cursors.Hand,
            Focusable = true,
            FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(24),
            ToolTip = "Click cover to expand into Motion Art"
        };
        AutomationProperties.SetName(coverBevelOuter, "Album artwork tile — activate to toggle Motion Art");

        _compactCoverImage = new Image { Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(_compactCoverImage, BitmapScalingMode.HighQuality);
        coverBevelOuter.Child = _compactCoverImage;

        coverBevelOuter.MouseLeftButtonDown += (_, e) => { _vm.IsMotionArtExpanded = true; e.Handled = true; };
        coverBevelOuter.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Space)
            {
                _vm.IsMotionArtExpanded = !_vm.IsMotionArtExpanded;
                e.Handled = true;
            }
        };

        _compactCoverHost.Children.Add(coverBevelOuter);
        Grid.SetRow(_compactCoverHost, 1);
        fg.Children.Add(_compactCoverHost);

        // Row 2: Track metadata, circular transport row, Lyrics pill, scrub/volume, and secondary bottom row
        StackPanel controlsStack = new()
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(24, 6, 24, 16),
            Width = 372
        };
        Grid.SetRow(controlsStack, 2);

        _titleText = new TextBlock
        {
            Text = _vm.CurrentTrackTitle,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 18.5,
            FontWeight = FontWeights.Bold,
            Foreground = StudioTheme.TextPrimary,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            MaxHeight = 52
        };
        controlsStack.Children.Add(_titleText);

        _artistText = new TextBlock
        {
            Text = _vm.CurrentTrackArtist,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.8,
            Foreground = StudioTheme.TextSecondary,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 12)
        };
        controlsStack.Children.Add(_artistText);

        // Circular transport row: -15s, Previous, Play/Pause, Next, +15s
        StackPanel transportRow = new()
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 10)
        };

        _back15Btn = CreateCircularTransportButton("−15", "Seek back 15 seconds", _vm.Rewind15Command, size: 34, fontSize: 10.5);
        _prevBtn = CreateCircularTransportButton("⏮", "Previous track", _vm.SkipPreviousCommand, size: 36, fontSize: 12);
        _playPauseBtn = CreateCircularTransportButton("⏸", "Play or Pause", _vm.PlayPauseCommand, size: 42, fontSize: 14, isPrimary: true);
        _nextBtn = CreateCircularTransportButton("⏭", "Next track", _vm.SkipNextCommand, size: 36, fontSize: 12);
        _fwd15Btn = CreateCircularTransportButton("+15", "Seek forward 15 seconds", _vm.Forward15Command, size: 34, fontSize: 10.5);

        transportRow.Children.Add(_back15Btn);
        transportRow.Children.Add(_prevBtn);
        transportRow.Children.Add(_playPauseBtn);
        transportRow.Children.Add(_nextBtn);
        transportRow.Children.Add(_fwd15Btn);
        controlsStack.Children.Add(transportRow);

        // Centered "Lyrics" pill button
        Button lyricsPill = StudioTheme.CreatePillButton(
            "✦ Lyrics",
            "Toggle live lyrics overlay on display",
            _vm.ToggleShowPresentationCommand,
            cornerRadius: 13,
            padding: new Thickness(16, 4, 16, 4),
            fontSize: 11.8);
        lyricsPill.HorizontalAlignment = HorizontalAlignment.Center;
        lyricsPill.Margin = new Thickness(0, 0, 0, 10);
        controlsStack.Children.Add(lyricsPill);

        // Scrub slider + explicit scope & timestamps
        _scrubSlider = StudioTheme.CreateSleekSlider(0, 20, 5.9, "Track timeline scrub position in seconds");
        _scrubSlider.Margin = new Thickness(0, 0, 0, 2);
        _scrubSlider.PreviewMouseLeftButtonDown += (_, _) => _isDraggingScrub = true;
        _scrubSlider.PreviewMouseLeftButtonUp += (_, _) =>
        {
            _isDraggingScrub = false;
            _ = _vm.MediaService.SeekToAsync(_scrubSlider.Value);
        };
        controlsStack.Children.Add(_scrubSlider);

        DockPanel scrubMeta = new() { Margin = new Thickness(0, 0, 0, 8) };
        _timeReadout = new TextBlock
        {
            Text = "0:05 / 0:20",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 10.5,
            Foreground = StudioTheme.TextMuted
        };
        DockPanel.SetDock(_timeReadout, Dock.Right);
        _scopeLabel = new TextBlock
        {
            Text = "Scope: Local demo audio & lyric clock",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 10.5,
            Foreground = StudioTheme.TextMuted
        };
        scrubMeta.Children.Add(_timeReadout);
        scrubMeta.Children.Add(_scopeLabel);
        controlsStack.Children.Add(scrubMeta);

        // Explicit Demo Volume row
        DockPanel volRow = new() { Margin = new Thickness(0, 0, 0, 12) };
        TextBlock volLbl = new()
        {
            Text = "Demo Vol",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 10.8,
            Foreground = StudioTheme.TextMuted,
            Width = 58,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(volLbl, Dock.Left);
        Slider volSlider = StudioTheme.CreateSleekSlider(0.0, 1.0, _vm.DemoVolume, "Local demo audio volume (does not alter Spotify app volume)");
        volSlider.VerticalAlignment = VerticalAlignment.Center;
        volSlider.ValueChanged += (_, e) => _vm.DemoVolume = (float)e.NewValue;
        volRow.Children.Add(volLbl);
        volRow.Children.Add(volSlider);
        controlsStack.Children.Add(volRow);

        // Compact bottom secondary row matching lumn-hero.mp4 (Motion Art, Edge Light, Settings, Keep Awake, Idle Stage)
        StackPanel bottomSecondary = new()
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        bottomSecondary.Children.Add(CreateSecondaryBottomButton("Motion", "Toggle expanded Motion Art", _vm.ToggleMotionArtCommand));
        bottomSecondary.Children.Add(CreateSecondaryBottomButton("Light", "Toggle Light-only vs Together mode",
            new RelayCommand(_ => _vm.LayerMode = _vm.LayerMode == Rendering.StageLayerMode.LightOnly ? Rendering.StageLayerMode.Together : Rendering.StageLayerMode.LightOnly)));
        bottomSecondary.Children.Add(CreateSecondaryBottomButton("Settings", "Focus Afterlight Studio settings",
            new RelayCommand(_ => _vm.OpenPopover = StudioPopoverKind.Lighting)));
        bottomSecondary.Children.Add(CreateSecondaryBottomButton("Awake", "Toggle Keep Screen Awake while playing",
            new RelayCommand(_ => _vm.KeepScreenAwakeWhilePlaying = !_vm.KeepScreenAwakeWhilePlaying)));
        controlsStack.Children.Add(bottomSecondary);

        fg.Children.Add(controlsStack);
        root.Children.Add(fg);
        Content = root;

        SyncPlayerStateOnce();

        _motionTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(33)
        };
        _motionTimer.Tick += (_, _) =>
        {
            if (IsVisible && WindowState != WindowState.Minimized)
            {
                SyncPlayerStateOnce();
            }
        };
        _motionTimer.Start();

        _vm.PropertyChanged += OnVmPropertyChanged;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _vm.IsMotionArtExpanded)
            {
                _vm.IsMotionArtExpanded = false;
                e.Handled = true;
            }
        };
    }

    public void RenderDeterministicSnapshotAt(double timeSeconds, bool expandedMotionArt)
    {
        _vm.IsMotionArtExpanded = expandedMotionArt;
        _vm.DisplayRouting.SharedClock.Seek(timeSeconds);
        SyncPlayerStateOnce();
        UpdateLayout();
    }

    public void ClosePermanently()
    {
        _allowPermanentClose = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowPermanentClose)
        {
            e.Cancel = true;
            HidePlayer();
            return;
        }

        _motionTimer.Stop();
        _vm.PropertyChanged -= OnVmPropertyChanged;
        base.OnClosing(e);
    }

    private void HidePlayer()
    {
        _vm.ShowAlbumPlayerWindow = false;
        Hide();
    }

    private void SyncPlayerStateOnce()
    {
        MediaClockSnapshot clock = _vm.DisplayRouting.SharedClock.Sample();
        PalettePreset pal = _vm.EvaluateEffectivePalette(clock.RawPositionSeconds);
        bool reduced = _vm.EffectiveReducedMotion;

        // Update procedural demo kinetic art or live session cover
        if (_vm.MediaService.IsDemoMode || _vm.MediaService.SelectedSession?.ThumbnailBytes is null)
        {
            var bmp = ProceduralAlbumArtworkRenderer.RenderProceduralDemoArtwork(512, 512, pal, clock.RawPositionSeconds, reduced);
            _compactCoverImage.Source = bmp;
            _motionArtImage.Source = bmp;
        }
        else
        {
            _compactCoverImage.Source = _vm.CurrentCoverArt;
            _motionArtImage.Source = _vm.CurrentCoverArt;
        }

        // Masked slow push & parallax in Motion Art mode (honoring ReducedMotion!)
        _motionArtHost.Visibility = _vm.IsMotionArtExpanded ? Visibility.Visible : Visibility.Collapsed;
        _compactCoverHost.Visibility = _vm.IsMotionArtExpanded ? Visibility.Hidden : Visibility.Visible;
        _motionBadge.Text = reduced
            ? "Generated motion art (Reduced motion — static)"
            : "Generated motion art · Click artwork to collapse";

        if (_vm.IsMotionArtExpanded && !reduced && !clock.IsPaused)
        {
            double phase = clock.RawPositionSeconds * 0.45;
            double scale = 1.07 + 0.035 * (0.5 + 0.5 * Math.Sin(phase));
            _motionScale.ScaleX = scale;
            _motionScale.ScaleY = scale;
            _motionTranslate.X = Math.Cos(phase * 0.8) * 7.0;
            _motionTranslate.Y = Math.Sin(phase * 0.65) * 5.0;
        }
        else
        {
            _motionScale.ScaleX = 1.04;
            _motionScale.ScaleY = 1.04;
            _motionTranslate.X = 0;
            _motionTranslate.Y = 0;
        }

        // Reflect actual session transport capabilities!
        MediaSessionSnapshot? session = _vm.MediaService.SelectedSession;
        bool isDemo = _vm.MediaService.IsDemoMode || session is null;
        _titleText.Text = _vm.CurrentTrackTitle;
        _artistText.Text = _vm.CurrentTrackArtist;
        _playPauseBtn.Content = clock.IsPaused ? "▶" : "⏸";

        _prevBtn.IsEnabled = !isDemo && session!.Capabilities.CanSkipPrevious;
        _nextBtn.IsEnabled = !isDemo && session!.Capabilities.CanSkipNext;
        bool canSeek = isDemo || session!.Capabilities.CanSeek;
        _back15Btn.IsEnabled = canSeek;
        _fwd15Btn.IsEnabled = canSeek;
        _scrubSlider.IsEnabled = canSeek;

        double dur = Math.Max(1.0, clock.DurationSeconds > 0 ? clock.DurationSeconds : 20.0);
        _scrubSlider.Maximum = dur;
        if (!_isDraggingScrub)
        {
            _scrubSlider.Value = Math.Clamp(clock.RawPositionSeconds, 0.0, dur);
        }

        _timeReadout.Text = $"{FormatMmSs(clock.RawPositionSeconds)} / {FormatMmSs(dur)}";
        _scopeLabel.Text = isDemo
            ? "Scope: Local demo audio & lyric clock"
            : $"Scope: {session!.DisplaySourceName} session timeline";
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e) => SyncPlayerStateOnce();

    private static Button CreateCircularTransportButton(string glyph, string accessibleName, ICommand cmd, double size, double fontSize, bool isPrimary = false)
    {
        Button b = StudioTheme.CreatePillButton(
            glyph,
            accessibleName,
            cmd,
            isPrimaryLight: isPrimary,
            cornerRadius: size * 0.5,
            padding: new Thickness(0),
            fontSize: fontSize);
        b.Width = size;
        b.Height = size;
        b.Margin = new Thickness(4, 0, 4, 0);
        return b;
    }

    private static Button CreateSecondaryBottomButton(string text, string accessibleName, ICommand cmd)
    {
        Button b = StudioTheme.CreatePillButton(
            text,
            accessibleName,
            cmd,
            cornerRadius: 12,
            padding: new Thickness(11, 4, 11, 4),
            fontSize: 11.0);
        b.Margin = new Thickness(3, 0, 3, 0);
        return b;
    }

    private static string FormatMmSs(double sec)
    {
        if (!double.IsFinite(sec) || sec < 0) sec = 0;
        int total = (int)Math.Floor(sec);
        return string.Create(CultureInfo.InvariantCulture, $"{total / 60}:{total % 60:D2}");
    }
}
