using System.ComponentModel;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Rendering;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectComposition;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Afterlight.Host.Stage;

public enum ImmersiveStripAction
{
    TogglePlayPause,
    SwitchToClickThroughOverlay,
    OpenStudio,
    ExitImmersiveFullscreen
}

/// <summary>
/// Abstraction for a per-display live presentation stage surface so <see cref="MultiMonitorStageHost"/>
/// works seamlessly across real DirectComposition HWNDs and deterministic headless integration tests.
/// </summary>
public interface IStageOutputSurface : IDisposable
{
    string StableId { get; }
    IntPtr Handle { get; }
    PresentationSurfaceMode SurfaceMode { get; }
    ScreenRectPx BoundsPx { get; }
    double DpiScale { get; }
    uint ExtendedWindowStyles { get; }
    bool IsVisible { get; }
    bool IsHudVisible { get; }

    event EventHandler<ImmersiveStripAction>? ImmersiveActionRequested;

    void UpdatePlacement(ScreenRectPx boundsPx, double dpiScale);
    void Show();
    void Hide();

    void RenderFrame(
        ISceneRenderer? sceneRenderer,
        in SceneFrameState state,
        StageLayerMode layerMode,
        in PerimeterLightOptions lightOptions);
}

/// <summary>
/// Real Win32 + DirectComposition + DXGI per-monitor stage surface supporting:
/// 1. Transparent click-through desktop overlay (<c>WS_EX_NOREDIRECTIONBITMAP | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE</c>).
/// 2. Pure <c>#000000</c> borderless OLED <see cref="PresentationSurfaceMode.ImmersiveFullscreen"/> stage with zero baked-in chrome,
///    <c>Escape</c> to exit, and a temporary floating HUD control strip revealed on mouse movement and hidden after <c>2.0s</c> of inactivity.
/// </summary>
public sealed class DirectCompositionOutputSurface : IStageOutputSurface
{
    public const double ImmersiveHudHideDelaySeconds = 2.5;
    public const double EscHintDurationSeconds = 3.0;
    private static bool s_escHintConsumed;

    private const uint WS_POPUP = 0x80000000u;
    private const uint WS_EX_TOPMOST = 0x00000008u;
    private const uint WS_EX_TRANSPARENT = 0x00000020u;
    private const uint WS_EX_TOOLWINDOW = 0x00000080u;
    private const uint WS_EX_LAYERED = 0x00080000u;
    private const uint WS_EX_NOREDIRECTIONBITMAP = 0x00200000u;
    private const uint WS_EX_NOACTIVATE = 0x08000000u;

    private const int SW_HIDE = 0;
    private const int SW_SHOWNORMAL = 1;
    private const int SW_SHOWNOACTIVATE = 4;
    private const uint SWP_NOZORDER = 0x0004u;
    private const uint SWP_NOACTIVATE = 0x0010u;

    private const uint WM_DESTROY = 0x0002;
    private const uint WM_PAINT = 0x000F;
    private const uint WM_CLOSE = 0x0010;
    private const uint WM_ERASEBKGND = 0x0014;
    private const uint WM_SETCURSOR = 0x0020;
    private const uint WM_MOUSEACTIVATE = 0x0021;
    private const uint WM_NCHITTEST = 0x0084;
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_MOUSEMOVE = 0x0200;
    private const uint WM_LBUTTONDOWN = 0x0201;
    private const int VK_F11 = 0x7A;

    private const int VK_ESCAPE = 0x1B;
    private const int VK_SPACE = 0x20;
    private const int MA_NOACTIVATE = 3;
    private const int HTTRANSPARENT = -1;

    private static readonly string WindowClassName = "AfterlightHostDCompStageClass";
    private static readonly object s_classLock = new();
    private static bool s_classRegistered;
    private static WndProcDelegate? s_wndProcPin;
    private static readonly Dictionary<IntPtr, DirectCompositionOutputSurface> s_byHwnd = [];

    private readonly GpuRenderDevice _gpu;
    private readonly StageCompositor _compositor;
    private readonly PresentationSurfaceMode _mode;

    private IntPtr _hwnd;
    private IDXGISwapChain1? _swapChain;
    private ID2D1Bitmap1? _backBufferTarget;
    private IDCompositionDevice? _dcompDevice;
    private IDCompositionTarget? _dcompTarget;
    private IDCompositionVisual? _dcompVisual;

    private ScreenRectPx _boundsPx;
    private double _dpiScale;
    private bool _isVisible;
    private long _lastMouseActivityTick = -1;
    private long _firstShowHintStartTick = -1;
    private int _lastMouseX = int.MinValue;
    private int _lastMouseY = int.MinValue;
    private readonly Rect[] _hudButtonRectsDip = new Rect[4];
    private bool _disposed;

    public DirectCompositionOutputSurface(
        string stableId,
        GpuRenderDevice gpu,
        StageCompositor compositor,
        PresentationSurfaceMode mode,
        ScreenRectPx boundsPx,
        double dpiScale)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stableId);
        _gpu = gpu ?? throw new ArgumentNullException(nameof(gpu));
        _compositor = compositor ?? throw new ArgumentNullException(nameof(compositor));
        StableId = stableId;
        _mode = mode;
        _boundsPx = NormalizeBounds(boundsPx);
        _dpiScale = dpiScale > 0.05 ? dpiScale : 1.0;

        EnsureWindowClassRegistered();

        uint exStyle = WS_EX_NOREDIRECTIONBITMAP | WS_EX_TOPMOST;
        if (mode == PresentationSurfaceMode.ClickThroughOverlay)
        {
            exStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        }

        _hwnd = CreateWindowExW(
            exStyle,
            WindowClassName,
            "Afterlight Stage",
            WS_POPUP,
            _boundsPx.X,
            _boundsPx.Y,
            _boundsPx.Width,
            _boundsPx.Height,
            IntPtr.Zero,
            IntPtr.Zero,
            GetModuleHandleW(null),
            IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed creating DirectComposition stage HWND.");
        }

        lock (s_classLock)
        {
            s_byHwnd[_hwnd] = this;
        }

        InitializeSwapChain();
    }

    public event EventHandler<ImmersiveStripAction>? ImmersiveActionRequested;

    public string StableId { get; }
    public IntPtr Handle => _hwnd;
    public PresentationSurfaceMode SurfaceMode => _mode;
    public ScreenRectPx BoundsPx => _boundsPx;
    public double DpiScale => _dpiScale;
    public bool IsVisible => _isVisible;

    public uint ExtendedWindowStyles => _hwnd != IntPtr.Zero ? (uint)GetWindowLongPtrW(_hwnd, -20) : 0u;

    public bool IsHudVisible
    {
        get
        {
            if (_mode != PresentationSurfaceMode.ImmersiveFullscreen || _lastMouseActivityTick < 0)
            {
                return false;
            }

            double elapsed = (double)(Stopwatch.GetTimestamp() - _lastMouseActivityTick) / Stopwatch.Frequency;
            return elapsed >= 0.0 && elapsed <= ImmersiveHudHideDelaySeconds;
        }
    }

    /// <summary>
    /// Simulates or records mouse movement inside the immersive stage (used by Win32 <c>WM_MOUSEMOVE</c> and tests).
    /// </summary>
    public void NotifyPointerMoved(int clientXPx, int clientYPx)
    {
        if (_mode != PresentationSurfaceMode.ImmersiveFullscreen)
        {
            return;
        }

        if (_lastMouseX == int.MinValue ||
            Math.Abs(clientXPx - _lastMouseX) > 2 ||
            Math.Abs(clientYPx - _lastMouseY) > 2)
        {
            _lastMouseX = clientXPx;
            _lastMouseY = clientYPx;
            _lastMouseActivityTick = Stopwatch.GetTimestamp();
        }
    }

    public void UpdatePlacement(ScreenRectPx boundsPx, double dpiScale)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ScreenRectPx norm = NormalizeBounds(boundsPx);
        double safeScale = dpiScale > 0.05 ? dpiScale : 1.0;

        bool sizeChanged = norm.Width != _boundsPx.Width || norm.Height != _boundsPx.Height;
        bool posChanged = norm.X != _boundsPx.X || norm.Y != _boundsPx.Y;
        bool scaleChanged = Math.Abs(safeScale - _dpiScale) > 0.005;

        _boundsPx = norm;
        _dpiScale = safeScale;

        if ((posChanged || sizeChanged) && _hwnd != IntPtr.Zero)
        {
            SetWindowPos(_hwnd, IntPtr.Zero, norm.X, norm.Y, norm.Width, norm.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        }

        if (sizeChanged || scaleChanged)
        {
            ReleaseSwapChain();
            InitializeSwapChain();
        }
    }

    public void Show()
    {
        if (_hwnd == IntPtr.Zero || _isVisible)
        {
            return;
        }

        ShowWindow(
            _hwnd,
            _mode == PresentationSurfaceMode.ClickThroughOverlay ? SW_SHOWNOACTIVATE : SW_SHOWNORMAL);
        _isVisible = true;
        if (_mode == PresentationSurfaceMode.ImmersiveFullscreen && !s_escHintConsumed)
        {
            s_escHintConsumed = true;
            _firstShowHintStartTick = Stopwatch.GetTimestamp();
        }
    }

    public void Hide()
    {
        if (_hwnd == IntPtr.Zero || !_isVisible)
        {
            return;
        }

        ShowWindow(_hwnd, SW_HIDE);
        _isVisible = false;
    }

    public void RenderFrame(
        ISceneRenderer? sceneRenderer,
        in SceneFrameState state,
        StageLayerMode layerMode,
        in PerimeterLightOptions lightOptions)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_gpu.RenderSyncRoot)
        {
            if (_gpu.RecoverIfDeviceLost())
            {
                ReleaseSwapChain();
                InitializeSwapChain();
            }

            if (_backBufferTarget is null || _swapChain is null)
            {
                return;
            }

            StageBackgroundMode bgMode = _mode == PresentationSurfaceMode.ClickThroughOverlay
                ? StageBackgroundMode.TransparentOverlay
                : StageBackgroundMode.OpaqueStage;

            // Immersive mode defaults strictly to pure OLED #000000 background with zero permanent chrome!
            SceneFrameState effectiveState = _mode == PresentationSurfaceMode.ImmersiveFullscreen
                ? state with { Palette = state.Palette with { Background = RgbaColor.Black } }
                : state;

            _compositor.RenderFrame(_backBufferTarget, sceneRenderer, in effectiveState, layerMode, bgMode, in lightOptions);

            // In ImmersiveFullscreen ONLY, draw the auto-hiding glass HUD (2.5s) and/or 3.0s first-use "Esc to exit" hint.
            float escHintAlpha = EvaluateEscHintAlpha();
            if (IsHudVisible || escHintAlpha > 0.01f)
            {
                DrawImmersiveHudOverlay(in effectiveState, escHintAlpha, sceneRenderer?.DisplayName ?? "Afterlight", lightOptions.Glow > 0.01f);
            }

            SharpGen.Runtime.Result presentHr = _swapChain.Present(0, PresentFlags.None);
            if (presentHr.Failure && _gpu.RecoverIfDeviceLost())
            {
                ReleaseSwapChain();
                InitializeSwapChain();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;

        ReleaseSwapChain();

        if (_hwnd != IntPtr.Zero)
        {
            lock (s_classLock)
            {
                s_byHwnd.Remove(_hwnd);
            }
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    private float EvaluateEscHintAlpha()
    {
        if (_mode != PresentationSurfaceMode.ImmersiveFullscreen || _firstShowHintStartTick < 0)
        {
            return 0f;
        }
        double elapsed = (double)(Stopwatch.GetTimestamp() - _firstShowHintStartTick) / Stopwatch.Frequency;
        if (elapsed < 0.0 || elapsed > EscHintDurationSeconds)
        {
            return 0f;
        }
        if (elapsed < 0.25) return (float)(elapsed / 0.25);
        if (elapsed > EscHintDurationSeconds - 0.45) return (float)Math.Clamp((EscHintDurationSeconds - elapsed) / 0.45, 0.0, 1.0);
        return 1f;
    }

    private void DrawImmersiveHudOverlay(in SceneFrameState state, float escHintAlpha, string activeStyleName, bool lightOn)
    {
        if (_backBufferTarget is null)
        {
            return;
        }

        float hudFade = 0f;
        if (IsHudVisible)
        {
            double elapsed = (double)(Stopwatch.GetTimestamp() - _lastMouseActivityTick) / Stopwatch.Frequency;
            hudFade = elapsed > (ImmersiveHudHideDelaySeconds - 0.30)
                ? (float)Math.Clamp((ImmersiveHudHideDelaySeconds - elapsed) / 0.30, 0.0, 1.0)
                : 1f;
        }

        if (hudFade <= 0.01f && escHintAlpha <= 0.01f)
        {
            return;
        }

        ID2D1DeviceContext ctx = _gpu.D2DContext;
        float dpi = (float)(96.0 * _dpiScale);
        ctx.Target = _backBufferTarget;
        ctx.SetDpi(dpi, dpi);
        ctx.Transform = Matrix3x2.Identity;

        ctx.BeginDraw();
        try
        {
            DrawImmersiveHudBar(ctx, _gpu.WriteFactory, _compositor.TextCache, in state, hudFade, escHintAlpha, activeStyleName, lightOn, _hudButtonRectsDip);
        }
        finally
        {
            ctx.EndDraw();
            ctx.Target = null;
        }
    }

    /// <summary>
    /// Pure Direct2D Lumn/Verci glass Fullscreen HUD (Bible U5) rendered directly on the DXGI surface
    /// (zero WPF airspace issues). Shared between live Fullscreen surfaces and Stage 5A QA captures.
    /// </summary>
    public static void DrawImmersiveHudBar(
        ID2D1DeviceContext ctx,
        IDWriteFactory writeFactory,
        Afterlight.Rendering.Text.TextLayoutCache textCache,
        in SceneFrameState state,
        float hudFade,
        float escHintAlpha,
        string activeStyleName,
        bool lightOn,
        Span<Rect> outButtonRects)
    {
        float w = state.WidthDip;
        float h = state.HeightDip;

        // 1. One-time top-center "Esc to exit" glass hint pill (3 s on first fullscreen use)
        if (escHintAlpha > 0.01f)
        {
            const float hintW = 216f;
            const float hintH = 34f;
            float hx = (w - hintW) * 0.5f;
            float hy = 28f;
            using ID2D1SolidColorBrush hBg = ctx.CreateSolidColorBrush(new Color4(0.07f, 0.08f, 0.11f, 0.86f * escHintAlpha));
            using ID2D1SolidColorBrush hStroke = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 0.16f * escHintAlpha));
            using ID2D1SolidColorBrush hText = ctx.CreateSolidColorBrush(new Color4(0.95f, 0.96f, 0.99f, 0.92f * escHintAlpha));

            var hr = new RoundedRectangle(new System.Drawing.RectangleF(hx, hy, hintW, hintH), 17f, 17f);
            ctx.FillRoundedRectangle(hr, hBg);
            ctx.DrawRoundedRectangle(hr, hStroke, 1f);

            IDWriteTextFormat hf = textCache.GetOrCreateFormat("Inter", 12f, FontWeight.Medium, Vortice.DirectWrite.FontStyle.Normal);
            using IDWriteTextLayout hl = writeFactory.CreateTextLayout("Press Esc to exit fullscreen", hf, hintW, hintH);
            hl.TextAlignment = Vortice.DirectWrite.TextAlignment.Center;
            hl.ParagraphAlignment = ParagraphAlignment.Center;
            ctx.DrawTextLayout(new Vector2(hx, hy), hl, hText);
        }

        if (hudFade <= 0.01f)
        {
            return;
        }

        // 2. Bottom glass HUD bar (art emblem, title/artist, live seek progress, style & light chips, 4 interactive controls)
        float barW = MathF.Min(w - 48f, 820f);
        const float barH = 74f;
        float bx = (w - barW) * 0.5f;
        float by = MathF.Max(24f, h - barH - 34f);

        using ID2D1SolidColorBrush glassBg = ctx.CreateSolidColorBrush(new Color4(0.068f, 0.074f, 0.102f, 0.90f * hudFade));
        using ID2D1SolidColorBrush strokeBrush = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 0.14f * hudFade));
        using ID2D1SolidColorBrush hiLine = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 0.10f * hudFade));
        using ID2D1SolidColorBrush accentRose = ctx.CreateSolidColorBrush(new Color4(1.0f, 0.56f, 0.66f, 0.95f * hudFade));
        using ID2D1SolidColorBrush accentViolet = ctx.CreateSolidColorBrush(new Color4(0.54f, 0.48f, 1.0f, 0.95f * hudFade));
        using ID2D1SolidColorBrush text1 = ctx.CreateSolidColorBrush(new Color4(0.96f, 0.96f, 0.99f, 0.96f * hudFade));
        using ID2D1SolidColorBrush text2 = ctx.CreateSolidColorBrush(new Color4(0.70f, 0.72f, 0.80f, 0.84f * hudFade));
        using ID2D1SolidColorBrush pillBg = ctx.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 0.065f * hudFade));
        using ID2D1SolidColorBrush exitBg = ctx.CreateSolidColorBrush(new Color4(1.0f, 0.56f, 0.66f, 0.22f * hudFade));

        var barRect = new RoundedRectangle(new System.Drawing.RectangleF(bx, by, barW, barH), 20f, 20f);
        ctx.FillRoundedRectangle(barRect, glassBg);
        ctx.DrawRoundedRectangle(barRect, strokeBrush, 1f);
        ctx.DrawLine(new Vector2(bx + 20f, by + 1f), new Vector2(bx + barW - 20f, by + 1f), hiLine, 1f);

        // Album / accent emblem square (42x42)
        float artX = bx + 16f;
        float artY = by + 16f;
        var artRr = new RoundedRectangle(new System.Drawing.RectangleF(artX, artY, 42f, 42f), 10f, 10f);
        ctx.FillRoundedRectangle(artRr, accentViolet);
        ctx.FillEllipse(new Ellipse(new Vector2(artX + 21f, artY + 21f), 11f, 11f), accentRose);

        // Track title + artist + style/light chips
        IDWriteTextFormat titleFmt = textCache.GetOrCreateFormat("Inter", 13.5f, FontWeight.SemiBold, Vortice.DirectWrite.FontStyle.Normal);
        IDWriteTextFormat subFmt = textCache.GetOrCreateFormat("Inter", 11.0f, FontWeight.Normal, Vortice.DirectWrite.FontStyle.Normal);
        IDWriteTextFormat btnFmt = textCache.GetOrCreateFormat("Inter", 11.5f, FontWeight.Medium, Vortice.DirectWrite.FontStyle.Normal);

        string title = string.IsNullOrWhiteSpace(state.Document.Title) ? "Afterlight" : state.Document.Title;
        string artist = string.IsNullOrWhiteSpace(state.Document.Artist) ? "Live Session" : state.Document.Artist;
        float metaX = artX + 54f;
        float metaW = 210f;

        using (IDWriteTextLayout tl = writeFactory.CreateTextLayout(title, titleFmt, metaW, 20f))
        {
            ctx.DrawTextLayout(new Vector2(metaX, by + 14f), tl, text1);
        }
        using (IDWriteTextLayout al = writeFactory.CreateTextLayout($"{artist} · {activeStyleName}", subFmt, metaW + 30f, 18f))
        {
            ctx.DrawTextLayout(new Vector2(metaX, by + 35f), al, text2);
        }

        // Live seek progress line under title/artist
        float seekX = metaX;
        float seekY = by + 57f;
        float seekW = 225f;
        double dur = Math.Max(1.0, state.Document.DurationSeconds);
        float progress = (float)Math.Clamp(state.TimeSeconds / dur, 0.0, 1.0);
        ctx.FillRoundedRectangle(new RoundedRectangle(new System.Drawing.RectangleF(seekX, seekY, seekW, 3.5f), 1.75f, 1.75f), pillBg);
        ctx.FillRoundedRectangle(new RoundedRectangle(new System.Drawing.RectangleF(seekX, seekY, MathF.Max(4f, seekW * progress), 3.5f), 1.75f, 1.75f), accentRose);

        // Status chip (Light On/Off)
        float chipX = bx + barW - 418f;
        float chipY = by + 21f;
        var chipRect = new RoundedRectangle(new System.Drawing.RectangleF(chipX, chipY, 76f, 32f), 16f, 16f);
        ctx.FillRoundedRectangle(chipRect, pillBg);
        ctx.DrawRoundedRectangle(chipRect, strokeBrush, 1f);
        using (IDWriteTextLayout cl = writeFactory.CreateTextLayout(lightOn ? "● Light" : "○ Light", subFmt, 76f, 32f))
        {
            cl.TextAlignment = Vortice.DirectWrite.TextAlignment.Center;
            cl.ParagraphAlignment = ParagraphAlignment.Center;
            ctx.DrawTextLayout(new Vector2(chipX, chipY), cl, lightOn ? accentRose : text2);
        }

        // 4 interactive glass pills: [Play/Pause] [Overlay] [Studio] [Exit (Esc)]
        string[] labels = [state.IsPaused ? "▶ Play" : "⏸ Pause", "Overlay", "Studio", "Exit (Esc)"];
        float btnStartX = bx + barW - 332f;
        const float btnW = 76f;
        const float btnGap = 6f;
        const float btnH = 34f;
        float btnY = by + 20f;

        for (int i = 0; i < 4; i++)
        {
            float x0 = btnStartX + i * (btnW + btnGap);
            float wCur = i == 3 ? 82f : btnW;
            var r = new Rect(x0, btnY, wCur, btnH);
            if (i < outButtonRects.Length)
            {
                outButtonRects[i] = r;
            }

            var rr = new RoundedRectangle(new System.Drawing.RectangleF(x0, btnY, wCur, btnH), 17f, 17f);
            ctx.FillRoundedRectangle(rr, i == 3 ? exitBg : pillBg);
            ctx.DrawRoundedRectangle(rr, i == 3 ? accentRose : strokeBrush, 1f);

            using IDWriteTextLayout bl = writeFactory.CreateTextLayout(labels[i], btnFmt, wCur, btnH);
            bl.TextAlignment = Vortice.DirectWrite.TextAlignment.Center;
            bl.ParagraphAlignment = ParagraphAlignment.Center;
            ctx.DrawTextLayout(new Vector2(x0, btnY), bl, text1);
        }
    }

    private void HandleHudLeftClick(int clientXPx, int clientYPx)
    {
        if (!IsHudVisible)
        {
            // Moving/clicking wakes the HUD first if it was hidden.
            NotifyPointerMoved(clientXPx, clientYPx);
            return;
        }

        float xDip = (float)(clientXPx / _dpiScale);
        float yDip = (float)(clientYPx / _dpiScale);

        ImmersiveStripAction[] actions =
        [
            ImmersiveStripAction.TogglePlayPause,
            ImmersiveStripAction.SwitchToClickThroughOverlay,
            ImmersiveStripAction.OpenStudio,
            ImmersiveStripAction.ExitImmersiveFullscreen
        ];

        for (int i = 0; i < _hudButtonRectsDip.Length; i++)
        {
            Rect r = _hudButtonRectsDip[i];
            if (xDip >= r.Left && xDip <= r.Right && yDip >= r.Top && yDip <= r.Bottom)
            {
                ImmersiveActionRequested?.Invoke(this, actions[i]);
                return;
            }
        }
    }

    private void InitializeSwapChain()
    {
        using IDXGIAdapter adapter = _gpu.DxgiDevice.GetAdapter();
        using IDXGIFactory2 factory2 = adapter.GetParent<IDXGIFactory2>();

        var desc = new SwapChainDescription1
        {
            Width = (uint)_boundsPx.Width,
            Height = (uint)_boundsPx.Height,
            Format = Format.B8G8R8A8_UNorm,
            Stereo = false,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage = Usage.RenderTargetOutput,
            BufferCount = 2,
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipSequential,
            // DirectComposition swap chains require Premultiplied alpha (ImmersiveFullscreen clears to opaque #000000).
            AlphaMode = Vortice.DXGI.AlphaMode.Premultiplied,
            Flags = SwapChainFlags.None
        };

        _swapChain = factory2.CreateSwapChainForComposition(_gpu.D3DDevice, desc);

        using IDXGISurface surface = _swapChain.GetBuffer<IDXGISurface>(0);
        float dpi = (float)(96.0 * _dpiScale);
        var bmpProps = new BitmapProperties1(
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

    private void ReleaseSwapChain()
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

    private static ScreenRectPx NormalizeBounds(ScreenRectPx r) =>
        new(r.X, r.Y, Math.Max(64, r.Width), Math.Max(64, r.Height));

    private static void EnsureWindowClassRegistered()
    {
        lock (s_classLock)
        {
            if (s_classRegistered)
            {
                return;
            }

            s_wndProcPin = StaticWndProc;
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProcPin),
                hInstance = GetModuleHandleW(null),
                lpszClassName = WindowClassName
            };

            ushort atom = RegisterClassExW(ref wc);
            if (atom == 0 && Marshal.GetLastWin32Error() != 1410)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "RegisterClassExW failed for stage surface.");
            }

            s_classRegistered = true;
        }
    }

    private static IntPtr StaticWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        DirectCompositionOutputSurface? surface;
        lock (s_classLock)
        {
            s_byHwnd.TryGetValue(hwnd, out surface);
        }

        if (surface is not null)
        {
            switch (msg)
            {
                case WM_MOUSEACTIVATE:
                    if (surface._mode == PresentationSurfaceMode.ClickThroughOverlay)
                    {
                        return (IntPtr)MA_NOACTIVATE;
                    }
                    break;

                case WM_NCHITTEST:
                    if (surface._mode == PresentationSurfaceMode.ClickThroughOverlay)
                    {
                        return (IntPtr)HTTRANSPARENT;
                    }
                    break;

                case WM_MOUSEMOVE:
                    if (surface._mode == PresentationSurfaceMode.ImmersiveFullscreen)
                    {
                        int mx = (short)((long)lParam & 0xFFFF);
                        int my = (short)(((long)lParam >> 16) & 0xFFFF);
                        surface.NotifyPointerMoved(mx, my);
                    }
                    break;

                case WM_LBUTTONDOWN:
                    if (surface._mode == PresentationSurfaceMode.ImmersiveFullscreen)
                    {
                        int cx = (short)((long)lParam & 0xFFFF);
                        int cy = (short)(((long)lParam >> 16) & 0xFFFF);
                        surface.HandleHudLeftClick(cx, cy);
                        return IntPtr.Zero;
                    }
                    break;

                case WM_ERASEBKGND:
                    return (IntPtr)1;

                case WM_PAINT:
                    ValidateRect(hwnd, IntPtr.Zero);
                    return IntPtr.Zero;

                case WM_SETCURSOR:
                    if (surface._mode == PresentationSurfaceMode.ImmersiveFullscreen && !surface.IsHudVisible)
                    {
                        SetCursor(IntPtr.Zero);
                        return (IntPtr)1;
                    }
                    break;

                case WM_KEYDOWN:
                    if (surface._mode == PresentationSurfaceMode.ImmersiveFullscreen)
                    {
                        int vk = (int)wParam;
                        if (vk == VK_ESCAPE || vk == VK_F11)
                        {
                            surface.ImmersiveActionRequested?.Invoke(surface, ImmersiveStripAction.ExitImmersiveFullscreen);
                            return IntPtr.Zero;
                        }
                        if (vk == VK_SPACE)
                        {
                            surface.ImmersiveActionRequested?.Invoke(surface, ImmersiveStripAction.TogglePlayPause);
                            return IntPtr.Zero;
                        }
                    }
                    break;

                case WM_CLOSE:
                    surface.ImmersiveActionRequested?.Invoke(surface, ImmersiveStripAction.ExitImmersiveFullscreen);
                    return IntPtr.Zero;

                case WM_DESTROY:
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

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtrW(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern bool ValidateRect(IntPtr hWnd, IntPtr lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr SetCursor(IntPtr hCursor);
}
