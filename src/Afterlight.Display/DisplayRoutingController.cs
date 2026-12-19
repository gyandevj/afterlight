using Afterlight.Core;

namespace Afterlight.Display;

/// <summary>
/// Coordinates single-screen auto-targeting, multi-monitor independent Lyrics / EdgeLight routing,
/// live docking &amp; undocking (<c>3 -&gt; 1 -&gt; 3</c>) temporary click-through fallback &amp; hardware-stable restore,
/// Studio window bounds rescue/clamping, and shared <see cref="MediaClock"/> frame synchronization.
/// </summary>
public sealed class DisplayRoutingController : IDisposable
{
    public static readonly TimeSpan DefaultIdentifyDuration = TimeSpan.FromSeconds(2.0);

    private readonly object _gate = new();
    private readonly IDisplayTopologyProvider _topologyProvider;
    private readonly UserSettingsStore _settingsStore;
    private readonly AfterlightUserSettings _settings;
    private readonly HashSet<string> _explicitImmersiveStableIds = new(StringComparer.OrdinalIgnoreCase);

    private List<DisplayMonitorInfo> _activeDisplays = [];
    private List<DisplaySelectionItem> _displayItems = [];
    private List<ActiveDisplayOutput> _activeOutputs = [];
    private StudioPlacementResult _currentStudioPlacement;
    private bool _isShowActive;
    private bool _shouldPromptForScreenSelection;
    private bool _suppressLyricsFallbackOnCurrentSingleTopology;
    private bool _suppressEdgeLightFallbackOnCurrentSingleTopology;
    private bool _disposed;

    public DisplayRoutingController(
        IDisplayTopologyProvider topologyProvider,
        UserSettingsStore settingsStore,
        MediaClock? sharedClock = null,
        bool startShowActive = false)
    {
        ArgumentNullException.ThrowIfNull(topologyProvider);
        ArgumentNullException.ThrowIfNull(settingsStore);

        _topologyProvider = topologyProvider;
        _settingsStore = settingsStore;
        SharedClock = sharedClock ?? new MediaClock();
        _isShowActive = startShowActive;

        LastSettingsLoadResult = _settingsStore.LoadWithDiagnostics();
        _settings = LastSettingsLoadResult.Settings;

        _activeDisplays = QueryDeduplicatedDisplays();
        _currentStudioPlacement = StudioWindowPlacementPolicy.ComputeInitialPlacement(
            _activeDisplays,
            _settings.StudioPlacement);

        ReconcileTopologyLocked(isInitialLoad: true, persistIfMutated: true);
        _topologyProvider.TopologyChanged += OnProviderTopologyChanged;
    }

    public event EventHandler? RoutingChanged;

    public event EventHandler<StudioPlacementResult>? StudioPlacementChanged;

    public event EventHandler<IdentifyDisplayRequestedEventArgs>? IdentifyDisplayRequested;

    public MediaClock SharedClock { get; }

    public SettingsLoadResult LastSettingsLoadResult { get; }

    public bool IsShowActive
    {
        get { lock (_gate) return _isShowActive; }
    }

    /// <summary>
    /// False whenever only 1 active display is connected (skips monitor picker on 1-screen first launch),
    /// or once multi-monitor routing has already been configured/confirmed.
    /// </summary>
    public bool ShouldPromptForScreenSelection
    {
        get { lock (_gate) return _shouldPromptForScreenSelection; }
    }

    public IReadOnlyList<DisplayMonitorInfo> ActiveDisplays
    {
        get { lock (_gate) return _activeDisplays.ToArray(); }
    }

    public IReadOnlyList<DisplaySelectionItem> DisplayItems
    {
        get { lock (_gate) return _displayItems.ToArray(); }
    }

    public IReadOnlyList<ActiveDisplayOutput> ActiveOutputs
    {
        get { lock (_gate) return _activeOutputs.ToArray(); }
    }

    public StudioPlacementResult CurrentStudioPlacement
    {
        get { lock (_gate) return _currentStudioPlacement; }
    }

    public void ShowPresentation() => SetShowActive(true);

    public void HidePresentation() => SetShowActive(false);

    public void SetShowActive(bool active)
    {
        bool changed = false;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_isShowActive != active)
            {
                _isShowActive = active;
                if (!active)
                {
                    // Exiting/hiding the show always exits immersive fullscreen so a subsequent Show starts cleanly.
                    _explicitImmersiveStableIds.Clear();
                }

                RebuildDerivedStateLocked();
                changed = true;
            }
        }

        if (changed)
        {
            RoutingChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ConfirmScreenSelection()
    {
        bool changed = false;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_settings.HasCompletedMultiDisplaySelection || _shouldPromptForScreenSelection)
            {
                _settings.HasCompletedMultiDisplaySelection = true;
                EnsureAllActiveDisplaysRecordedLocked();
                _settingsStore.Save(_settings);
                RebuildDerivedStateLocked();
                changed = true;
            }
        }

        if (changed)
        {
            RoutingChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void SetLyricsEnabled(string stableId, bool enabled) =>
        UpdateDisplayRouting(stableId, lyricsEnabled: enabled, edgeLightEnabled: null);

    public void SetEdgeLightEnabled(string stableId, bool enabled) =>
        UpdateDisplayRouting(stableId, lyricsEnabled: null, edgeLightEnabled: enabled);

    public void SetDisplayRouting(string stableId, bool lyricsEnabled, bool edgeLightEnabled) =>
        UpdateDisplayRouting(stableId, lyricsEnabled, edgeLightEnabled);

    /// <summary>
    /// Sets the presentation surface mode for a specific active display.
    /// <see cref="PresentationSurfaceMode.ImmersiveFullscreen"/> is only entered via this explicit call on a connected display.
    /// </summary>
    public bool SetSurfaceMode(string stableId, PresentationSurfaceMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stableId);

        bool changed = false;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            DisplayMonitorInfo? connected = _activeDisplays.FirstOrDefault(
                d => string.Equals(d.StableId, stableId.Trim(), StringComparison.OrdinalIgnoreCase));

            if (connected is null)
            {
                return false;
            }

            if (mode == PresentationSurfaceMode.ImmersiveFullscreen)
            {
                changed = _explicitImmersiveStableIds.Add(connected.StableId);
            }
            else
            {
                changed = _explicitImmersiveStableIds.Remove(connected.StableId);
            }

            if (changed)
            {
                RebuildDerivedStateLocked();
            }
        }

        if (changed)
        {
            RoutingChanged?.Invoke(this, EventArgs.Empty);
        }

        return true;
    }

    public void ExitAllImmersiveFullscreen()
    {
        bool changed = false;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_explicitImmersiveStableIds.Count > 0)
            {
                _explicitImmersiveStableIds.Clear();
                RebuildDerivedStateLocked();
                changed = true;
            }
        }

        if (changed)
        {
            RoutingChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool RequestIdentifyDisplay(string stableId, TimeSpan? duration = null)
    {
        if (string.IsNullOrWhiteSpace(stableId))
        {
            return false;
        }

        DisplayMonitorInfo? matchedMonitor = null;
        int displayNumber = 0;

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            for (int i = 0; i < _activeDisplays.Count; i++)
            {
                if (string.Equals(_activeDisplays[i].StableId, stableId.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    matchedMonitor = _activeDisplays[i];
                    displayNumber = i + 1;
                    break;
                }
            }
        }

        if (matchedMonitor is null)
        {
            return false;
        }

        TimeSpan effectiveDuration = duration is { TotalMilliseconds: > 100 } d ? d : DefaultIdentifyDuration;
        IdentifyDisplayRequested?.Invoke(
            this,
            new IdentifyDisplayRequestedEventArgs(matchedMonitor, displayNumber, effectiveDuration));

        return true;
    }

    public StudioPlacementResult UpdateStudioWindowBounds(ScreenRectDip windowBoundsDip, bool isMaximized = false)
    {
        StudioPlacementResult placement;
        bool placementChanged;

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            StudioPlacementResult previous = _currentStudioPlacement;
            placement = StudioWindowPlacementPolicy.EnsureVisibleOnActiveTopology(
                windowBoundsDip,
                _activeDisplays,
                isMaximized);

            _currentStudioPlacement = placement;
            _settings.StudioPlacement = new SavedStudioPlacement(
                LeftDip: placement.BoundsDip.X,
                TopDip: placement.BoundsDip.Y,
                WidthDip: placement.BoundsDip.Width,
                HeightDip: placement.BoundsDip.Height,
                IsMaximized: placement.IsMaximized,
                LastMonitorStableId: placement.TargetMonitorStableId);

            _settingsStore.Save(_settings);
            placementChanged = placement != previous;
        }

        if (placementChanged)
        {
            StudioPlacementChanged?.Invoke(this, placement);
        }

        return placement;
    }

    /// <summary>
    /// Re-queries the active display topology (invoked automatically on <see cref="IDisplayTopologyProvider.TopologyChanged"/>
    /// or manually from <c>WM_DISPLAYCHANGE</c>), rescuing offscreen Studio bounds and transitioning
    /// live presentation outputs seamlessly.
    /// </summary>
    public void RefreshTopology()
    {
        StudioPlacementResult? updatedStudio = null;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            StudioPlacementResult previousPlacement = _currentStudioPlacement;
            _activeDisplays = QueryDeduplicatedDisplays();

            // Reset temporary manual fallback-suppression flags whenever physical topology changes.
            _suppressLyricsFallbackOnCurrentSingleTopology = false;
            _suppressEdgeLightFallbackOnCurrentSingleTopology = false;

            // Drop explicit immersive flags for any display that disconnected, or if a display suddenly became primary.
            var connectedIds = new HashSet<string>(_activeDisplays.Select(static d => d.StableId), StringComparer.OrdinalIgnoreCase);
            _explicitImmersiveStableIds.RemoveWhere(id => !connectedIds.Contains(id));

            _currentStudioPlacement = StudioWindowPlacementPolicy.EnsureVisibleOnActiveTopology(
                previousPlacement.BoundsDip,
                _activeDisplays,
                previousPlacement.IsMaximized);

            if (_currentStudioPlacement != previousPlacement)
            {
                updatedStudio = _currentStudioPlacement;
            }

            ReconcileTopologyLocked(isInitialLoad: false, persistIfMutated: true);
        }

        if (updatedStudio is not null)
        {
            StudioPlacementChanged?.Invoke(this, updatedStudio);
        }

        RoutingChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Samples the single shared <see cref="MediaClock"/> exactly once and builds synchronized
    /// <see cref="SynchronizedDisplayFrame"/> states for every currently active display output.
    /// </summary>
    public IReadOnlyList<SynchronizedDisplayFrame> SampleSynchronizedFrames(
        LyricDocument document,
        PalettePreset? paletteOverride = null,
        bool reducedMotion = false,
        uint deterministicSeed = 1u,
        float audioEnvelope = 0f,
        float audioTransient = 0f)
    {
        ArgumentNullException.ThrowIfNull(document);

        ActiveDisplayOutput[] outputs;
        PalettePreset palette;
        float textScale;
        string fontFamily;

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_isShowActive || _activeOutputs.Count == 0)
            {
                return [];
            }

            outputs = _activeOutputs.ToArray();
            palette = paletteOverride ?? PalettePreset.FromNameOrDefault(_settings.PalettePresetName, _settings.SelectedStyle);
            textScale = _settings.TextSizeScale;
            fontFamily = _settings.FontFamilyName;
        }

        MediaClockSnapshot clock = SharedClock.Sample();
        var frames = new SynchronizedDisplayFrame[outputs.Length];

        for (int i = 0; i < outputs.Length; i++)
        {
            ActiveDisplayOutput output = outputs[i];
            PalettePreset outputPalette = output.RenderEdgeLight
                ? palette
                : palette with { EnableEdgeLight = false, EdgePrimary = RgbaColor.Transparent, EdgeSecondary = RgbaColor.Transparent };

            var sceneState = new SceneFrameState(
                Document: document,
                TimeSeconds: clock.EffectiveLyricTimeSeconds,
                IsPaused: clock.IsPaused,
                WidthDip: (float)output.Monitor.BoundsDip.Width,
                HeightDip: (float)output.Monitor.BoundsDip.Height,
                DpiScale: (float)output.Monitor.DpiScale,
                TextSizeScale: textScale,
                FontFamilyName: fontFamily,
                Palette: outputPalette,
                ReducedMotion: reducedMotion,
                DeterministicSeed: deterministicSeed,
                AudioEnvelope: audioEnvelope,
                AudioTransient: audioTransient);

            frames[i] = new SynchronizedDisplayFrame(output, clock, sceneState);
        }

        return frames;
    }

    public AfterlightUserSettings GetSettingsSnapshot()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return new AfterlightUserSettings
            {
                SchemaVersion = _settings.SchemaVersion,
                SelectedStyle = _settings.SelectedStyle,
                PinnedStyles = [.. _settings.PinnedStyles],
                PalettePresetName = _settings.PalettePresetName,
                TextSizeScale = _settings.TextSizeScale,
                TextGlowIntensity = _settings.TextGlowIntensity,
                FontFamilyName = _settings.FontFamilyName,
                KeepScreenAwakeWhilePlaying = _settings.KeepScreenAwakeWhilePlaying,
                ReducedMotionOverride = _settings.ReducedMotionOverride,
                PinnedMediaSourceAppId = _settings.PinnedMediaSourceAppId,
                HasCompletedMultiDisplaySelection = _settings.HasCompletedMultiDisplaySelection,
                StudioPlacement = _settings.StudioPlacement,
                DisplayRoutings = new Dictionary<string, SavedDisplayRouting>(_settings.DisplayRoutings, StringComparer.OrdinalIgnoreCase),
                TrackLyricFileBindings = new Dictionary<string, string>(_settings.TrackLyricFileBindings, StringComparer.OrdinalIgnoreCase),
                ChosenLyricCandidateIds = new Dictionary<string, string>(_settings.ChosenLyricCandidateIds, StringComparer.OrdinalIgnoreCase)
            };
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _topologyProvider.TopologyChanged -= OnProviderTopologyChanged;
        }
    }

    private void OnProviderTopologyChanged(object? sender, EventArgs e) => RefreshTopology();

    private void UpdateDisplayRouting(string stableId, bool? lyricsEnabled, bool? edgeLightEnabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stableId);
        string key = stableId.Trim();

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            DisplayMonitorInfo? activeMonitor = _activeDisplays.FirstOrDefault(
                d => string.Equals(d.StableId, key, StringComparison.OrdinalIgnoreCase));

            _settings.DisplayRoutings.TryGetValue(key, out SavedDisplayRouting? existing);
            string resolvedId = activeMonitor?.StableId ?? existing?.StableId ?? key;
            string friendlyName = activeMonitor?.FriendlyName ?? existing?.LastKnownFriendlyName ?? "Display";
            bool isBuiltIn = activeMonitor?.IsBuiltIn ?? existing?.IsBuiltIn ?? false;

            bool newLyrics = lyricsEnabled ?? existing?.LyricsEnabled ?? false;
            bool newEdgeLight = edgeLightEnabled ?? existing?.EdgeLightEnabled ?? false;

            // If user explicitly disables a fallback role while on a single fallback screen, honor it immediately
            // without corrupting disconnected monitors' saved StableId entries.
            if (_activeDisplays.Count == 1 && activeMonitor is not null)
            {
                if (lyricsEnabled == false)
                {
                    _suppressLyricsFallbackOnCurrentSingleTopology = true;
                }
                else if (lyricsEnabled == true)
                {
                    _suppressLyricsFallbackOnCurrentSingleTopology = false;
                }

                if (edgeLightEnabled == false)
                {
                    _suppressEdgeLightFallbackOnCurrentSingleTopology = true;
                }
                else if (edgeLightEnabled == true)
                {
                    _suppressEdgeLightFallbackOnCurrentSingleTopology = false;
                }
            }

            _settings.DisplayRoutings[resolvedId] = new SavedDisplayRouting(
                StableId: resolvedId,
                LastKnownFriendlyName: friendlyName,
                IsBuiltIn: isBuiltIn,
                LyricsEnabled: newLyrics,
                EdgeLightEnabled: newEdgeLight);

            if (_activeDisplays.Count > 1)
            {
                _settings.HasCompletedMultiDisplaySelection = true;
                EnsureAllActiveDisplaysRecordedLocked();
            }

            if (!newLyrics)
            {
                _explicitImmersiveStableIds.Remove(resolvedId);
            }

            _settingsStore.Save(_settings);
            RebuildDerivedStateLocked();
        }

        RoutingChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ReconcileTopologyLocked(bool isInitialLoad, bool persistIfMutated)
    {
        bool settingsMutated = false;

        // Refresh FriendlyName / IsBuiltIn metadata for any already-saved display that is currently connected.
        for (int i = 0; i < _activeDisplays.Count; i++)
        {
            DisplayMonitorInfo monitor = _activeDisplays[i];
            if (_settings.DisplayRoutings.TryGetValue(monitor.StableId, out SavedDisplayRouting? saved))
            {
                if (!string.Equals(saved.LastKnownFriendlyName, monitor.FriendlyName, StringComparison.Ordinal) ||
                    saved.IsBuiltIn != monitor.IsBuiltIn)
                {
                    _settings.DisplayRoutings[monitor.StableId] = saved with
                    {
                        LastKnownFriendlyName = monitor.FriendlyName,
                        IsBuiltIn = monitor.IsBuiltIn
                    };
                    settingsMutated = true;
                }
            }
        }

        // Effortless 1-screen first launch: when Windows reports 1 active display and no prior multi-display
        // routing exists at all, auto-target that single display for BOTH Lyrics and EdgeLight!
        if (_activeDisplays.Count == 1 && _settings.DisplayRoutings.Count == 0)
        {
            DisplayMonitorInfo single = _activeDisplays[0];
            _settings.DisplayRoutings[single.StableId] = new SavedDisplayRouting(
                StableId: single.StableId,
                LastKnownFriendlyName: single.FriendlyName,
                IsBuiltIn: single.IsBuiltIn,
                LyricsEnabled: true,
                EdgeLightEnabled: true);
            settingsMutated = true;
        }

        if (isInitialLoad && _settings.StudioPlacement is null && _activeDisplays.Count > 0)
        {
            _settings.StudioPlacement = new SavedStudioPlacement(
                LeftDip: _currentStudioPlacement.BoundsDip.X,
                TopDip: _currentStudioPlacement.BoundsDip.Y,
                WidthDip: _currentStudioPlacement.BoundsDip.Width,
                HeightDip: _currentStudioPlacement.BoundsDip.Height,
                IsMaximized: _currentStudioPlacement.IsMaximized,
                LastMonitorStableId: _currentStudioPlacement.TargetMonitorStableId);
            settingsMutated = true;
        }

        if (persistIfMutated && settingsMutated)
        {
            _settingsStore.Save(_settings);
        }

        RebuildDerivedStateLocked();
    }

    private void EnsureAllActiveDisplaysRecordedLocked()
    {
        for (int i = 0; i < _activeDisplays.Count; i++)
        {
            DisplayMonitorInfo monitor = _activeDisplays[i];
            if (!_settings.DisplayRoutings.ContainsKey(monitor.StableId))
            {
                _settings.DisplayRoutings[monitor.StableId] = new SavedDisplayRouting(
                    StableId: monitor.StableId,
                    LastKnownFriendlyName: monitor.FriendlyName,
                    IsBuiltIn: monitor.IsBuiltIn,
                    LyricsEnabled: false,
                    EdgeLightEnabled: false);
            }
        }
    }

    private void RebuildDerivedStateLocked()
    {
        if (_activeDisplays.Count == 0)
        {
            _shouldPromptForScreenSelection = false;
            _displayItems = [];
            _activeOutputs = [];
            return;
        }

        var connectedIds = new HashSet<string>(_activeDisplays.Select(static d => d.StableId), StringComparer.OrdinalIgnoreCase);
        bool anyConnectedInSaved = _activeDisplays.Any(d => _settings.DisplayRoutings.ContainsKey(d.StableId));

        if (_activeDisplays.Count == 1)
        {
            // Never prompt for screen selection when only 1 display is active!
            _shouldPromptForScreenSelection = false;
        }
        else
        {
            _shouldPromptForScreenSelection = !_settings.HasCompletedMultiDisplaySelection && !anyConnectedInSaved;
        }

        bool anyConnectedHasLyrics = _activeDisplays.Any(
            d => _settings.DisplayRoutings.TryGetValue(d.StableId, out SavedDisplayRouting? r) && r.LyricsEnabled);

        bool anyConnectedHasEdgeLight = _activeDisplays.Any(
            d => _settings.DisplayRoutings.TryGetValue(d.StableId, out SavedDisplayRouting? r) && r.EdgeLightEnabled);

        bool anyDisconnectedHadLyrics = _settings.DisplayRoutings.Values.Any(
            r => !connectedIds.Contains(r.StableId) && r.LyricsEnabled);

        bool anyDisconnectedHadEdgeLight = _settings.DisplayRoutings.Values.Any(
            r => !connectedIds.Contains(r.StableId) && r.EdgeLightEnabled);

        // If on a multi-display clean first launch before user picks, pre-target a sensible non-primary external
        // (or primary if none) so clicking Show immediately works as a ClickThroughOverlay even before customizing.
        string? unconfiguredDefaultTargetId = null;
        if (_settings.DisplayRoutings.Count == 0 && _activeDisplays.Count > 1)
        {
            DisplayMonitorInfo suggested = _activeDisplays.FirstOrDefault(static d => !d.IsPrimary && !d.IsBuiltIn)
                ?? _activeDisplays.FirstOrDefault(static d => !d.IsPrimary)
                ?? _activeDisplays[0];
            unconfiguredDefaultTargetId = suggested.StableId;
        }

        DisplayMonitorInfo fallbackMonitor = SelectFallbackMonitor(_activeDisplays);
        bool needLyricsFallback = !anyConnectedHasLyrics &&
                                  anyDisconnectedHadLyrics &&
                                  !_suppressLyricsFallbackOnCurrentSingleTopology;

        bool needEdgeLightFallback = !anyConnectedHasEdgeLight &&
                                     anyDisconnectedHadEdgeLight &&
                                     !_suppressEdgeLightFallbackOnCurrentSingleTopology;

        var items = new List<DisplaySelectionItem>(_activeDisplays.Count);
        var outputs = new List<ActiveDisplayOutput>(_activeDisplays.Count);

        for (int i = 0; i < _activeDisplays.Count; i++)
        {
            DisplayMonitorInfo monitor = _activeDisplays[i];
            bool hasSaved = _settings.DisplayRoutings.TryGetValue(monitor.StableId, out SavedDisplayRouting? saved);

            bool savedLyrics = hasSaved
                ? saved!.LyricsEnabled
                : string.Equals(monitor.StableId, unconfiguredDefaultTargetId, StringComparison.OrdinalIgnoreCase);

            bool savedEdgeLight = hasSaved
                ? saved!.EdgeLightEnabled
                : string.Equals(monitor.StableId, unconfiguredDefaultTargetId, StringComparison.OrdinalIgnoreCase);

            bool isFallbackTarget = string.Equals(monitor.StableId, fallbackMonitor.StableId, StringComparison.OrdinalIgnoreCase);
            bool lyricsFallbackHere = isFallbackTarget && needLyricsFallback;
            bool edgeFallbackHere = isFallbackTarget && needEdgeLightFallback;

            bool effectiveLyrics = savedLyrics || lyricsFallbackHere;
            bool effectiveEdgeLight = savedEdgeLight || edgeFallbackHere;
            bool isTemporaryFallback = lyricsFallbackHere || edgeFallbackHere;

            // Surface mode rule:
            // - Temporary fallback MUST ALWAYS use ClickThroughOverlay (NEVER ImmersiveFullscreen!).
            // - Light-only (effectiveLyrics == false) MUST ALWAYS use ClickThroughOverlay.
            // - Otherwise use ImmersiveFullscreen ONLY if explicitly activated on this StableId.
            PresentationSurfaceMode surfaceMode =
                !isTemporaryFallback &&
                effectiveLyrics &&
                _explicitImmersiveStableIds.Contains(monitor.StableId)
                    ? PresentationSurfaceMode.ImmersiveFullscreen
                    : PresentationSurfaceMode.ClickThroughOverlay;

            items.Add(new DisplaySelectionItem(
                DisplayNumber: i + 1,
                StableId: monitor.StableId,
                DeviceName: monitor.DeviceName,
                FriendlyName: monitor.FriendlyName,
                IsBuiltIn: monitor.IsBuiltIn,
                IsPrimary: monitor.IsPrimary,
                RefreshRateHz: monitor.RefreshRateHz,
                DpiScale: monitor.DpiScale,
                BoundsPx: monitor.BoundsPx,
                BoundsDip: monitor.BoundsDip,
                WorkAreaDip: monitor.WorkAreaDip,
                LyricsEnabled: effectiveLyrics,
                EdgeLightEnabled: effectiveEdgeLight,
                SavedLyricsEnabled: savedLyrics,
                SavedEdgeLightEnabled: savedEdgeLight,
                IsTemporaryFallback: isTemporaryFallback,
                EffectiveSurfaceMode: surfaceMode));

            if (_isShowActive && (effectiveLyrics || effectiveEdgeLight))
            {
                outputs.Add(new ActiveDisplayOutput(
                    StableId: monitor.StableId,
                    DeviceName: monitor.DeviceName,
                    FriendlyName: monitor.FriendlyName,
                    Monitor: monitor,
                    RenderLyrics: effectiveLyrics,
                    RenderEdgeLight: effectiveEdgeLight,
                    SurfaceMode: surfaceMode,
                    IsTemporaryFallback: isTemporaryFallback,
                    IsLyricsFallback: lyricsFallbackHere,
                    IsEdgeLightFallback: edgeFallbackHere));
            }
        }

        _displayItems = items;
        _activeOutputs = outputs;
    }

    private List<DisplayMonitorInfo> QueryDeduplicatedDisplays()
    {
        IReadOnlyList<DisplayMonitorInfo> raw = _topologyProvider.GetActiveDisplays() ?? [];
        var deduplicated = new List<DisplayMonitorInfo>(raw.Count);
        var seenStableIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < raw.Count; i++)
        {
            DisplayMonitorInfo item = raw[i];
            if (item is not null && !string.IsNullOrWhiteSpace(item.StableId) && seenStableIds.Add(item.StableId))
            {
                deduplicated.Add(item);
            }
        }

        return deduplicated;
    }

    private static DisplayMonitorInfo SelectFallbackMonitor(List<DisplayMonitorInfo> connected)
    {
        // Prefer built-in laptop panel first (avoids intruding on a 240 Hz desktop monitor if 3->2),
        // otherwise primary display, otherwise first connected display.
        return connected.FirstOrDefault(static d => d.IsBuiltIn)
            ?? connected.FirstOrDefault(static d => d.IsPrimary)
            ?? connected[0];
    }
}
