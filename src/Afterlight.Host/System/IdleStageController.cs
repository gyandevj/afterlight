using System.Runtime.InteropServices;

namespace Afterlight.Host.SystemServices;

public enum IdleStagePlayerLayout
{
    CompactAlbumPlayer,
    ExpandedMotionArt
}

/// <summary>
/// Optional unlocked-desktop **Idle stage** controller.
/// Enters after the user's configured inactivity timeout, exits immediately on deliberate mouse/keyboard input,
/// and strictly respects Windows session lock, active screen savers, and fullscreen games/presentations
/// (<c>SHQueryUserNotificationState</c>).
/// </summary>
public sealed class IdleStageController : IDisposable
{
    private const uint SPI_GETSCREENSAVERRUNNING = 0x0072u;
    private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
    private const int QUNS_PRESENTATION_MODE = 4;

    private readonly object _gate = new();
    private readonly Func<TimeSpan> _queryIdleDuration;
    private readonly Func<bool> _queryOtherFullscreenOrScreensaverActive;
    private readonly Func<bool> _queryIsSessionLocked;

    private Timer? _pollTimer;
    private bool _isEnabled;
    private TimeSpan _idleTimeout = TimeSpan.FromMinutes(5);
    private IdleStagePlayerLayout _playerLayout = IdleStagePlayerLayout.CompactAlbumPlayer;
    private bool _isIdleStageActive;
    private bool _wasPresentationActiveBeforeIdleEntry;
    private TimeSpan _idleDurationAtEntry;
    private bool _disposed;

    public IdleStageController(
        Func<bool>? queryIsSessionLocked = null,
        Func<TimeSpan>? queryIdleDuration = null,
        Func<bool>? queryOtherFullscreenOrScreensaverActive = null,
        bool startBackgroundPolling = false)
    {
        _queryIsSessionLocked = queryIsSessionLocked ?? (static () => false);
        _queryIdleDuration = queryIdleDuration ?? QuerySystemIdleDuration;
        _queryOtherFullscreenOrScreensaverActive = queryOtherFullscreenOrScreensaverActive ?? QuerySystemFullscreenOrScreensaverBlocked;

        if (startBackgroundPolling)
        {
            StartPolling();
        }
    }

    public event EventHandler? IdleStageEntered;
    public event EventHandler<bool>? IdleStageExited; // bool arg = WasPresentationActiveBeforeIdleEntry

    public bool IsEnabled
    {
        get { lock (_gate) return _isEnabled; }
        set
        {
            bool exited = false;
            bool priorShowState = false;
            lock (_gate)
            {
                _isEnabled = value;
                if (!value && _isIdleStageActive)
                {
                    _isIdleStageActive = false;
                    priorShowState = _wasPresentationActiveBeforeIdleEntry;
                    exited = true;
                }
            }

            if (exited)
            {
                IdleStageExited?.Invoke(this, priorShowState);
            }
        }
    }

    public TimeSpan IdleTimeout
    {
        get { lock (_gate) return _idleTimeout; }
        set
        {
            TimeSpan clamped = value < TimeSpan.FromSeconds(5) ? TimeSpan.FromSeconds(5) : value;
            lock (_gate) _idleTimeout = clamped;
        }
    }

    public IdleStagePlayerLayout PlayerLayout
    {
        get { lock (_gate) return _playerLayout; }
        set { lock (_gate) _playerLayout = value; }
    }

    public bool IsIdleStageActive
    {
        get { lock (_gate) return _isIdleStageActive; }
    }

    public void StartPolling(int intervalMs = 350)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _pollTimer ??= new Timer(_ => EvaluateTick(currentPresentationActive: false), null, intervalMs, intervalMs);
        }
    }

    public void StopPolling()
    {
        lock (_gate)
        {
            _pollTimer?.Dispose();
            _pollTimer = null;
        }
    }

    /// <summary>
    /// Evaluates idle state against current input, session lock, screen saver, and fullscreen app blockers.
    /// </summary>
    public void EvaluateTick(bool currentPresentationActive)
    {
        bool entered = false;
        bool exited = false;
        bool priorShow = false;

        lock (_gate)
        {
            if (_disposed || !_isEnabled)
            {
                return;
            }

            bool blocked = _queryIsSessionLocked() || _queryOtherFullscreenOrScreensaverActive();
            TimeSpan idle = _queryIdleDuration();

            if (_isIdleStageActive)
            {
                // Exit immediately on deliberate user input (idle timer dropped below entry or < 0.35s) OR OS lock/screensaver!
                bool userMovedOrTyped = idle < TimeSpan.FromMilliseconds(350) || idle + TimeSpan.FromMilliseconds(250) < _idleDurationAtEntry;
                if (blocked || userMovedOrTyped)
                {
                    _isIdleStageActive = false;
                    priorShow = _wasPresentationActiveBeforeIdleEntry;
                    exited = true;
                }
                else
                {
                    _idleDurationAtEntry = idle;
                }
            }
            else if (!blocked && idle >= _idleTimeout)
            {
                _isIdleStageActive = true;
                _wasPresentationActiveBeforeIdleEntry = currentPresentationActive;
                _idleDurationAtEntry = idle;
                entered = true;
            }
        }

        if (entered)
        {
            IdleStageEntered?.Invoke(this, EventArgs.Empty);
        }
        else if (exited)
        {
            IdleStageExited?.Invoke(this, priorShow);
        }
    }

    public static TimeSpan QuerySystemIdleDuration()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref info))
        {
            return TimeSpan.Zero;
        }

        uint currentTick = unchecked((uint)Environment.TickCount);
        uint elapsedMs = unchecked(currentTick - info.dwTime);
        return TimeSpan.FromMilliseconds(elapsedMs);
    }

    public static bool QuerySystemFullscreenOrScreensaverBlocked()
    {
        try
        {
            int ssRunning = 0;
            if (SystemParametersInfoW(SPI_GETSCREENSAVERRUNNING, 0, ref ssRunning, 0) && ssRunning != 0)
            {
                return true;
            }

            if (SHQueryUserNotificationState(out int quns) == 0)
            {
                if (quns is QUNS_RUNNING_D3D_FULL_SCREEN or QUNS_PRESENTATION_MODE)
                {
                    return true;
                }
            }
        }
        catch
        {
            // Ignore.
        }

        return false;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _pollTimer?.Dispose();
            _pollTimer = null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, ref int pvParam, uint fWinIni);

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHQueryUserNotificationState(out int pquns);
}
