using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media.Imaging;
using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Media;
using Afterlight.Rendering;
using Afterlight.Rendering.Foundations;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Studio.Controls;
using Afterlight.Studio.Models;

namespace Afterlight.Studio.ViewModels;

public sealed class StyleTileViewModel : INotifyPropertyChanged
{
    private bool _isPreviewed;
    private bool _isApplied;
    private bool _isPinned;
    private bool _isFocusedForAnimation;
    private BitmapSource? _thumbnail;

    public StyleTileViewModel(StyleCatalogMetadata metadata, Action<StyleTileViewModel> onPreview, Action<StyleTileViewModel> onApply, Action<StyleTileViewModel> onTogglePin)
    {
        Metadata = metadata;
        PreviewCommand = new RelayCommand(_ => onPreview(this));
        ApplyCommand = new RelayCommand(_ => onApply(this));
        TogglePinCommand = new RelayCommand(_ => onTogglePin(this));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public StyleCatalogMetadata Metadata { get; }
    public StyleId StyleId => Metadata.StyleId;
    public string DisplayName => Metadata.DisplayName;
    public string FamilyName => Metadata.FamilyName;
    public string Description => Metadata.ShortDescription;
    public bool PreservesCuratedPalette => Metadata.PreservesCuratedPalette;

    public RelayCommand PreviewCommand { get; }
    public RelayCommand ApplyCommand { get; }
    public RelayCommand TogglePinCommand { get; }

    public bool IsPreviewed
    {
        get => _isPreviewed;
        set { if (_isPreviewed != value) { _isPreviewed = value; Notify(); } }
    }

    public bool IsApplied
    {
        get => _isApplied;
        set { if (_isApplied != value) { _isApplied = value; Notify(); } }
    }

    public bool IsPinned
    {
        get => _isPinned;
        set { if (_isPinned != value) { _isPinned = value; Notify(); } }
    }

    public bool IsFocusedForAnimation
    {
        get => _isFocusedForAnimation;
        set { if (_isFocusedForAnimation != value) { _isFocusedForAnimation = value; Notify(); } }
    }

    public BitmapSource? Thumbnail
    {
        get => _thumbnail;
        set { if (!ReferenceEquals(_thumbnail, value)) { _thumbnail = value; Notify(); } }
    }

    private void Notify([CallerMemberName] string? prop = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}

public sealed class DisplaySelectionRowViewModel : INotifyPropertyChanged
{
    private readonly DisplayRoutingController _routing;
    private readonly Func<DisplaySelectionItem, bool> _confirmPrimaryImmersive;
    private DisplaySelectionItem _item;

    public DisplaySelectionRowViewModel(
        DisplaySelectionItem item,
        DisplayRoutingController routing,
        Func<DisplaySelectionItem, bool> confirmPrimaryImmersive)
    {
        _item = item;
        _routing = routing;
        _confirmPrimaryImmersive = confirmPrimaryImmersive;

        IdentifyCommand = new RelayCommand(_ => _routing.RequestIdentifyDisplay(_item.StableId));
        SetClickThroughCommand = new RelayCommand(_ => _routing.SetSurfaceMode(_item.StableId, PresentationSurfaceMode.ClickThroughOverlay));
        SetImmersiveCommand = new RelayCommand(_ =>
        {
            if (_item.IsPrimary && _routing.ActiveDisplays.Count > 1 && !_confirmPrimaryImmersive(_item))
            {
                return;
            }
            _routing.SetSurfaceMode(_item.StableId, PresentationSurfaceMode.ImmersiveFullscreen);
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string StableId => _item.StableId;
    public int DisplayNumber => _item.DisplayNumber;
    public string FriendlyName => _item.FriendlyName;
    public bool IsBuiltIn => _item.IsBuiltIn;
    public bool IsPrimary => _item.IsPrimary;
    public bool IsTemporaryFallback => _item.IsTemporaryFallback;

    public string SpecsBadge
    {
        get
        {
            string role = _item.IsBuiltIn ? "Laptop" : (_item.IsPrimary ? "Main" : "External");
            int scalePct = (int)Math.Round(_item.DpiScale * 100.0);
            string fallbackTag = _item.IsTemporaryFallback ? " · Fallback overlay" : string.Empty;
            return $"{role} · {_item.RefreshRateHz} Hz · {scalePct}%{fallbackTag}";
        }
    }

    public bool LyricsEnabled
    {
        get => _item.LyricsEnabled;
        set
        {
            if (_item.LyricsEnabled != value)
            {
                _routing.SetLyricsEnabled(_item.StableId, value);
            }
        }
    }

    public bool EdgeLightEnabled
    {
        get => _item.EdgeLightEnabled;
        set
        {
            if (_item.EdgeLightEnabled != value)
            {
                _routing.SetEdgeLightEnabled(_item.StableId, value);
            }
        }
    }

    public bool IsImmersiveFullscreen => _item.EffectiveSurfaceMode == PresentationSurfaceMode.ImmersiveFullscreen;
    public string SurfaceModeBadge => IsImmersiveFullscreen ? "Immersive #000000" : "Click-through overlay";

    public RelayCommand IdentifyCommand { get; }
    public RelayCommand SetClickThroughCommand { get; }
    public RelayCommand SetImmersiveCommand { get; }

    public void UpdateFrom(DisplaySelectionItem updated)
    {
        _item = updated;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

/// <summary>
/// Central ViewModel driving the Afterlight Studio window, live preview, 13-style gallery,
/// Screen / Font / Size / Aesthetics / Lighting / Spotify / Apple Music popovers, and Album Player.
/// </summary>
public sealed partial class StudioViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly UserSettingsStore _settingsStore;
    private readonly DisplayRoutingController _displayRouting;
    private readonly WindowsMediaSessionService _mediaService;
    private readonly DemoAudioController? _demoAudio;
    private readonly WasapiLoopbackAnalyzer _loopbackAnalyzer;
    private readonly PaletteCrossfader _paletteCrossfader = new();
    private readonly Direct2DPreviewRenderer _previewRenderer;
    private readonly LyricDocument _demoDocument = DemoFixture.CreateDemoDocument();
    private readonly bool _ownsDisplayRouting;
    private readonly bool _ownsMediaService;
    private readonly bool _ownsLoopback;

    private StudioPopoverKind _openPopover = StudioPopoverKind.None;
    private StyleId _previewedStyle;
    private StyleId _appliedStyle;
    private TypographyPersonalitySlot _selectedFontSlot;
    private float _textSizeScale;
    private float _textGlowIntensity;
    private AlbumArtworkFrame? _currentAlbumArtwork;
    private System.Windows.Threading.DispatcherTimer? _persistDebounceTimer;
    private bool _settingsDirty;
    private PalettePreset _selectedBasePreset;
    private RgbaColor _customPrimaryText;
    private RgbaColor _customHighlight;
    private RgbaColor _customSecondaryText;
    private bool _hasManualTextColorOverride;
    private bool _matchAlbumCover = true;
    private bool _overrideAlbumColor;
    private RgbaColor _manualEdgePrimary;
    private RgbaColor _manualEdgeSecondary;

    private PerimeterGradientMode _gradientMode = PerimeterGradientMode.TwoColor;
    private PerimeterAnimationMode _animationMode = PerimeterAnimationMode.Default;
    private float _edgeThickness = 1.0f;
    private float _edgeGlow = 1.0f;
    private bool _notchCompatibility;
    private StageLayerMode _layerMode = StageLayerMode.Together;

    private bool _keepScreenAwake;
    private bool _startMinimizedInTray;
    private bool? _reducedMotionOverride;
    private bool _enableIdleStage;
    private int _idleStageTimeoutMinutes = 5;
    private bool _useExpandedMotionArtInIdleStage = true;
    private bool _batteryMode30Fps;
    private bool _showStudioInTaskbar = true;
    private bool _showAlbumPlayerWindow;
    private bool _isMotionArtExpanded;
    private bool _enableAudioLoopback;
    private string _loopbackStatusNote = "Default: uses Music Sync when loopback is enabled & active, otherwise sculptural Idle motion.";
    private string _importFeedbackMessage = string.Empty;
    private string _updateStatusText = "Local build (v1.0.0) — automatic update channel not configured.";
    private string _onDemandCurrentLineText = string.Empty;
    private byte[]? _lastArtworkBytes;
    private BitmapSource? _currentCoverArt;
    private bool _disposed;

    public StudioViewModel(
        UserSettingsStore? settingsStore = null,
        DisplayRoutingController? displayRouting = null,
        WindowsMediaSessionService? mediaService = null,
        DemoAudioController? demoAudio = null,
        WasapiLoopbackAnalyzer? loopbackAnalyzer = null,
        GpuRenderDevice? sharedGpu = null,
        SceneRegistry? sharedRegistry = null,
        bool enableBackgroundDiscovery = true,
        bool deferUiResources = false)
    {
        _settingsStore = settingsStore ?? new UserSettingsStore();

        if (displayRouting is null)
        {
            _displayRouting = new DisplayRoutingController(new WindowsDisplayEnumerator(), _settingsStore);
            _ownsDisplayRouting = true;
        }
        else
        {
            _displayRouting = displayRouting;
            _ownsDisplayRouting = false;
        }

        _demoAudio = demoAudio;

        if (mediaService is null)
        {
            var resolver = new LyricResolver(_settingsStore);
            _mediaService = new WindowsMediaSessionService(
                new WindowsGsmtcSessionProvider(),
                _settingsStore,
                _displayRouting.SharedClock,
                resolver,
                _demoAudio);
            _ownsMediaService = true;
        }
        else
        {
            _mediaService = mediaService;
            _ownsMediaService = false;
        }

        if (loopbackAnalyzer is null)
        {
            _loopbackAnalyzer = new WasapiLoopbackAnalyzer();
            _ownsLoopback = true;
        }
        else
        {
            _loopbackAnalyzer = loopbackAnalyzer;
            _ownsLoopback = false;
        }

        _previewRenderer = new Direct2DPreviewRenderer(sharedGpu, sharedRegistry);

        // Load persisted per-user settings cleanly (never blocking Frame 1!)
        AfterlightUserSettings saved = _displayRouting.GetSettingsSnapshot();
        _appliedStyle = saved.SelectedStyle;
        _previewedStyle = saved.SelectedStyle;
        _textSizeScale = Math.Clamp(saved.TextSizeScale, 0.50f, 1.80f);
        _textGlowIntensity = Math.Clamp(saved.TextGlowIntensity, 0.0f, 1.0f);
        _selectedFontSlot = StudioTypographyCatalog.MatchSlotOrDefault(saved.FontFamilyName);
        _selectedBasePreset = PalettePreset.FromNameOrDefault(saved.PalettePresetName, _appliedStyle);
        _customPrimaryText = _selectedBasePreset.PrimaryText;
        _customHighlight = _selectedBasePreset.Highlight;
        _customSecondaryText = _selectedBasePreset.SecondaryText;
        _manualEdgePrimary = _selectedBasePreset.EdgePrimary.A > 0.01f ? _selectedBasePreset.EdgePrimary : PalettePreset.MidnightEmber.EdgePrimary;
        _manualEdgeSecondary = _selectedBasePreset.EdgeSecondary.A > 0.01f ? _selectedBasePreset.EdgeSecondary : PalettePreset.MidnightEmber.EdgeSecondary;
        _keepScreenAwake = saved.KeepScreenAwakeWhilePlaying;
        _startMinimizedInTray = saved.StartMinimizedInTray;
        _reducedMotionOverride = saved.ReducedMotionOverride;
        _reduceFlashing = saved.ReduceFlashing;
        InitializeStage5AState(saved);
        _paletteCrossfader.TransitionToTrackPalette(_selectedBasePreset, 0.0, 0.05);

        // Start local 20s demo clock immediately so Frame 1 renders Constellation on ink black with zero delay!
        MediaClockSnapshot initialClock = _displayRouting.SharedClock.Sample();
        if (string.IsNullOrEmpty(initialClock.TrackId))
        {
            _mediaService.SwitchToDemoMode(initialPositionSeconds: 5.85, paused: false);
        }

        TypographySlots = StudioTypographyCatalog.GetTypographySlots();
        StyleTiles = new ObservableCollection<StyleTileViewModel>(
            StudioTypographyCatalog.AllStyleMetadata.Select(m =>
                new StyleTileViewModel(m, OnPreviewTile, OnApplyTile, OnTogglePinTile)));
        DisplayRows = new ObservableCollection<DisplaySelectionRowViewModel>();
        AmbiguousCandidates = new ObservableCollection<ScoredLyricCandidate>();
        AvailableSources = new ObservableCollection<MediaSessionSnapshot>();

        SyncStyleTileFlags(saved.PinnedStyles);
        SyncDisplayRows();
        if (!deferUiResources)
        {
            GenerateAllStaticGalleryThumbnails();
        }
        RefreshArtworkSnapshot(forceRegenerate: true);

        // Wire commands
        TogglePopoverCommand = new RelayCommand(p =>
        {
            if (p is StudioPopoverKind kind)
            {
                OpenPopover = OpenPopover == kind ? StudioPopoverKind.None : kind;
            }
        });
        ClosePopoverCommand = new RelayCommand(_ => OpenPopover = StudioPopoverKind.None);
        SelectPreviewedStyleCommand = new RelayCommand(_ => ApplyPreviewedStyleToLive());
        TogglePinPreviewedStyleCommand = new RelayCommand(_ => TogglePinStyle(_previewedStyle));
        PreviousStyleCommand = new RelayCommand(_ => StepPreviewStyle(-1));
        NextStyleCommand = new RelayCommand(_ => StepPreviewStyle(+1));
        ToggleShowPresentationCommand = new RelayCommand(_ => ToggleShowPresentation());
        ToggleFullscreenCommand = new RelayCommand(_ => ToggleFullscreen());
        ShowOnDisplayCommand = new RelayCommand(_ =>
        {
            _displayRouting.ConfirmScreenSelection();
            _displayRouting.ShowPresentation();
            RaiseLiveSettingsChanged();
        });
        ResetTextSizeCommand = new RelayCommand(_ => TextSizeScale = 1.0f);
        ResetColorsCommand = new RelayCommand(_ => ResetColorsToPreset(_selectedBasePreset));
        ApplyPresetMidnightEmberCommand = new RelayCommand(_ => ApplyNamedPreset(PalettePreset.MidnightEmber));
        ApplyPresetVioletThreadCommand = new RelayCommand(_ => ApplyNamedPreset(PalettePreset.VioletThread));
        ApplyPresetBlackoutCommand = new RelayCommand(_ => ApplyNamedPreset(PalettePreset.Blackout));

        PlayPauseCommand = new RelayCommand(_ => _ = TogglePlayPauseAsync());
        SkipPreviousCommand = new RelayCommand(_ => _ = _mediaService.SkipPreviousAsync());
        SkipNextCommand = new RelayCommand(_ => _ = _mediaService.SkipNextAsync());
        Rewind15Command = new RelayCommand(_ => _ = _mediaService.Rewind15SecondsAsync());
        Forward15Command = new RelayCommand(_ => _ = _mediaService.FastForward15SecondsAsync());
        NudgeEarlierCommand = new RelayCommand(_ => _mediaService.NudgeEarlier());
        NudgeLaterCommand = new RelayCommand(_ => _mediaService.NudgeLater());
        ResetNudgeCommand = new RelayCommand(_ => _mediaService.ResetTimingNudge());
        RetryLyricsLookupCommand = new RelayCommand(_ => _ = _mediaService.RefreshSessionsAsync());
        ClearLyricsCacheCommand = new RelayCommand(_ =>
        {
            _mediaService.Lyrics.ClearCache();
            ImportFeedbackMessage = "Local lyric cache cleared.";
            Notify(nameof(ImportFeedbackMessage));
        });
        SwitchToDemoCommand = new RelayCommand(_ => _mediaService.SwitchToDemoMode(0.0, paused: false));
        ReadCurrentLineCommand = new RelayCommand(_ => UpdateOnDemandCurrentLineText());
        CheckUpdatesCommand = new RelayCommand(_ =>
        {
            _updateStatusText = "Local build (v1.0.0) — up to date (self-contained local build, no remote feed configured).";
            Notify(nameof(UpdateStatusText));
        });
        OpenAlbumPlayerCommand = new RelayCommand(_ => ShowAlbumPlayerWindow = !ShowAlbumPlayerWindow);
        ToggleMotionArtCommand = new RelayCommand(_ => IsMotionArtExpanded = !IsMotionArtExpanded);
        QuitApplicationCommand = new RelayCommand(_ => QuitRequested?.Invoke(this, EventArgs.Empty));

        _displayRouting.RoutingChanged += OnDisplayRoutingChanged;
        _mediaService.StateChanged += OnMediaServiceStateChanged;
        _mediaService.Lyrics.ResultChanged += OnLyricResultChanged;

        if (enableBackgroundDiscovery)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await _mediaService.RefreshSessionsAsync().ConfigureAwait(false);
                }
                catch
                {
                    // Keep offline demo running smoothly if GSMTC is unavailable.
                }
            });
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler<StudioLiveSettingsSnapshot>? LiveSettingsChanged;
    public event EventHandler? QuitRequested;
    public event EventHandler<bool>? ShowAlbumPlayerChanged;

    public Func<DisplaySelectionItem, bool>? ConfirmPrimaryImmersiveCallback { get; set; }

    public Direct2DPreviewRenderer PreviewRenderer => _previewRenderer;
    public DisplayRoutingController DisplayRouting => _displayRouting;
    public WindowsMediaSessionService MediaService => _mediaService;
    public UserSettingsStore SettingsStore => _settingsStore;

    public IReadOnlyList<TypographyPersonalitySlot> TypographySlots { get; }
    public ObservableCollection<StyleTileViewModel> StyleTiles { get; }
    public ObservableCollection<DisplaySelectionRowViewModel> DisplayRows { get; }
    public ObservableCollection<ScoredLyricCandidate> AmbiguousCandidates { get; }
    public ObservableCollection<MediaSessionSnapshot> AvailableSources { get; }

    public string EditorialTitleFontFamily { get; } = StudioTypographyCatalog.ResolveEditorialTitleFontFamily();

    // Commands
    public RelayCommand TogglePopoverCommand { get; }
    public RelayCommand ClosePopoverCommand { get; }
    public RelayCommand SelectPreviewedStyleCommand { get; }
    public RelayCommand TogglePinPreviewedStyleCommand { get; }
    public RelayCommand PreviousStyleCommand { get; }
    public RelayCommand NextStyleCommand { get; }
    public RelayCommand ToggleShowPresentationCommand { get; }
    public RelayCommand ToggleFullscreenCommand { get; }
    public RelayCommand ShowOnDisplayCommand { get; }
    public RelayCommand ResetTextSizeCommand { get; }
    public RelayCommand ResetColorsCommand { get; }
    public RelayCommand ApplyPresetMidnightEmberCommand { get; }
    public RelayCommand ApplyPresetVioletThreadCommand { get; }
    public RelayCommand ApplyPresetBlackoutCommand { get; }
    public RelayCommand PlayPauseCommand { get; }
    public RelayCommand SkipPreviousCommand { get; }
    public RelayCommand SkipNextCommand { get; }
    public RelayCommand Rewind15Command { get; }
    public RelayCommand Forward15Command { get; }
    public RelayCommand NudgeEarlierCommand { get; }
    public RelayCommand NudgeLaterCommand { get; }
    public RelayCommand ResetNudgeCommand { get; }
    public RelayCommand RetryLyricsLookupCommand { get; }
    public RelayCommand ClearLyricsCacheCommand { get; }
    public RelayCommand SwitchToDemoCommand { get; }
    public RelayCommand ReadCurrentLineCommand { get; }
    public RelayCommand CheckUpdatesCommand { get; }
    public RelayCommand OpenAlbumPlayerCommand { get; }
    public RelayCommand ToggleMotionArtCommand { get; }
    public RelayCommand QuitApplicationCommand { get; }

    public StudioPopoverKind OpenPopover
    {
        get => _openPopover;
        set
        {
            if (_openPopover != value)
            {
                _openPopover = value;
                Notify();
            }
        }
    }

    public StyleId PreviewedStyle
    {
        get => _previewedStyle;
        set
        {
            if (_previewedStyle != value)
            {
                _previewedStyle = value;
                SyncStyleTileFlags(null);
                Notify();
                Notify(nameof(PreviewedMetadata));
                Notify(nameof(PreviewFamilyUpper));
                Notify(nameof(PreviewTitle));
                Notify(nameof(PreviewDescription));
                Notify(nameof(IsPreviewedAlreadyApplied));
                Notify(nameof(SelectButtonText));
                Notify(nameof(IsPreviewedPinned));
                Notify(nameof(CuratedPaletteExplanationVisible));
                RaiseLiveSettingsChanged();
            }
        }
    }

    public StyleId AppliedStyle => _appliedStyle;
    public StyleCatalogMetadata PreviewedMetadata => StudioTypographyCatalog.GetMetadata(_previewedStyle);
    public string PreviewFamilyUpper => PreviewedMetadata.FamilyName.ToUpperInvariant();
    public string PreviewTitle => PreviewedMetadata.DisplayName;
    public string PreviewDescription => PreviewedMetadata.ShortDescription;
    public bool IsPreviewedAlreadyApplied => _previewedStyle == _appliedStyle;
    public string SelectButtonText => IsPreviewedAlreadyApplied ? "Selected" : "Select";
    public bool IsPreviewedPinned => StyleTiles.FirstOrDefault(t => t.StyleId == _previewedStyle)?.IsPinned ?? false;
    public bool CuratedPaletteExplanationVisible => PreviewedMetadata.PreservesCuratedPalette;

    public string CuratedPaletteExplanationText =>
        "Native Design styles preserve their curated message/card colors and contrast for legibility; text size and edge lighting still apply.";

    public float TextSizeScale
    {
        get => _textSizeScale;
        set
        {
            float clamped = Math.Clamp(MathF.Round(value * 100f) / 100f, 0.50f, 1.80f);
            if (MathF.Abs(_textSizeScale - clamped) > 0.002f)
            {
                _textSizeScale = clamped;
                PersistUserSettings(debounced: true);
                Notify();
                Notify(nameof(TextSizePercentLabel));
                RaiseLiveSettingsChanged();
            }
        }
    }

    public string TextSizePercentLabel => $"{(int)MathF.Round(_textSizeScale * 100f)}%";

    /// <summary>
    /// Opt-in text glow intensity (0.0 = crisp non-glowing editorial typography by default; 1.0 = full bloom).
    /// </summary>
    public float TextGlowIntensity
    {
        get => _textGlowIntensity;
        set
        {
            float clamped = Math.Clamp(MathF.Round(value * 100f) / 100f, 0.0f, 1.0f);
            if (MathF.Abs(_textGlowIntensity - clamped) > 0.002f)
            {
                _textGlowIntensity = clamped;
                PersistUserSettings(debounced: true);
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public AlbumArtworkFrame? CurrentAlbumArtwork => _currentAlbumArtwork;

    public TypographyPersonalitySlot SelectedFontSlot
    {
        get => _selectedFontSlot;
        set
        {
            if (value is not null && _selectedFontSlot != value)
            {
                _selectedFontSlot = value;
                PersistUserSettings();
                GenerateAllStaticGalleryThumbnails();
                Notify();
                Notify(nameof(ActiveFontSummary));
                RaiseLiveSettingsChanged();
            }
        }
    }

    public string ActiveFontSummary =>
        $"{_selectedFontSlot.ReferenceName} -> {_selectedFontSlot.ResolvedWindowsFamily}";

    public bool IsShowActive => _displayRouting.IsShowActive;
    public string ShowLyricsButtonLabel => IsShowActive ? "Hide show" : "Show lyrics";
    public bool IsSingleDisplayMode => _displayRouting.ActiveDisplays.Count <= 1;
    public bool ShouldPromptForScreenSelection => _displayRouting.ShouldPromptForScreenSelection;

    public string ScreenModeSummary => IsSingleDisplayMode
        ? $"1 screen active ({_displayRouting.DisplayItems.FirstOrDefault()?.FriendlyName ?? "Built-in Display"}) — auto-targeted for transparent click-through overlay."
        : $"{_displayRouting.ActiveDisplays.Count} screens active — toggle Lyrics and Edge light independently per monitor.";

    public StageLayerMode LayerMode
    {
        get => _layerMode;
        set
        {
            if (_layerMode != value)
            {
                _layerMode = value;
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public bool MatchAlbumCover
    {
        get => _matchAlbumCover;
        set
        {
            if (_matchAlbumCover != value)
            {
                _matchAlbumCover = value;
                if (value)
                {
                    _hasManualTextColorOverride = false;
                    _paletteCrossfader.ClearManualOverride();
                    RefreshArtworkSnapshot(forceRegenerate: false);
                }
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public bool OverrideAlbumColor
    {
        get => _overrideAlbumColor;
        set
        {
            if (_overrideAlbumColor != value)
            {
                _overrideAlbumColor = value;
                UpdateManualOverridePalette();
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public RgbaColor CustomPrimaryText
    {
        get => _customPrimaryText;
        set
        {
            _customPrimaryText = value;
            _hasManualTextColorOverride = true;
            _matchAlbumCover = false;
            UpdateManualOverridePalette();
            GenerateAllStaticGalleryThumbnails();
            Notify();
            Notify(nameof(MatchAlbumCover));
            RaiseLiveSettingsChanged();
        }
    }

    public RgbaColor CustomHighlight
    {
        get => _customHighlight;
        set
        {
            _customHighlight = value;
            _hasManualTextColorOverride = true;
            _matchAlbumCover = false;
            UpdateManualOverridePalette();
            GenerateAllStaticGalleryThumbnails();
            Notify();
            Notify(nameof(MatchAlbumCover));
            RaiseLiveSettingsChanged();
        }
    }

    public RgbaColor CustomSecondaryText
    {
        get => _customSecondaryText;
        set
        {
            _customSecondaryText = value;
            _hasManualTextColorOverride = true;
            _matchAlbumCover = false;
            UpdateManualOverridePalette();
            GenerateAllStaticGalleryThumbnails();
            Notify();
            Notify(nameof(MatchAlbumCover));
            RaiseLiveSettingsChanged();
        }
    }

    public RgbaColor ManualEdgePrimary
    {
        get => _manualEdgePrimary;
        set
        {
            _manualEdgePrimary = value;
            if (_overrideAlbumColor)
            {
                UpdateManualOverridePalette();
            }
            Notify();
            RaiseLiveSettingsChanged();
        }
    }

    public RgbaColor ManualEdgeSecondary
    {
        get => _manualEdgeSecondary;
        set
        {
            _manualEdgeSecondary = value;
            if (_overrideAlbumColor)
            {
                UpdateManualOverridePalette();
            }
            Notify();
            RaiseLiveSettingsChanged();
        }
    }

    public PerimeterGradientMode GradientMode
    {
        get => _gradientMode;
        set
        {
            if (_gradientMode != value)
            {
                _gradientMode = value;
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public PerimeterAnimationMode AnimationMode
    {
        get => _animationMode;
        set
        {
            if (_animationMode != value)
            {
                _animationMode = value;
                if (value == PerimeterAnimationMode.MusicSync && !_enableAudioLoopback)
                {
                    EnableAudioLoopback = true;
                }
                UpdateLoopbackStatusNote();
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public float EdgeThickness
    {
        get => _edgeThickness;
        set
        {
            float clamped = Math.Clamp(value, 0.40f, 2.20f);
            if (MathF.Abs(_edgeThickness - clamped) > 0.005f)
            {
                _edgeThickness = clamped;
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public float EdgeGlow
    {
        get => _edgeGlow;
        set
        {
            float clamped = Math.Clamp(value, 0.0f, 2.0f);
            if (MathF.Abs(_edgeGlow - clamped) > 0.005f)
            {
                _edgeGlow = clamped;
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public bool NotchCompatibility
    {
        get => _notchCompatibility;
        set
        {
            if (_notchCompatibility != value)
            {
                _notchCompatibility = value;
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public bool EnableAudioLoopback
    {
        get => _enableAudioLoopback;
        set
        {
            if (_enableAudioLoopback != value)
            {
                _enableAudioLoopback = value;
                if (value)
                {
                    var probe = WasapiLoopbackAnalyzer.ProbeDefaultOutputLoopback();
                    if (probe.IsAvailable)
                    {
                        _loopbackAnalyzer.ReducedMotion = EffectiveReducedMotion;
                        _loopbackAnalyzer.Start();
                        _loopbackStatusNote = WasapiLoopbackAnalyzer.AccurateScopeDescription;
                    }
                    else
                    {
                        _loopbackStatusNote = probe.UnavailableReason ?? "Audio output loopback unavailable; using Idle motion.";
                    }
                }
                else
                {
                    _loopbackAnalyzer.Stop();
                    UpdateLoopbackStatusNote();
                }

                Notify();
                Notify(nameof(LoopbackStatusNote));
                RaiseLiveSettingsChanged();
            }
        }
    }

    public string LoopbackStatusNote => _loopbackStatusNote;

    public bool KeepScreenAwakeWhilePlaying
    {
        get => _keepScreenAwake;
        set
        {
            if (_keepScreenAwake != value)
            {
                _keepScreenAwake = value;
                PersistUserSettings();
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public bool StartMinimizedInTray
    {
        get => _startMinimizedInTray;
        set
        {
            if (_startMinimizedInTray != value)
            {
                _startMinimizedInTray = value;
                PersistUserSettings();
                Notify();
            }
        }
    }

    public bool? ReducedMotionOverride
    {
        get => _reducedMotionOverride;
        set
        {
            if (_reducedMotionOverride != value)
            {
                _reducedMotionOverride = value;
                _loopbackAnalyzer.ReducedMotion = EffectiveReducedMotion;
                PersistUserSettings();
                Notify();
                Notify(nameof(EffectiveReducedMotion));
                RaiseLiveSettingsChanged();
            }
        }
    }

    public bool EffectiveReducedMotion =>
        _reducedMotionOverride ?? !SystemParameters.ClientAreaAnimation;

    public bool EnableIdleStage
    {
        get => _enableIdleStage;
        set
        {
            if (_enableIdleStage != value)
            {
                _enableIdleStage = value;
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public int IdleStageTimeoutMinutes
    {
        get => _idleStageTimeoutMinutes;
        set
        {
            int clamped = Math.Clamp(value, 1, 60);
            if (_idleStageTimeoutMinutes != clamped)
            {
                _idleStageTimeoutMinutes = clamped;
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public bool UseExpandedMotionArtInIdleStage
    {
        get => _useExpandedMotionArtInIdleStage;
        set
        {
            if (_useExpandedMotionArtInIdleStage != value)
            {
                _useExpandedMotionArtInIdleStage = value;
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public bool BatteryMode30Fps
    {
        get => _batteryMode30Fps;
        set
        {
            if (_batteryMode30Fps != value)
            {
                _batteryMode30Fps = value;
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public bool ShowStudioInTaskbar
    {
        get => _showStudioInTaskbar;
        set
        {
            if (_showStudioInTaskbar != value)
            {
                _showStudioInTaskbar = value;
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public bool ShowAlbumPlayerWindow
    {
        get => _showAlbumPlayerWindow;
        set
        {
            if (_showAlbumPlayerWindow != value)
            {
                _showAlbumPlayerWindow = value;
                Notify();
                ShowAlbumPlayerChanged?.Invoke(this, value);
                RaiseLiveSettingsChanged();
            }
        }
    }

    public bool IsMotionArtExpanded
    {
        get => _isMotionArtExpanded;
        set
        {
            if (_isMotionArtExpanded != value)
            {
                _isMotionArtExpanded = value;
                Notify();
            }
        }
    }

    public bool AnimateBetweenLineTimestamps
    {
        get => _mediaService.Lyrics.AnimateBetweenLineTimestamps;
        set
        {
            if (_mediaService.Lyrics.AnimateBetweenLineTimestamps != value)
            {
                _mediaService.Lyrics.AnimateBetweenLineTimestamps = value;
                Notify();
                NotifyPlaybackAndStatusProperties();
            }
        }
    }

    public float DemoVolume
    {
        get => _demoAudio?.Volume ?? 0.75f;
        set
        {
            if (_demoAudio is not null)
            {
                _demoAudio.Volume = Math.Clamp(value, 0f, 1f);
                Notify();
            }
        }
    }

    // Status & Track Readouts (kept strictly inside Studio, never baked onto presentation stage!)
    public string StudioStatusBadgeText
    {
        get
        {
            StudioMediaStatusKind kind = _mediaService.StudioStatus;
            LyricResolutionResult? res = _mediaService.Lyrics.CurrentResult;

            if (kind == StudioMediaStatusKind.Demo) return "Demo";
            if (kind == StudioMediaStatusKind.UnavailableTimeline) return "Unavailable timeline";
            if (kind == StudioMediaStatusKind.LookingUpLyrics) return "Looking up lyrics";

            if (res is not null)
            {
                if (res.Status == LyricLookupStatus.Offline) return "Offline";
                if (res.Status == LyricLookupStatus.Throttled) return "Throttled";
                if (res.Status == LyricLookupStatus.NoMatch) return "No match";
                if (res.Precision == TimingPrecision.WordEstimated) return "Estimated words";
                if (res.Precision == TimingPrecision.LineSynced) return "Synced lines";
                if (res.Precision == TimingPrecision.PlainText) return "Plain text";
                if (res.Precision == TimingPrecision.Instrumental) return "Instrumental";
            }

            return kind switch
            {
                StudioMediaStatusKind.Paused => "Paused",
                StudioMediaStatusKind.NoTiming => "No timing",
                _ => "Live"
            };
        }
    }

    public string CurrentTrackTitle =>
        _mediaService.IsDemoMode || _mediaService.SelectedSession is null
            ? _demoDocument.Title
            : _mediaService.SelectedSession.Title;

    public string CurrentTrackArtist =>
        _mediaService.IsDemoMode || _mediaService.SelectedSession is null
            ? $"{_demoDocument.Artist} · Local sample"
            : $"{_mediaService.SelectedSession.Artist} · {_mediaService.SelectedSession.DisplaySourceName}";

    public DedicatedMusicServicePopoverStatus SpotifyStatus => _mediaService.GetSpotifyStatus();
    public DedicatedMusicServicePopoverStatus AppleMusicStatus => _mediaService.GetAppleMusicStatus();

    public string TimingNudgeLabel =>
        string.Create(CultureInfo.InvariantCulture, $"{_mediaService.TimingNudgeSeconds:+0.0;-0.0;0.0} s");

    public string TimingNudgeSignConvention => WindowsMediaSessionService.TimingNudgeSignConventionText;
    public string ImportFeedbackMessage { get => _importFeedbackMessage; private set => _importFeedbackMessage = value; }
    public string UpdateStatusText => _updateStatusText;
    public string OnDemandCurrentLineText => _onDemandCurrentLineText;
    public BitmapSource? CurrentCoverArt => _currentCoverArt;

    public string PlainTextManualReadingContent
    {
        get
        {
            LyricDocument? doc = _mediaService.ActiveLyricDocument;
            if (doc is null || doc.Precision != TimingPrecision.PlainText || doc.Lines.Count == 0)
            {
                return string.Empty;
            }
            return string.Join(Environment.NewLine, doc.Lines.Select(static l => l.Text));
        }
    }

    public bool IsPlainTextReadingVisible =>
        _mediaService.ActiveLyricDocument?.Precision == TimingPrecision.PlainText;

    public string AcknowledgmentsText =>
        "Afterlight 1.0.0 for Windows (x64)\n" +
        "Original desktop lyric & perimeter-light studio.\n\n" +
        "Third-Party Open-Source Notices:\n" +
        "• .NET 10 Runtime & WPF — MIT License (Microsoft Corporation)\n" +
        "• Vortice.Windows (Direct3D11, Direct2D1, DirectWrite, DXGI, DirectComposition, WIC, MediaFoundation) — MIT License (Amer Koleci & contributors)\n" +
        "• LRCLIB Public API (https://lrclib.net) — Community synced-lyric lookup (queried live with descriptive User-Agent; zero embedded keys or bundled copyrighted lyrics).";

    public PalettePreset EvaluateEffectivePalette(double nowSeconds)
    {
        PalettePreset basePal = _paletteCrossfader.Evaluate(nowSeconds);
        if (_selectedBasePreset.OledBlackout)
        {
            return PalettePreset.Blackout with
            {
                PrimaryText = _hasManualTextColorOverride ? _customPrimaryText : PalettePreset.Blackout.PrimaryText,
                Highlight = _hasManualTextColorOverride ? _customHighlight : PalettePreset.Blackout.Highlight,
                SecondaryText = _hasManualTextColorOverride ? _customSecondaryText : PalettePreset.Blackout.SecondaryText,
            };
        }

        return basePal with
        {
            PrimaryText = _hasManualTextColorOverride ? _customPrimaryText : basePal.PrimaryText,
            Highlight = _hasManualTextColorOverride ? _customHighlight : basePal.Highlight,
            SecondaryText = _hasManualTextColorOverride ? _customSecondaryText : basePal.SecondaryText,
            EdgePrimary = _overrideAlbumColor ? _manualEdgePrimary : basePal.EdgePrimary,
            EdgeSecondary = _overrideAlbumColor ? _manualEdgeSecondary : basePal.EdgeSecondary,
        };
    }

    public PerimeterLightOptions BuildLightOptions() => new(
        AnimationMode: _animationMode,
        GradientMode: _gradientMode,
        PrimaryMixRatio: _primaryMixRatio,
        Thickness: _edgeThickness,
        Glow: _masterLightEnabled ? _edgeGlow : 0f,
        NotchCompatibility: _notchCompatibility,
        EnableRotation: _enableRotation,
        SecondsPerRevolution: _secondsPerRevolution,
        Direction: _rotationDirection,
        Lobes: _lobes,
        Intensity: _masterLightEnabled ? _lightIntensity : 0f,
        Mode: _lightMode,
        Preset: _lightPreset,
        DropEmphasis: _dropEmphasis,
        BuildResponse: _buildResponse);

    public StudioLiveSettingsSnapshot CaptureLiveSettingsSnapshot()
    {
        MediaClockSnapshot clock = _displayRouting.SharedClock.Sample();
        return new StudioLiveSettingsSnapshot(
            AppliedStyle: _appliedStyle,
            PreviewedStyle: _previewedStyle,
            EffectivePalette: EvaluateEffectivePalette(clock.RawPositionSeconds),
            LightOptions: BuildLightOptions(),
            LayerMode: _layerMode,
            TextSizeScale: _textSizeScale,
            ResolvedFontFamily: _selectedFontSlot.ResolvedWindowsFamily,
            PersonalityLabel: _selectedFontSlot.ReferenceName,
            MatchAlbumCover: _matchAlbumCover,
            OverrideAlbumColor: _overrideAlbumColor,
            KeepScreenAwakeWhilePlaying: _keepScreenAwake,
            ReducedMotionOverride: _reducedMotionOverride,
            EffectiveReducedMotion: EffectiveReducedMotion,
            EnableIdleStage: _enableIdleStage,
            IdleStageTimeoutMinutes: _idleStageTimeoutMinutes,
            UseExpandedMotionArtInIdleStage: _useExpandedMotionArtInIdleStage,
            BatteryMode30Fps: _batteryMode30Fps,
            ShowStudioInTaskbar: _showStudioInTaskbar,
            ShowAlbumPlayerWindow: _showAlbumPlayerWindow,
            EnableAudioLoopback: _enableAudioLoopback,
            ReduceFlashing: _reduceFlashing,
            TextGlowIntensity: _textGlowIntensity);
    }

    public (float Envelope, float Transient) SampleAudioMetrics(double timeSeconds, bool isPaused)
    {
        if (isPaused)
        {
            return (0f, 0f);
        }

        if (_enableAudioLoopback && _loopbackAnalyzer.State == LoopbackAnalyzerState.RunningActiveOutput)
        {
            AudioLoopbackSample s = _loopbackAnalyzer.Sample();
            return (s.AmplitudeEnvelope, s.TransientStrength);
        }

        if (_mediaService.IsDemoMode)
        {
            return DemoFixture.EvaluateDemoAudioMetrics(timeSeconds);
        }

        return (0f, 0f);
    }

    public LyricDocument GetPreviewDocument() =>
        _mediaService.ActiveLyricDocument ?? _demoDocument;

    public void ApplyPreviewedStyleToLive() => ApplyStyleLive(_previewedStyle);

    public void ApplyStyleLive(StyleId styleId)
    {
        _previewedStyle = styleId;
        _appliedStyle = styleId;
        PersistUserSettings();
        SyncStyleTileFlags(null);
        Notify(nameof(PreviewedStyle));
        Notify(nameof(AppliedStyle));
        Notify(nameof(PreviewedMetadata));
        Notify(nameof(PreviewFamilyUpper));
        Notify(nameof(PreviewTitle));
        Notify(nameof(PreviewDescription));
        Notify(nameof(IsPreviewedAlreadyApplied));
        Notify(nameof(SelectButtonText));
        Notify(nameof(IsPreviewedPinned));
        Notify(nameof(CuratedPaletteExplanationVisible));
        RaiseLiveSettingsChanged();
    }

    public void TogglePinStyle(StyleId styleId)
    {
        AfterlightUserSettings s = _displayRouting.GetSettingsSnapshot();
        List<StyleId> pins = [.. s.PinnedStyles];
        if (!pins.Remove(styleId))
        {
            pins.Add(styleId);
        }

        AfterlightUserSettings disk = _settingsStore.Load();
        disk.PinnedStyles = pins;
        _settingsStore.Save(disk);

        SyncStyleTileFlags(pins);
        Notify(nameof(IsPreviewedPinned));
        RaiseLiveSettingsChanged();
    }

    public bool IsFullscreenActive =>
        _displayRouting.ActiveOutputs.Any(static o => o.SurfaceMode == PresentationSurfaceMode.ImmersiveFullscreen);

    public string FullscreenButtonLabel => IsFullscreenActive ? "Exit Fullscreen" : "Fullscreen";

    public void ToggleFullscreen()
    {
        if (IsFullscreenActive)
        {
            _displayRouting.ExitAllImmersiveFullscreen();
        }
        else
        {
            DisplaySelectionItem? target =
                _displayRouting.DisplayItems.FirstOrDefault(static d => d.LyricsEnabled)
                ?? _displayRouting.DisplayItems.FirstOrDefault(static d => d.IsPrimary)
                ?? _displayRouting.DisplayItems.FirstOrDefault();
            if (target is not null)
            {
                _displayRouting.ConfirmScreenSelection();
                if (!target.LyricsEnabled && !target.EdgeLightEnabled)
                {
                    _displayRouting.SetDisplayRouting(target.StableId, lyricsEnabled: true, edgeLightEnabled: true);
                }
                _displayRouting.SetSurfaceMode(target.StableId, PresentationSurfaceMode.ImmersiveFullscreen);
                _displayRouting.ShowPresentation();
            }
        }
        Notify(nameof(IsShowActive));
        Notify(nameof(ShowLyricsButtonLabel));
        Notify(nameof(IsFullscreenActive));
        Notify(nameof(FullscreenButtonLabel));
        SyncDisplayRows();
        RaiseLiveSettingsChanged();
    }

    public void EnsureGalleryThumbnailsGenerated()
    {
        if (StyleTiles.Any(static t => t.Thumbnail is null))
        {
            GenerateAllStaticGalleryThumbnails();
        }
    }

    public void ReleaseStudioUiResources()
    {
        foreach (StyleTileViewModel tile in StyleTiles)
        {
            tile.Thumbnail = null;
        }
        _previewRenderer.ReleaseCachedResources();
    }

    public void ToggleShowPresentation()
    {
        if (_displayRouting.IsShowActive)
        {
            _displayRouting.HidePresentation();
        }
        else
        {
            _displayRouting.ConfirmScreenSelection();
            _displayRouting.ShowPresentation();
        }
        Notify(nameof(IsShowActive));
        Notify(nameof(ShowLyricsButtonLabel));
        RaiseLiveSettingsChanged();
    }

    public void StepPreviewStyle(int delta)
    {
        if (StyleTiles.Count == 0) return;
        int idx = 0;
        for (int i = 0; i < StyleTiles.Count; i++)
        {
            if (StyleTiles[i].StyleId == _previewedStyle)
            {
                idx = i;
                break;
            }
        }
        int next = (idx + delta % StyleTiles.Count + StyleTiles.Count) % StyleTiles.Count;
        PreviewedStyle = StyleTiles[next].StyleId;
    }

    public void SetFocusedAnimatedTile(StyleId? focusedStyle)
    {
        StyleId activeAnim = focusedStyle ?? _previewedStyle;
        foreach (StyleTileViewModel tile in StyleTiles)
        {
            tile.IsFocusedForAnimation = tile.StyleId == activeAnim;
        }
    }

    public void ImportLocalLyricFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            _importFeedbackMessage = $"File not found: '{filePath}'.";
            Notify(nameof(ImportFeedbackMessage));
            return;
        }

        MediaSessionSnapshot? session = _mediaService.SelectedSession;
        TrackQuery query = session is not null && !_mediaService.IsDemoMode
            ? new TrackQuery(session.Title, session.Artist, session.Album, session.DurationSeconds)
            : new TrackQuery(_demoDocument.Title, _demoDocument.Artist, _demoDocument.Album, _demoDocument.DurationSeconds);

        LyricResolutionResult res = _mediaService.Lyrics.BindAndImportLocalFile(query, filePath);
        _importFeedbackMessage = res.Status == LyricLookupStatus.ImportError
            ? $"Import error in {Path.GetFileName(filePath)}: {res.DiagnosticMessage}"
            : $"Linked {Path.GetFileName(filePath)} ({res.StatusBadgeText}).";

        Notify(nameof(ImportFeedbackMessage));
        NotifyPlaybackAndStatusProperties();
        RaiseLiveSettingsChanged();
    }

    public async Task ChooseEditionAsync(string candidateId)
    {
        MediaSessionSnapshot? session = _mediaService.SelectedSession;
        if (session is null) return;
        TrackQuery query = new(session.Title, session.Artist, session.Album, session.DurationSeconds);
        await _mediaService.Lyrics.ChooseCandidateEditionAsync(query, candidateId).ConfigureAwait(true);
        NotifyPlaybackAndStatusProperties();
    }

    public async Task PinSelectedSourceAsync(string? sessionAppId)
    {
        await _mediaService.PinSourceAsync(sessionAppId).ConfigureAwait(true);
        NotifyPlaybackAndStatusProperties();
    }

    public void UpdateOnDemandCurrentLineText()
    {
        LyricDocument doc = GetPreviewDocument();
        double t = _displayRouting.SharedClock.Sample().EffectiveLyricTimeSeconds;
        LyricLine? current = doc.Lines.LastOrDefault(l => t >= l.StartSeconds && t <= l.EndSeconds + 0.5)
                             ?? doc.Lines.FirstOrDefault();
        _onDemandCurrentLineText = current?.Text ?? "(Instrumental / silence)";
        Notify(nameof(OnDemandCurrentLineText));
    }

    public void GenerateAllStaticGalleryThumbnails()
    {
        PalettePreset userPal = EvaluateEffectivePalette(_displayRouting.SharedClock.Sample().RawPositionSeconds);
        foreach (StyleTileViewModel tile in StyleTiles)
        {
            tile.Thumbnail = _previewRenderer.RenderGalleryThumbnail(
                tile.StyleId,
                _demoDocument,
                tile.Metadata.ThumbnailSampleTimeSeconds,
                widthPx: 260,
                heightPx: 146,
                fontFamilyName: _selectedFontSlot.ResolvedWindowsFamily,
                userPalette: userPal,
                freezeBitmap: true);
        }
    }

    public void UpdateAnimatedFocusedTileThumbnail(double timeSeconds)
    {
        StyleTileViewModel? focused = StyleTiles.FirstOrDefault(static t => t.IsFocusedForAnimation);
        if (focused is null)
        {
            return;
        }

        PalettePreset userPal = EvaluateEffectivePalette(timeSeconds);
        focused.Thumbnail = _previewRenderer.RenderGalleryThumbnail(
            focused.StyleId,
            _demoDocument,
            timeSeconds % DemoFixture.DemoDurationSeconds,
            widthPx: 260,
            heightPx: 146,
            fontFamilyName: _selectedFontSlot.ResolvedWindowsFamily,
            userPalette: userPal,
            freezeBitmap: true);
    }

    private async Task TogglePlayPauseAsync()
    {
        MediaClockSnapshot snap = _displayRouting.SharedClock.Sample();
        if (snap.IsPaused)
        {
            await _mediaService.PlayAsync().ConfigureAwait(true);
        }
        else
        {
            await _mediaService.PauseAsync().ConfigureAwait(true);
        }
        NotifyPlaybackAndStatusProperties();
    }

    private void ApplyNamedPreset(PalettePreset preset)
    {
        _selectedBasePreset = preset;
        _hasManualTextColorOverride = false;
        _overrideAlbumColor = false;
        _customPrimaryText = preset.PrimaryText;
        _customHighlight = preset.Highlight;
        _customSecondaryText = preset.SecondaryText;
        if (preset.EdgePrimary.A > 0.01f) _manualEdgePrimary = preset.EdgePrimary;
        if (preset.EdgeSecondary.A > 0.01f) _manualEdgeSecondary = preset.EdgeSecondary;

        _paletteCrossfader.ClearManualOverride();
        _paletteCrossfader.TransitionToTrackPalette(preset, _displayRouting.SharedClock.Sample().RawPositionSeconds, EffectiveReducedMotion ? 0.05 : 0.45);
        PersistUserSettings();
        GenerateAllStaticGalleryThumbnails();

        Notify(nameof(CustomPrimaryText));
        Notify(nameof(CustomHighlight));
        Notify(nameof(CustomSecondaryText));
        Notify(nameof(ManualEdgePrimary));
        Notify(nameof(ManualEdgeSecondary));
        Notify(nameof(OverrideAlbumColor));
        RaiseLiveSettingsChanged();
    }

    private void ResetColorsToPreset(PalettePreset preset) => ApplyNamedPreset(preset);

    private void UpdateManualOverridePalette()
    {
        if (!_hasManualTextColorOverride && !_overrideAlbumColor)
        {
            _paletteCrossfader.ClearManualOverride();
            return;
        }

        PalettePreset manual = _selectedBasePreset with
        {
            PrimaryText = _customPrimaryText,
            Highlight = _customHighlight,
            SecondaryText = _customSecondaryText,
            EdgePrimary = _overrideAlbumColor ? _manualEdgePrimary : _selectedBasePreset.EdgePrimary,
            EdgeSecondary = _overrideAlbumColor ? _manualEdgeSecondary : _selectedBasePreset.EdgeSecondary,
        };
        _paletteCrossfader.SetManualOverride(manual);
    }

    private void UpdateLoopbackStatusNote()
    {
        _loopbackStatusNote = _animationMode switch
        {
            PerimeterAnimationMode.Default => "Default: automatically uses Music Sync when loopback audio is active, otherwise sculptural Idle drift.",
            PerimeterAnimationMode.MusicSync => WasapiLoopbackAnalyzer.AccurateScopeDescription,
            PerimeterAnimationMode.Idle => "Idle: gentle procedural perimeter lobes independent of desktop audio.",
            _ => "No Animation: static perimeter edge light."
        };
        Notify(nameof(LoopbackStatusNote));
    }

    private void PersistUserSettings(bool debounced = false)
    {
        if (debounced && Application.Current?.Dispatcher is { } disp)
        {
            _settingsDirty = true;
            if (_persistDebounceTimer is null)
            {
                _persistDebounceTimer = new System.Windows.Threading.DispatcherTimer(
                    TimeSpan.FromMilliseconds(220),
                    System.Windows.Threading.DispatcherPriority.Background,
                    (_, _) =>
                    {
                        _persistDebounceTimer?.Stop();
                        if (_settingsDirty && !_disposed)
                        {
                            _settingsDirty = false;
                            FlushUserSettingsNow();
                        }
                    },
                    disp);
            }
            _persistDebounceTimer.Stop();
            _persistDebounceTimer.Start();
            return;
        }

        _settingsDirty = false;
        FlushUserSettingsNow();
    }

    private void FlushUserSettingsNow()
    {
        AfterlightUserSettings s = _settingsStore.Load();
        s.SelectedStyle = _appliedStyle;
        s.TextSizeScale = _textSizeScale;
        s.TextGlowIntensity = _textGlowIntensity;
        s.FontFamilyName = _selectedFontSlot.ResolvedWindowsFamily;
        s.PalettePresetName = _selectedBasePreset.Name;
        s.KeepScreenAwakeWhilePlaying = _keepScreenAwake;
        s.StartMinimizedInTray = _startMinimizedInTray;
        s.ReducedMotionOverride = _reducedMotionOverride;
        s.ReduceFlashing = _reduceFlashing;
        s.SavedLooks = [.. SavedLooks];
        _settingsStore.Save(s);
    }

    private void OnPreviewTile(StyleTileViewModel tile)
    {
        PreviewedStyle = tile.StyleId;
        SetFocusedAnimatedTile(tile.StyleId);
    }

    private void OnApplyTile(StyleTileViewModel tile) => ApplyStyleLive(tile.StyleId);

    private void OnTogglePinTile(StyleTileViewModel tile) => TogglePinStyle(tile.StyleId);

    private void SyncStyleTileFlags(IReadOnlyCollection<StyleId>? pinnedOverride)
    {
        IReadOnlyCollection<StyleId> pins = pinnedOverride ?? _settingsStore.Load().PinnedStyles;
        HashSet<StyleId> pinSet = [.. pins];
        foreach (StyleTileViewModel tile in StyleTiles)
        {
            tile.IsPreviewed = tile.StyleId == _previewedStyle;
            tile.IsApplied = tile.StyleId == _appliedStyle;
            tile.IsPinned = pinSet.Contains(tile.StyleId);
            tile.IsFocusedForAnimation = tile.StyleId == _previewedStyle;
        }
    }

    private void SyncDisplayRows()
    {
        IReadOnlyList<DisplaySelectionItem> items = _displayRouting.DisplayItems;
        DisplayRows.Clear();
        foreach (DisplaySelectionItem item in items)
        {
            DisplayRows.Add(new DisplaySelectionRowViewModel(
                item,
                _displayRouting,
                d => ConfirmPrimaryImmersiveCallback?.Invoke(d) ?? true));
        }

        Notify(nameof(IsShowActive));
        Notify(nameof(ShowLyricsButtonLabel));
        Notify(nameof(IsSingleDisplayMode));
        Notify(nameof(ShouldPromptForScreenSelection));
        Notify(nameof(ScreenModeSummary));
    }

    private void OnDisplayRoutingChanged(object? sender, EventArgs e)
    {
        RunOnUiThread(() =>
        {
            SyncDisplayRows();
            RaiseLiveSettingsChanged();
        });
    }

    private void OnMediaServiceStateChanged(object? sender, EventArgs e)
    {
        RunOnUiThread(() =>
        {
            RefreshCollectionsAndArtwork();
            NotifyPlaybackAndStatusProperties();
            RaiseLiveSettingsChanged();
        });
    }

    private void OnLyricResultChanged(object? sender, LyricResolutionResult e)
    {
        RunOnUiThread(() =>
        {
            AmbiguousCandidates.Clear();
            foreach (ScoredLyricCandidate c in e.AmbiguousCandidates)
            {
                AmbiguousCandidates.Add(c);
            }
            NotifyPlaybackAndStatusProperties();
            RaiseLiveSettingsChanged();
        });
    }

    private void RefreshCollectionsAndArtwork()
    {
        AvailableSources.Clear();
        foreach (MediaSessionSnapshot s in _mediaService.AvailableSessions)
        {
            AvailableSources.Add(s);
        }

        RefreshArtworkSnapshot(forceRegenerate: false);
    }

    private void RefreshArtworkSnapshot(bool forceRegenerate)
    {
        byte[]? thumb = _mediaService.SelectedSession?.ThumbnailBytes;
        bool changedBytes = forceRegenerate || !ByteArraysEqual(_lastArtworkBytes, thumb);
        if (!changedBytes)
        {
            return;
        }

        _lastArtworkBytes = thumb;
        double now = _displayRouting.SharedClock.Sample().RawPositionSeconds;
        PalettePreset effectivePal = EvaluateEffectivePalette(now);
        _currentCoverArt = ProceduralAlbumArtworkRenderer.DecodeOrCreateDemoCover(
            thumb,
            effectivePal,
            now,
            EffectiveReducedMotion);
        _currentAlbumArtwork = AlbumArtworkDecoder.TryDecodeFromBytes(_previewRenderer.Gpu.WicFactory, thumb)
            ?? AlbumArtworkDecoder.GetOrCreateSynthetic(effectivePal, DemoFixture.DefaultDeterministicSeed);
        Notify(nameof(CurrentCoverArt));

        if (_matchAlbumCover && thumb is { Length: > 32 } && !_overrideAlbumColor)
        {
            _ = Task.Run(async () =>
            {
                ArtworkAccentResult extracted = await ArtworkPaletteExtractor.ExtractAccentsAsync(thumb, _selectedBasePreset).ConfigureAwait(false);
                RunOnUiThread(() =>
                {
                    if (_matchAlbumCover && !_overrideAlbumColor)
                    {
                        _paletteCrossfader.TransitionToTrackPalette(
                            extracted.SuggestedPalette,
                            _displayRouting.SharedClock.Sample().RawPositionSeconds,
                            EffectiveReducedMotion ? 0.05 : 0.65);
                        RaiseLiveSettingsChanged();
                    }
                });
            });
        }
    }

    private void NotifyPlaybackAndStatusProperties()
    {
        Notify(nameof(StudioStatusBadgeText));
        Notify(nameof(CurrentTrackTitle));
        Notify(nameof(CurrentTrackArtist));
        Notify(nameof(SpotifyStatus));
        Notify(nameof(AppleMusicStatus));
        Notify(nameof(TimingNudgeLabel));
        Notify(nameof(IsPlainTextReadingVisible));
        Notify(nameof(PlainTextManualReadingContent));
    }

    private void RaiseLiveSettingsChanged() =>
        LiveSettingsChanged?.Invoke(this, CaptureLiveSettingsSnapshot());

    private static void RunOnUiThread(Action action)
    {
        if (Application.Current?.Dispatcher is { } disp && !disp.CheckAccess())
        {
            disp.BeginInvoke(action);
        }
        else
        {
            action();
        }
    }

    private static bool ByteArraysEqual(byte[]? a, byte[]? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null || a.Length != b.Length) return false;
        return a.AsSpan().SequenceEqual(b);
    }

    private void Notify([CallerMemberName] string? prop = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _persistDebounceTimer?.Stop();
        if (_settingsDirty)
        {
            _settingsDirty = false;
            try { FlushUserSettingsNow(); } catch { }
        }

        _displayRouting.RoutingChanged -= OnDisplayRoutingChanged;
        _mediaService.StateChanged -= OnMediaServiceStateChanged;
        _mediaService.Lyrics.ResultChanged -= OnLyricResultChanged;

        _previewRenderer.Dispose();
        if (_ownsLoopback) _loopbackAnalyzer.Dispose();
        if (_ownsMediaService) _mediaService.Dispose();
        if (_ownsDisplayRouting) _displayRouting.Dispose();
    }
}
