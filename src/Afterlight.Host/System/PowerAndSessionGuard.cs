using System.Runtime.InteropServices;
using Afterlight.Core;
using Afterlight.Host.Stage;
using Microsoft.Win32;

namespace Afterlight.Host.SystemServices;

/// <summary>
/// Scopes Windows display keep-awake (<c>PowerCreateRequest</c> + <c>PowerRequestDisplayRequired</c>) strictly to
/// <c>KeepScreenAwakeEnabled &amp;&amp; IsPresentationVisible &amp;&amp; IsMediaPlaying &amp;&amp; !IsSessionLocked</c>,
/// suspends custom windows on Windows session lock so Windows sign-in stays 100% OS-controlled,
/// resyncs <see cref="MediaClock"/> on unlock / sleep resume, and evaluates OS + user <c>ReducedMotion</c>.
/// </summary>
public sealed class PowerAndSessionGuard : IDisposable
{
    private const uint SPI_GETCLIENTAREAANIMATION = 0x1042u;
    private const uint POWER_REQUEST_CONTEXT_VERSION = 0u;
    private const uint POWER_REQUEST_CONTEXT_SIMPLE_STRING = 0x00000001u;
    private const int PowerRequestSystemRequired = 0;
    private const int PowerRequestDisplayRequired = 1;

    private readonly object _gate = new();
    private readonly MediaClock _clock;
    private readonly MultiMonitorStageHost? _stageHost;
    private readonly Action<bool>? _externalKeepAwakeHook;

    private IntPtr _powerRequestHandle = IntPtr.Zero;
    private bool _keepAwakeUserEnabled;
    private bool _isPresentationVisible;
    private bool _isMediaPlaying;
    private bool _isSessionLocked;
    private bool _isPowerRequestCurrentlyHeld;
    private bool? _reducedMotionManualOverride;
    private bool _disposed;

    public PowerAndSessionGuard(
        MediaClock clock,
        MultiMonitorStageHost? stageHost = null,
        Action<bool>? externalKeepAwakeHook = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
        _stageHost = stageHost;
        _externalKeepAwakeHook = externalKeepAwakeHook;

        SystemEvents.SessionSwitch += OnSystemSessionSwitch;
        SystemEvents.PowerModeChanged += OnSystemPowerModeChanged;
        SystemEvents.UserPreferenceChanged += OnSystemUserPreferenceChanged;
    }

    public event EventHandler? SessionResumedOrUnlocked;
    public event EventHandler? StateChanged;

    public bool IsSessionLocked
    {
        get { lock (_gate) return _isSessionLocked; }
    }

    public bool IsDisplayKeepAwakeActive
    {
        get { lock (_gate) return _isPowerRequestCurrentlyHeld; }
    }

    public bool KeepScreenAwakeUserEnabled
    {
        get { lock (_gate) return _keepAwakeUserEnabled; }
        set
        {
            lock (_gate)
            {
                _keepAwakeUserEnabled = value;
                ReconcilePowerRequestLocked();
            }
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool? ReducedMotionManualOverride
    {
        get { lock (_gate) return _reducedMotionManualOverride; }
        set
        {
            lock (_gate) _reducedMotionManualOverride = value;
            ApplyReducedMotionToStage();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool EffectiveReducedMotion
    {
        get
        {
            bool? manual;
            lock (_gate) manual = _reducedMotionManualOverride;
            return manual ?? QuerySystemReducedMotion();
        }
    }

    public void UpdateRuntimeConditions(bool isPresentationVisible, bool isMediaPlaying)
    {
        bool changed;
        lock (_gate)
        {
            if (_disposed) return;
            bool before = _isPowerRequestCurrentlyHeld;
            _isPresentationVisible = isPresentationVisible;
            _isMediaPlaying = isMediaPlaying;
            ReconcilePowerRequestLocked();
            changed = before != _isPowerRequestCurrentlyHeld;
        }

        if (changed)
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Handles session lock/unlock transitions (invoked automatically by <see cref="SystemEvents.SessionSwitch"/>
    /// and callable directly in deterministic integration tests).
    /// </summary>
    public void HandleSessionLockTransition(bool sessionLocked)
    {
        lock (_gate)
        {
            if (_disposed || _isSessionLocked == sessionLocked)
            {
                return;
            }

            _isSessionLocked = sessionLocked;
            ReconcilePowerRequestLocked();
        }

        // Suspend custom overlays immediately on lock so Windows Lock Screen stays untouched; restore on unlock!
        _stageHost?.SetSuspendedForSessionLock(sessionLocked);

        if (!sessionLocked)
        {
            _clock.MarkWakeFromSleep();
            SessionResumedOrUnlocked?.Invoke(this, EventArgs.Empty);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void HandlePowerSuspendResume(bool isResuming)
    {
        if (_disposed) return;

        if (!isResuming)
        {
            lock (_gate)
            {
                ReleasePowerRequestLocked();
            }
        }
        else
        {
            _clock.MarkWakeFromSleep();
            lock (_gate)
            {
                ReconcilePowerRequestLocked();
            }
            SessionResumedOrUnlocked?.Invoke(this, EventArgs.Empty);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public static bool QuerySystemReducedMotion()
    {
        try
        {
            int clientAnimationsEnabled = 1;
            if (SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION, 0, ref clientAnimationsEnabled, 0))
            {
                return clientAnimationsEnabled == 0;
            }
        }
        catch
        {
            // Default false if unavailable.
        }

        return false;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            ReleasePowerRequestLocked();

            if (_powerRequestHandle != IntPtr.Zero)
            {
                _ = CloseHandle(_powerRequestHandle);
                _powerRequestHandle = IntPtr.Zero;
            }
        }

        SystemEvents.SessionSwitch -= OnSystemSessionSwitch;
        SystemEvents.PowerModeChanged -= OnSystemPowerModeChanged;
        SystemEvents.UserPreferenceChanged -= OnSystemUserPreferenceChanged;
    }

    private void ReconcilePowerRequestLocked()
    {
        bool shouldHold = !_disposed &&
                          _keepAwakeUserEnabled &&
                          _isPresentationVisible &&
                          _isMediaPlaying &&
                          !_isSessionLocked;

        if (shouldHold == _isPowerRequestCurrentlyHeld)
        {
            return;
        }

        if (shouldHold)
        {
            AcquirePowerRequestLocked();
        }
        else
        {
            ReleasePowerRequestLocked();
        }
    }

    private void AcquirePowerRequestLocked()
    {
        try
        {
            if (_powerRequestHandle == IntPtr.Zero)
            {
                var ctx = new REASON_CONTEXT
                {
                    Version = POWER_REQUEST_CONTEXT_VERSION,
                    Flags = POWER_REQUEST_CONTEXT_SIMPLE_STRING,
                    SimpleReasonString = "Afterlight visible lyric presentation while music is playing."
                };
                _powerRequestHandle = PowerCreateRequest(ref ctx);
            }

            if (_powerRequestHandle != IntPtr.Zero)
            {
                _ = PowerSetRequest(_powerRequestHandle, PowerRequestDisplayRequired);
                _ = PowerSetRequest(_powerRequestHandle, PowerRequestSystemRequired);
            }
        }
        catch
        {
            // Non-fatal in restricted sandboxes.
        }

        _isPowerRequestCurrentlyHeld = true;
        _externalKeepAwakeHook?.Invoke(true);
    }

    private void ReleasePowerRequestLocked()
    {
        if (!_isPowerRequestCurrentlyHeld)
        {
            return;
        }

        try
        {
            if (_powerRequestHandle != IntPtr.Zero)
            {
                _ = PowerClearRequest(_powerRequestHandle, PowerRequestDisplayRequired);
                _ = PowerClearRequest(_powerRequestHandle, PowerRequestSystemRequired);
            }
        }
        catch
        {
            // Ignore.
        }

        _isPowerRequestCurrentlyHeld = false;
        _externalKeepAwakeHook?.Invoke(false);
    }

    private void ApplyReducedMotionToStage()
    {
        if (_stageHost is not null)
        {
            _stageHost.ReducedMotion = EffectiveReducedMotion;
        }
    }

    private void OnSystemSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionLock)
        {
            HandleSessionLockTransition(sessionLocked: true);
        }
        else if (e.Reason == SessionSwitchReason.SessionUnlock)
        {
            HandleSessionLockTransition(sessionLocked: false);
        }
    }

    private void OnSystemPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend)
        {
            HandlePowerSuspendResume(isResuming: false);
        }
        else if (e.Mode == PowerModes.Resume)
        {
            HandlePowerSuspendResume(isResuming: true);
        }
    }

    private void OnSystemUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e) =>
        ApplyReducedMotionToStage();

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct REASON_CONTEXT
    {
        public uint Version;
        public uint Flags;
        public string SimpleReasonString;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern IntPtr PowerCreateRequest(ref REASON_CONTEXT Context);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool PowerSetRequest(IntPtr PowerRequest, int RequestType);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool PowerClearRequest(IntPtr PowerRequest, int RequestType);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, ref int pvParam, uint fWinIni);
}
