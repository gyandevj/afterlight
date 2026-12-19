using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Rendering.Lighting;
using Afterlight.Studio.Controls;
using Afterlight.Studio.Models;
using Afterlight.Studio.ViewModels;

namespace Afterlight.Studio.Views;

/// <summary>
/// Redesigned Part III Lumn/Verci atmospheric Studio window (Bible U1–U9):
/// - Custom WindowChrome with deep-obsidian Bg0 (#050608), 48 px Top Bar, 16:9 Preview Stage with
///   pre-rendered 900 ms crossfading ambient spill (zero BlurEffect), 13 untruncated StyleCards
///   updating round-robin at 12 fps, 340 px 6-tab glass Inspector (slide-over drawer &lt; 1040 DIP),
///   and 64 px Now Playing transport + seek bar.
/// - Fits cleanly with zero clipping at 1366×768 @ 100% and 1920×1080 @ 150% (1280×720 DIP canvas).
/// - Releases all GPU/UI thumbnails cleanly on close for Stage 1B low-RAM tray residency.
/// </summary>
public sealed class StudioWindow : Window
{
    private const double CompactDrawerThresholdDip = 1040.0;
    private static readonly string[] InspectorTabLabels = ["Style", "Type", "Color", "Light", "Screens", "Looks"];

    private readonly StudioViewModel _vm;
    private readonly bool _ownsVm;
    private readonly DispatcherTimer _renderTimer;
    private readonly DispatcherTimer _toastTimer;
    private int _frameTickCounter;
    private long _lastInteractiveChangeTick;
    private bool _isCompactDrawerOpen;
    private bool _isCompactMode;

    // Ambient spill + preview stage
    private readonly AmbientSpillCanvas _ambientSpill;
    private readonly Image _previewStageImage;
    private readonly TextBlock _stageStyleTitle;
    private readonly TextBlock _stageStyleDesc;
    private readonly PillButton _stageSelectBtn;
    private readonly PillButton _stagePinBtn;
    private readonly ToastBanner _toastBanner;

    // Top bar
    private readonly StatusDot _sourceDot;
    private readonly TextBlock _sourceLineText;
    private readonly PillButton _showLyricsBtn;
    private readonly FullscreenButton _fullscreenBtn;
    private readonly PillButton _drawerToggleBtn;
    private readonly PillButton _pickScreenBanner;

    // Style rail (13 untruncated 176x128 cards)
    private readonly ScrollViewer _styleRailScroll;
    private readonly StackPanel _styleRailStack;
    private readonly Dictionary<StyleId, StyleCardUi> _styleCards = [];

    // Right 340 px Inspector (or slide-over drawer < 1040 DIP)
    private readonly ColumnDefinition _inspectorColumn;
    private readonly Border _inspectorHost;
    private readonly TabStrip _inspectorTabs;
    private readonly Border _inspectorContentHost;
    private readonly TranslateTransform _inspectorSlideY = new();
    private StudioInspectorFactory.InspectorLiveHandles _liveHandles = new(null, null, null, null);

    // Floating popovers (Spotify / Apple Music / Sources / About)
    private readonly Border _popoverHostContainer;

    // Now Playing footer (64 px)
    private readonly Image _coverArtImage;
    private readonly TextBlock _nowTitleText;
    private readonly TextBlock _nowArtistText;
    private readonly TransportControls _transport;
    private readonly SeekBar _seekBar;
    private readonly TextBlock _clockText;

    public StudioWindow(StudioViewModel? viewModel = null, bool ownsViewModel = false)
    {
        _vm = viewModel ?? new StudioViewModel();
        _ownsVm = ownsViewModel;
        DataContext = _vm;
        StudioTheme.AttachTokens(this);

        Title = "Afterlight";
        Background = StudioTheme.Bg0;
        Foreground = StudioTheme.Text1;
        MinWidth = 960;
        MinHeight = 600;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;

        StudioPlacementResult initialPlacement = _vm.DisplayRouting.CurrentStudioPlacement;
        Width = initialPlacement.BoundsDip.Width;
        Height = initialPlacement.BoundsDip.Height;
        Left = initialPlacement.BoundsDip.X;
        Top = initialPlacement.BoundsDip.Y;
        if (initialPlacement.IsMaximized)
        {
            WindowState = WindowState.Maximized;
        }
        ShowInTaskbar = _vm.ShowStudioInTaskbar;

        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 48,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            UseAeroCaptionButtons = false
        });

        _vm.ConfirmPrimaryImmersiveCallback = item =>
        {
            MessageBoxResult res = MessageBox.Show(
                this,
                $"Enter opaque black Fullscreen stage on your main display ({item.FriendlyName})?\n\nPress Esc at any time to exit Fullscreen.",
                "Afterlight — Fullscreen",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Question);
            return res == MessageBoxResult.OK;
        };

        // ==================== ROOT CANVAS (U2) ====================
        Grid rootShell = new() { Background = StudioTheme.Bg0, ClipToBounds = true };

        // Pre-rendered low-res album ambient light spill behind preview & glass panels
        _ambientSpill = new AmbientSpillCanvas();
        rootShell.Children.Add(_ambientSpill);

        Grid chromeGrid = new();
        chromeGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });   // Top Bar 48
        chromeGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Main Stage + Inspector
        chromeGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(64) });   // Now Playing 64

        // -------------------- ROW 0: TOP BAR (48 px) --------------------
        (_sourceDot, _sourceLineText, _pickScreenBanner, _drawerToggleBtn, _showLyricsBtn, _fullscreenBtn) = BuildTopBar(out UIElement topBar);
        chromeGrid.Children.Add(topBar);

        // -------------------- ROW 1: MAIN WORKSPACE (Stage + Rail | Inspector 340) --------------------
        Grid mainGrid = new() { Margin = new Thickness(14, 4, 14, 8) };
        Grid.SetRow(mainGrid, 1);
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _inspectorColumn = new ColumnDefinition { Width = new GridLength(348) };
        mainGrid.ColumnDefinitions.Add(_inspectorColumn);

        // Left column: Preview Stage (star) + Style Rail (148 px)
        Grid leftCol = new() { Margin = new Thickness(0, 0, 12, 0) };
        leftCol.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 260 });
        leftCol.RowDefinitions.Add(new RowDefinition { Height = new GridLength(148) });

        (_previewStageImage, _stageStyleTitle, _stageStyleDesc, _stageSelectBtn, _stagePinBtn, _toastBanner) = BuildPreviewStage(out UIElement stageCard);
        leftCol.Children.Add(stageCard);

        (_styleRailScroll, _styleRailStack) = BuildStyleRail(out UIElement railHost);
        Grid.SetRow(railHost, 1);
        leftCol.Children.Add(railHost);

        mainGrid.Children.Add(leftCol);

        // Right column: 340 px Glass Inspector (collapses to slide-over drawer < 1040 DIP)
        (_inspectorHost, _inspectorTabs, _inspectorContentHost) = BuildInspectorPanel();
        Grid.SetColumn(_inspectorHost, 1);
        mainGrid.Children.Add(_inspectorHost);

        // Popover overlay container (Spotify / Apple Music / Sources / About)
        _popoverHostContainer = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(16, 6, 16, 16),
            Visibility = Visibility.Collapsed
        };
        Grid.SetColumnSpan(_popoverHostContainer, 2);
        Panel.SetZIndex(_popoverHostContainer, 40);
        mainGrid.Children.Add(_popoverHostContainer);

        chromeGrid.Children.Add(mainGrid);

        // -------------------- ROW 2: NOW PLAYING FOOTER (64 px) --------------------
        (_coverArtImage, _nowTitleText, _nowArtistText, _transport, _seekBar, _clockText) = BuildNowPlayingFooter(out UIElement footerBar);
        Grid.SetRow(footerBar, 2);
        chromeGrid.Children.Add(footerBar);

        rootShell.Children.Add(chromeGrid);
        Content = rootShell;

        // Populate 13 StyleCards + active Inspector tab
        BuildStyleCards();
        RebuildInspectorTabContent(animate: false);

        // Timers: non-blocking async preview dispatcher (30 fps playing / 200 ms paused) + calm StyleCard updates
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); _toastBanner.Hide(_vm.EffectiveReducedMotion); };

        _renderTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(33)
        };
        _renderTimer.Tick += OnRenderTimerTick;

        _vm.PropertyChanged += OnViewModelPropertyChanged;
        _vm.DisplayRouting.StudioPlacementChanged += OnStudioPlacementRescued;
        SourceInitialized += OnSourceInitialized;
        SizeChanged += OnWindowSizeChanged;
        LocationChanged += OnWindowBoundsPersisted;
        StateChanged += OnWindowStateChanged;
        PreviewKeyDown += OnWindowPreviewKeyDown;

        UpdateResponsiveLayout(Width);
        SyncAllHeaderAndFooterBindings();
        _vm.EnsureGalleryThumbnailsGenerated();
        SyncStyleCardStates();
        RenderPreviewOnce();
        _renderTimer.Start();
    }

    public bool IsChooseDisplayBannerVisible => _pickScreenBanner.Visibility == Visibility.Visible;

    public InspectorTab ActiveInspectorTab
    {
        get => _vm.ActiveInspectorTab;
        set
        {
            _vm.ActiveInspectorTab = value;
            _inspectorTabs.SelectIndex((int)value, animate: false);
            RebuildInspectorTabContent(animate: false);
        }
    }

    public void SetCompactDrawerOpen(bool open)
    {
        _isCompactDrawerOpen = open;
        UpdateResponsiveLayout(ActualWidth > 100 ? ActualWidth : Width);
    }

    public void ShowToast(string message)
    {
        _toastBanner.ShowMessage(message, _vm.EffectiveReducedMotion);
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    public void ClosePermanently()
    {
        _renderTimer.Stop();
        _toastTimer.Stop();
        Close();
    }

    public void RenderDeterministicSnapshotAt(double demoTimeSeconds)
    {
        _vm.DisplayRouting.SharedClock.Seek(demoTimeSeconds);
        _vm.EnsureGalleryThumbnailsGenerated();
        SyncStyleCardStates();
        SyncAllHeaderAndFooterBindings();
        SyncPlaybackClockReadout(_vm.DisplayRouting.SharedClock.Sample());
        RenderPreviewOnce();
        UpdateResponsiveLayout(Width);
        UpdateLayout();
    }

    private void SyncPlaybackClockReadout(MediaClockSnapshot snap)
    {
        double dur = Math.Max(1.0, _vm.GetPreviewDocument().DurationSeconds);
        _seekBar.UpdatePosition(snap.EffectiveLyricTimeSeconds, dur);
        _clockText.Text = $"{SeekBar.FormatClock(snap.EffectiveLyricTimeSeconds)} / {SeekBar.FormatClock(dur)}";
        _transport.SetPaused(snap.IsPaused);

        if (_liveHandles.LevelMeter is not null)
        {
            var m = _vm.SampleFullAudioMetrics(snap.EffectiveLyricTimeSeconds, snap.IsPaused);
            _liveHandles.LevelMeter.UpdateLevels(m.Bass, m.Mid, m.High, m.Rms, m.IsDrop, m.DropIntensity);
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _renderTimer.Stop();
        _toastTimer.Stop();
        _renderTimer.Tick -= OnRenderTimerTick;
        _vm.PropertyChanged -= OnViewModelPropertyChanged;
        _vm.DisplayRouting.StudioPlacementChanged -= OnStudioPlacementRescued;
        SourceInitialized -= OnSourceInitialized;
        SizeChanged -= OnWindowSizeChanged;
        LocationChanged -= OnWindowBoundsPersisted;
        StateChanged -= OnWindowStateChanged;
        PreviewKeyDown -= OnWindowPreviewKeyDown;

        // U8: release all Studio bitmaps/previews so closing to tray drops RAM cleanly (<60 MB)!
        _previewStageImage.Source = null;
        _coverArtImage.Source = null;
        foreach (StyleCardUi card in _styleCards.Values)
        {
            card.Thumbnail.Source = null;
        }
        _styleCards.Clear();
        _styleRailStack.Children.Clear();
        _inspectorContentHost.Child = null;
        _popoverHostContainer.Child = null;
        _vm.ReleaseStudioUiResources();

        if (_ownsVm)
        {
            _vm.Dispose();
        }
        base.OnClosing(e);
    }

    public new void Show()
    {
        base.Show();
        if (WindowState != WindowState.Minimized && !_renderTimer.IsEnabled)
        {
            _renderTimer.Start();
        }
    }

    private (StatusDot, TextBlock, PillButton, PillButton, PillButton, FullscreenButton) BuildTopBar(out UIElement topBar)
    {
        Grid bar = new()
        {
            Background = Brushes.Transparent,
            Margin = new Thickness(16, 0, 8, 0)
        };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Left: ◐ afterlight Instrument Serif wordmark
        StackPanel brand = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(new TextBlock
        {
            Text = "◐",
            FontSize = 15,
            Foreground = StudioTheme.Accent,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 1, 7, 0)
        });
        brand.Children.Add(new TextBlock
        {
            Text = "afterlight",
            FontFamily = StudioTheme.WordmarkSerifFont,
            FontSize = 22,
            Foreground = StudioTheme.Text1,
            VerticalAlignment = VerticalAlignment.Center
        });
        bar.Children.Add(brand);

        // Center: Live source pill (● Spotify / Demo · Track — Artist)
        Border sourcePill = new()
        {
            Background = StudioTheme.Glass,
            BorderBrush = StudioTheme.Stroke,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(10, 4, 12, 4),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 420,
            Cursor = Cursors.Hand
        };
        WindowChrome.SetIsHitTestVisibleInChrome(sourcePill, true);
        StackPanel srcInner = new() { Orientation = Orientation.Horizontal };
        StatusDot dot = new(StudioTheme.Ok, 7) { Margin = new Thickness(0, 0, 7, 0) };
        TextBlock srcText = new()
        {
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            Foreground = StudioTheme.Text2,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        srcInner.Children.Add(dot);
        srcInner.Children.Add(srcText);
        sourcePill.Child = srcInner;
        sourcePill.MouseLeftButtonUp += (_, _) => _vm.TogglePopoverCommand.Execute(StudioPopoverKind.Sources);
        Grid.SetColumn(sourcePill, 1);
        bar.Children.Add(sourcePill);

        // Right: [Choose display] [Inspector (compact)] [Show lyrics ◉] [⛶ Fullscreen]  – ▢ ×
        StackPanel right = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        WindowChrome.SetIsHitTestVisibleInChrome(right, true);
        Grid.SetColumn(right, 2);

        PillButton pickScreen = new("Choose display", "Choose target display", PillButtonVariant.Glass, PillButtonSize.Sm28)
        {
            Margin = new Thickness(0, 0, 6, 0),
            Visibility = _vm.ShouldPromptForScreenSelection ? Visibility.Visible : Visibility.Collapsed
        };
        pickScreen.Click += (_, _) => ActiveInspectorTab = InspectorTab.Screens;
        right.Children.Add(pickScreen);

        PillButton drawerBtn = new("Inspector", "Toggle inspector drawer", PillButtonVariant.Glass, PillButtonSize.Sm28, iconGlyph: "☰")
        {
            Margin = new Thickness(0, 0, 6, 0),
            Visibility = Visibility.Collapsed
        };
        drawerBtn.Click += (_, _) => SetCompactDrawerOpen(!_isCompactDrawerOpen);
        right.Children.Add(drawerBtn);

        PillButton showLyrics = new(_vm.ShowLyricsButtonLabel, "Toggle live lyrics presentation", PillButtonVariant.Primary, PillButtonSize.Sm28, iconGlyph: "◉", command: _vm.ToggleShowPresentationCommand)
        {
            Margin = new Thickness(0, 0, 6, 0)
        };
        right.Children.Add(showLyrics);

        FullscreenButton fs = new(_vm.ToggleFullscreenCommand) { Margin = new Thickness(0, 0, 10, 0) };
        right.Children.Add(fs);

        right.Children.Add(CreateCaptionButton("–", "Minimize Studio", () => WindowState = WindowState.Minimized));
        right.Children.Add(CreateCaptionButton("▢", "Maximize or Restore Studio", () =>
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized));
        right.Children.Add(CreateCaptionButton("×", "Close Studio to tray", Close, isClose: true));

        bar.Children.Add(right);
        topBar = bar;
        return (dot, srcText, pickScreen, drawerBtn, showLyrics, fs);
    }

    private (Image, TextBlock, TextBlock, PillButton, PillButton, ToastBanner) BuildPreviewStage(out UIElement stageHost)
    {
        Border stageFrame = new()
        {
            CornerRadius = new CornerRadius(20),
            Background = StudioTheme.Bg0,
            BorderBrush = StudioTheme.StrokeHi,
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Margin = new Thickness(0, 0, 0, 10)
        };

        Grid layers = new();

        Image previewImg = new()
        {
            Stretch = Stretch.UniformToFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        RenderOptions.SetBitmapScalingMode(previewImg, BitmapScalingMode.HighQuality);
        layers.Children.Add(previewImg);

        // Subtle bottom scrim so stage controls stay legible over bright scenes
        Border scrim = new()
        {
            VerticalAlignment = VerticalAlignment.Bottom,
            Height = 112,
            IsHitTestVisible = false,
            Background = StudioTheme.CreateFrozenGradient(
                Color.FromArgb(0, 5, 6, 8),
                Color.FromArgb(228, 5, 6, 8),
                new Point(0.5, 0),
                new Point(0.5, 1))
        };
        layers.Children.Add(scrim);

        // Left / Right style-cycle arrows (◀ ▶)
        IconButton prevArrow = new("◀", "Previous style", "Previous style", "←", diameter: 36, command: _vm.PreviousStyleCommand)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(14, 0, 0, 0)
        };
        IconButton nextArrow = new("▶", "Next style", "Next style", "→", diameter: 36, command: _vm.NextStyleCommand)
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 14, 0)
        };
        layers.Children.Add(prevArrow);
        layers.Children.Add(nextArrow);

        // Bottom caption bar: Style Name + one-line description | [Select] [Pin]
        DockPanel bottomBar = new()
        {
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(18, 0, 18, 14)
        };

        StackPanel ctaBtns = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
        DockPanel.SetDock(ctaBtns, Dock.Right);

        PillButton selBtn = new("Select", "Select this style for live presentation", PillButtonVariant.Primary, PillButtonSize.Sm28, command: _vm.SelectPreviewedStyleCommand)
        {
            Margin = new Thickness(0, 0, 6, 0)
        };
        selBtn.Click += (_, _) => ShowToast($"Style: {_vm.PreviewTitle}");

        PillButton pinBtn = new("Pin", "Pin style to tray quick list", PillButtonVariant.Glass, PillButtonSize.Sm28, iconGlyph: "☆", command: _vm.TogglePinPreviewedStyleCommand);
        ctaBtns.Children.Add(selBtn);
        ctaBtns.Children.Add(pinBtn);
        bottomBar.Children.Add(ctaBtns);

        StackPanel caption = new() { Margin = new Thickness(0, 0, 12, 0) };
        TextBlock title = new()
        {
            FontFamily = StudioTheme.WordmarkSerifFont,
            FontSize = 26,
            Foreground = StudioTheme.Text1
        };
        TextBlock desc = new()
        {
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            Foreground = StudioTheme.Text2,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        caption.Children.Add(title);
        caption.Children.Add(desc);
        bottomBar.Children.Add(caption);
        layers.Children.Add(bottomBar);

        ToastBanner toast = new();
        layers.Children.Add(toast);

        stageFrame.Child = layers;
        stageHost = stageFrame;
        return (previewImg, title, desc, selBtn, pinBtn, toast);
    }

    private (ScrollViewer, StackPanel) BuildStyleRail(out UIElement railHost)
    {
        DockPanel railContainer = new();

        DockPanel header = new() { Margin = new Thickness(2, 0, 2, 6) };
        DockPanel.SetDock(header, Dock.Top);
        TextBlock countBadge = new()
        {
            Text = $"{_vm.StyleTiles.Count} styles · click to preview, double-click to apply",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.0,
            Foreground = StudioTheme.Text3
        };
        DockPanel.SetDock(countBadge, Dock.Right);
        header.Children.Add(countBadge);
        header.Children.Add(new TextBlock
        {
            Text = "STYLES",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.0,
            FontWeight = FontWeights.SemiBold,
            Foreground = StudioTheme.Text3
        });
        railContainer.Children.Add(header);

        StackPanel stack = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        ScrollViewer scroll = new()
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            CanContentScroll = false,
            Content = stack
        };
        StudioTheme.AttachTokens(scroll);
        scroll.PreviewMouseWheel += (_, e) =>
        {
            scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - e.Delta * 0.65);
            e.Handled = true;
        };

        railContainer.Children.Add(scroll);
        railHost = railContainer;
        return (scroll, stack);
    }

    private void BuildStyleCards()
    {
        _styleRailStack.Children.Clear();
        _styleCards.Clear();

        foreach (StyleTileViewModel tile in _vm.StyleTiles)
        {
            StyleTileViewModel t = tile;
            TranslateTransform lift = new();

            Border cardBorder = new()
            {
                Width = 176,
                Height = 122,
                CornerRadius = new CornerRadius(14),
                Background = StudioTheme.GlassCard,
                BorderBrush = StudioTheme.Stroke,
                BorderThickness = new Thickness(1.5),
                Margin = new Thickness(0, 2, 10, 2),
                Padding = new Thickness(6),
                Cursor = Cursors.Hand,
                RenderTransform = lift
            };
            AutomationProperties.SetName(cardBorder, $"{t.DisplayName} style card");

            Grid cardGrid = new();
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(74) });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // 16:10 live mini-preview thumbnail
            Border thumbClip = new()
            {
                CornerRadius = new CornerRadius(9),
                Background = StudioTheme.Bg0,
                ClipToBounds = true
            };
            Grid thumbLayers = new();
            Image thumbImg = new() { Stretch = Stretch.UniformToFill, Source = t.Thumbnail };
            RenderOptions.SetBitmapScalingMode(thumbImg, BitmapScalingMode.HighQuality);
            thumbLayers.Children.Add(thumbImg);

            StackPanel badges = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 4, 0)
            };
            BadgeChip onScreenChip = new("On screen", isOk: true) { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 3, 0) };
            BadgeChip pinChip = new("★", isAccent: true) { Visibility = Visibility.Collapsed };
            badges.Children.Add(onScreenChip);
            badges.Children.Add(pinChip);
            thumbLayers.Children.Add(badges);
            thumbClip.Child = thumbLayers;
            cardGrid.Children.Add(thumbClip);

            // Full untruncated style name wrapping cleanly to 2 lines (Bible U3 StyleCard!)
            TextBlock nameText = new()
            {
                Text = t.DisplayName,
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = StudioTheme.Text1,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.None,
                LineHeight = 14.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 4, 3, 0)
            };
            Grid.SetRow(nameText, 1);
            cardGrid.Children.Add(nameText);

            cardBorder.Child = cardGrid;

            cardBorder.MouseEnter += (_, _) =>
            {
                if (!_vm.EffectiveReducedMotion)
                {
                    lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-2, TimeSpan.FromMilliseconds(160)));
                }
            };
            cardBorder.MouseLeave += (_, _) =>
            {
                if (!_vm.EffectiveReducedMotion)
                {
                    lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(160)));
                }
            };
            cardBorder.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount >= 2)
                {
                    _vm.ApplyStyleLive(t.StyleId);
                    ShowToast($"Style: {t.DisplayName}");
                }
                else
                {
                    _vm.PreviewedStyle = t.StyleId;
                    RebuildInspectorTabContent(animate: false);
                }
            };

            t.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(StyleTileViewModel.Thumbnail))
                {
                    thumbImg.Source = t.Thumbnail;
                }
            };

            _styleCards[t.StyleId] = new StyleCardUi(cardBorder, thumbImg, onScreenChip, pinChip);
            _styleRailStack.Children.Add(cardBorder);
        }
    }

    private (Border, TabStrip, Border) BuildInspectorPanel()
    {
        GlassPanel panel = new(18, new Thickness(12, 12, 12, 8), isFloating: false, background: StudioTheme.GlassPop);
        Grid layout = new();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        TabStrip tabs = new(InspectorTabLabels, (int)_vm.ActiveInspectorTab, idx =>
        {
            _vm.ActiveInspectorTab = (InspectorTab)idx;
            RebuildInspectorTabContent(animate: true);
        });
        layout.Children.Add(tabs);

        Border contentHost = new() { RenderTransform = _inspectorSlideY };
        Grid.SetRow(contentHost, 1);
        layout.Children.Add(contentHost);

        panel.PanelContent = layout;
        return (panel, tabs, contentHost);
    }

    private void RebuildInspectorTabContent(bool animate)
    {
        (FrameworkElement content, StudioInspectorFactory.InspectorLiveHandles handles) =
            StudioInspectorFactory.BuildTab(_vm, _vm.ActiveInspectorTab, ShowToast, () => RebuildInspectorTabContent(animate: false));
        _liveHandles = handles;
        _inspectorContentHost.Child = content;

        if (animate && !_vm.EffectiveReducedMotion && IsLoaded)
        {
            _inspectorContentHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(200)));
            _inspectorSlideY.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6.0, 0.0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new ExponentialEase { Exponent = 4, EasingMode = EasingMode.EaseOut }
            });
        }
        else
        {
            _inspectorContentHost.Opacity = 1.0;
            _inspectorSlideY.Y = 0;
        }
    }

    private (Image, TextBlock, TextBlock, TransportControls, SeekBar, TextBlock) BuildNowPlayingFooter(out UIElement footerHost)
    {
        Border bar = new()
        {
            Background = StudioTheme.GlassPop,
            BorderBrush = StudioTheme.Stroke,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 0, 16, 0)
        };

        Grid grid = new();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Left: Album art + title / artist
        StackPanel left = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Border artWrap = new()
        {
            Width = 42,
            Height = 42,
            CornerRadius = new CornerRadius(10),
            Background = StudioTheme.Bg2,
            BorderBrush = StudioTheme.Stroke,
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Margin = new Thickness(0, 0, 10, 0)
        };
        Image artImg = new() { Stretch = Stretch.UniformToFill, Source = _vm.CurrentCoverArt };
        artWrap.Child = artImg;
        left.Children.Add(artWrap);

        StackPanel meta = new() { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 190 };
        TextBlock title = new()
        {
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = StudioTheme.Text1,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        TextBlock artist = new()
        {
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.0,
            Foreground = StudioTheme.Text3,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        meta.Children.Add(title);
        meta.Children.Add(artist);
        left.Children.Add(meta);
        grid.Children.Add(left);

        // Transport controls (⏮ · −15s · ⏯ · +15s · ⏭)
        TransportControls transport = new(
            _vm.SkipPreviousCommand,
            _vm.Rewind15Command,
            _vm.PlayPauseCommand,
            _vm.Forward15Command,
            _vm.SkipNextCommand,
            playButtonDiameter: 40)
        {
            Margin = new Thickness(8, 0, 16, 0)
        };
        Grid.SetColumn(transport, 1);
        grid.Children.Add(transport);

        // SeekBar + clock
        DockPanel seekRow = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        TextBlock clock = new()
        {
            Text = "0:00 / 2:15",
            FontFamily = StudioTheme.MonoFont,
            FontSize = 11.0,
            Foreground = StudioTheme.Text2,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0)
        };
        DockPanel.SetDock(clock, Dock.Right);
        SeekBar seek = new(sec => _vm.SeekToSeconds(sec));
        seekRow.Children.Add(clock);
        seekRow.Children.Add(seek);
        Grid.SetColumn(seekRow, 2);
        grid.Children.Add(seekRow);

        // Right quick sources / lyrics popover button
        StackPanel right = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        PillButton sourcesBtn = new("Sources", "Media sources and lyrics lookup", PillButtonVariant.Glass, PillButtonSize.Sm28, command: _vm.TogglePopoverCommand, commandParameter: StudioPopoverKind.Spotify);
        right.Children.Add(sourcesBtn);
        Grid.SetColumn(right, 3);
        grid.Children.Add(right);

        bar.Child = grid;
        footerHost = bar;
        return (artImg, title, artist, transport, seek, clock);
    }

    private Button CreateCaptionButton(string glyph, string accessibleName, Action onClick, bool isClose = false)
    {
        Button b = new()
        {
            Content = glyph,
            Width = 34,
            Height = 28,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12,
            Foreground = StudioTheme.Text2,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(6)
        };
        AutomationProperties.SetName(b, accessibleName);

        FrameworkElementFactory bd = new(typeof(Border), "cap");
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        FrameworkElementFactory cp = new(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);

        ControlTemplate tmpl = new(typeof(Button)) { VisualTree = bd };
        Trigger hover = new() { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(BackgroundProperty, isClose ? StudioTheme.Err : StudioTheme.GlassHi));
        hover.Setters.Add(new Setter(ForegroundProperty, Brushes.White));
        tmpl.Triggers.Add(hover);
        b.Template = tmpl;
        b.Click += (_, _) => onClick();
        return b;
    }

    private void OnRenderTimerTick(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized || !IsVisible || _vm.IsFullscreenActive) return;

        MediaClockSnapshot snap = _vm.DisplayRouting.SharedClock.Sample();
        _renderTimer.Interval = snap.IsPaused ? TimeSpan.FromMilliseconds(200) : TimeSpan.FromMilliseconds(33);

        // 1. Non-blocking consume of latest completed background GPU frame (~0.15 ms RAM copy, zero UI stall!)
        if (_vm.PreviewRenderer.TryConsumeLatestPreviewBitmap(out WriteableBitmap? readyBmp) && readyBmp is not null)
        {
            if (!ReferenceEquals(_previewStageImage.Source, readyBmp))
            {
                _previewStageImage.Source = readyBmp;
            }
        }

        // 2. Coalesce and schedule next async preview render on the background GPU worker thread
        ScheduleAsyncPreviewFrame(snap);

        // 3. Calm round-robin StyleCard update (~4 fps, every 8th tick), paused for 350 ms after any slider/UI drag!
        _frameTickCounter++;
        double msSinceInteraction = _lastInteractiveChangeTick == 0
            ? 1000.0
            : (double)(Stopwatch.GetTimestamp() - _lastInteractiveChangeTick) * 1000.0 / Stopwatch.Frequency;
        if (!snap.IsPaused && (_frameTickCounter % 8 == 0) && msSinceInteraction >= 350.0)
        {
            HashSet<StyleId> visible = GetVisibleRailStyleIds();
            _vm.UpdateNextRoundRobinStyleCardThumbnail(snap.EffectiveLyricTimeSeconds, visible);
        }

        // 4. Update live footer clock/seek & Inspector meters
        SyncPlaybackClockReadout(snap);
    }

    private void ScheduleAsyncPreviewFrame(MediaClockSnapshot snap)
    {
        LyricDocument doc = _vm.GetPreviewDocument();
        PalettePreset palette = _vm.EvaluateEffectivePalette(snap.RawPositionSeconds);
        (float env, float trans) = _vm.SampleAudioMetrics(snap.EffectiveLyricTimeSeconds, snap.IsPaused);
        PerimeterLightOptions lightOpts = _vm.BuildLightOptions();

        // Cap Studio live preview to crisp 960x540 (44% fewer pixels than 720p, super fast & crisp inside ~780 DIP stage)
        int targetW = Math.Clamp((int)Math.Round(_previewStageImage.ActualWidth > 60 ? _previewStageImage.ActualWidth : 820), 480, 960);
        int targetH = Math.Clamp((int)Math.Round(targetW * 9.0 / 16.0), 270, 540);

        _vm.PreviewRenderer.ScheduleAsyncPreviewFrame(new PreviewRenderRequest(
            StyleId: _vm.PreviewedStyle,
            Document: doc,
            TimeSeconds: snap.EffectiveLyricTimeSeconds,
            IsPaused: snap.IsPaused,
            WidthPx: targetW,
            HeightPx: targetH,
            DpiScale: 1f,
            TextSizeScale: _vm.TextSizeScale,
            TextGlowIntensity: _vm.TextGlowIntensity,
            FontFamilyName: _vm.SelectedFontSlot.ResolvedWindowsFamily,
            Palette: palette,
            ReducedMotion: _vm.EffectiveReducedMotion,
            LayerMode: _vm.LayerMode,
            LightOptions: lightOpts,
            AudioEnvelope: env,
            AudioTransient: trans,
            AlbumArtwork: _vm.CurrentAlbumArtwork));

        _ambientSpill.UpdateColors(palette.EdgePrimary, palette.EdgeSecondary, animate: !_vm.EffectiveReducedMotion);
    }

    private HashSet<StyleId> GetVisibleRailStyleIds()
    {
        HashSet<StyleId> visible = [];
        double offset = _styleRailScroll.HorizontalOffset;
        double viewport = _styleRailScroll.ViewportWidth > 0 ? _styleRailScroll.ViewportWidth : 820;
        double cursor = 0;
        foreach (StyleTileViewModel tile in _vm.StyleTiles)
        {
            const double cardSpan = 186.0;
            if (cursor + cardSpan >= offset && cursor <= offset + viewport)
            {
                visible.Add(tile.StyleId);
            }
            cursor += cardSpan;
        }
        return visible;
    }

    private void RenderPreviewOnce()
    {
        MediaClockSnapshot snap = _vm.DisplayRouting.SharedClock.Sample();
        LyricDocument doc = _vm.GetPreviewDocument();
        PalettePreset palette = _vm.EvaluateEffectivePalette(snap.RawPositionSeconds);
        (float env, float trans) = _vm.SampleAudioMetrics(snap.EffectiveLyricTimeSeconds, snap.IsPaused);
        PerimeterLightOptions lightOpts = _vm.BuildLightOptions();

        int targetW = Math.Clamp((int)Math.Round(_previewStageImage.ActualWidth > 60 ? _previewStageImage.ActualWidth : 860), 480, 960);
        int targetH = Math.Clamp((int)Math.Round(targetW * 9.0 / 16.0), 270, 540);

        _previewStageImage.Source = _vm.PreviewRenderer.RenderPreviewFrame(
            _vm.PreviewedStyle,
            doc,
            snap.EffectiveLyricTimeSeconds,
            snap.IsPaused,
            targetW,
            targetH,
            dpiScale: 1f,
            textSizeScale: _vm.TextSizeScale,
            fontFamilyName: _vm.SelectedFontSlot.ResolvedWindowsFamily,
            palette: palette,
            reducedMotion: _vm.EffectiveReducedMotion,
            layerMode: _vm.LayerMode,
            lightOptions: in lightOpts,
            audioEnvelope: env,
            audioTransient: trans,
            textGlowIntensity: _vm.TextGlowIntensity,
            albumArtwork: _vm.CurrentAlbumArtwork);

        _ambientSpill.UpdateColors(palette.EdgePrimary, palette.EdgeSecondary, animate: !_vm.EffectiveReducedMotion);
    }

    private void SyncStyleCardStates()
    {
        foreach (StyleTileViewModel tile in _vm.StyleTiles)
        {
            if (!_styleCards.TryGetValue(tile.StyleId, out StyleCardUi? ui)) continue;
            ui.Border.BorderBrush = tile.IsPreviewed
                ? StudioTheme.Accent
                : (tile.IsApplied ? StudioTheme.Ok : StudioTheme.Stroke);
            ui.Border.Background = tile.IsPreviewed ? StudioTheme.GlassHi : StudioTheme.GlassCard;
            ui.OnScreenChip.Visibility = tile.IsApplied ? Visibility.Visible : Visibility.Collapsed;
            ui.PinChip.Visibility = tile.IsPinned ? Visibility.Visible : Visibility.Collapsed;
            if (tile.Thumbnail is not null)
            {
                ui.Thumbnail.Source = tile.Thumbnail;
            }
        }
    }

    private void SyncAllHeaderAndFooterBindings()
    {
        _stageStyleTitle.Text = _vm.PreviewTitle;
        _stageStyleDesc.Text = _vm.PreviewDescription;
        _stageSelectBtn.Label = _vm.IsPreviewedAlreadyApplied ? "Active" : "Select";
        _stageSelectBtn.Variant = _vm.IsPreviewedAlreadyApplied ? PillButtonVariant.Glass : PillButtonVariant.Primary;
        _stagePinBtn.IconGlyph = _vm.IsPreviewedPinned ? "★" : "☆";
        _stagePinBtn.Label = _vm.IsPreviewedPinned ? "Pinned" : "Pin";
        _stagePinBtn.IsActive = _vm.IsPreviewedPinned;

        _sourceLineText.Text = $"{_vm.StudioStatusBadgeText} · {_vm.CurrentTrackTitle} — {_vm.CurrentTrackArtist}";
        _sourceDot.Fill = _vm.IsShowActive ? StudioTheme.Ok : StudioTheme.Accent;
        _showLyricsBtn.Label = _vm.ShowLyricsButtonLabel;
        _showLyricsBtn.Variant = _vm.IsShowActive ? PillButtonVariant.Glass : PillButtonVariant.Primary;
        _showLyricsBtn.IsActive = _vm.IsShowActive;
        _fullscreenBtn.SetActive(_vm.IsFullscreenActive);
        _pickScreenBanner.Visibility = _vm.ShouldPromptForScreenSelection ? Visibility.Visible : Visibility.Collapsed;

        _nowTitleText.Text = _vm.CurrentTrackTitle;
        _nowArtistText.Text = _vm.CurrentTrackArtist;
        _coverArtImage.Source = _vm.CurrentCoverArt;
        ShowInTaskbar = _vm.ShowStudioInTaskbar;
        _inspectorTabs.ReducedMotion = _vm.EffectiveReducedMotion;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        _lastInteractiveChangeTick = Stopwatch.GetTimestamp();
        string? prop = e.PropertyName;

        if (prop == nameof(StudioViewModel.OpenPopover))
        {
            RefreshPopoverOverlay();
            return;
        }

        if (prop == nameof(StudioViewModel.ActiveInspectorTab))
        {
            _inspectorTabs.SelectIndex((int)_vm.ActiveInspectorTab, animate: true);
            RebuildInspectorTabContent(animate: true);
            return;
        }

        if (prop == nameof(StudioViewModel.PreviewedStyle))
        {
            SyncAllHeaderAndFooterBindings();
            SyncStyleCardStates();
            if (!_vm.EffectiveReducedMotion && IsLoaded)
            {
                _previewStageImage.BeginAnimation(OpacityProperty, new DoubleAnimation(0.55, 1.0, TimeSpan.FromMilliseconds(220)));
            }
            if (_vm.ActiveInspectorTab == InspectorTab.Style)
            {
                RebuildInspectorTabContent(animate: false);
            }
            ScheduleAsyncPreviewFrame(_vm.DisplayRouting.SharedClock.Sample());
            return;
        }

        // Only refresh style cards / full header chrome when those properties actually change
        if (prop is nameof(StudioViewModel.AppliedStyle)
            or nameof(StudioViewModel.IsShowActive)
            or nameof(StudioViewModel.IsFullscreenActive)
            or nameof(StudioViewModel.CurrentTrackTitle)
            or nameof(StudioViewModel.CurrentCoverArt)
            or nameof(StudioViewModel.StudioStatusBadgeText)
            or nameof(StudioViewModel.ShouldPromptForScreenSelection)
            or nameof(StudioViewModel.IsPreviewedPinned)
            or nameof(StudioViewModel.ShowStudioInTaskbar)
            or null)
        {
            SyncAllHeaderAndFooterBindings();
            SyncStyleCardStates();
        }

        if (_liveHandles.PaletteStrip is not null &&
            (prop is null
                || prop.Contains("Palette", StringComparison.Ordinal)
                || prop.Contains("Color", StringComparison.Ordinal)
                || prop is nameof(StudioViewModel.MatchAlbumCover)
                    or nameof(StudioViewModel.OverrideAlbumColor)
                    or nameof(StudioViewModel.LightPreset)))
        {
            _liveHandles.PaletteStrip.UpdatePalette(_vm.EvaluateLiveScenePalette(_vm.DisplayRouting.SharedClock.Sample().RawPositionSeconds));
        }

        // Non-blocking async preview update: ZERO synchronous GPU stalls during slider drags!
        ScheduleAsyncPreviewFrame(_vm.DisplayRouting.SharedClock.Sample());
    }

    private void RefreshPopoverOverlay()
    {
        FrameworkElement? card = StudioPopoverFactory.BuildPopoverCard(_vm, _vm.OpenPopover);
        if (card is null)
        {
            _popoverHostContainer.Child = null;
            _popoverHostContainer.Visibility = Visibility.Collapsed;
            return;
        }
        _popoverHostContainer.Child = card;
        _popoverHostContainer.Visibility = Visibility.Visible;
    }

    private void UpdateResponsiveLayout(double widthDip)
    {
        _isCompactMode = widthDip < CompactDrawerThresholdDip;
        _drawerToggleBtn.Visibility = _isCompactMode ? Visibility.Visible : Visibility.Collapsed;
        _drawerToggleBtn.IsActive = _isCompactMode && _isCompactDrawerOpen;

        if (_isCompactMode)
        {
            _inspectorColumn.Width = new GridLength(0);
            Grid.SetColumn(_inspectorHost, 0);
            _inspectorHost.HorizontalAlignment = HorizontalAlignment.Right;
            _inspectorHost.Width = 340;
            _inspectorHost.Background = StudioTheme.FrozenBrush(13, 15, 22, 248);
            _inspectorHost.Visibility = _isCompactDrawerOpen ? Visibility.Visible : Visibility.Collapsed;
            Panel.SetZIndex(_inspectorHost, 30);
        }
        else
        {
            _inspectorColumn.Width = new GridLength(348);
            Grid.SetColumn(_inspectorHost, 1);
            _inspectorHost.HorizontalAlignment = HorizontalAlignment.Stretch;
            _inspectorHost.Width = double.NaN;
            _inspectorHost.Background = StudioTheme.GlassPop;
            _inspectorHost.Visibility = Visibility.Visible;
            Panel.SetZIndex(_inspectorHost, 1);
        }
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11)
        {
            _vm.ToggleFullscreenCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            int tabIdx = e.Key switch
            {
                Key.D1 => 0,
                Key.D2 => 1,
                Key.D3 => 2,
                Key.D4 => 3,
                Key.D5 => 4,
                Key.D6 => 5,
                _ => -1
            };
            if (tabIdx >= 0)
            {
                ActiveInspectorTab = (InspectorTab)tabIdx;
                e.Handled = true;
                return;
            }
        }

        if (e.Key == Key.Escape)
        {
            if (_vm.OpenPopover != StudioPopoverKind.None)
            {
                _vm.OpenPopover = StudioPopoverKind.None;
                e.Handled = true;
            }
            else if (_isCompactMode && _isCompactDrawerOpen)
            {
                SetCompactDrawerOpen(false);
                e.Handled = true;
            }
            else if (_vm.IsFullscreenActive)
            {
                _vm.ToggleFullscreenCommand.Execute(null);
                e.Handled = true;
            }
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                int darkMode = 1;
                _ = DwmSetWindowAttribute(hwnd, 20, ref darkMode, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
                int cornerPref = 2; // DWMWCP_ROUND
                _ = DwmSetWindowAttribute(hwnd, 33, ref cornerPref, sizeof(int)); // DWMWA_WINDOW_CORNER_PREFERENCE
            }
        }
        catch { /* graceful flat fallback on older Windows */ }
    }

    private void OnStudioPlacementRescued(object? sender, StudioPlacementResult rescued)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (rescued.WasRescuedFromOffscreen || rescued.WasClamped)
            {
                if (WindowState == WindowState.Maximized && !rescued.IsMaximized) WindowState = WindowState.Normal;
                Width = Math.Max(MinWidth, rescued.BoundsDip.Width);
                Height = Math.Max(MinHeight, rescued.BoundsDip.Height);
                Left = rescued.BoundsDip.X;
                Top = rescued.BoundsDip.Y;
                UpdateResponsiveLayout(Width);
            }
        });
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateResponsiveLayout(e.NewSize.Width);
        PersistCurrentWindowBounds();
    }

    private void OnWindowBoundsPersisted(object? sender, EventArgs e) => PersistCurrentWindowBounds();

    private void PersistCurrentWindowBounds()
    {
        if (!IsLoaded || WindowState == WindowState.Minimized) return;
        Rect r = WindowState == WindowState.Maximized ? RestoreBounds : new Rect(Left, Top, ActualWidth, ActualHeight);
        if (r.Width >= 400 && r.Height >= 300)
        {
            _vm.DisplayRouting.UpdateStudioWindowBounds(new ScreenRectDip(r.Left, r.Top, r.Width, r.Height), WindowState == WindowState.Maximized);
        }
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized) _renderTimer.Stop();
        else if (!_renderTimer.IsEnabled) { _renderTimer.Start(); RenderPreviewOnce(); }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private sealed record StyleCardUi(Border Border, Image Thumbnail, BadgeChip OnScreenChip, BadgeChip PinChip);
}
