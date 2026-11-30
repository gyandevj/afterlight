using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using Afterlight.Core;
using Afterlight.Rendering;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace Afterlight.App.Stage;

public enum LiveStageWindowMode
{
    ClickThroughOverlay,
    ImmersiveOledStage
}

/// <summary>
/// Native Win32 + DirectComposition + DXGI composition swapchain stage window.
/// Proves true per-pixel premultiplied alpha transparency with pointer pass-through and focus retention
/// (WS_EX_NOREDIRECTIONBITMAP | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE) as well as
/// borderless #000000 OLED immersive presentation.
/// </summary>
public sealed class DirectCompositionStageWindow : IDisposable
{
    private const uint WS_POPUP = 0x80000000u;
    private const uint WS_EX_TOPMOST = 0x00000008u;
    private const uint WS_EX_TRANSPARENT = 0x00000020u;
    private const uint WS_EX_TOOLWINDOW = 0x00000080u;
    private const uint WS_EX_LAYERED = 0x00080000u;
    private const uint WS_EX_NOREDIRECTIONBITMAP = 0x00200000u;
    private const uint WS_EX_NOACTIVATE = 0x08000000u;

    private const int SW_SHOWNOACTIVATE = 4;
    private const int SW_SHOWNORMAL = 1;
    private const int SW_HIDE = 0;

    private const uint WM_DESTROY = 0x0002;
    private const uint WM_CLOSE = 0x0010;
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_MOUSEACTIVATE = 0x0021;
    private const uint WM_NCHITTEST = 0x0084;
    private const uint WM_DPICHANGED = 0x02E0;
    private const int VK_ESCAPE = 0x1B;
    private const int MA_NOACTIVATE = 3;
    private const int HTTRANSPARENT = -1;

    private static readonly string WindowClassName = "AfterlightDCompStageWndClass";
    private static bool s_classRegistered;
    private static WndProcDelegate? s_wndProcPin;
    private static readonly Dictionary<IntPtr, DirectCompositionStageWindow> s_instances = [];

    private readonly GpuRenderDevice _gpu;
    private readonly StageCompositor _compositor;
    private readonly LiveStageWindowMode _mode;

    private IntPtr _hwnd;
    private IDXGISwapChain1? _swapChain;
    private ID2D1Bitmap1? _backBufferTarget;
    private IDCompositionDevice? _dcompDevice;
    private IDCompositionTarget? _dcompTarget;
    private IDCompositionVisual? _dcompVisual;

    private int _widthPx;
    private int _heightPx;
    private float _dpiScale = 1f;
    private bool _closeRequested;
    private bool _disposed;

    public DirectCompositionStageWindow(
        GpuRenderDevice gpu,
        StageCompositor compositor,
        LiveStageWindowMode mode,
        int xPx,
        int yPx,
        int widthPx,
        int heightPx)
    {
        _gpu = gpu ?? throw new ArgumentNullException(nameof(gpu));
        _compositor = compositor ?? throw new ArgumentNullException(nameof(compositor));
        _mode = mode;
        _widthPx = Math.Max(64, widthPx);
        _heightPx = Math.Max(64, heightPx);

        EnsureWindowClass();

        uint exStyle = WS_EX_NOREDIRECTIONBITMAP | WS_EX_TOPMOST;
        if (mode == LiveStageWindowMode.ClickThroughOverlay)
        {
            exStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        }

        IntPtr hInstance = GetModuleHandleW(null);
        _hwnd = CreateWindowExW(
            exStyle,
            WindowClassName,
            "Afterlight Stage",
            WS_POPUP,
            xPx,
            yPx,
            _widthPx,
            _heightPx,
            IntPtr.Zero,
            IntPtr.Zero,
            hInstance,
            IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to create DirectComposition stage HWND.");
        }

        s_instances[_hwnd] = this;

        uint dpi = GetDpiForWindow(_hwnd);
        _dpiScale = dpi > 0 ? dpi / 96f : 1f;

        InitializeCompositionSwapChain();
    }

    public IntPtr Handle => _hwnd;
    public int WidthPx => _widthPx;
    public int HeightPx => _heightPx;
    public float DpiScale => _dpiScale;
    public bool IsCloseRequested => _closeRequested;
    public uint ExtendedWindowStyles => _hwnd != IntPtr.Zero ? (uint)GetWindowLongPtrW(_hwnd, -20) : 0u;

    public void Show()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        ShowWindow(_hwnd, _mode == LiveStageWindowMode.ClickThroughOverlay ? SW_SHOWNOACTIVATE : SW_SHOWNORMAL);
    }

    public void Hide()
    {
        if (_hwnd != IntPtr.Zero)
        {
            ShowWindow(_hwnd, SW_HIDE);
        }
    }

    public void RenderPresent(
        ISceneRenderer? sceneRenderer,
        in SceneFrameState state,
        StageLayerMode layerMode = StageLayerMode.Together,
        in PerimeterLightOptions lightOptions = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_gpu.RecoverIfDeviceLost())
        {
            ReleaseSwapChainResources();
            InitializeCompositionSwapChain();
        }

        if (_backBufferTarget is null || _swapChain is null)
        {
            return;
        }

        StageBackgroundMode bgMode = _mode == LiveStageWindowMode.ClickThroughOverlay
            ? StageBackgroundMode.TransparentOverlay
            : StageBackgroundMode.OpaqueStage;

        _compositor.RenderFrame(_backBufferTarget, sceneRenderer, in state, layerMode, bgMode, in lightOptions);

        SharpGen.Runtime.Result presentResult = _swapChain.Present(1, PresentFlags.None);
        if (presentResult.Failure && _gpu.RecoverIfDeviceLost())
        {
            ReleaseSwapChainResources();
            InitializeCompositionSwapChain();
        }
    }

    public int RunLoop(
        ISceneRenderer? sceneRenderer,
        LyricDocument document,
        PalettePreset palette,
        MediaClock clock,
        StageLayerMode layerMode = StageLayerMode.Together,
        PerimeterLightOptions lightOptions = default,
        double? maxRunSeconds = null,
        string? playWavPath = null)
    {
        Show();

        SoundPlayer? player = null;
        if (!string.IsNullOrEmpty(playWavPath) && File.Exists(playWavPath))
        {
            try
            {
                player = new SoundPlayer(playWavPath);
                player.PlayLooping();
            }
            catch
            {
                player?.Dispose();
                player = null;
            }
        }

        Stopwatch wallTimer = Stopwatch.StartNew();
        int renderedFrames = 0;
        bool isDemo = string.Equals(document.TrackId, DemoFixture.DemoTrackId, StringComparison.Ordinal);

        try
        {
            while (!_closeRequested)
            {
                while (PeekMessageW(out MSG msg, IntPtr.Zero, 0, 0, 1))
                {
                    if (msg.message == 0x0012) // WM_QUIT
                    {
                        _closeRequested = true;
                        break;
                    }
                    TranslateMessage(ref msg);
                    DispatchMessageW(ref msg);
                }

                if (_closeRequested)
                {
                    break;
                }

                if (maxRunSeconds.HasValue && wallTimer.Elapsed.TotalSeconds >= maxRunSeconds.Value)
                {
                    break;
                }

                MediaClockSnapshot snap = clock.Sample();
                (float env, float trans) = isDemo
                    ? DemoFixture.EvaluateDemoAudioMetrics(snap.EffectiveLyricTimeSeconds)
                    : (0f, 0f);

                SceneFrameState state = new(
                    Document: document,
                    TimeSeconds: snap.EffectiveLyricTimeSeconds,
                    IsPaused: snap.IsPaused,
                    WidthDip: _widthPx / _dpiScale,
                    HeightDip: _heightPx / _dpiScale,
                    DpiScale: _dpiScale,
                    TextSizeScale: 1f,
                    FontFamilyName: Rendering.Text.TextLayoutCache.DefaultFontFamily,
                    Palette: palette,
                    ReducedMotion: false,
                    DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
                    AudioEnvelope: env,
                    AudioTransient: trans);

                RenderPresent(sceneRenderer, in state, layerMode, in lightOptions);
                renderedFrames++;
            }
        }
        finally
        {
            player?.Stop();
            player?.Dispose();
        }

        return renderedFrames;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;

        ReleaseSwapChainResources();

        if (_hwnd != IntPtr.Zero)
        {
            s_instances.Remove(_hwnd);
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    private void InitializeCompositionSwapChain()
    {
        using IDXGIAdapter adapter = _gpu.DxgiDevice.GetAdapter();
        using IDXGIFactory2 factory2 = adapter.GetParent<IDXGIFactory2>();

        SwapChainDescription1 scDesc = new()
        {
            Width = (uint)_widthPx,
            Height = (uint)_heightPx,
            Format = Format.B8G8R8A8_UNorm,
            Stereo = false,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage = Usage.RenderTargetOutput,
            BufferCount = 2,
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipSequential,
            AlphaMode = _mode == LiveStageWindowMode.ClickThroughOverlay
                ? Vortice.DXGI.AlphaMode.Premultiplied
                : Vortice.DXGI.AlphaMode.Ignore,
            Flags = SwapChainFlags.None
        };

        _swapChain = factory2.CreateSwapChainForComposition(_gpu.D3DDevice, scDesc);

        using IDXGISurface surface = _swapChain.GetBuffer<IDXGISurface>(0);
        float dpi = 96f * _dpiScale;
        BitmapProperties1 bmpProps = new(
            new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            dpi,
            dpi,
            BitmapOptions.Target | BitmapOptions.CannotDraw);

        _backBufferTarget = _gpu.D2DContext.CreateBitmapFromDxgiSurface(surface, bmpProps);

        DComp.DCompositionCreateDevice(_gpu.DxgiDevice, out _dcompDevice).CheckError();
        _dcompDevice!.CreateTargetForHwnd(_hwnd, topmost: true, out _dcompTarget).CheckError();
        _dcompDevice.CreateVisual(out _dcompVisual).CheckError();
        _dcompVisual!.SetContent(_swapChain).CheckError();
        _dcompTarget!.SetRoot(_dcompVisual).CheckError();
        _dcompDevice.Commit().CheckError();
    }

    private void ReleaseSwapChainResources()
    {
        _backBufferTarget?.Dispose();
        _backBufferTarget = null;
        _dcompVisual?.Dispose();
        _dcompVisual = null;
        _dcompTarget?.Dispose();
        _dcompTarget = null;
        _dcompDevice?.Dispose();
        _dcompDevice = null;
        _swapChain?.Dispose();
        _swapChain = null;
    }

    private static void EnsureWindowClass()
    {
        if (s_classRegistered)
        {
            return;
        }

        s_wndProcPin = StaticWndProc;
        WNDCLASSEXW wc = new()
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
            style = 0,
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProcPin),
            hInstance = GetModuleHandleW(null),
            hCursor = IntPtr.Zero,
            lpszClassName = WindowClassName
        };

        ushort atom = RegisterClassExW(ref wc);
        if (atom == 0 && Marshal.GetLastWin32Error() != 1410) // ERROR_CLASS_ALREADY_EXISTS
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "RegisterClassExW failed.");
        }

        s_classRegistered = true;
    }

    private static IntPtr StaticWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (s_instances.TryGetValue(hwnd, out DirectCompositionStageWindow? window))
        {
            switch (msg)
            {
                case WM_MOUSEACTIVATE:
                    if (window._mode == LiveStageWindowMode.ClickThroughOverlay)
                    {
                        return (IntPtr)MA_NOACTIVATE;
                    }
                    break;

                case WM_NCHITTEST:
                    if (window._mode == LiveStageWindowMode.ClickThroughOverlay)
                    {
                        return (IntPtr)HTTRANSPARENT;
                    }
                    break;

                case WM_KEYDOWN:
                    if ((int)wParam == VK_ESCAPE)
                    {
                        window._closeRequested = true;
                        return IntPtr.Zero;
                    }
                    break;

                case WM_DPICHANGED:
                    uint newDpi = (uint)((ulong)wParam & 0xFFFF);
                    if (newDpi > 0)
                    {
                        window._dpiScale = newDpi / 96f;
                    }
                    break;

                case WM_CLOSE:
                case WM_DESTROY:
                    window._closeRequested = true;
                    return IntPtr.Zero;
            }
        }

        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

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

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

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

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandleW(string? lpModuleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtrW(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool PeekMessageW(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DispatchMessageW(ref MSG lpMsg);
}
