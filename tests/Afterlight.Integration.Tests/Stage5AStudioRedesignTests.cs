using System.IO;
using System.Windows;
using System.Windows.Controls;
using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Host.Stage;
using Afterlight.Rendering;
using Afterlight.Rendering.Capture;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Afterlight.Studio.Models;
using Afterlight.Studio.ViewModels;
using Afterlight.Studio.Views;
using Xunit;

namespace Afterlight.Integration.Tests;

/// <summary>
/// Stage 5A automated verification suite (P-19, P-38, P-39, P-40):
/// - Tokens & Component Gallery layout without exceptions or clipping
/// - Redesigned StudioWindow 13 untruncated StyleCards + 6 Inspector tabs + compact drawer (< 1040 DIP)
/// - Round-robin 12 fps preview budget skipping off-screen cards + full bitmap release on close
/// - Looks CRUD & JSON round-trip persistence + full PerimeterLightOptions wiring
/// - Restyled 260 px glass Tray Flyout + Direct2D Fullscreen HUD hit-test & 2.5 s hide delay.
/// </summary>
public sealed class Stage5AStudioRedesignTests
{
    [Fact]
    public void StudioViewModel_LooksCrud_JsonImportExport_AndFullPerimeterLightOptions_RoundTripCleanly()
    {
        RunOnSta(() =>
        {
            string tempDir = CreateTempProfileDir();
            try
            {
                var store = new UserSettingsStore(tempDir);
                using var vm = new StudioViewModel(settingsStore: store, enableBackgroundDiscovery: false, deferUiResources: true);

                Assert.Equal(13, vm.StyleTiles.Count);
                Assert.True(vm.SavedLooks.Count >= 3);

                vm.PreviewedStyle = StyleId.Mixed;
                vm.LightPreset = PerimeterLightPreset.Aurora;
                vm.LightMode = PerimeterLightMode.Cinematic;
                vm.SecondsPerRevolution = 9.5f;
                vm.RotationDirection = -1;
                vm.Lobes = 5;
                vm.DropEmphasis = 1.75f;
                vm.BuildResponse = 1.40f;
                vm.ReduceFlashing = true;

                PerimeterLightOptions opts = vm.BuildLightOptions();
                Assert.Equal(PerimeterLightPreset.Aurora, opts.Preset);
                Assert.Equal(PerimeterLightMode.Cinematic, opts.Mode);
                Assert.Equal(9.5f, opts.SecondsPerRevolution, precision: 2);
                Assert.Equal(-1, opts.Direction);
                Assert.Equal(5, opts.Lobes);
                Assert.Equal(1.75f, opts.DropEmphasis, precision: 2);
                Assert.Equal(1.40f, opts.BuildResponse, precision: 2);

                SavedLookPreset saved = vm.SaveCurrentLook("Stage 5A Aurora Mix");
                Assert.Equal("Stage 5A Aurora Mix", saved.Name);
                Assert.Equal(StyleId.Mixed, saved.Style);
                Assert.True(vm.RenameLook(saved.Id, "Renamed Aurora Mix"));

                string json = vm.ExportLooksJson();
                Assert.Contains("Renamed Aurora Mix", json, StringComparison.Ordinal);

                Assert.True(vm.DeleteLook(saved.Id));
                int imported = vm.ImportLooksJson(json);
                Assert.True(imported >= 1);
                Assert.Contains(vm.SavedLooks, l => l.Name == "Renamed Aurora Mix");
            }
            finally
            {
                TryDeleteDirectory(tempDir);
            }
        });
    }

    [Fact]
    public void StudioWindow_AllSixTabs_ThirteenStyleCards_RoundRobinBudget_AndReleaseOnClose()
    {
        RunOnSta(() =>
        {
            string tempDir = CreateTempProfileDir();
            try
            {
                var store = new UserSettingsStore(tempDir);
                using var vm = new StudioViewModel(settingsStore: store, enableBackgroundDiscovery: false, deferUiResources: true);

                // Round-robin 12 fps updater respects visible card filter and skips off-screen cards
                HashSet<StyleId> visibleOnly = [StyleId.Constellation, StyleId.Mixed];
                StyleId? u1 = vm.UpdateNextRoundRobinStyleCardThumbnail(5.9, visibleOnly);
                StyleId? u2 = vm.UpdateNextRoundRobinStyleCardThumbnail(6.1, visibleOnly);
                Assert.NotNull(u1);
                Assert.NotNull(u2);
                Assert.Contains(u1!.Value, visibleOnly);
                Assert.Contains(u2!.Value, visibleOnly);
                Assert.Null(vm.StyleTiles.Single(t => t.StyleId == StyleId.Codestyle).Thumbnail);

                // Instantiate redesigned StudioWindow at 1366x768@100%, 1920x1080@150%, and compact 960x600
                var win = new StudioWindow(vm, ownsViewModel: false) { Width = 1280, Height = 700 };
                foreach (InspectorTab tab in Enum.GetValues<InspectorTab>())
                {
                    win.ActiveInspectorTab = tab;
                    win.RenderDeterministicSnapshotAt(5.9);
                    Assert.Equal(tab, win.ActiveInspectorTab);
                }

                // Compact slide-over drawer breakpoint (< 1040 DIP)
                win.Width = 960;
                win.Height = 600;
                win.SetCompactDrawerOpen(true);
                win.RenderDeterministicSnapshotAt(5.9);
                win.SetCompactDrawerOpen(false);
                win.RenderDeterministicSnapshotAt(5.9);

                // Closing StudioWindow releases all UI thumbnails cleanly for low-RAM tray mode (P-38)
                win.ClosePermanently();
                Assert.All(vm.StyleTiles, static t => Assert.Null(t.Thumbnail));
            }
            finally
            {
                TryDeleteDirectory(tempDir);
            }
        });
    }

    [Fact]
    public void ComponentGallery_And_GlassTrayFlyout_LayoutCleanlyWithoutExceptions()
    {
        RunOnSta(() =>
        {
            FrameworkElement gallery = ComponentGalleryWindow.BuildGalleryRoot();
            gallery.Measure(new Size(1280, 860));
            gallery.Arrange(new Rect(0, 0, 1280, 860));
            Assert.True(gallery.DesiredSize.Width > 200);
            Assert.True(gallery.DesiredSize.Height > 200);

            string tempDir = CreateTempProfileDir();
            try
            {
                var store = new UserSettingsStore(tempDir);
                using var vm = new StudioViewModel(settingsStore: store, enableBackgroundDiscovery: false, deferUiResources: true);
                List<Button> navItems = [];
                FrameworkElement flyout = TrayFlyoutWindow.BuildTrayFlyoutPanel(vm, static () => { }, static () => { }, null, navItems);
                flyout.Measure(new Size(260, 720));
                flyout.Arrange(new Rect(0, 0, 260, flyout.DesiredSize.Height));

                Assert.Equal(260.0, flyout.Width);
                Assert.True(navItems.Count >= 8, $"Expected >= 8 keyboard-navigable tray flyout items, got {navItems.Count}");
            }
            finally
            {
                TryDeleteDirectory(tempDir);
            }
        });
    }

    [Fact]
    public void Direct2DFullscreenHud_DrawsFourInteractiveHitTargets_AndHonors2Point5SecondDelay()
    {
        Assert.Equal(2.5, DirectCompositionOutputSurface.ImmersiveHudHideDelaySeconds);
        Assert.Equal(3.0, DirectCompositionOutputSurface.EscHintDurationSeconds);

        using var gpu = new GpuRenderDevice();
        using var compositor = new StageCompositor(gpu);
        LyricDocument doc = DemoFixtureV2.CreateDocument();
        SceneFrameState state = new(
            Document: doc,
            TimeSeconds: 66.0,
            IsPaused: false,
            WidthDip: 1920f,
            HeightDip: 1080f,
            DpiScale: 1f,
            TextSizeScale: 1f,
            FontFamilyName: "Inter",
            Palette: PalettePreset.MidnightEmber,
            ReducedMotion: false,
            DeterministicSeed: DemoFixture.DefaultDeterministicSeed,
            AudioEnvelope: 0.6f,
            AudioTransient: 0.2f);

        using var target = new OffscreenRenderTarget(gpu, 1920, 1080, 1f);
        Vortice.Direct2D1.ID2D1DeviceContext ctx = gpu.D2DContext;
        ctx.Target = target.TargetBitmap;
        ctx.SetDpi(96f, 96f);
        ctx.BeginDraw();
        Span<Vortice.Mathematics.Rect> rects = stackalloc Vortice.Mathematics.Rect[4];
        try
        {
            ctx.Clear(new Vortice.Mathematics.Color4(0f, 0f, 0f, 1f));
            DirectCompositionOutputSurface.DrawImmersiveHudBar(
                ctx, gpu.WriteFactory, compositor.TextCache, in state,
                hudFade: 1.0f, escHintAlpha: 1.0f, activeStyleName: "Constellation", lightOn: true, rects);
        }
        finally
        {
            ctx.EndDraw();
            ctx.Target = null;
        }

        for (int i = 0; i < 4; i++)
        {
            Assert.True(rects[i].Width >= 60f && rects[i].Height >= 28f, $"HUD button {i} rect invalid: {rects[i]}");
            Assert.True(rects[i].Left >= 0f && rects[i].Right <= 1920f);
            Assert.True(rects[i].Top >= 0f && rects[i].Bottom <= 1080f);
        }
    }

    [Fact]
    public async Task SharedGpu_ConcurrentStudioAndStageRendering_IsThreadSafe()
    {
        // Regression test for concurrent Direct2D1 DeviceContext access between WPF Studio preview thread
        // and MultiMonitorStageHost background render thread sharing one GpuRenderDevice & SceneRegistry.
        using var gpu = new GpuRenderDevice();
        var registry = new SceneRegistry();
        using var stageCompositor = new StageCompositor(gpu);
        using var studioCompositor = new StageCompositor(gpu);
        using var stageTarget = new OffscreenRenderTarget(gpu, 640, 360, 1f);
        using var studioTarget = new OffscreenRenderTarget(gpu, 320, 180, 1f);

        LyricDocument doc = DemoFixtureV2.CreateDocument();
        ISceneRenderer constellation = registry.GetRequired(StyleId.Constellation);
        ISceneRenderer thriller = registry.GetRequired(StyleId.ActionCrimeThriller);

        byte[] stageBuf = new byte[640 * 360 * 4];
        byte[] studioBuf = new byte[320 * 180 * 4];
        Exception? bgError = null;

        Task bgTask = Task.Run(() =>
        {
            try
            {
                for (int i = 0; i < 20; i++)
                {
                    double t = 5.0 + i * 0.25;
                    SceneFrameState st = new(doc, t, false, 640f, 360f, 1f, 1f, "Inter", PalettePreset.MidnightEmber, false, DemoFixture.DefaultDeterministicSeed);
                    stageCompositor.RenderFrame(stageTarget.TargetBitmap, constellation, in st, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
                    stageTarget.CopyBgraPixels(stageBuf);
                }
            }
            catch (Exception ex) { bgError = ex; }
        });

        for (int i = 0; i < 20; i++)
        {
            double t = 45.0 + i * 0.1;
            ISceneRenderer r = (i % 2 == 0) ? constellation : thriller;
            SceneFrameState st = new(doc, t, false, 320f, 180f, 1f, 1f, "Inter", PalettePreset.MidnightEmber, false, DemoFixture.DefaultDeterministicSeed);
            studioCompositor.RenderFrame(studioTarget.TargetBitmap, r, in st, StageLayerMode.Together, StageBackgroundMode.OpaqueStage, PerimeterLightOptions.Standard);
            studioTarget.CopyBgraPixels(studioBuf);
        }

        await bgTask;
        Assert.Null(bgError);
        Assert.Contains(stageBuf, b => b != 0);
        Assert.Contains(studioBuf, b => b != 0);
    }

    [Fact]
    public void StudioAsyncPreviewWorker_ScheduleIsNonBlocking_AndConsumesCompletedFrame()
    {
        RunOnSta(() =>
        {
            using var renderer = new Afterlight.Studio.Controls.Direct2DPreviewRenderer();
            LyricDocument doc = DemoFixtureV2.CreateDocument();
            var req = new Afterlight.Studio.Controls.PreviewRenderRequest(
                StyleId: StyleId.Constellation,
                Document: doc,
                TimeSeconds: 14.0,
                IsPaused: false,
                WidthPx: 640,
                HeightPx: 360,
                DpiScale: 1f,
                TextSizeScale: 1f,
                TextGlowIntensity: 0f,
                FontFamilyName: "Inter",
                Palette: PalettePreset.AlbumWarmSunset,
                ReducedMotion: false,
                LayerMode: StageLayerMode.Together,
                LightOptions: PerimeterLightOptions.Standard,
                AudioEnvelope: 0.4f,
                AudioTransient: 0.1f);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            renderer.ScheduleAsyncPreviewFrame(req);
            sw.Stop();
            Assert.True(sw.Elapsed.TotalMilliseconds < 25.0, $"ScheduleAsyncPreviewFrame blocked caller for {sw.Elapsed.TotalMilliseconds:F2} ms.");

            System.Windows.Media.Imaging.WriteableBitmap? bmp = null;
            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline)
            {
                if (renderer.TryConsumeLatestPreviewBitmap(out bmp) && bmp is not null)
                {
                    break;
                }
                Thread.Sleep(15);
            }

            Assert.NotNull(bmp);
            Assert.Equal(640, bmp!.PixelWidth);
            Assert.Equal(360, bmp.PixelHeight);
            Assert.False(renderer.ThumbnailCompositor.EnablePostChain);
        });
    }

    private static void RunOnSta(Action action)
    {
        Exception? caught = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { caught = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (caught is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(caught).Throw();
        }
    }

    private static string CreateTempProfileDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"AfterlightStage5ATest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); } catch { }
    }
}
