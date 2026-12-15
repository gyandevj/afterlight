using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Afterlight.App.Stage;
using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Host;
using Afterlight.Host.Stage;
using Afterlight.Host.SystemServices;
using Afterlight.Media;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Rendering.Text;
using Afterlight.Studio.Capture;
using Afterlight.Studio.Models;

namespace Afterlight.App;

public static class Program
{
    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight, IntPtr hdcSrc, int nXSrc, int nYSrc, uint dwRop);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    private const uint SRCCOPY = 0x00CC0020u;
    private const uint CAPTUREBLT = 0x40000000u;

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0)
        {
            AttachConsole(-1);
        }

        try
        {
            if (HasFlag(args, "--help") || HasFlag(args, "-h"))
            {
                PrintHelp();
                return 0;
            }

            if (HasFlag(args, "--generate-demo-wav"))
            {
                string wavOut = GetOption(args, "--output") ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Afterlight",
                    "Cache",
                    "afterlight-demo-01.wav");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(wavOut))!);
                File.WriteAllBytes(Path.GetFullPath(wavOut), DemoFixture.GenerateProceduralDemoWavBytes());
                Console.WriteLine($"Wrote procedural 20s demo WAV: {Path.GetFullPath(wavOut)}");
                return 0;
            }

            if (HasFlag(args, "--render-frame"))
            {
                return ExecuteRenderFrame(args);
            }

            if (HasFlag(args, "--render-video"))
            {
                return ExecuteRenderVideo(args);
            }

            if (HasFlag(args, "--contact-sheet"))
            {
                return ExecuteContactSheet(args);
            }

            if (HasFlag(args, "--lab"))
            {
                var wpfApp = Application.Current ?? new Application();
                var lab = new Afterlight.Studio.Views.SceneLabWindow();
                wpfApp.Run(lab);
                return 0;
            }

            if (HasFlag(args, "--gallery"))
            {
                string? outPath = GetOption(args, "--out");
                if (!string.IsNullOrWhiteSpace(outPath))
                {
                    double dpi = ParseDouble(GetOption(args, "--dpi-scale"), 1.0);
                    FrameworkElement root = Afterlight.Studio.Views.ComponentGalleryWindow.BuildGalleryRoot();
                    StudioScreenshotCapture.CaptureElementToPng(root, 1280, 860, outPath, dpi);
                    Console.WriteLine($"Captured Component Gallery PNG: {Path.GetFullPath(outPath)}");
                    return 0;
                }

                var wpfApp = Application.Current ?? new Application();
                var gallery = new Afterlight.Studio.Views.ComponentGalleryWindow();
                wpfApp.Run(gallery);
                return 0;
            }

            if (HasFlag(args, "--capture-studio-qa"))
            {
                string outDir = GetOption(args, "--out") ?? Path.Combine(Environment.CurrentDirectory, "docs", "phase2", "qa", "studio");
                StudioScreenshotCapture.CaptureStage5AQaSuite(outDir);
                CaptureFullscreenHudStill(Path.Combine(outDir, "fullscreen-hud.png"));
                Console.WriteLine($"Captured Stage 5A Studio QA suite to: {Path.GetFullPath(outDir)}");
                return 0;
            }

            if (HasFlag(args, "--smoke-stage"))
            {
                return ExecuteLiveStage(args);
            }

            if (HasFlag(args, "--smoke-launch"))
            {
                return ExecuteSmokeLaunch(args);
            }

            return ExecuteInteractiveDesktopApp(args);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Afterlight Error] {ex.GetType().Name}: {ex.Message}");
            Console.Error.WriteLine(ex.StackTrace);
            return 1;
        }
    }

    private static int ExecuteInteractiveDesktopApp(string[] args)
    {
        string? customProfileDir = GetOption(args, "--profile-dir");
        string? instanceScope = string.IsNullOrWhiteSpace(customProfileDir) ? null : Path.GetFullPath(customProfileDir);

        using var singleInstance = new SingleInstanceCoordinator(instanceScope);
        if (!singleInstance.IsPrimaryInstance)
        {
            _ = singleInstance.SignalPrimaryInstanceAsync("OPEN_STUDIO").GetAwaiter().GetResult();
            return 0;
        }

        var settingsStore = new UserSettingsStore(customProfileDir);
        using var topologyProvider = new WindowsDisplayEnumerator();
        using var mediaSessionProvider = new WindowsGsmtcSessionProvider();

        var wpfApp = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

        using var appHost = new AfterlightApplicationHost(
            settingsStore,
            topologyProvider,
            mediaSessionProvider,
            enableNativeTrayIcon: true,
            enableGlobalShortcuts: true,
            enableDemoHardwareAudio: true);

        bool startInTray = HasFlag(args, "--tray") || settingsStore.Load().StartMinimizedInTray;
        using var bridge = new StudioHostBridge(
            appHost,
            enableBackgroundMediaDiscovery: true,
            startMinimizedInTray: startInTray,
            keepAliveInTray: true);

        singleInstance.SecondInstanceActivated += (_, _) => bridge.ReopenAndFocusStudio();
        bridge.ShutdownCompleted += (_, _) => wpfApp.Dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);

        if (startInTray)
        {
            bridge.CloseStudioToTray();
        }
        else
        {
            // Show Studio immediately on Frame 1 (Constellation + MidnightEmber running local 20s demo)!
            bridge.ShowInitialStudioWindow();
        }
        wpfApp.Run();

        return 0;
    }

    private static int ExecuteSmokeLaunch(string[] args)
    {
        string? customProfileDir = GetOption(args, "--profile-dir");
        string? studioScreenshotPath = GetOption(args, "--screenshot");
        string? desktopScreenshotPath = GetOption(args, "--desktop-screenshot");
        string? simulatedSingleSpec = GetOption(args, "--simulate-single-display");
        string? openPopoverArg = GetOption(args, "--popover");
        string? styleArg = GetOption(args, "--style");
        bool battery30 = HasFlag(args, "--battery-30fps");
        double runDurationSec = ParseDouble(GetOption(args, "--duration"), 0.90);

        var settingsStore = new UserSettingsStore(customProfileDir);

        using var realEnumerator = new WindowsDisplayEnumerator();
        IDisplayTopologyProvider topologyProvider = simulatedSingleSpec is not null
            ? CreateSimulatedSingleDisplayProvider(simulatedSingleSpec)
            : realEnumerator;

        using var mediaSessionProvider = new WindowsGsmtcSessionProvider();
        var wpfApp = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

        using var appHost = new AfterlightApplicationHost(
            settingsStore,
            topologyProvider,
            mediaSessionProvider,
            enableNativeTrayIcon: false,
            enableGlobalShortcuts: false,
            enableDemoHardwareAudio: false);

        using var bridge = new StudioHostBridge(appHost, enableBackgroundMediaDiscovery: false, keepAliveInTray: false);

        if (!string.IsNullOrWhiteSpace(styleArg) && SceneRegistry.TryParseStyleId(styleArg, out StyleId parsedStyle))
        {
            bridge.ViewModel.ApplyStyleLive(parsedStyle);
        }

        if (battery30)
        {
            bridge.ViewModel.BatteryMode30Fps = true;
        }

        if (!string.IsNullOrWhiteSpace(openPopoverArg) &&
            Enum.TryParse<StudioPopoverKind>(openPopoverArg, ignoreCase: true, out StudioPopoverKind popKind))
        {
            bridge.ViewModel.OpenPopover = popKind;
        }

        IntPtr fgBefore = GetForegroundWindow();
        bool bannerVisibleBeforeShow = bridge.StudioWindow.IsChooseDisplayBannerVisible;

        if (simulatedSingleSpec is null)
        {
            bridge.ShowInitialStudioWindow();
        }
        else
        {
            bridge.StudioWindow.RenderDeterministicSnapshotAt(5.90);
        }

        // Activate live ClickThroughOverlay presentation on real hardware when not simulating virtual display bounds!
        IntPtr fgBeforeOverlay = GetForegroundWindow();
        if (simulatedSingleSpec is null)
        {
            appHost.Routing.ShowPresentation();
        }
        IntPtr fgAfterOverlay = GetForegroundWindow();
        bool overlayPreservedFocus = simulatedSingleSpec is not null || (fgBeforeOverlay == fgAfterOverlay);

        var doneTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(Math.Max(0.25, runDurationSec))
        };

        PerformanceTelemetrySnapshot? telemetry = null;
        double studioWidthDip = bridge.StudioWindow.Width;
        double studioHeightDip = bridge.StudioWindow.Height;

        doneTimer.Tick += (_, _) =>
        {
            doneTimer.Stop();

            studioWidthDip = bridge.StudioWindow.Width;
            studioHeightDip = bridge.StudioWindow.Height;

            if (!string.IsNullOrWhiteSpace(studioScreenshotPath) && bridge.StudioWindow.Content is FrameworkElement contentEl)
            {
                double capW = studioWidthDip;
                double capH = studioHeightDip;
                double capDpi = appHost.Routing.ActiveDisplays.FirstOrDefault()?.DpiScale ?? 1.0;
                bridge.StudioWindow.RenderDeterministicSnapshotAt(5.90);
                StudioScreenshotCapture.CaptureElementToPng(contentEl, capW, capH, studioScreenshotPath, capDpi);
            }

            if (!string.IsNullOrWhiteSpace(desktopScreenshotPath) && simulatedSingleSpec is null)
            {
                DisplayMonitorInfo? mon = appHost.Routing.ActiveOutputs.FirstOrDefault()?.Monitor
                    ?? appHost.Routing.ActiveDisplays.FirstOrDefault();
                if (mon is not null)
                {
                    CaptureScreenRegionToPng(mon.BoundsPx, desktopScreenshotPath);
                }
            }

            telemetry = appHost.StageHost.CaptureTelemetrySnapshot();
            bridge.RequestFullApplicationShutdown();
            wpfApp.Shutdown();
        };

        doneTimer.Start();
        wpfApp.Run();

        _ = fgBefore;
        PerformanceTelemetrySnapshot snap = telemetry ?? appHost.StageHost.CaptureTelemetrySnapshot();
        Console.WriteLine(
            $"SmokeLaunch OK: cleanFirstLaunch={appHost.Routing.LastSettingsLoadResult.WasCleanFirstLaunch}, " +
            $"displays={appHost.Routing.ActiveDisplays.Count}, " +
            $"chooseDisplayBannerVisible={bannerVisibleBeforeShow}, " +
            $"overlayPreservedFocus={overlayPreservedFocus}, " +
            $"studioBoundsDip={studioWidthDip:F0}x{studioHeightDip:F0}, " +
            $"targetFps={snap.TargetFps}, frames={snap.TotalRenderedFrames}, dropped={snap.DroppedFrameCount}, " +
            $"avgMs={snap.AverageFrameTimeMs:F2}, p95Ms={snap.P95FrameTimeMs:F2}, p99Ms={snap.P99FrameTimeMs:F2}, " +
            $"cpuPct={snap.ProcessCpuPercent:F2}, memMb={snap.WorkingSetMegabytes:F1}, " +
            $"idleStoppedAfterShutdown={!appHost.StageHost.IsRenderLoopRunning}, " +
            $"gpu={snap.GpuAdapterDescription}");

        return 0;
    }

    private static IDisplayTopologyProvider CreateSimulatedSingleDisplayProvider(string spec)
    {
        // Format: "1366x768@1.0" or "1920x1080@1.5"
        string[] scaleParts = spec.Split('@', StringSplitOptions.TrimEntries);
        (int wPx, int hPx) = ParseSize(scaleParts[0]);
        double scale = scaleParts.Length > 1 ? ParseDouble(scaleParts[1], 1.0) : 1.0;
        int taskbarPx = (int)Math.Round(48 * scale);

        var monitor = DisplayMonitorInfo.Create(
            stableId: "simulated:single-laptop-panel",
            deviceName: @"\\.\DISPLAY1",
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, wPx, hPx),
            workAreaPx: new ScreenRectPx(0, 0, wPx, Math.Max(200, hPx - taskbarPx)),
            dpiScale: scale,
            refreshRateHz: 60);

        return new StaticSingleTopologyProvider(monitor);
    }

    private static void CaptureScreenRegionToPng(ScreenRectPx bounds, string outputPath)
    {
        string full = Path.GetFullPath(outputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);

        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = CreateCompatibleDC(screenDc);
        IntPtr hBmp = CreateCompatibleBitmap(screenDc, bounds.Width, bounds.Height);
        IntPtr oldObj = SelectObject(memDc, hBmp);

        try
        {
            _ = BitBlt(memDc, 0, 0, bounds.Width, bounds.Height, screenDc, bounds.X, bounds.Y, SRCCOPY | CAPTUREBLT);
            BitmapSource bmpSrc = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                hBmp,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmpSrc));
            using var fs = new FileStream(full, FileMode.Create, FileAccess.Write, FileShare.Read);
            encoder.Save(fs);
        }
        finally
        {
            _ = SelectObject(memDc, oldObj);
            _ = DeleteObject(hBmp);
            _ = DeleteDC(memDc);
            _ = ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private sealed class StaticSingleTopologyProvider(DisplayMonitorInfo monitor) : IDisplayTopologyProvider
    {
        public event EventHandler? TopologyChanged { add { } remove { } }
        public IReadOnlyList<DisplayMonitorInfo> GetActiveDisplays() => [monitor];
    }

    private static int ExecuteRenderFrame(string[] args)
    {
        string output = GetOption(args, "--output") ?? GetRequiredOption(args, "--out");
        (int widthPx, int heightPx) = ParseSize(GetOption(args, "--size") ?? "1920x1080");
        float dpiScale = ParseFloat(GetOption(args, "--dpi"), 1f);
        float textScale = ParseFloat(GetOption(args, "--text-scale"), 1f);
        string fontFamily = GetOption(args, "--font") ?? TextLayoutCache.DefaultFontFamily;
        bool calibration = HasFlag(args, "--calibration");
        double defaultTime = calibration ? 6.3 : 5.9;
        string? timeRaw = GetOption(args, "--time");
        double timeSec = timeRaw is not null && timeRaw.EndsWith("ms", StringComparison.OrdinalIgnoreCase)
            ? ParseDouble(timeRaw[..^2], defaultTime * 1000.0) / 1000.0
            : ParseDouble(timeRaw, defaultTime);
        bool paused = HasFlag(args, "--paused");
        bool reducedMotion = HasFlag(args, "--reduced-motion");
        bool lightOnly = HasFlag(args, "--light-only");
        bool lyricsOnly = HasFlag(args, "--lyrics-only");
        bool transparent = HasFlag(args, "--transparent");
        uint seed = ParseUInt(GetOption(args, "--seed"), DemoFixture.DefaultDeterministicSeed);

        using GpuRenderDevice gpu = new();
        using StageCompositor compositor = new(gpu);
        compositor.PostChain.EnableTonemap = !HasFlag(args, "--no-tonemap");
        SceneRegistry registry = new();

        string? styleArg = GetOption(args, "--style");
        ISceneRenderer? renderer = null;
        StyleId styleHint = StyleId.Constellation;

        if (string.Equals(styleArg, "foundations", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(styleArg, "palettesampler", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(styleArg, "palette-sampler", StringComparison.OrdinalIgnoreCase))
        {
            if (!registry.TryGetByName(styleArg!, out renderer))
            {
                throw new InvalidOperationException($"Diagnostic style '{styleArg}' not found.");
            }
            styleHint = renderer.StyleId;
        }
        else if (!lightOnly)
        {
            string targetStyle = styleArg ?? "constellation";
            if (!SceneRegistry.TryParseStyleId(targetStyle, out styleHint))
            {
                throw new ArgumentException($"Unknown style '{targetStyle}'.");
            }

            if (!registry.TryGetByName(targetStyle, out renderer))
            {
                throw new InvalidOperationException(
                    $"Style '{targetStyle}' ({styleHint}) is not registered in Afterlight.Rendering.");
            }
            styleHint = renderer.StyleId;
        }
        else if (!string.IsNullOrWhiteSpace(styleArg) && SceneRegistry.TryParseStyleId(styleArg, out StyleId parsedHint))
        {
            styleHint = parsedHint;
        }

        string? presetArg = GetOption(args, "--preset") ?? GetOption(args, "--palette");
        bool demoV2 = HasFlag(args, "--demo-v2");
        PalettePreset palette = presetArg is not null
            ? PalettePreset.FromNameOrDefault(presetArg, styleHint)
            : (calibration ? PalettePreset.ConstellationCalibration : PalettePreset.FromNameOrDefault(null, styleHint));

        LyricDocument document = calibration
            ? DemoFixture.CreateCalibrationDocument()
            : (demoV2 ? DemoFixtureV2.CreateDocument() : DemoFixture.CreateDemoDocument());

        AudioFrameMetrics metrics = calibration
            ? default
            : (demoV2
                ? DemoFixtureV2.EvaluateAudioMetrics(timeSec)
                : new AudioFrameMetrics(0f, 0f, 0f, 0f, 0f, 0f, 0f, false, SongSection.Verse, 0f,
                    DemoFixture.EvaluateDemoAudioMetrics(timeSec).Envelope,
                    DemoFixture.EvaluateDemoAudioMetrics(timeSec).Transient));

        PerimeterLightOptions lightOptions = ParseLightOptions(args);
        StageLayerMode layerMode = lightOnly
            ? StageLayerMode.LightOnly
            : (lyricsOnly ? StageLayerMode.LyricsOnly : StageLayerMode.Together);

        StageBackgroundMode bgMode = transparent
            ? StageBackgroundMode.TransparentOverlay
            : StageBackgroundMode.OpaqueStage;

        using OffscreenRenderTarget target = new(gpu, widthPx, heightPx, dpiScale);

        LookProfile? activeLook = (HasFlag(args, "--look") || string.Equals(styleArg, "foundations", StringComparison.OrdinalIgnoreCase))
            ? LookProfile.ForStyle(styleHint)
            : null;

        SceneFrameState state = new(
            Document: document,
            TimeSeconds: timeSec,
            IsPaused: paused,
            WidthDip: target.WidthDip,
            HeightDip: target.HeightDip,
            DpiScale: dpiScale,
            TextSizeScale: textScale,
            FontFamilyName: fontFamily,
            Palette: palette,
            ReducedMotion: reducedMotion,
            DeterministicSeed: seed,
            AudioEnvelope: metrics.Envelope,
            AudioTransient: metrics.Transient,
            Bass: metrics.Bass,
            Mid: metrics.Mid,
            High: metrics.High,
            Rms: metrics.Rms,
            Beat: metrics.Beat,
            BuildAmount: metrics.BuildAmount,
            DropIntensity: metrics.DropIntensity,
            IsDropActive: metrics.IsDropActive,
            Section: metrics.Section,
            SectionProgress: metrics.SectionProgress,
            ActiveLook: activeLook);

        compositor.RenderFrame(target.TargetBitmap, renderer, in state, layerMode, bgMode, in lightOptions);
        target.SavePng(output, preserveAlpha: transparent);

        Console.WriteLine(
            $"Rendered PNG: {Path.GetFullPath(output)} ({widthPx}x{heightPx} @ {dpiScale:0.##}x DPI, " +
            $"style={(lightOnly ? "light-only" : styleHint.ToString())}, preset={palette.Name}, t={timeSec:0.###}s, gpu={gpu.AdapterDescription})");
        return 0;
    }

    private static int ExecuteContactSheet(string[] args)
    {
        string output = GetOption(args, "--output") ?? GetRequiredOption(args, "--out");
        string targetStyle = GetOption(args, "--style") ?? "constellation";
        string? presetArg = GetOption(args, "--preset") ?? GetOption(args, "--palette");

        using GpuRenderDevice gpu = new();
        using StageCompositor compositor = new(gpu);
        compositor.PostChain.EnableTonemap = !HasFlag(args, "--no-tonemap");
        SceneRegistry registry = new();
        if (!registry.TryGetByName(targetStyle, out ISceneRenderer renderer))
        {
            throw new ArgumentException($"Unknown style '{targetStyle}'.");
        }

        PalettePreset palette = presetArg is not null
            ? PalettePreset.FromNameOrDefault(presetArg, renderer.StyleId)
            : PalettePreset.FromNameOrDefault(null, renderer.StyleId);
        LyricDocument doc = DemoFixtureV2.CreateDocument();

        const int cols = 4;
        const int rows = 3;
        (int srcW, int srcH) = ParseSize(GetOption(args, "--size") ?? "1920x1080");
        int tileW = Math.Max(160, srcW / cols);
        int tileH = Math.Max(90, srcH / rows);
        using OffscreenRenderTarget tileTarget = new(gpu, tileW, tileH, 1f);
        byte[] tileBuf = new byte[tileW * tileH * 4];

        var wb = new WriteableBitmap(cols * tileW, rows * tileH, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null);
        for (int i = 0; i < DemoFixtureV2.CanonicalTimestamps.Length && i < 12; i++)
        {
            double t = DemoFixtureV2.CanonicalTimestamps[i];
            AudioFrameMetrics m = DemoFixtureV2.EvaluateAudioMetrics(t);
            var state = new SceneFrameState(
                doc, t, false, tileTarget.WidthDip, tileTarget.HeightDip, 1f, 1f,
                TextLayoutCache.DefaultFontFamily, palette, false, DemoFixture.DefaultDeterministicSeed,
                m.Envelope, m.Transient, m.Bass, m.Mid, m.High, m.Rms, m.Beat, m.BuildAmount, m.DropIntensity, m.IsDropActive, m.Section, m.SectionProgress);
            compositor.RenderFrame(tileTarget.TargetBitmap, renderer, in state, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);

            // Stamp crisp corner timestamp label (K01..K12) on QA contact-sheet tile (§3.2 #2)
            Vortice.Direct2D1.ID2D1DeviceContext labelDc = gpu.D2DContext;
            labelDc.Target = tileTarget.TargetBitmap;
            labelDc.SetDpi(96f, 96f);
            labelDc.Transform = System.Numerics.Matrix3x2.Identity;
            labelDc.BeginDraw();
            try
            {
                string label = $"K{i + 1:00} ({t:0.#}s)";
                float labelSize = MathF.Max(10f, tileH * 0.036f);
                (Vortice.DirectWrite.IDWriteTextLayout lblLayout, TextMeasurement lm) = compositor.TextCache.GetMeasuredLayout(
                    label, "Space Grotesk", labelSize, tileW * 0.5f, labelSize * 2f,
                    Vortice.DirectWrite.FontWeight.SemiBold, wordWrapping: Vortice.DirectWrite.WordWrapping.NoWrap);
                var pillRect = new Vortice.Mathematics.Rect(8f, 8f, lm.WidthDip + 12f, lm.HeightDip + 5f);
                using var pillBg = labelDc.CreateSolidColorBrush(new Vortice.Mathematics.Color4(0.02f, 0.02f, 0.04f, 0.72f));
                using var lblFg = labelDc.CreateSolidColorBrush(new Vortice.Mathematics.Color4(0.86f, 0.89f, 0.96f, 0.88f));
                labelDc.FillRoundedRectangle(new Vortice.Direct2D1.RoundedRectangle { Rect = pillRect, RadiusX = 4f, RadiusY = 4f }, pillBg);
                labelDc.DrawTextLayout(new System.Numerics.Vector2(14f, 10f), lblLayout, lblFg);
            }
            finally
            {
                labelDc.EndDraw();
                labelDc.Target = null;
            }

            tileTarget.CopyBgraPixels(tileBuf);

            int r = i / cols;
            int c = i % cols;
            wb.WritePixels(new Int32Rect(c * tileW, r * tileH, tileW, tileH), tileBuf, tileW * 4, 0);
        }

        string fullOut = Path.GetFullPath(output);
        Directory.CreateDirectory(Path.GetDirectoryName(fullOut)!);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(wb));
        using FileStream fs = File.Create(fullOut);
        encoder.Save(fs);
        return 0;
    }

    private static int ExecuteRenderVideo(string[] args)
    {
        string output = GetRequiredOption(args, "--output");
        (int widthPx, int heightPx) = ParseSize(GetOption(args, "--size") ?? "1920x1080");
        int fps = (int)Math.Round(ParseDouble(GetOption(args, "--fps"), 60.0));
        double startSec = ParseDouble(GetOption(args, "--start"), 0.0);
        double durationSec = ParseDouble(GetOption(args, "--duration"), DemoFixture.DemoDurationSeconds);
        float dpiScale = ParseFloat(GetOption(args, "--dpi"), 1f);
        float textScale = ParseFloat(GetOption(args, "--text-scale"), 1f);
        string fontFamily = GetOption(args, "--font") ?? TextLayoutCache.DefaultFontFamily;
        bool calibration = HasFlag(args, "--calibration");
        bool reducedMotion = HasFlag(args, "--reduced-motion");
        bool lightOnly = HasFlag(args, "--light-only");
        bool lyricsOnly = HasFlag(args, "--lyrics-only");
        uint seed = ParseUInt(GetOption(args, "--seed"), DemoFixture.DefaultDeterministicSeed);

        using GpuRenderDevice gpu = new();
        using StageCompositor compositor = new(gpu);
        compositor.PostChain.EnableTonemap = !HasFlag(args, "--no-tonemap");
        SceneRegistry registry = new();

        string? styleArg = GetOption(args, "--style");
        ISceneRenderer? renderer = null;
        StyleId styleHint = StyleId.Constellation;

        if (string.Equals(styleArg, "foundations", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(styleArg, "palettesampler", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(styleArg, "palette-sampler", StringComparison.OrdinalIgnoreCase))
        {
            if (!registry.TryGetByName(styleArg!, out renderer))
            {
                throw new InvalidOperationException($"Diagnostic style '{styleArg}' not found.");
            }
            styleHint = renderer.StyleId;
        }
        else if (!lightOnly)
        {
            string targetStyle = styleArg ?? "constellation";
            if (!SceneRegistry.TryParseStyleId(targetStyle, out styleHint))
            {
                throw new ArgumentException($"Unknown style '{targetStyle}'.");
            }

            if (!registry.TryGetByName(targetStyle, out renderer))
            {
                throw new InvalidOperationException(
                    $"Style '{targetStyle}' ({styleHint}) is not registered in Afterlight.Rendering.");
            }
            styleHint = renderer.StyleId;
        }
        else if (!string.IsNullOrWhiteSpace(styleArg) && SceneRegistry.TryParseStyleId(styleArg, out StyleId parsedHint))
        {
            styleHint = parsedHint;
        }

        string? presetArg = GetOption(args, "--preset") ?? GetOption(args, "--palette");
        bool demoV2 = HasFlag(args, "--demo-v2");
        PalettePreset palette = presetArg is not null
            ? PalettePreset.FromNameOrDefault(presetArg, styleHint)
            : (calibration ? PalettePreset.ConstellationCalibration : PalettePreset.FromNameOrDefault(null, styleHint));

        LyricDocument document = calibration
            ? DemoFixture.CreateCalibrationDocument()
            : (demoV2 ? DemoFixtureV2.CreateDocument() : DemoFixture.CreateDemoDocument());

        PerimeterLightOptions lightOptions = ParseLightOptions(args);
        StageLayerMode layerMode = lightOnly
            ? StageLayerMode.LightOnly
            : (lyricsOnly ? StageLayerMode.LyricsOnly : StageLayerMode.Together);

        Mp4VideoExporter.RenderClip(
            gpu: gpu,
            compositor: compositor,
            sceneRenderer: renderer,
            document: document,
            palette: palette,
            outputPath: output,
            widthPx: widthPx,
            heightPx: heightPx,
            fps: fps,
            startSeconds: startSec,
            durationSeconds: durationSec,
            dpiScale: dpiScale,
            textSizeScale: textScale,
            fontFamilyName: fontFamily,
            reducedMotion: reducedMotion,
            deterministicSeed: seed,
            layerMode: layerMode,
            lightOptions: lightOptions);

        Console.WriteLine(
            $"Rendered MP4: {Path.GetFullPath(output)} ({widthPx}x{heightPx} @ {fps}fps, " +
            $"start={startSec:0.##}s, duration={durationSec:0.##}s, style={(lightOnly ? "light-only" : styleHint.ToString())}, preset={palette.Name})");
        return 0;
    }

    private static int ExecuteLiveStage(string[] args)
    {
        bool immersive = HasFlag(args, "--immersive");
        LiveStageWindowMode windowMode = immersive
            ? LiveStageWindowMode.ImmersiveOledStage
            : LiveStageWindowMode.ClickThroughOverlay;

        double? maxDuration = null;
        string? durOpt = GetOption(args, "--duration");
        if (durOpt is not null)
        {
            maxDuration = ParseDouble(durOpt, 2.0);
        }
        else if (HasFlag(args, "--smoke-stage"))
        {
            maxDuration = 1.5;
        }

        bool lightOnly = HasFlag(args, "--light-only");
        bool mute = HasFlag(args, "--mute") || HasFlag(args, "--smoke-stage");

        using GpuRenderDevice gpu = new();
        using StageCompositor compositor = new(gpu);
        compositor.PostChain.EnableTonemap = !HasFlag(args, "--no-tonemap");
        SceneRegistry registry = new();

        string styleArg = GetOption(args, "--style") ?? "constellation";
        ISceneRenderer? renderer = null;
        StyleId styleHint = StyleId.Constellation;
        if (!lightOnly && registry.TryGetByName(styleArg, out ISceneRenderer found))
        {
            renderer = found;
            styleHint = found.StyleId;
        }

        PalettePreset palette = PalettePreset.FromNameOrDefault(GetOption(args, "--preset"), styleHint);
        LyricDocument document = DemoFixture.CreateDemoDocument();
        MediaClock clock = new();
        clock.StartDemo(document.TrackId, document.DurationSeconds, initialPositionSeconds: 0.0, paused: false, loop: true);

        int screenW = Math.Max(640, GetSystemMetrics(0));
        int screenH = Math.Max(480, GetSystemMetrics(1));
        if (GetOption(args, "--size") is { } customSize)
        {
            (screenW, screenH) = ParseSize(customSize);
        }

        string? wavPath = null;
        if (!mute)
        {
            wavPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Afterlight",
                "Cache",
                "afterlight-demo-01.wav");
            DemoFixture.EnsureDemoWavFile(wavPath);
        }

        IntPtr foregroundBefore = GetForegroundWindow();

        using DirectCompositionStageWindow stageWindow = new(
            gpu,
            compositor,
            windowMode,
            xPx: 0,
            yPx: 0,
            widthPx: screenW,
            heightPx: screenH);

        StageLayerMode layerMode = lightOnly ? StageLayerMode.LightOnly : StageLayerMode.Together;
        PerimeterLightOptions lightOptions = ParseLightOptions(args);

        int frames = stageWindow.RunLoop(
            renderer,
            document,
            palette,
            clock,
            layerMode,
            lightOptions,
            maxDuration,
            wavPath);

        IntPtr foregroundAfter = GetForegroundWindow();
        if (HasFlag(args, "--smoke-stage"))
        {
            Console.WriteLine(
                $"StageSmoke OK: mode={windowMode}, size={screenW}x{screenH}, dpi={stageWindow.DpiScale:0.##}, " +
                $"exStyle=0x{stageWindow.ExtendedWindowStyles:X8}, focusPreserved={foregroundBefore == foregroundAfter}, " +
                $"framesRendered={frames}, gpu={gpu.AdapterDescription}");
        }

        return 0;
    }

    private static PerimeterLightOptions ParseLightOptions(string[] args)
    {
        PerimeterAnimationMode anim = PerimeterAnimationMode.Default;
        if (GetOption(args, "--anim") is { } animStr &&
            Enum.TryParse<PerimeterAnimationMode>(animStr, ignoreCase: true, out PerimeterAnimationMode parsedAnim))
        {
            anim = parsedAnim;
        }

        PerimeterGradientMode grad = HasFlag(args, "--one-color")
            ? PerimeterGradientMode.OneColor
            : PerimeterGradientMode.TwoColor;

        float mix = ParseFloat(GetOption(args, "--mix"), 0.60f);
        float thickness = ParseFloat(GetOption(args, "--thickness"), 1.0f);
        float glow = ParseFloat(GetOption(args, "--glow"), 1.0f);
        bool notch = HasFlag(args, "--notch");

        return new PerimeterLightOptions(
            AnimationMode: anim,
            GradientMode: grad,
            PrimaryMixRatio: mix,
            Thickness: thickness,
            Glow: glow,
            NotchCompatibility: notch);
    }

    private static (int Width, int Height) ParseSize(string raw)
    {
        string[] parts = raw.Split(['x', 'X', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2 ||
            !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int w) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int h) ||
            w < 16 || h < 16)
        {
            throw new ArgumentException($"Invalid --size '{raw}'. Expected WxH such as 1920x1080.");
        }
        return (w, h);
    }

    private static bool HasFlag(string[] args, string flag) =>
        args.Any(a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

    private static string? GetOption(string[] args, string name)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                return args[i + 1];
            }

            if (args[i].StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
            {
                return args[i][(name.Length + 1)..];
            }
        }
        return null;
    }

    private static string GetRequiredOption(string[] args, string name) =>
        GetOption(args, name) ?? throw new ArgumentException($"Missing required option '{name}'.");

    private static double ParseDouble(string? value, double fallback) =>
        value is not null && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
            ? d
            : fallback;

    private static float ParseFloat(string? value, float fallback) =>
        value is not null && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float f)
            ? f
            : fallback;

    private static uint ParseUInt(string? value, uint fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        ReadOnlySpan<char> span = value.AsSpan().Trim();
        if (span.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return uint.TryParse(span[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint hex) ? hex : fallback;
        }

        return uint.TryParse(span, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint u) ? u : fallback;
    }

    private static void CaptureFullscreenHudStill(string outputPngPath)
    {
        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        var registry = new SceneRegistry();
        ISceneRenderer scene = registry.GetRequired(StyleId.Constellation);
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        const double t = 66.0;
        AudioFrameMetrics audio = DemoFixtureV2.EvaluateAudioMetrics(t);

        SceneFrameState state = new(
            Document: doc,
            TimeSeconds: t,
            IsPaused: false,
            WidthDip: 1920f,
            HeightDip: 1080f,
            DpiScale: 1f,
            TextSizeScale: 1f,
            FontFamilyName: "Inter",
            Palette: PalettePreset.MidnightEmber,
            ReducedMotion: false,
            DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
            AudioEnvelope: audio.Envelope,
            AudioTransient: audio.Transient,
            Bass: audio.Bass,
            Mid: audio.Mid,
            High: audio.High,
            Rms: audio.Rms,
            Beat: audio.Beat,
            BuildAmount: audio.BuildAmount,
            DropIntensity: audio.DropIntensity,
            IsDropActive: audio.IsDropActive,
            Section: audio.Section,
            SectionProgress: audio.SectionProgress);

        using var target = new OffscreenRenderTarget(gpu, 1920, 1080, 1f);
        compositor.RenderFrame(target.TargetBitmap, scene, in state, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);

        // Draw exact Direct2D Fullscreen HUD bar + one-time Esc hint on the same D2D surface!
        var ctx = gpu.D2DContext;
        ctx.Target = target.TargetBitmap;
        ctx.SetDpi(96f, 96f);
        ctx.Transform = System.Numerics.Matrix3x2.Identity;
        ctx.BeginDraw();
        try
        {
            Span<Vortice.Mathematics.Rect> rects = stackalloc Vortice.Mathematics.Rect[4];
            DirectCompositionOutputSurface.DrawImmersiveHudBar(
                ctx, gpu.WriteFactory, compositor.TextCache, in state,
                hudFade: 1.0f, escHintAlpha: 0.95f, activeStyleName: "Constellation", lightOn: true, rects);
        }
        finally
        {
            ctx.EndDraw();
            ctx.Target = null;
        }

        byte[] bgra = new byte[1920 * 1080 * 4];
        target.CopyBgraPixels(bgra);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPngPath))!);
        var bmp = BitmapSource.Create(1920, 1080, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, bgra, 1920 * 4);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = new FileStream(Path.GetFullPath(outputPngPath), FileMode.Create, FileAccess.Write, FileShare.Read);
        enc.Save(fs);
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Afterlight — Windows GPU Lyric & Perimeter Light Studio

            Interactive Launch:
              Afterlight.exe [--profile-dir <path>]

            Developer & Verification CLI:
              Afterlight.exe --smoke-launch [--profile-dir <path>] [--duration <sec>] [--screenshot <studio.png>] [--desktop-screenshot <desk.png>] [--simulate-single-display <WxH@dpi>]
              Afterlight.exe --render-frame --style <name> --demo [--calibration] --time <sec> --size <WxH> [--preset <name>] [--light-only] --output <path.png>
              Afterlight.exe --render-video --style <name> --demo [--start <sec>] --duration <sec> --fps <fps> --size <WxH> [--preset <name>] [--light-only] --output <path.mp4>
              Afterlight.exe --smoke-stage [--overlay | --immersive] [--duration <sec>] [--light-only]
              Afterlight.exe --generate-demo-wav --output <path.wav>
            """);
    }
}
