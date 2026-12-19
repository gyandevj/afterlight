using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Display;
using Afterlight.Media;
using Afterlight.Rendering.Lighting;
using Afterlight.Studio.Models;

namespace Afterlight.Studio.ViewModels;

public sealed partial class StudioViewModel
{
    private static readonly JsonSerializerOptions LooksJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new StyleIdMigrationJsonConverter(), new JsonStringEnumConverter() }
    };

    private InspectorTab _activeInspectorTab = InspectorTab.Style;
    private bool _masterLightEnabled = true;
    private PerimeterLightPreset _lightPreset = PerimeterLightPreset.Album;
    private PerimeterLightMode _lightMode = PerimeterLightMode.Orbit;
    private bool _enableRotation = true;
    private float _secondsPerRevolution = 12.0f;
    private int _rotationDirection = 1;
    private int _lobes = 4;
    private float _primaryMixRatio = 0.60f;
    private float _lightIntensity = 1.0f;
    private float _dropEmphasis = 1.0f;
    private int _dropTimingOffsetMs;
    private float _buildResponse = 1.0f;
    private bool _reduceFlashing;

    // U4 Type / Color / Screens controls
    private float _heroScale = 1.0f;
    private float _weightContrast = 1.0f;
    private float _matchAlbumAmount = 1.0f;
    private StagePositionPreset _stagePosition = StagePositionPreset.Center;
    private int _stageMarginPx = 32;

    // U4 Contextual Style Options
    private string _branchesThemeName = "Auto";
    private string _visualIconStyleName = "Fluent 3D";
    private float _visualDensity = 1.0f;
    private bool _visualFamilyFriendly = true;
    private string _codestyleVariety = "All 10 languages";
    private float _constellationStarDensity = 1.0f;
    private float _constellationLineBrightness = 1.0f;
    private bool _nativeShowReactions = true;
    private bool _nativeShowRichCards = true;
    private string _nativeCardFrequency = "Balanced";
    private string _mixedTransitionStyle = "Adaptive (Morph + Depth)";
    private bool _mixedAllowThrillerOnDrops = true;

    private int _roundRobinTileIndex;

    public ObservableCollection<SavedLookPreset> SavedLooks { get; } = [];

    private void InitializeStage5AState(AfterlightUserSettings saved)
    {
        SavedLooks.Clear();
        if (saved.SavedLooks.Count > 0)
        {
            foreach (SavedLookPreset lk in saved.SavedLooks)
            {
                SavedLooks.Add(lk);
            }
        }
        else
        {
            // Seed 3 curated starter Looks so Looks tab is immediately useful (zero empty placeholders!)
            SavedLooks.Add(new SavedLookPreset(
                "preset-midnight-constellation",
                "Midnight Starlight",
                StyleId.Constellation,
                TextSizeScale: 1.0f,
                HeroScale: 1.08f,
                FontFamilyName: "Inter",
                PalettePresetName: "MidnightEmber",
                LightPreset: "Album",
                LightMode: "Orbit",
                EnableRotation: true,
                SecondsPerRevolution: 12f,
                RotationDirection: 1,
                Lobes: 4,
                DropEmphasis: 1.15f,
                BuildResponse: 1.0f));
            SavedLooks.Add(new SavedLookPreset(
                "preset-noir-drop",
                "Noir Tactical Drop",
                StyleId.ActionCrimeThriller,
                TextSizeScale: 1.05f,
                HeroScale: 1.15f,
                FontFamilyName: "Inter",
                PalettePresetName: "MidnightEmber",
                LightPreset: "Ember",
                LightMode: "Cinematic",
                EnableRotation: true,
                SecondsPerRevolution: 8f,
                RotationDirection: 1,
                Lobes: 3,
                DropEmphasis: 1.65f,
                BuildResponse: 1.35f));
            SavedLooks.Add(new SavedLookPreset(
                "preset-adaptive-show",
                "Adaptive Showcase",
                StyleId.Mixed,
                TextSizeScale: 1.0f,
                HeroScale: 1.0f,
                FontFamilyName: "Inter",
                PalettePresetName: "VioletThread",
                LightPreset: "Aurora",
                LightMode: "Orbit",
                EnableRotation: true,
                SecondsPerRevolution: 14f,
                RotationDirection: -1,
                Lobes: 4,
                DropEmphasis: 1.30f,
                BuildResponse: 1.10f));
        }
    }

    public InspectorTab ActiveInspectorTab
    {
        get => _activeInspectorTab;
        set
        {
            if (_activeInspectorTab != value)
            {
                _activeInspectorTab = value;
                Notify();
            }
        }
    }

    public bool MasterLightEnabled
    {
        get => _masterLightEnabled;
        set { if (_masterLightEnabled != value) { _masterLightEnabled = value; Notify(); RaiseLiveSettingsChanged(); } }
    }

    public PerimeterLightPreset LightPreset
    {
        get => _lightPreset;
        set { if (_lightPreset != value) { _lightPreset = value; Notify(); RaiseLiveSettingsChanged(); } }
    }

    public PerimeterLightMode LightMode
    {
        get => _lightMode;
        set { if (_lightMode != value) { _lightMode = value; Notify(); RaiseLiveSettingsChanged(); } }
    }

    public bool EnableRotation
    {
        get => _enableRotation;
        set { if (_enableRotation != value) { _enableRotation = value; Notify(); RaiseLiveSettingsChanged(); } }
    }

    public float SecondsPerRevolution
    {
        get => _secondsPerRevolution;
        set
        {
            float c = Math.Clamp(value, 3f, 60f);
            if (MathF.Abs(_secondsPerRevolution - c) > 0.05f) { _secondsPerRevolution = c; Notify(); RaiseLiveSettingsChanged(); }
        }
    }

    public int RotationDirection
    {
        get => _rotationDirection;
        set
        {
            int d = value >= 0 ? 1 : -1;
            if (_rotationDirection != d) { _rotationDirection = d; Notify(); RaiseLiveSettingsChanged(); }
        }
    }

    public int Lobes
    {
        get => _lobes;
        set
        {
            int c = Math.Clamp(value, 1, 6);
            if (_lobes != c) { _lobes = c; Notify(); RaiseLiveSettingsChanged(); }
        }
    }

    public float PrimaryMixRatio
    {
        get => _primaryMixRatio;
        set
        {
            float c = Math.Clamp(value, 0.15f, 0.85f);
            if (MathF.Abs(_primaryMixRatio - c) > 0.005f) { _primaryMixRatio = c; Notify(); RaiseLiveSettingsChanged(); }
        }
    }

    public float LightIntensity
    {
        get => _lightIntensity;
        set
        {
            float c = Math.Clamp(value, 0.15f, 1.8f);
            if (MathF.Abs(_lightIntensity - c) > 0.01f) { _lightIntensity = c; Notify(); RaiseLiveSettingsChanged(); }
        }
    }

    public float DropEmphasis
    {
        get => _dropEmphasis;
        set
        {
            float c = Math.Clamp(value, 0f, 2.0f);
            if (MathF.Abs(_dropEmphasis - c) > 0.01f) { _dropEmphasis = c; Notify(); RaiseLiveSettingsChanged(); }
        }
    }

    public int DropTimingOffsetMs
    {
        get => _dropTimingOffsetMs;
        set
        {
            int c = Math.Clamp(value, -150, 150);
            if (_dropTimingOffsetMs != c) { _dropTimingOffsetMs = c; Notify(); RaiseLiveSettingsChanged(); }
        }
    }

    public float BuildResponse
    {
        get => _buildResponse;
        set
        {
            float c = Math.Clamp(value, 0f, 2.0f);
            if (MathF.Abs(_buildResponse - c) > 0.01f) { _buildResponse = c; Notify(); RaiseLiveSettingsChanged(); }
        }
    }

    public bool ReduceFlashing
    {
        get => _reduceFlashing;
        set
        {
            if (_reduceFlashing != value)
            {
                _reduceFlashing = value;
                PersistUserSettings();
                Notify();
                RaiseLiveSettingsChanged();
            }
        }
    }

    public float HeroScale
    {
        get => _heroScale;
        set { float c = Math.Clamp(value, 0.8f, 1.2f); if (MathF.Abs(_heroScale - c) > 0.005f) { _heroScale = c; Notify(); RaiseLiveSettingsChanged(); } }
    }

    public float WeightContrast
    {
        get => _weightContrast;
        set { float c = Math.Clamp(value, 0.6f, 1.4f); if (MathF.Abs(_weightContrast - c) > 0.01f) { _weightContrast = c; Notify(); RaiseLiveSettingsChanged(); } }
    }

    public float MatchAlbumAmount
    {
        get => _matchAlbumAmount;
        set
        {
            float c = Math.Clamp(value, 0f, 1f);
            if (MathF.Abs(_matchAlbumAmount - c) > 0.01f)
            {
                _matchAlbumAmount = c;
                _matchAlbumCover = c > 0.05f;
                Notify();
                Notify(nameof(MatchAlbumCover));
                RaiseLiveSettingsChanged();
            }
        }
    }

    public StagePositionPreset StagePosition
    {
        get => _stagePosition;
        set { if (_stagePosition != value) { _stagePosition = value; Notify(); RaiseLiveSettingsChanged(); } }
    }

    public int StageMarginPx
    {
        get => _stageMarginPx;
        set { int c = Math.Clamp(value, 0, 96); if (_stageMarginPx != c) { _stageMarginPx = c; Notify(); RaiseLiveSettingsChanged(); } }
    }

    public string BranchesThemeName { get => _branchesThemeName; set { if (_branchesThemeName != value) { _branchesThemeName = value; Notify(); RaiseLiveSettingsChanged(); } } }
    public string VisualIconStyleName { get => _visualIconStyleName; set { if (_visualIconStyleName != value) { _visualIconStyleName = value; Notify(); RaiseLiveSettingsChanged(); } } }
    public float VisualDensity { get => _visualDensity; set { float c = Math.Clamp(value, 0.5f, 1.5f); if (MathF.Abs(_visualDensity - c) > 0.01f) { _visualDensity = c; Notify(); RaiseLiveSettingsChanged(); } } }
    public bool VisualFamilyFriendly { get => _visualFamilyFriendly; set { if (_visualFamilyFriendly != value) { _visualFamilyFriendly = value; Notify(); RaiseLiveSettingsChanged(); } } }
    public string CodestyleVariety { get => _codestyleVariety; set { if (_codestyleVariety != value) { _codestyleVariety = value; Notify(); RaiseLiveSettingsChanged(); } } }
    public float ConstellationStarDensity { get => _constellationStarDensity; set { float c = Math.Clamp(value, 0.5f, 1.5f); if (MathF.Abs(_constellationStarDensity - c) > 0.01f) { _constellationStarDensity = c; Notify(); RaiseLiveSettingsChanged(); } } }
    public float ConstellationLineBrightness { get => _constellationLineBrightness; set { float c = Math.Clamp(value, 0.4f, 1.6f); if (MathF.Abs(_constellationLineBrightness - c) > 0.01f) { _constellationLineBrightness = c; Notify(); RaiseLiveSettingsChanged(); } } }
    public bool NativeShowReactions { get => _nativeShowReactions; set { if (_nativeShowReactions != value) { _nativeShowReactions = value; Notify(); RaiseLiveSettingsChanged(); } } }
    public bool NativeShowRichCards { get => _nativeShowRichCards; set { if (_nativeShowRichCards != value) { _nativeShowRichCards = value; Notify(); RaiseLiveSettingsChanged(); } } }
    public string NativeCardFrequency { get => _nativeCardFrequency; set { if (_nativeCardFrequency != value) { _nativeCardFrequency = value; Notify(); RaiseLiveSettingsChanged(); } } }
    public string MixedTransitionStyle { get => _mixedTransitionStyle; set { if (_mixedTransitionStyle != value) { _mixedTransitionStyle = value; Notify(); RaiseLiveSettingsChanged(); } } }
    public bool MixedAllowThrillerOnDrops { get => _mixedAllowThrillerOnDrops; set { if (_mixedAllowThrillerOnDrops != value) { _mixedAllowThrillerOnDrops = value; Notify(); RaiseLiveSettingsChanged(); } } }

    public string DockingTopologySummary
    {
        get
        {
            int count = DisplayRows.Count;
            int active = DisplayRows.Count(static d => d.LyricsEnabled || d.EdgeLightEnabled);
            return count <= 1
                ? "Single display · Auto-routed (1 → 3 ready)"
                : $"{count} displays connected · {active} routed · Docking auto-restore active";
        }
    }

    public ScenePalette EvaluateLiveScenePalette(double nowSeconds)
    {
        PalettePreset effective = EvaluateEffectivePalette(nowSeconds);
        uint seed = SeedHelper.ComputeSongSeed(GetPreviewDocument().TrackId, DemoFixture.DefaultDeterministicSeed);
        return OklchColorEngine.FromPreset(effective, _previewedStyle, 0, seed);
    }

    public (float Bass, float Mid, float High, float Rms, bool IsDrop, float DropIntensity) SampleFullAudioMetrics(double timeSeconds, bool isPaused)
    {
        if (isPaused)
        {
            return (0f, 0f, 0f, 0f, false, 0f);
        }

        if (_enableAudioLoopback && _loopbackAnalyzer.State == LoopbackAnalyzerState.RunningActiveOutput)
        {
            AudioLoopbackSample s = _loopbackAnalyzer.Sample();
            float bass = Math.Clamp(s.AmplitudeEnvelope * 1.15f + s.TransientStrength * 0.45f, 0f, 1f);
            float mid = Math.Clamp(s.AmplitudeEnvelope, 0f, 1f);
            float high = Math.Clamp(s.AmplitudeEnvelope * 0.72f + s.TransientStrength * 0.55f, 0f, 1f);
            return (bass, mid, high, s.AmplitudeEnvelope, s.TransientStrength >= 0.62f, s.TransientStrength);
        }

        AudioFrameMetrics m = DemoFixtureV2.EvaluateAudioMetrics(timeSeconds % DemoFixtureV2.DurationSeconds);
        return (m.Bass, m.Mid, m.High, m.Rms, m.IsDropActive, m.DropIntensity);
    }

    public void SeekToSeconds(double seconds)
    {
        double dur = Math.Max(1.0, GetPreviewDocument().DurationSeconds);
        _displayRouting.SharedClock.Seek(Math.Clamp(seconds, 0.0, dur));
        RaiseLiveSettingsChanged();
    }

    public SavedLookPreset SaveCurrentLook(string? requestedName = null)
    {
        string cleanName = string.IsNullOrWhiteSpace(requestedName)
            ? $"{PreviewTitle} Look {SavedLooks.Count + 1}"
            : requestedName.Trim();

        SavedLookPreset created = new(
            Id: $"look-{Guid.NewGuid():N}"[..16],
            Name: cleanName,
            Style: _previewedStyle,
            TextSizeScale: _textSizeScale,
            HeroScale: _heroScale,
            FontFamilyName: _selectedFontSlot.ReferenceName,
            PalettePresetName: _selectedBasePreset.Name,
            LightPreset: _lightPreset.ToString(),
            LightMode: _lightMode.ToString(),
            EnableRotation: _enableRotation,
            SecondsPerRevolution: _secondsPerRevolution,
            RotationDirection: _rotationDirection,
            Lobes: _lobes,
            DropEmphasis: _dropEmphasis,
            BuildResponse: _buildResponse,
            ReduceFlashing: _reduceFlashing);

        SavedLooks.Insert(0, created);
        PersistUserSettings();
        Notify(nameof(SavedLooks));
        return created;
    }

    public void ApplyLook(SavedLookPreset look)
    {
        ArgumentNullException.ThrowIfNull(look);
        ApplyStyleLive(look.Style);
        TextSizeScale = look.TextSizeScale;
        HeroScale = look.HeroScale;
        SelectedFontSlot = StudioTypographyCatalog.MatchSlotOrDefault(look.FontFamilyName);
        ApplyNamedPreset(PalettePreset.FromNameOrDefault(look.PalettePresetName, look.Style));
        if (Enum.TryParse<PerimeterLightPreset>(look.LightPreset, true, out PerimeterLightPreset lp)) LightPreset = lp;
        if (Enum.TryParse<PerimeterLightMode>(look.LightMode, true, out PerimeterLightMode lm)) LightMode = lm;
        EnableRotation = look.EnableRotation;
        SecondsPerRevolution = look.SecondsPerRevolution;
        RotationDirection = look.RotationDirection;
        Lobes = look.Lobes;
        DropEmphasis = look.DropEmphasis;
        BuildResponse = look.BuildResponse;
        ReduceFlashing = look.ReduceFlashing;
    }

    public bool RenameLook(string id, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return false;
        for (int i = 0; i < SavedLooks.Count; i++)
        {
            if (string.Equals(SavedLooks[i].Id, id, StringComparison.Ordinal))
            {
                SavedLooks[i] = SavedLooks[i] with { Name = newName.Trim() };
                PersistUserSettings();
                Notify(nameof(SavedLooks));
                return true;
            }
        }
        return false;
    }

    public bool DeleteLook(string id)
    {
        for (int i = 0; i < SavedLooks.Count; i++)
        {
            if (string.Equals(SavedLooks[i].Id, id, StringComparison.Ordinal))
            {
                SavedLooks.RemoveAt(i);
                PersistUserSettings();
                Notify(nameof(SavedLooks));
                return true;
            }
        }
        return false;
    }

    public string ExportLooksJson() => JsonSerializer.Serialize(SavedLooks, LooksJsonOptions);

    public int ImportLooksJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return 0;
        List<SavedLookPreset>? imported = JsonSerializer.Deserialize<List<SavedLookPreset>>(json, LooksJsonOptions);
        if (imported is null || imported.Count == 0) return 0;

        int added = 0;
        foreach (SavedLookPreset item in imported)
        {
            if (string.IsNullOrWhiteSpace(item.Name)) continue;
            StyleId safeStyle = Enum.IsDefined(item.Style) ? item.Style : StyleId.NativeDesign;
            string safeId = string.IsNullOrWhiteSpace(item.Id) ? $"look-{Guid.NewGuid():N}"[..16] : item.Id;
            if (SavedLooks.Any(l => string.Equals(l.Id, safeId, StringComparison.Ordinal)))
            {
                safeId = $"look-{Guid.NewGuid():N}"[..16];
            }
            SavedLooks.Add(item with { Id = safeId, Style = safeStyle });
            added++;
        }

        if (added > 0)
        {
            PersistUserSettings();
            Notify(nameof(SavedLooks));
        }
        return added;
    }

    /// <summary>
    /// U8 Round-robin 12 fps StyleCard preview budget: updates exactly ONE visible card per tick
    /// using the single shared Direct2DPreviewRenderer, pausing off-screen cards.
    /// </summary>
    public StyleId? UpdateNextRoundRobinStyleCardThumbnail(double timeSeconds, IReadOnlySet<StyleId>? visibleStyles = null)
    {
        if (StyleTiles.Count == 0) return null;

        for (int attempt = 0; attempt < StyleTiles.Count; attempt++)
        {
            int idx = (_roundRobinTileIndex++) % StyleTiles.Count;
            StyleTileViewModel tile = StyleTiles[idx];
            if (visibleStyles is not null && visibleStyles.Count > 0 && !visibleStyles.Contains(tile.StyleId))
            {
                continue;
            }

            PalettePreset userPal = EvaluateEffectivePalette(timeSeconds);
            tile.Thumbnail = _previewRenderer.RenderGalleryThumbnail(
                tile.StyleId,
                _demoDocument,
                (tile.Metadata.ThumbnailSampleTimeSeconds + timeSeconds * 0.25) % DemoFixture.DemoDurationSeconds,
                widthPx: 256,
                heightPx: 160,
                fontFamilyName: _selectedFontSlot.ResolvedWindowsFamily,
                userPalette: userPal,
                freezeBitmap: false,
                textGlowIntensity: _textGlowIntensity,
                albumArtwork: _currentAlbumArtwork);
            return tile.StyleId;
        }

        return null;
    }
}
