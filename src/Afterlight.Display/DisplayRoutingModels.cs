using Afterlight.Core;

namespace Afterlight.Display;

/// <summary>
/// Presentation window composition mode.
/// <see cref="ClickThroughOverlay"/> is the default on launch and the mandatory mode for temporary undock fallbacks.
/// <see cref="ImmersiveFullscreen"/> is only entered via explicit user action.
/// </summary>
public enum PresentationSurfaceMode
{
    ClickThroughOverlay = 0,
    ImmersiveFullscreen = 1
}

/// <summary>
/// Deduplicated per-display item exposed for Studio "Screen" popover and Tray menu binding.
/// </summary>
public sealed record DisplaySelectionItem(
    int DisplayNumber,
    string StableId,
    string DeviceName,
    string FriendlyName,
    bool IsBuiltIn,
    bool IsPrimary,
    int RefreshRateHz,
    double DpiScale,
    ScreenRectPx BoundsPx,
    ScreenRectDip BoundsDip,
    ScreenRectDip WorkAreaDip,
    bool LyricsEnabled,
    bool EdgeLightEnabled,
    bool SavedLyricsEnabled,
    bool SavedEdgeLightEnabled,
    bool IsTemporaryFallback,
    PresentationSurfaceMode EffectiveSurfaceMode);

/// <summary>
/// Concrete live presentation output descriptor for a single physical display.
/// At most one <see cref="ActiveDisplayOutput"/> exists per <see cref="StableId"/> when the show is active.
/// </summary>
public sealed record ActiveDisplayOutput(
    string StableId,
    string DeviceName,
    string FriendlyName,
    DisplayMonitorInfo Monitor,
    bool RenderLyrics,
    bool RenderEdgeLight,
    PresentationSurfaceMode SurfaceMode,
    bool IsTemporaryFallback,
    bool IsLyricsFallback,
    bool IsEdgeLightFallback)
{
    public bool IsClickThrough => SurfaceMode == PresentationSurfaceMode.ClickThroughOverlay;

    public bool TakesFocus => SurfaceMode == PresentationSurfaceMode.ImmersiveFullscreen;
}

/// <summary>
/// Event payload raised when the user clicks "Identify" in Studio or Tray to flash a display label temporarily.
/// </summary>
public sealed class IdentifyDisplayRequestedEventArgs(
    DisplayMonitorInfo monitor,
    int displayNumber,
    TimeSpan duration) : EventArgs
{
    public DisplayMonitorInfo Monitor { get; } = monitor;
    public int DisplayNumber { get; } = displayNumber;
    public string StableId => Monitor.StableId;
    public string FriendlyName => Monitor.FriendlyName;
    public TimeSpan Duration { get; } = duration;
}

/// <summary>
/// Synchronized render frame descriptor pairing an <see cref="ActiveDisplayOutput"/> with a
/// <see cref="SceneFrameState"/> sampled from the single shared <see cref="MediaClock"/>.
/// </summary>
public sealed record SynchronizedDisplayFrame(
    ActiveDisplayOutput Output,
    MediaClockSnapshot ClockSnapshot,
    SceneFrameState SceneFrame);
