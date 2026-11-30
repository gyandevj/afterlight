using System.Runtime.InteropServices;

namespace Afterlight.Host.SystemServices;

[Flags]
public enum HotkeyModifiers : uint
{
    None = 0x0000,
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Win = 0x0008,
    NoRepeat = 0x4000
}

public readonly record struct HotkeyGesture(HotkeyModifiers Modifiers, uint VirtualKey)
{
    public static HotkeyGesture DefaultToggleShow => new(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x4C); // Ctrl+Alt+L
    public static HotkeyGesture DefaultOpenStudio => new(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x53); // Ctrl+Alt+S

    public override string ToString()
    {
        var parts = new List<string>(4);
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(VirtualKey is >= 0x30 and <= 0x5A ? ((char)VirtualKey).ToString() : $"VK_0x{VirtualKey:X2}");
        return string.Join("+", parts);
    }
}

/// <summary>
/// Registers configurable global Win32 shortcuts (<c>RegisterHotKey</c>) on a dedicated message-only thread
/// so users can toggle/hide a click-through presentation overlay (which never holds focus) or summon Studio anytime.
/// </summary>
public sealed class GlobalShortcutService : IDisposable
{
    private const int HotkeyIdToggleShow = 0xAF01;
    private const int HotkeyIdOpenStudio = 0xAF02;
    private const uint WM_HOTKEY = 0x0312;
    private const uint WM_QUIT = 0x0012;
    private const uint WM_USER_REBIND = 0x0400 + 41;
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    private readonly object _gate = new();
    private readonly ManualResetEventSlim _readySignal = new(false);

    private Thread? _messageThread;
    private uint _messageThreadId;
    private IntPtr _hwnd;
    private HotkeyGesture _toggleShowGesture;
    private HotkeyGesture _openStudioGesture;
    private bool _isToggleRegistered;
    private bool _isOpenStudioRegistered;
    private string? _lastRegistrationConflictMessage;
    private bool _disposed;

    public GlobalShortcutService(
        HotkeyGesture? toggleShowGesture = null,
        HotkeyGesture? openStudioGesture = null,
        bool autoStart = true)
    {
        _toggleShowGesture = toggleShowGesture ?? HotkeyGesture.DefaultToggleShow;
        _openStudioGesture = openStudioGesture ?? HotkeyGesture.DefaultOpenStudio;

        if (autoStart)
        {
            Start();
        }
    }

    public event EventHandler? TogglePresentationRequested;
    public event EventHandler? OpenStudioRequested;

    public HotkeyGesture ToggleShowGesture
    {
        get { lock (_gate) return _toggleShowGesture; }
    }

    public HotkeyGesture OpenStudioGesture
    {
        get { lock (_gate) return _openStudioGesture; }
    }

    public bool IsToggleShortcutRegistered
    {
        get { lock (_gate) return _isToggleRegistered; }
    }

    public bool IsOpenStudioShortcutRegistered
    {
        get { lock (_gate) return _isOpenStudioRegistered; }
    }

    public string? LastRegistrationConflictMessage
    {
        get { lock (_gate) return _lastRegistrationConflictMessage; }
    }

    public void Start()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_messageThread is not null)
            {
                return;
            }

            _readySignal.Reset();
            _messageThread = new Thread(MessagePumpMain)
            {
                IsBackground = true,
                Name = "AfterlightGlobalHotkeys"
            };
            _messageThread.Start();
        }

        _readySignal.Wait(TimeSpan.FromSeconds(2.0));
    }

    public bool TryRebindShortcuts(HotkeyGesture toggleShowGesture, HotkeyGesture openStudioGesture)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _toggleShowGesture = toggleShowGesture;
            _openStudioGesture = openStudioGesture;
        }

        if (_messageThreadId != 0)
        {
            using var rebindDone = new ManualResetEventSlim(false);
            GCHandle handle = GCHandle.Alloc(rebindDone);
            if (PostThreadMessageW(_messageThreadId, WM_USER_REBIND, GCHandle.ToIntPtr(handle), IntPtr.Zero))
            {
                rebindDone.Wait(TimeSpan.FromSeconds(1.5));
            }
            if (handle.IsAllocated)
            {
                handle.Free();
            }
        }

        return IsToggleShortcutRegistered;
    }

    public void Dispose()
    {
        Thread? thread;
        uint tid;

        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            thread = _messageThread;
            tid = _messageThreadId;
            _messageThread = null;
        }

        if (tid != 0)
        {
            _ = PostThreadMessageW(tid, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        }

        if (thread is not null)
        {
            try { thread.Join(TimeSpan.FromMilliseconds(500)); } catch { }
        }

        _readySignal.Dispose();
    }

    private void MessagePumpMain()
    {
        _messageThreadId = GetCurrentThreadId();
        _hwnd = CreateWindowExW(
            0,
            "STATIC",
            "AfterlightHotkeySink",
            0,
            0, 0, 0, 0,
            HWND_MESSAGE,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);

        RegisterConfiguredHotkeysOnPumpThread();
        _readySignal.Set();

        try
        {
            while (GetMessageW(out MSG msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message == WM_HOTKEY)
                {
                    int id = (int)msg.wParam;
                    if (id == HotkeyIdToggleShow)
                    {
                        TogglePresentationRequested?.Invoke(this, EventArgs.Empty);
                    }
                    else if (id == HotkeyIdOpenStudio)
                    {
                        OpenStudioRequested?.Invoke(this, EventArgs.Empty);
                    }
                }
                else if (msg.message == WM_USER_REBIND)
                {
                    RegisterConfiguredHotkeysOnPumpThread();
                    if (msg.wParam != IntPtr.Zero)
                    {
                        try
                        {
                            GCHandle h = GCHandle.FromIntPtr(msg.wParam);
                            if (h.Target is ManualResetEventSlim ev)
                            {
                                ev.Set();
                            }
                        }
                        catch
                        {
                            // Ignore.
                        }
                    }
                }
            }
        }
        finally
        {
            if (_hwnd != IntPtr.Zero)
            {
                _ = UnregisterHotKey(_hwnd, HotkeyIdToggleShow);
                _ = UnregisterHotKey(_hwnd, HotkeyIdOpenStudio);
                _ = DestroyWindow(_hwnd);
                _hwnd = IntPtr.Zero;
            }

            lock (_gate)
            {
                _isToggleRegistered = false;
                _isOpenStudioRegistered = false;
            }
        }
    }

    private void RegisterConfiguredHotkeysOnPumpThread()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        _ = UnregisterHotKey(_hwnd, HotkeyIdToggleShow);
        _ = UnregisterHotKey(_hwnd, HotkeyIdOpenStudio);

        HotkeyGesture toggle;
        HotkeyGesture studio;
        lock (_gate)
        {
            toggle = _toggleShowGesture;
            studio = _openStudioGesture;
        }

        bool okToggle = RegisterHotKey(
            _hwnd,
            HotkeyIdToggleShow,
            (uint)(toggle.Modifiers | HotkeyModifiers.NoRepeat),
            toggle.VirtualKey);

        int toggleErr = okToggle ? 0 : Marshal.GetLastWin32Error();

        bool okStudio = RegisterHotKey(
            _hwnd,
            HotkeyIdOpenStudio,
            (uint)(studio.Modifiers | HotkeyModifiers.NoRepeat),
            studio.VirtualKey);

        int studioErr = okStudio ? 0 : Marshal.GetLastWin32Error();

        lock (_gate)
        {
            _isToggleRegistered = okToggle;
            _isOpenStudioRegistered = okStudio;

            if (!okToggle || !okStudio)
            {
                var conflicts = new List<string>(2);
                if (!okToggle) conflicts.Add($"{toggle} in use (Win32 {toggleErr})");
                if (!okStudio) conflicts.Add($"{studio} in use (Win32 {studioErr})");
                _lastRegistrationConflictMessage = string.Join("; ", conflicts);
            }
            else
            {
                _lastRegistrationConflictMessage = null;
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(
        uint dwExStyle,
        string lpClassName,
        string lpWindowName,
        uint dwStyle,
        int x,
        int y,
        int nWidth,
        int nHeight,
        IntPtr hWndParent,
        IntPtr hMenu,
        IntPtr hInstance,
        IntPtr lpParam);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetMessageW(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool PostThreadMessageW(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);
}
