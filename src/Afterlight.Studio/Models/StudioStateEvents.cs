using System.Windows.Input;
using Afterlight.Core;
using Afterlight.Rendering;
using Afterlight.Rendering.Lighting;

namespace Afterlight.Studio.Models;

public enum InspectorTab
{
    Style = 0,
    Type = 1,
    Color = 2,
    Light = 3,
    Screens = 4,
    Looks = 5
}

public enum StagePositionPreset
{
    Center,
    LowerThird,
    Left,
    Right
}

public enum StudioPopoverKind
{
    None,
    Size,
    Font,
    Screen,
    Aesthetics,
    Lighting,
    Spotify,
    AppleMusic,
    Sources,
    Overflow,
    About
}

/// <summary>
/// Immutable snapshot of all live personalization, lighting, power, and display-layer settings
/// published whenever the user adjusts controls in Studio or Tray so live outputs update immediately.
/// </summary>
public sealed record StudioLiveSettingsSnapshot(
    StyleId AppliedStyle,
    StyleId PreviewedStyle,
    PalettePreset EffectivePalette,
    PerimeterLightOptions LightOptions,
    StageLayerMode LayerMode,
    float TextSizeScale,
    string ResolvedFontFamily,
    string PersonalityLabel,
    bool MatchAlbumCover,
    bool OverrideAlbumColor,
    bool KeepScreenAwakeWhilePlaying,
    bool? ReducedMotionOverride,
    bool EffectiveReducedMotion,
    bool EnableIdleStage,
    int IdleStageTimeoutMinutes,
    bool UseExpandedMotionArtInIdleStage,
    bool BatteryMode30Fps,
    bool ShowStudioInTaskbar,
    bool ShowAlbumPlayerWindow,
    bool EnableAudioLoopback,
    bool ReduceFlashing = false,
    float TextGlowIntensity = 0f);

public sealed class RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null) : ICommand
{
    private readonly Action<object?> _execute = execute ?? throw new ArgumentNullException(nameof(execute));

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter) => _execute(parameter);

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
