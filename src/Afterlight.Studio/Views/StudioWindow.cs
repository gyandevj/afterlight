using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Rendering.Lighting;
using Afterlight.Studio.Models;
using Afterlight.Studio.ViewModels;

namespace Afterlight.Studio.Views;

/// <summary>
/// Resizable native Windows Studio window (~1060x680 default, clamped cleanly to 1366x768@100%
/// and 1920x1080@150% = 1280x720 DIPs) with live Direct2D GPU preview, top-center slim grouped
/// controls, bottom-left editorial serif header, and responsive 13-style gallery.
/// </summary>
public sealed class StudioWindow : Window
{
    private readonly StudioViewModel _vm;
    private readonly bool _ownsVm;
    private readonly DispatcherTimer _renderTimer;
    private int _frameTickCounter;

    private readonly Image _previewStageImage;
    private readonly Border _previewBackdropTint;
    private readonly TextBlock _familyText;
    private readonly TextBlock _editorialTitleText;
    private readonly TextBlock _descriptionText;
    private readonly Button _selectButton;
    private readonly Button _pinButton;
    private readonly TextBlock _statusBadgeText;
    private readonly Button _showLyricsTopButton;
    private readonly Button _fullscreenTopButton;
    private readonly StackPanel _paginationDotsPanel;
    private readonly WrapPanel _galleryWrapPanel;
    private readonly Border _popoverHostContainer;
    private readonly Dictionary<StyleId, TileUiElements> _tileElements = [];

    // Responsive top-bar buttons (collapse lower-priority items on narrow widths < 960 DIPs)
    private readonly Button _aestheticsTopBtn;
    private readonly Button _lightingTopBtn;
    private readonly Button _spotifyTopBtn;
    private readonly Button _appleMusicTopBtn;
    private readonly Button _overflowTopBtn;
    private readonly Button _pickScreenBanner;

    public StudioWindow(StudioViewModel? viewModel = null, bool ownsViewModel = false)
    {
        _vm = viewModel ?? new StudioViewModel();
        _ownsVm = ownsViewModel;
        DataContext = _vm;

        Title = "Afterlight";
        Background = StudioTheme.WindowBg;
        Foreground = StudioTheme.TextPrimary;
        MinWidth = 820;
        MinHeight = 540;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;

        // Apply work-area clamped initial placement via StudioWindowPlacementPolicy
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

        // Preserve native Windows resize, Aero snap, drag, minimize, maximize & close behavior
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 32,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(1),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });

        _vm.ConfirmPrimaryImmersiveCallback = item =>
        {
            MessageBoxResult res = MessageBox.Show(
                this,
                $"Enter opaque black Fullscreen stage on your main display ({item.FriendlyName})?\n\nTip: Click-through overlay lets you keep using your apps underneath; press Escape at any time to exit Fullscreen.",
                "Afterlight — Fullscreen on Main Display",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Question);
            return res == MessageBoxResult.OK;
        };

        // Root layout: [0] Slim 32px native caption strip, [1] ~62% Preview Stage, [2] ~38% All styles gallery
        Grid rootGrid = new() { Background = StudioTheme.WindowBg };
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(32) });
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6.1, GridUnitType.Star) });
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3.9, GridUnitType.Star), MinHeight = 205 });

        // Row 0: Native caption bar with wordmark + Windows minimize/maximize/close buttons
        rootGrid.Children.Add(BuildTitleCaptionBar());

        // Row 1: Upper Preview Stage (~upper two thirds)
        Grid previewOuter = new() { Margin = new Thickness(14, 2, 14, 6) };
        Grid.SetRow(previewOuter, 1);

        _previewBackdropTint = new Border
        {
            CornerRadius = new CornerRadius(16),
            BorderBrush = StudioTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Background = CreateDirectionalPreviewBrush(_vm.EvaluateEffectivePalette(5.9))
        };

        Grid stageLayers = new();

        _previewStageImage = new Image
        {
            Stretch = Stretch.UniformToFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        RenderOptions.SetBitmapScalingMode(_previewStageImage, BitmapScalingMode.HighQuality);
        stageLayers.Children.Add(_previewStageImage);

        // Directional bottom vignette fading cleanly to ink black behind editorial serif title
        Border bottomScrim = new()
        {
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Bottom,
            Height = 165,
            Background = new LinearGradientBrush(
                Color.FromArgb(0, 5, 6, 9),
                Color.FromArgb(236, 5, 6, 9),
                new Point(0.5, 0.0),
                new Point(0.5, 1.0))
        };
        stageLayers.Children.Add(bottomScrim);

        // Top floating controls: Center grouped [Size | Font | Screen | Aesthetics] + [Lighting]; Right [Status | Spotify | Apple Music | Show lyrics]
        Grid topOverlayBar = new()
        {
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(14, 12, 14, 0)
        };
        topOverlayBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        topOverlayBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topOverlayBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });

        // Top-left subtle First-Use multi-monitor prompt pill ONLY when ShouldPromptForScreenSelection is true (strictly hidden on 1 display!)
        _pickScreenBanner = StudioTheme.CreatePillButton(
            "Choose display ▾",
            "Choose target display for lyrics and lighting",
            _vm.TogglePopoverCommand,
            StudioPopoverKind.Screen,
            cornerRadius: 12,
            padding: new Thickness(10, 5, 10, 5),
            fontSize: 11.5);
        _pickScreenBanner.Visibility = _vm.ShouldPromptForScreenSelection ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(_pickScreenBanner, 0);
        topOverlayBar.Children.Add(_pickScreenBanner);

        // Top-center grouped slim pill + adjacent Lighting pill
        StackPanel centerControls = new()
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        Grid.SetColumn(centerControls, 1);

        Border groupedBar = new()
        {
            Background = StudioTheme.FrozenBrush(15, 18, 26, 232),
            BorderBrush = StudioTheme.BorderStrong,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(15),
            Padding = new Thickness(3, 2, 3, 2)
        };
        StackPanel groupedInner = new() { Orientation = Orientation.Horizontal };
        groupedInner.Children.Add(CreateTopBarTabButton("Size", "Text size and motion settings", StudioPopoverKind.Size));
        groupedInner.Children.Add(CreateTopBarTabButton("Font", "Typeface personality settings", StudioPopoverKind.Font));
        groupedInner.Children.Add(CreateTopBarTabButton("Screen", "Screen selection and overlay routing", StudioPopoverKind.Screen));
        _aestheticsTopBtn = CreateTopBarTabButton("Aesthetics", "Colors and presets", StudioPopoverKind.Aesthetics);
        groupedInner.Children.Add(_aestheticsTopBtn);
        groupedBar.Child = groupedInner;
        centerControls.Children.Add(groupedBar);

        _lightingTopBtn = StudioTheme.CreatePillButton(
            "Lighting",
            "Perimeter edge lighting controls",
            _vm.TogglePopoverCommand,
            StudioPopoverKind.Lighting,
            cornerRadius: 15,
            padding: new Thickness(12, 5, 12, 5),
            fontSize: 12);
        _lightingTopBtn.Margin = new Thickness(7, 0, 0, 0);
        centerControls.Children.Add(_lightingTopBtn);

        _overflowTopBtn = StudioTheme.CreatePillButton(
            "More ⋯",
            "More Studio controls",
            _vm.TogglePopoverCommand,
            StudioPopoverKind.Overflow,
            cornerRadius: 15,
            padding: new Thickness(10, 5, 10, 5),
            fontSize: 12);
        _overflowTopBtn.Margin = new Thickness(7, 0, 0, 0);
        _overflowTopBtn.Visibility = Visibility.Collapsed;
        centerControls.Children.Add(_overflowTopBtn);

        topOverlayBar.Children.Add(centerControls);

        // Top-right status badge + Spotify + Apple Music + one-click Show lyrics CTA
        StackPanel rightControls = new()
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(rightControls, 2);

        Border statusPill = new()
        {
            Background = StudioTheme.FrozenBrush(15, 18, 26, 224),
            BorderBrush = StudioTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(9, 4, 9, 4),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        StackPanel statusInner = new() { Orientation = Orientation.Horizontal };
        statusInner.Children.Add(new Border
        {
            Width = 6,
            Height = 6,
            CornerRadius = new CornerRadius(3),
            Background = StudioTheme.AccentCoral,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        });
        _statusBadgeText = new TextBlock
        {
            Text = _vm.StudioStatusBadgeText,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.2,
            FontWeight = FontWeights.Medium,
            Foreground = StudioTheme.TextSecondary,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(_statusBadgeText, "Playback and lyric timing status");
        statusInner.Children.Add(_statusBadgeText);
        statusPill.Child = statusInner;
        rightControls.Children.Add(statusPill);

        _spotifyTopBtn = StudioTheme.CreatePillButton("Spotify", "Spotify session status and timing nudge",
            _vm.TogglePopoverCommand, StudioPopoverKind.Spotify, cornerRadius: 14, padding: new Thickness(10, 5, 10, 5), fontSize: 11.5);
        _spotifyTopBtn.Margin = new Thickness(0, 0, 5, 0);
        rightControls.Children.Add(_spotifyTopBtn);

        _appleMusicTopBtn = StudioTheme.CreatePillButton("Apple Music", "Apple Music session status and timing nudge",
            _vm.TogglePopoverCommand, StudioPopoverKind.AppleMusic, cornerRadius: 14, padding: new Thickness(10, 5, 10, 5), fontSize: 11.5);
        _appleMusicTopBtn.Margin = new Thickness(0, 0, 6, 0);
        rightControls.Children.Add(_appleMusicTopBtn);

        _showLyricsTopButton = StudioTheme.CreatePillButton(
            _vm.ShowLyricsButtonLabel,
            "Toggle live lyrics and edge light presentation",
            _vm.ToggleShowPresentationCommand,
            isPrimaryLight: true,
            cornerRadius: 14,
            padding: new Thickness(12, 5, 12, 5),
            fontSize: 11.8);
        _showLyricsTopButton.Margin = new Thickness(0, 0, 6, 0);
        rightControls.Children.Add(_showLyricsTopButton);

        _fullscreenTopButton = StudioTheme.CreatePillButton(
            _vm.FullscreenButtonLabel,
            "Toggle Fullscreen (F11)",
            _vm.ToggleFullscreenCommand,
            cornerRadius: 14,
            padding: new Thickness(10, 5, 10, 5),
            fontSize: 11.5);
        AutomationProperties.SetName(_fullscreenTopButton, "Fullscreen");
        rightControls.Children.Add(_fullscreenTopButton);

        topOverlayBar.Children.Add(rightControls);
        stageLayers.Children.Add(topOverlayBar);

        // Opposite preview edges: unobtrusive Previous / Next chevrons
        Button prevChevron = StudioTheme.CreatePillButton("‹", "Previous lyric style", _vm.PreviousStyleCommand,
            cornerRadius: 16, padding: new Thickness(10, 4, 10, 6), fontSize: 18);
        prevChevron.HorizontalAlignment = HorizontalAlignment.Left;
        prevChevron.VerticalAlignment = VerticalAlignment.Center;
        prevChevron.Margin = new Thickness(12, 0, 0, 0);
        prevChevron.Opacity = 0.78;
        stageLayers.Children.Add(prevChevron);

        Button nextChevron = StudioTheme.CreatePillButton("›", "Next lyric style", _vm.NextStyleCommand,
            cornerRadius: 16, padding: new Thickness(10, 4, 10, 6), fontSize: 18);
        nextChevron.HorizontalAlignment = HorizontalAlignment.Right;
        nextChevron.VerticalAlignment = VerticalAlignment.Center;
        nextChevron.Margin = new Thickness(0, 0, 12, 0);
        nextChevron.Opacity = 0.78;
        stageLayers.Children.Add(nextChevron);

        // Bottom-left anchored family label, 40 DIP editorial serif title, short description, Select & Pin
        StackPanel bottomLeftAnchor = new()
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(22, 0, 220, 16),
            MaxWidth = 540
        };

        _familyText = new TextBlock
        {
            Text = _vm.PreviewFamilyUpper,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = StudioTheme.TextMuted,
            Margin = new Thickness(1, 0, 0, 1)
        };
        bottomLeftAnchor.Children.Add(_familyText);

        _editorialTitleText = new TextBlock
        {
            Text = _vm.PreviewTitle,
            FontFamily = new FontFamily(_vm.EditorialTitleFontFamily),
            FontSize = 40,
            FontWeight = FontWeights.Normal,
            Foreground = StudioTheme.TextPrimary,
            Margin = new Thickness(0, -3, 0, 3)
        };
        bottomLeftAnchor.Children.Add(_editorialTitleText);

        _descriptionText = new TextBlock
        {
            Text = _vm.PreviewDescription,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.2,
            Foreground = StudioTheme.TextSecondary,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(1, 0, 0, 10)
        };
        bottomLeftAnchor.Children.Add(_descriptionText);

        StackPanel actionRow = new() { Orientation = Orientation.Horizontal };
        _selectButton = StudioTheme.CreatePillButton(
            _vm.SelectButtonText,
            "Apply previewed style to live display",
            _vm.SelectPreviewedStyleCommand,
            isPrimaryLight: !_vm.IsPreviewedAlreadyApplied,
            cornerRadius: 15,
            padding: new Thickness(18, 6, 18, 6),
            fontSize: 12.5);
        actionRow.Children.Add(_selectButton);

        _pinButton = StudioTheme.CreatePillButton(
            _vm.IsPreviewedPinned ? "★ Pinned" : "☆ Pin",
            "Pin or unpin style in system tray",
            _vm.TogglePinPreviewedStyleCommand,
            cornerRadius: 15,
            padding: new Thickness(12, 6, 12, 6),
            fontSize: 12.0);
        _pinButton.Margin = new Thickness(8, 0, 0, 0);
        actionRow.Children.Add(_pinButton);

        bottomLeftAnchor.Children.Add(actionRow);
        stageLayers.Children.Add(bottomLeftAnchor);

        // Bottom-center tiny pagination dots
        _paginationDotsPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 12)
        };
        RebuildPaginationDots();
        stageLayers.Children.Add(_paginationDotsPanel);

        _previewBackdropTint.Child = stageLayers;
        previewOuter.Children.Add(_previewBackdropTint);
        rootGrid.Children.Add(previewOuter);

        // Row 2: Black "All styles" gallery section with responsive 13-style tile grid
        Grid gallerySection = new() { Margin = new Thickness(16, 0, 16, 10) };
        Grid.SetRow(gallerySection, 2);
        gallerySection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        gallerySection.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        DockPanel galleryHeader = new() { Margin = new Thickness(2, 0, 2, 6) };
        StackPanel rightGalleryTools = new() { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(rightGalleryTools, Dock.Right);

        Button playerBtn = StudioTheme.CreatePillButton("Album Player", "Open compact and motion-art Album Player",
            _vm.OpenAlbumPlayerCommand, cornerRadius: 11, padding: new Thickness(10, 3, 10, 3), fontSize: 11.2);
        rightGalleryTools.Children.Add(playerBtn);
        galleryHeader.Children.Add(rightGalleryTools);

        StackPanel leftGalleryTitle = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        leftGalleryTitle.Children.Add(new TextBlock
        {
            Text = "All styles",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 14.0,
            FontWeight = FontWeights.SemiBold,
            Foreground = StudioTheme.TextPrimary
        });
        leftGalleryTitle.Children.Add(new TextBlock
        {
            Text = $" · {_vm.StyleTiles.Count} scenes",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.0,
            Foreground = StudioTheme.TextMuted,
            VerticalAlignment = VerticalAlignment.Center
        });
        galleryHeader.Children.Add(leftGalleryTitle);
        gallerySection.Children.Add(galleryHeader);

        _galleryWrapPanel = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        PopulateGalleryTiles();

        ScrollViewer galleryScroller = new()
        {
            Content = _galleryWrapPanel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Resources = StudioTheme.CreateMinimalScrollViewerResources()
        };
        Grid.SetRow(galleryScroller, 1);
        gallerySection.Children.Add(galleryScroller);

        rootGrid.Children.Add(gallerySection);

        // Floating popover host layer spanning the full Studio window below the top control bar (never clipped by preview height!)
        _popoverHostContainer = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(24, 82, 24, 14),
            Visibility = Visibility.Collapsed
        };
        Grid.SetRow(_popoverHostContainer, 0);
        Grid.SetRowSpan(_popoverHostContainer, 3);
        Panel.SetZIndex(_popoverHostContainer, 50);
        rootGrid.Children.Add(_popoverHostContainer);

        Content = rootGrid;

        _vm.EnsureGalleryThumbnailsGenerated();

        // Render Frame 1 synchronously BEFORE Show returns so the very first visible frame is Constellation on ink black!
        RenderPreviewOnce();

        _renderTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(1000.0 / 30.0)
        };
        _renderTimer.Tick += OnRenderTimerTick;
        _renderTimer.Start();

        _vm.PropertyChanged += OnViewModelPropertyChanged;
        _vm.DisplayRouting.StudioPlacementChanged += OnStudioPlacementRescued;
        SizeChanged += OnWindowSizeChanged;
        LocationChanged += OnWindowBoundsPersisted;
        StateChanged += OnWindowStateChanged;
        PreviewKeyDown += OnWindowPreviewKeyDown;
        UpdateCompactOverflowVisibility(Width);
    }

    public StudioViewModel ViewModel => _vm;

    /// <summary>
    /// True only when multiple unconfigured displays are connected on first use; strictly false on 1-display setups.
    /// </summary>
    public bool IsChooseDisplayBannerVisible => _pickScreenBanner.Visibility == Visibility.Visible;

    /// <summary>
    /// Allows true shutdown teardown when Quit is invoked (otherwise closing Studio while a show is active hides to tray).
    /// </summary>
    public void ClosePermanently()
    {
        Close();
    }

    public void RenderDeterministicSnapshotAt(double demoTimeSeconds)
    {
        _vm.DisplayRouting.SharedClock.Seek(demoTimeSeconds);
        RenderPreviewOnce();
        UpdateLayout();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _renderTimer.Stop();
        _renderTimer.Tick -= OnRenderTimerTick;
        _vm.PropertyChanged -= OnViewModelPropertyChanged;
        _vm.DisplayRouting.StudioPlacementChanged -= OnStudioPlacementRescued;
        SizeChanged -= OnWindowSizeChanged;
        LocationChanged -= OnWindowBoundsPersisted;
        StateChanged -= OnWindowStateChanged;
        PreviewKeyDown -= OnWindowPreviewKeyDown;

        _previewStageImage.Source = null;
        foreach (TileUiElements tileUi in _tileElements.Values)
        {
            tileUi.Thumbnail.Source = null;
        }
        _tileElements.Clear();
        _galleryWrapPanel.Children.Clear();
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

    private UIElement BuildTitleCaptionBar()
    {
        DockPanel bar = new()
        {
            Background = StudioTheme.WindowBg,
            Margin = new Thickness(16, 0, 6, 0)
        };

        StackPanel winButtons = new() { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(winButtons, Dock.Right);
        WindowChrome.SetIsHitTestVisibleInChrome(winButtons, true);

        Button minBtn = CreateCaptionButton("—", "Minimize Studio", () => WindowState = WindowState.Minimized);
        Button maxBtn = CreateCaptionButton("□", "Maximize or Restore Studio", () =>
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
        Button closeBtn = CreateCaptionButton("✕", "Close Studio", Close, isClose: true);

        winButtons.Children.Add(minBtn);
        winButtons.Children.Add(maxBtn);
        winButtons.Children.Add(closeBtn);
        bar.Children.Add(winButtons);

        StackPanel brand = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(new TextBlock
        {
            Text = "✦",
            FontSize = 11,
            Foreground = StudioTheme.FrozenBrush(216, 154, 162),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        });
        brand.Children.Add(new TextBlock
        {
            Text = "Afterlight",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.2,
            FontWeight = FontWeights.SemiBold,
            Foreground = StudioTheme.TextSecondary,
            VerticalAlignment = VerticalAlignment.Center
        });
        brand.Children.Add(new TextBlock
        {
            Text = $"  ·  {_vm.CurrentTrackTitle}",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            Foreground = StudioTheme.TextMuted,
            VerticalAlignment = VerticalAlignment.Center
        });
        bar.Children.Add(brand);

        return bar;
    }

    private Button CreateCaptionButton(string glyph, string accessibleName, Action onClick, bool isClose = false)
    {
        Button b = new()
        {
            Content = glyph,
            Width = 38,
            Height = 28,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            Foreground = StudioTheme.TextSecondary,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(4)
        };
        AutomationProperties.SetName(b, accessibleName);

        FrameworkElementFactory bd = new(typeof(Border), "capBd");
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        FrameworkElementFactory cp = new(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);

        ControlTemplate tmpl = new(typeof(Button)) { VisualTree = bd };
        Trigger hover = new() { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BackgroundProperty, isClose ? StudioTheme.FrozenBrush(196, 43, 28) : StudioTheme.SurfacePillHover));
        hover.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        tmpl.Triggers.Add(hover);
        b.Template = tmpl;

        b.Click += (_, _) => onClick();
        return b;
    }

    private Button CreateTopBarTabButton(string label, string accessibleName, StudioPopoverKind kind)
    {
        Button b = StudioTheme.CreatePillButton(
            label,
            accessibleName,
            _vm.TogglePopoverCommand,
            kind,
            cornerRadius: 12,
            padding: new Thickness(11, 4, 11, 4),
            fontSize: 11.8);
        b.Background = Brushes.Transparent;
        b.BorderThickness = new Thickness(0);
        return b;
    }

    private void PopulateGalleryTiles()
    {
        _galleryWrapPanel.Children.Clear();
        _tileElements.Clear();

        for (int i = 0; i < _vm.StyleTiles.Count; i++)
        {
            StyleTileViewModel tile = _vm.StyleTiles[i];

            Border tileBorder = new()
            {
                Width = 138,
                Height = 82,
                CornerRadius = new CornerRadius(11),
                BorderThickness = new Thickness(tile.IsPreviewed ? 1.5 : 1.0),
                BorderBrush = tile.IsPreviewed ? StudioTheme.SurfaceAccentActive : StudioTheme.BorderSubtle,
                Background = StudioTheme.SurfaceDark,
                Margin = new Thickness(0, 0, 7, 7),
                ClipToBounds = true,
                Cursor = Cursors.Hand,
                Focusable = true,
                FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(11)
            };
            AutomationProperties.SetName(tileBorder, $"{tile.DisplayName} ({tile.FamilyName}) style tile");

            Grid tileGrid = new();
            Image thumbImg = new()
            {
                Source = tile.Thumbnail,
                Stretch = Stretch.UniformToFill
            };
            RenderOptions.SetBitmapScalingMode(thumbImg, BitmapScalingMode.HighQuality);
            tileGrid.Children.Add(thumbImg);

            Border bottomGrad = new()
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Height = 40,
                Background = new LinearGradientBrush(
                    Color.FromArgb(0, 6, 7, 10),
                    Color.FromArgb(228, 6, 7, 10),
                    new Point(0.5, 0),
                    new Point(0.5, 1))
            };
            tileGrid.Children.Add(bottomGrad);

            // Top-right Applied / Pinned indicator badges
            StackPanel badges = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 5, 6, 0)
            };
            Border liveDot = new()
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                Background = StudioTheme.AccentCoral,
                Visibility = tile.IsApplied ? Visibility.Visible : Visibility.Collapsed,
                ToolTip = "Active on live display",
                Margin = new Thickness(0, 0, 4, 0)
            };
            TextBlock pinStar = new()
            {
                Text = "★",
                FontSize = 10,
                Foreground = StudioTheme.TextPrimary,
                Visibility = tile.IsPinned ? Visibility.Visible : Visibility.Collapsed,
                Margin = new Thickness(0, -2, 0, 0)
            };
            badges.Children.Add(liveDot);
            badges.Children.Add(pinStar);
            tileGrid.Children.Add(badges);

            // Bottom-left tile title
            TextBlock tileTitle = new()
            {
                Text = tile.DisplayName,
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 11.2,
                FontWeight = FontWeights.SemiBold,
                Foreground = StudioTheme.TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(8, 0, 6, 6)
            };
            tileGrid.Children.Add(tileTitle);

            tileBorder.Child = tileGrid;

            StyleTileViewModel captured = tile;
            int capturedIndex = i;

            // Distinct interactions: single click previews; double-click or Enter applies; P pins; arrows navigate!
            tileBorder.GotKeyboardFocus += (_, _) => _vm.SetFocusedAnimatedTile(captured.StyleId);
            tileBorder.MouseLeftButtonDown += (_, e) =>
            {
                tileBorder.Focus();
                if (e.ClickCount >= 2)
                {
                    captured.ApplyCommand.Execute(null);
                }
                else
                {
                    captured.PreviewCommand.Execute(null);
                }
                e.Handled = true;
            };
            tileBorder.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Space)
                {
                    captured.PreviewCommand.Execute(null);
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter)
                {
                    captured.ApplyCommand.Execute(null);
                    e.Handled = true;
                }
                else if (e.Key == Key.P)
                {
                    captured.TogglePinCommand.Execute(null);
                    e.Handled = true;
                }
                else if (e.Key is Key.Right or Key.Left or Key.Down or Key.Up)
                {
                    int cols = Math.Max(1, (int)(_galleryWrapPanel.ActualWidth / 145.0));
                    int delta = e.Key switch
                    {
                        Key.Right => 1,
                        Key.Left => -1,
                        Key.Down => cols,
                        _ => -cols
                    };
                    int target = Math.Clamp(capturedIndex + delta, 0, _galleryWrapPanel.Children.Count - 1);
                    if (_galleryWrapPanel.Children[target] is UIElement el)
                    {
                        el.Focus();
                        _vm.StyleTiles[target].PreviewCommand.Execute(null);
                    }
                    e.Handled = true;
                }
            };

            tile.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName is nameof(StyleTileViewModel.Thumbnail) or "")
                {
                    thumbImg.Source = captured.Thumbnail;
                }
                tileBorder.BorderBrush = captured.IsPreviewed ? StudioTheme.SurfaceAccentActive : StudioTheme.BorderSubtle;
                tileBorder.BorderThickness = new Thickness(captured.IsPreviewed ? 1.5 : 1.0);
                liveDot.Visibility = captured.IsApplied ? Visibility.Visible : Visibility.Collapsed;
                pinStar.Visibility = captured.IsPinned ? Visibility.Visible : Visibility.Collapsed;
            };

            _tileElements[tile.StyleId] = new TileUiElements(tileBorder, thumbImg);
            _galleryWrapPanel.Children.Add(tileBorder);
        }
    }

    private void RebuildPaginationDots()
    {
        _paginationDotsPanel.Children.Clear();
        foreach (StyleTileViewModel tile in _vm.StyleTiles)
        {
            bool active = tile.StyleId == _vm.PreviewedStyle;
            Border dot = new()
            {
                Width = active ? 14 : 5,
                Height = 5,
                CornerRadius = new CornerRadius(2.5),
                Background = active ? StudioTheme.TextPrimary : StudioTheme.FrozenBrush(90, 95, 114),
                Margin = new Thickness(2.5, 0, 2.5, 0),
                Cursor = Cursors.Hand
            };
            StyleId id = tile.StyleId;
            dot.MouseLeftButtonDown += (_, e) => { _vm.PreviewedStyle = id; e.Handled = true; };
            _paginationDotsPanel.Children.Add(dot);
        }
    }

    private void RenderPreviewOnce()
    {
        if (!IsVisible && _previewStageImage.Source is not null && WindowState == WindowState.Minimized)
        {
            return;
        }

        double dpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (dpiScale <= 0.1) dpiScale = 1.0;

        double stageW = _previewBackdropTint.ActualWidth > 64 ? _previewBackdropTint.ActualWidth : Math.Max(480, Width - 28);
        double stageH = _previewBackdropTint.ActualHeight > 64 ? _previewBackdropTint.ActualHeight : Math.Max(260, (Height - 36) * 0.60);

        int renderW = Math.Clamp((int)Math.Round(stageW * dpiScale), 480, 1280);
        int renderH = Math.Clamp((int)Math.Round(stageH * dpiScale), 270, 720);

        MediaClockSnapshot clock = _vm.DisplayRouting.SharedClock.Sample();
        PalettePreset effectivePal = _vm.EvaluateEffectivePalette(clock.RawPositionSeconds);
        PerimeterLightOptions lightOpts = _vm.BuildLightOptions();
        (float env, float trans) = _vm.SampleAudioMetrics(clock.RawPositionSeconds, clock.IsPaused);

        _previewStageImage.Source = _vm.PreviewRenderer.RenderPreviewFrame(
            styleId: _vm.PreviewedStyle,
            document: _vm.GetPreviewDocument(),
            timeSeconds: clock.EffectiveLyricTimeSeconds,
            isPaused: clock.IsPaused,
            widthPx: renderW,
            heightPx: renderH,
            dpiScale: (float)dpiScale,
            textSizeScale: _vm.TextSizeScale,
            fontFamilyName: _vm.SelectedFontSlot.ResolvedWindowsFamily,
            palette: effectivePal,
            reducedMotion: _vm.EffectiveReducedMotion,
            layerMode: _vm.LayerMode,
            lightOptions: in lightOpts,
            audioEnvelope: env,
            audioTransient: trans);

        // Animate ONLY the focused tile at ~15fps (every 4th preview tick) when not minimized & not ReducedMotion!
        _frameTickCounter++;
        if (!_vm.EffectiveReducedMotion && WindowState != WindowState.Minimized && (_frameTickCounter % 4 == 0))
        {
            _vm.UpdateAnimatedFocusedTileThumbnail(clock.EffectiveLyricTimeSeconds);
        }
    }

    private void OnRenderTimerTick(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized || !IsVisible)
        {
            return;
        }

        MediaClockSnapshot clock = _vm.DisplayRouting.SharedClock.Sample();
        double targetMs = clock.IsPaused ? 200.0 : (1000.0 / 30.0);
        if (Math.Abs(_renderTimer.Interval.TotalMilliseconds - targetMs) > 1.0)
        {
            _renderTimer.Interval = TimeSpan.FromMilliseconds(targetMs);
        }

        RenderPreviewOnce();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        _familyText.Text = _vm.PreviewFamilyUpper;
        _editorialTitleText.Text = _vm.PreviewTitle;
        _descriptionText.Text = _vm.PreviewDescription;
        _selectButton.Content = _vm.SelectButtonText;
        _selectButton.Background = _vm.IsPreviewedAlreadyApplied ? StudioTheme.SurfacePill : StudioTheme.SurfaceAccentActive;
        _selectButton.Foreground = _vm.IsPreviewedAlreadyApplied ? StudioTheme.TextPrimary : StudioTheme.TextDarkOnLight;
        _pinButton.Content = _vm.IsPreviewedPinned ? "★ Pinned" : "☆ Pin";
        _statusBadgeText.Text = _vm.StudioStatusBadgeText;
        _showLyricsTopButton.Content = _vm.ShowLyricsButtonLabel;
        _fullscreenTopButton.Content = _vm.FullscreenButtonLabel;
        _pickScreenBanner.Visibility = _vm.ShouldPromptForScreenSelection ? Visibility.Visible : Visibility.Collapsed;
        ShowInTaskbar = _vm.ShowStudioInTaskbar;

        if (e.PropertyName is nameof(StudioViewModel.PreviewedStyle))
        {
            RebuildPaginationDots();
            RenderPreviewOnce();
        }
        else if (e.PropertyName is nameof(StudioViewModel.OpenPopover))
        {
            RefreshPopoverOverlay();
        }
        else
        {
            _previewBackdropTint.Background = CreateDirectionalPreviewBrush(
                _vm.EvaluateEffectivePalette(_vm.DisplayRouting.SharedClock.Sample().RawPositionSeconds));
            RenderPreviewOnce();
        }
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

        _popoverHostContainer.HorizontalAlignment = _vm.OpenPopover is StudioPopoverKind.Spotify or StudioPopoverKind.AppleMusic
            ? HorizontalAlignment.Right
            : HorizontalAlignment.Center;
        _popoverHostContainer.Child = card;
        _popoverHostContainer.Visibility = Visibility.Visible;
    }

    private void OnStudioPlacementRescued(object? sender, StudioPlacementResult rescued)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (rescued.WasRescuedFromOffscreen || rescued.WasClamped)
            {
                if (WindowState == WindowState.Maximized && !rescued.IsMaximized)
                {
                    WindowState = WindowState.Normal;
                }
                Width = rescued.BoundsDip.Width;
                Height = rescued.BoundsDip.Height;
                Left = rescued.BoundsDip.X;
                Top = rescued.BoundsDip.Y;
                UpdateCompactOverflowVisibility(Width);
            }
        });
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateCompactOverflowVisibility(e.NewSize.Width);
        PersistCurrentWindowBounds();
    }

    private void OnWindowBoundsPersisted(object? sender, EventArgs e) => PersistCurrentWindowBounds();

    private void PersistCurrentWindowBounds()
    {
        if (!IsLoaded || WindowState == WindowState.Minimized)
        {
            return;
        }

        Rect r = WindowState == WindowState.Maximized ? RestoreBounds : new Rect(Left, Top, ActualWidth, ActualHeight);
        if (r.Width >= 400 && r.Height >= 300)
        {
            _vm.DisplayRouting.UpdateStudioWindowBounds(
                new ScreenRectDip(r.Left, r.Top, r.Width, r.Height),
                WindowState == WindowState.Maximized);
        }
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        // Zero busy-loop when minimized!
        if (WindowState == WindowState.Minimized)
        {
            _renderTimer.Stop();
        }
        else if (!_renderTimer.IsEnabled)
        {
            _renderTimer.Start();
            RenderPreviewOnce();
        }
    }

    private void UpdateCompactOverflowVisibility(double currentWidthDip)
    {
        bool compact = currentWidthDip < StudioWindowPlacementPolicy.CompactControlsWidthThresholdDip;
        Visibility secondaryVis = compact ? Visibility.Collapsed : Visibility.Visible;

        _aestheticsTopBtn.Visibility = secondaryVis;
        _lightingTopBtn.Visibility = secondaryVis;
        _appleMusicTopBtn.Visibility = secondaryVis;
        _overflowTopBtn.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11)
        {
            _vm.ToggleFullscreenCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (_vm.OpenPopover != StudioPopoverKind.None)
            {
                _vm.OpenPopover = StudioPopoverKind.None;
                e.Handled = true;
                return;
            }
            if (_vm.IsFullscreenActive)
            {
                _vm.ToggleFullscreenCommand.Execute(null);
                e.Handled = true;
            }
        }
    }

    private static Brush CreateDirectionalPreviewBrush(PalettePreset palette)
    {
        RgbaColor accent = palette.EdgePrimary.A > 0.05f ? palette.EdgePrimary : RgbaColor.FromHex("#243456");
        Color topTint = Color.FromRgb(
            (byte)Math.Clamp(10 + accent.R * 22f, 8f, 38f),
            (byte)Math.Clamp(13 + accent.G * 20f, 10f, 40f),
            (byte)Math.Clamp(22 + accent.B * 30f, 16f, 54f));

        LinearGradientBrush brush = new(topTint, Color.FromRgb(5, 6, 9), new Point(0.18, 0.0), new Point(0.75, 1.0));
        brush.Freeze();
        return brush;
    }

    private sealed record TileUiElements(Border Border, Image Thumbnail);
}
