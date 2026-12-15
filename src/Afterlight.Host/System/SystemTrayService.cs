using System.Runtime.InteropServices;
using Afterlight.Core;
using Afterlight.Display;

namespace Afterlight.Host.SystemServices;

/// <summary>
/// Pure Win32 <c>Shell_NotifyIconW</c> system tray icon and popup menu service requiring zero third-party packages.
/// Supports double-click to reopen Studio, dynamic Pinned Styles, 1-click Show Lyrics / Show Edge Light,
/// Enter/Exit Immersive Stage, Keep Screen Awake, Text Size presets (75%..150% + Reset), per-monitor Displays submenu,
/// About &amp; Acknowledgments ("Local build"), and full Quit teardown.
/// </summary>
public sealed class SystemTrayService : IDisposable
{
    private const uint NIM_ADD = 0x00000000u;
    private const uint NIM_DELETE = 0x00000002u;
    private const uint NIF_MESSAGE = 0x00000001u;
    private const uint NIF_ICON = 0x00000002u;
    private const uint NIF_TIP = 0x00000004u;

    private const uint WM_DESTROY = 0x0002u;
    private const uint WM_COMMAND = 0x0111u;
    private const uint WM_LBUTTONDBLCLK = 0x0203u;
    private const uint WM_RBUTTONUP = 0x0205u;
    private const uint WM_CONTEXTMENU = 0x007Bu;
    private const uint WM_TRAYCALLBACK = 0x8000u + 77u;

    private const uint MF_STRING = 0x00000000u;
    private const uint MF_CHECKED = 0x00000008u;
    private const uint MF_POPUP = 0x00000010u;
    private const uint MF_SEPARATOR = 0x00000800u;
    private const uint TPM_RIGHTBUTTON = 0x0002u;
    private const uint TPM_RETURNCMD = 0x0100u;

    private const int CmdOpenStudio = 1001;
    private const int CmdToggleShowLyrics = 1002;
    private const int CmdToggleEdgeLight = 1003;
    private const int CmdToggleImmersive = 1004;
    private const int CmdToggleKeepAwake = 1005;
    private const int CmdTextSize75 = 1010;
    private const int CmdTextSize100 = 1011;
    private const int CmdTextSize125 = 1012;
    private const int CmdTextSize150 = 1013;
    private const int CmdTextSizeReset = 1014;
    private const int CmdIdentifyDisplays = 1020;
    private const int CmdAbout = 1030;
    private const int CmdQuit = 1099;
    private const int CmdPinnedStyleBase = 2000;
    private const int CmdDisplayLyricsBase = 3000;
    private const int CmdDisplayLightBase = 3500;

    private static readonly string TrayWndClassName = "AfterlightWin32TraySinkClass";
    private static readonly object s_classGate = new();
    private static bool s_classRegistered;
    private static WndProcDelegate? s_wndProcPin;
    private static readonly Dictionary<IntPtr, SystemTrayService> s_instances = [];

    private readonly DisplayRoutingController _routing;
    private readonly UserSettingsStore _settingsStore;

    private IntPtr _hwnd;
    private IntPtr _hIcon;
    private bool _iconAdded;
    private bool _disposed;

    public SystemTrayService(DisplayRoutingController routingController, UserSettingsStore settingsStore, bool createNativeIcon = true)
    {
        _routing = routingController ?? throw new ArgumentNullException(nameof(routingController));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));

        if (createNativeIcon)
        {
            InitializeNativeTrayIcon();
        }
    }

    public event EventHandler? OpenStudioRequested;
    public event EventHandler<StyleId>? StyleSelected;
    public event EventHandler? ToggleImmersiveRequested;
    public event EventHandler<bool>? KeepScreenAwakeToggled;
    public event EventHandler<float>? TextSizeChanged;
    public event EventHandler? AboutRequested;
    public event EventHandler? QuitRequested;

    /// <summary>
    /// Raised on tray icon context-menu activation when a custom glass flyout window (U6) is registered.
    /// Falls back cleanly to the Win32 menu when no handler is subscribed.
    /// </summary>
    public event EventHandler<(int ScreenX, int ScreenY)>? CustomFlyoutRequested;

    public bool IsTrayIconInstalled => _iconAdded;

    /// <summary>
    /// Executes a tray menu command ID directly (used both by the Win32 <c>TrackPopupMenu</c> loop and integration tests).
    /// </summary>
    public void ExecuteMenuCommand(int commandId)
    {
        AfterlightUserSettings settings = _settingsStore.Load();
        IReadOnlyList<DisplaySelectionItem> displays = _routing.DisplayItems;

        switch (commandId)
        {
            case CmdOpenStudio:
                OpenStudioRequested?.Invoke(this, EventArgs.Empty);
                return;

            case CmdToggleShowLyrics:
                _routing.SetShowActive(!_routing.IsShowActive);
                return;

            case CmdToggleEdgeLight:
                if (displays.Count > 0)
                {
                    bool anyLight = displays.Any(static d => d.EdgeLightEnabled);
                    foreach (DisplaySelectionItem d in displays)
                    {
                        if (d.LyricsEnabled || d.EdgeLightEnabled || displays.Count == 1)
                        {
                            _routing.SetEdgeLightEnabled(d.StableId, !anyLight);
                        }
                    }
                }
                return;

            case CmdToggleImmersive:
                ToggleImmersiveRequested?.Invoke(this, EventArgs.Empty);
                return;

            case CmdToggleKeepAwake:
                bool nextAwake = !settings.KeepScreenAwakeWhilePlaying;
                settings.KeepScreenAwakeWhilePlaying = nextAwake;
                _settingsStore.Save(settings);
                KeepScreenAwakeToggled?.Invoke(this, nextAwake);
                return;

            case CmdTextSize75:
                ApplyTextScale(settings, 0.75f);
                return;
            case CmdTextSize100:
            case CmdTextSizeReset:
                ApplyTextScale(settings, 1.00f);
                return;
            case CmdTextSize125:
                ApplyTextScale(settings, 1.25f);
                return;
            case CmdTextSize150:
                ApplyTextScale(settings, 1.50f);
                return;

            case CmdIdentifyDisplays:
                foreach (DisplaySelectionItem d in displays)
                {
                    _routing.RequestIdentifyDisplay(d.StableId);
                }
                return;

            case CmdAbout:
                AboutRequested?.Invoke(this, EventArgs.Empty);
                return;

            case CmdQuit:
                QuitRequested?.Invoke(this, EventArgs.Empty);
                return;
        }

        if (commandId >= CmdPinnedStyleBase && commandId < CmdPinnedStyleBase + 100)
        {
            int enumVal = commandId - CmdPinnedStyleBase;
            if (Enum.IsDefined(typeof(StyleId), enumVal))
            {
                var chosen = (StyleId)enumVal;
                settings.SelectedStyle = chosen;
                _settingsStore.Save(settings);
                StyleSelected?.Invoke(this, chosen);
            }
            return;
        }

        if (commandId >= CmdDisplayLyricsBase && commandId < CmdDisplayLyricsBase + displays.Count)
        {
            DisplaySelectionItem item = displays[commandId - CmdDisplayLyricsBase];
            _routing.SetLyricsEnabled(item.StableId, !item.SavedLyricsEnabled);
            return;
        }

        if (commandId >= CmdDisplayLightBase && commandId < CmdDisplayLightBase + displays.Count)
        {
            DisplaySelectionItem item = displays[commandId - CmdDisplayLightBase];
            _routing.SetEdgeLightEnabled(item.StableId, !item.SavedEdgeLightEnabled);
        }
    }

    public static string BuildAboutSummary(string appVersion = "1.0.0", string? configuredReleaseFeedUrl = null)
    {
        string updateStatus = string.IsNullOrWhiteSpace(configuredReleaseFeedUrl)
            ? "Local build (automatic update checks disabled)"
            : $"Release channel: {configuredReleaseFeedUrl}";

        return $"""
            Afterlight for Windows v{appVersion}
            {updateStatus}

            Acknowledgments & Third-Party Notices:
            - Vortice.Windows (MIT License) — Direct3D 11, Direct2D 1, DirectWrite, DXGI, DirectComposition, MediaFoundation bindings
            - LRCLIB Public API — Community synced lyric lookup
            - Original Afterlight demo composition, vector maps, and procedural audio generated locally at runtime.
            """;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_iconAdded && _hwnd != IntPtr.Zero)
        {
            var nid = new NOTIFYICONDATAW
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
                hWnd = _hwnd,
                uID = 1
            };
            _ = Shell_NotifyIconW(NIM_DELETE, ref nid);
            _iconAdded = false;
        }

        if (_hIcon != IntPtr.Zero)
        {
            _ = DestroyIcon(_hIcon);
            _hIcon = IntPtr.Zero;
        }

        if (_hwnd != IntPtr.Zero)
        {
            lock (s_classGate)
            {
                s_instances.Remove(_hwnd);
            }
            _ = DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    private void ApplyTextScale(AfterlightUserSettings settings, float scale)
    {
        settings.TextSizeScale = scale;
        _settingsStore.Save(settings);
        TextSizeChanged?.Invoke(this, scale);
    }

    private void InitializeNativeTrayIcon()
    {
        EnsureClassRegistered();

        _hwnd = CreateWindowExW(
            0,
            TrayWndClassName,
            "AfterlightTrayHost",
            0,
            0, 0, 0, 0,
            IntPtr.Zero,
            IntPtr.Zero,
            GetModuleHandleW(null),
            IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        lock (s_classGate)
        {
            s_instances[_hwnd] = this;
        }

        _hIcon = CreateProceduralStarTrayIcon();

        var nid = new NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAYCALLBACK,
            hIcon = _hIcon,
            szTip = "Afterlight — Lyrics & Perimeter Light"
        };

        _iconAdded = Shell_NotifyIconW(NIM_ADD, ref nid);
    }

    private void ShowContextMenu()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        if (CustomFlyoutRequested is { } flyoutHandler)
        {
            GetCursorPos(out POINT cur);
            flyoutHandler.Invoke(this, (cur.X, cur.Y));
            return;
        }

        AfterlightUserSettings settings = _settingsStore.Load();
        IReadOnlyList<DisplaySelectionItem> displays = _routing.DisplayItems;
        bool anyImmersive = _routing.ActiveOutputs.Any(static o => o.SurfaceMode == PresentationSurfaceMode.ImmersiveFullscreen);
        bool anyLight = displays.Any(static d => d.EdgeLightEnabled);

        IntPtr hMenu = CreatePopupMenu();
        IntPtr hPinnedMenu = CreatePopupMenu();
        IntPtr hTextMenu = CreatePopupMenu();
        IntPtr hDisplaysMenu = CreatePopupMenu();

        try
        {
            _ = AppendMenuW(hMenu, MF_STRING, CmdOpenStudio, "Open Studio");
            _ = AppendMenuW(hMenu, MF_SEPARATOR, 0, null);

            // Pinned Styles submenu
            IReadOnlyList<StyleId> pinned = settings.PinnedStyles.Count > 0
                ? settings.PinnedStyles
                : [StyleId.Constellation, StyleId.NativeDesign];

            foreach (StyleId style in pinned)
            {
                uint flags = MF_STRING | (settings.SelectedStyle == style ? MF_CHECKED : 0u);
                _ = AppendMenuW(hPinnedMenu, flags, (nuint)(CmdPinnedStyleBase + (int)style), style.ToString());
            }
            _ = AppendMenuW(hMenu, MF_POPUP, (nuint)hPinnedMenu, "Pinned Styles");

            _ = AppendMenuW(hMenu, MF_STRING | (_routing.IsShowActive ? MF_CHECKED : 0u), CmdToggleShowLyrics, "Show Lyrics");
            _ = AppendMenuW(hMenu, MF_STRING | (anyLight ? MF_CHECKED : 0u), CmdToggleEdgeLight, "Show Edge Light");
            _ = AppendMenuW(
                hMenu,
                MF_STRING | (anyImmersive ? MF_CHECKED : 0u),
                CmdToggleImmersive,
                anyImmersive ? "Exit Immersive Stage" : "Enter Immersive Stage");
            _ = AppendMenuW(
                hMenu,
                MF_STRING | (settings.KeepScreenAwakeWhilePlaying ? MF_CHECKED : 0u),
                CmdToggleKeepAwake,
                "Keep Screen Awake");

            // Text Size submenu
            int pct = (int)Math.Round(settings.TextSizeScale * 100f);
            _ = AppendMenuW(hTextMenu, MF_STRING | (pct == 75 ? MF_CHECKED : 0u), CmdTextSize75, "75%");
            _ = AppendMenuW(hTextMenu, MF_STRING | (pct == 100 ? MF_CHECKED : 0u), CmdTextSize100, "100%");
            _ = AppendMenuW(hTextMenu, MF_STRING | (pct == 125 ? MF_CHECKED : 0u), CmdTextSize125, "125%");
            _ = AppendMenuW(hTextMenu, MF_STRING | (pct == 150 ? MF_CHECKED : 0u), CmdTextSize150, "150%");
            _ = AppendMenuW(hTextMenu, MF_SEPARATOR, 0, null);
            _ = AppendMenuW(hTextMenu, MF_STRING, CmdTextSizeReset, "Reset Size (100%)");
            _ = AppendMenuW(hMenu, MF_POPUP, (nuint)hTextMenu, $"Text Size ({pct}%)");

            // Displays submenu
            for (int i = 0; i < displays.Count; i++)
            {
                DisplaySelectionItem d = displays[i];
                _ = AppendMenuW(
                    hDisplaysMenu,
                    MF_STRING | (d.LyricsEnabled ? MF_CHECKED : 0u),
                    (nuint)(CmdDisplayLyricsBase + i),
                    $"{d.FriendlyName} — Lyrics");
                _ = AppendMenuW(
                    hDisplaysMenu,
                    MF_STRING | (d.EdgeLightEnabled ? MF_CHECKED : 0u),
                    (nuint)(CmdDisplayLightBase + i),
                    $"{d.FriendlyName} — Edge Light");
                if (i + 1 < displays.Count)
                {
                    _ = AppendMenuW(hDisplaysMenu, MF_SEPARATOR, 0, null);
                }
            }
            _ = AppendMenuW(hDisplaysMenu, MF_SEPARATOR, 0, null);
            _ = AppendMenuW(hDisplaysMenu, MF_STRING, CmdIdentifyDisplays, "Identify Displays");
            _ = AppendMenuW(hMenu, MF_POPUP, (nuint)hDisplaysMenu, "Displays");

            _ = AppendMenuW(hMenu, MF_SEPARATOR, 0, null);
            _ = AppendMenuW(hMenu, MF_STRING, CmdAbout, "About & Acknowledgments");
            _ = AppendMenuW(hMenu, MF_STRING, CmdQuit, "Quit Afterlight");

            GetCursorPos(out POINT pt);
            _ = SetForegroundWindow(_hwnd);
            int selectedCmd = TrackPopupMenuEx(hMenu, TPM_RIGHTBUTTON | TPM_RETURNCMD, pt.X, pt.Y, _hwnd, IntPtr.Zero);
            if (selectedCmd != 0)
            {
                ExecuteMenuCommand(selectedCmd);
            }
        }
        finally
        {
            _ = DestroyMenu(hMenu);
        }
    }

    private static unsafe IntPtr CreateProceduralStarTrayIcon()
    {
        const int size = 32;
        uint[] pixels = new uint[size * size];
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = MathF.Abs(x - center) / center;
                float dy = MathF.Abs(y - center) / center;

                // Concave 4-point star silhouette matching Afterlight Constellation star
                float starDist = MathF.Pow(dx, 0.55f) + MathF.Pow(dy, 0.55f);
                float alpha = Math.Clamp((0.92f - starDist) * 4.2f, 0f, 1f);
                if (alpha <= 0.01f)
                {
                    continue;
                }

                // Warm rose-ember core -> crisp off-white center
                float core = Math.Clamp(1f - (dx + dy) * 1.4f, 0f, 1f);
                byte r = (byte)Math.Clamp((int)((242f * (1f - core * 0.2f) + 255f * core * 0.2f) * alpha), 0, 255);
                byte g = (byte)Math.Clamp((int)((136f * (1f - core) + 244f * core) * alpha), 0, 255);
                byte b = (byte)Math.Clamp((int)((128f * (1f - core) + 246f * core) * alpha), 0, 255);
                byte a = (byte)Math.Clamp((int)(alpha * 255f), 0, 255);

                pixels[(y * size) + x] = ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b;
            }
        }

        var bmi = new BITMAPV5HEADER
        {
            bV5Size = (uint)sizeof(BITMAPV5HEADER),
            bV5Width = size,
            bV5Height = -size, // top-down
            bV5Planes = 1,
            bV5BitCount = 32,
            bV5Compression = 3, // BI_BITFIELDS
            bV5RedMask = 0x00FF0000u,
            bV5GreenMask = 0x0000FF00u,
            bV5BlueMask = 0x000000FFu,
            bV5AlphaMask = 0xFF000000u
        };

        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr colorBmp = CreateDIBSection(screenDc, ref bmi, 0, out IntPtr bits, IntPtr.Zero, 0);
        _ = ReleaseDC(IntPtr.Zero, screenDc);

        if (colorBmp == IntPtr.Zero || bits == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        fixed (uint* src = pixels)
        {
            Buffer.MemoryCopy(src, (void*)bits, pixels.Length * 4, pixels.Length * 4);
        }

        IntPtr maskBmp = CreateBitmap(size, size, 1, 1, IntPtr.Zero);
        var iconInfo = new ICONINFO
        {
            fIcon = true,
            hbmMask = maskBmp,
            hbmColor = colorBmp
        };

        IntPtr hIcon = CreateIconIndirect(ref iconInfo);
        if (maskBmp != IntPtr.Zero) _ = DeleteObject(maskBmp);
        if (colorBmp != IntPtr.Zero) _ = DeleteObject(colorBmp);
        return hIcon;
    }

    private static void EnsureClassRegistered()
    {
        lock (s_classGate)
        {
            if (s_classRegistered) return;
            s_wndProcPin = StaticWndProc;
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProcPin),
                hInstance = GetModuleHandleW(null),
                lpszClassName = TrayWndClassName
            };
            _ = RegisterClassExW(ref wc);
            s_classRegistered = true;
        }
    }

    private static IntPtr StaticWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        SystemTrayService? svc;
        lock (s_classGate)
        {
            s_instances.TryGetValue(hwnd, out svc);
        }

        if (svc is not null)
        {
            if (msg == WM_TRAYCALLBACK)
            {
                uint mouseMsg = (uint)((ulong)lParam & 0xFFFF);
                if (mouseMsg == WM_LBUTTONDBLCLK)
                {
                    svc.OpenStudioRequested?.Invoke(svc, EventArgs.Empty);
                    return IntPtr.Zero;
                }
                if (mouseMsg is WM_RBUTTONUP or WM_CONTEXTMENU)
                {
                    svc.ShowContextMenu();
                    return IntPtr.Zero;
                }
            }
            else if (msg == WM_COMMAND)
            {
                int cmd = (int)((ulong)wParam & 0xFFFF);
                svc.ExecuteMenuCommand(cmd);
                return IntPtr.Zero;
            }
            else if (msg == WM_DESTROY)
            {
                return IntPtr.Zero;
            }
        }

        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ICONINFO
    {
        public bool fIcon;
        public uint xHotspot;
        public uint yHotspot;
        public IntPtr hbmMask;
        public IntPtr hbmColor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct BITMAPV5HEADER
    {
        public uint bV5Size;
        public int bV5Width;
        public int bV5Height;
        public ushort bV5Planes;
        public ushort bV5BitCount;
        public uint bV5Compression;
        public uint bV5SizeImage;
        public int bV5XPelsPerMeter;
        public int bV5YPelsPerMeter;
        public uint bV5ClrUsed;
        public uint bV5ClrImportant;
        public uint bV5RedMask;
        public uint bV5GreenMask;
        public uint bV5BlueMask;
        public uint bV5AlphaMask;
        public uint bV5CSType;
        public fixed byte bV5Endpoints[36];
        public uint bV5GammaRed;
        public uint bV5GammaGreen;
        public uint bV5GammaBlue;
        public uint bV5Intent;
        public uint bV5ProfileData;
        public uint bV5ProfileSize;
        public uint bV5Reserved;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? lpModuleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowExW(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATAW lpData);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, nuint uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(IntPtr hmenu, uint fuFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPV5HEADER pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateBitmap(int nWidth, int nHeight, uint nPlanes, uint nBitCount, IntPtr lpBits);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr ho);

    [DllImport("user32.dll")]
    private static extern IntPtr CreateIconIndirect(ref ICONINFO piconinfo);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
