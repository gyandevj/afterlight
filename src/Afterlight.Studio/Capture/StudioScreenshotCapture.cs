using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Studio.Models;
using Afterlight.Studio.ViewModels;
using Afterlight.Studio.Views;

namespace Afterlight.Studio.Capture;

/// <summary>
/// Deterministic STA offscreen/layout WPF PNG capture helper for verifying Studio window fit
/// (1060x680 default launch, 1280x672 = 1080p@150% compact fit with popovers, and AlbumPlayer Motion Art).
/// </summary>
public static class StudioScreenshotCapture
{
    public static void CaptureElementToPng(FrameworkElement element, double widthDip, double heightDip, string outputPath, double dpiScale = 1.0)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        string fullPath = Path.GetFullPath(outputPath);
        string? dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        Size targetSize = new(widthDip, heightDip);
        element.Width = widthDip;
        element.Height = heightDip;
        element.Measure(targetSize);
        element.Arrange(new Rect(0, 0, widthDip, heightDip));
        element.UpdateLayout();

        int pxW = Math.Max(16, (int)Math.Round(widthDip * dpiScale));
        int pxH = Math.Max(16, (int)Math.Round(heightDip * dpiScale));
        double dpi = 96.0 * dpiScale;

        RenderTargetBitmap rtb = new(pxW, pxH, dpi, dpi, PixelFormats.Pbgra32);

        DrawingVisual dv = new();
        using (DrawingContext dc = dv.RenderOpen())
        {
            dc.DrawRectangle(StudioTheme.WindowBg, null, new Rect(0, 0, widthDip, heightDip));
            VisualBrush vb = new(element) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
            dc.DrawRectangle(vb, null, new Rect(0, 0, widthDip, heightDip));
        }

        rtb.Render(dv);

        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using FileStream fs = new(fullPath, FileMode.Create, FileAccess.Write, FileShare.Read);
        encoder.Save(fs);
    }

    /// <summary>
    /// Captures the three verification screenshots (default 1060x680 Constellation Studio launch,
    /// 1080p@150% compact fit with Lighting HSV wheels popover, and AlbumPlayer Motion Art view)
    /// in an isolated temporary per-user profile without touching the user's real %LOCALAPPDATA%.
    /// </summary>
    public static void CaptureVerificationSuite(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        string tempProfileDir = Path.Combine(Path.GetTempPath(), $"AfterlightStudioVerify_{Guid.NewGuid():N}");

        try
        {
            var settingsStore = new UserSettingsStore(tempProfileDir);

            // 1. Default launch (1060x680 on Constellation, MidnightEmber)
            using (var vm = new StudioViewModel(settingsStore: settingsStore, enableBackgroundDiscovery: false))
            {
                var studioWin = new StudioWindow(vm, ownsViewModel: false)
                {
                    Width = 1060,
                    Height = 680
                };
                studioWin.RenderDeterministicSnapshotAt(5.90);
                if (studioWin.Content is FrameworkElement contentDefault)
                {
                    CaptureElementToPng(contentDefault, 1060, 680, Path.Combine(outputDirectory, "studio_default_constellation.png"));
                }

                // 2. 1080p @ 150% work-area fit (1060x644 inside 1280x672 DIP work area) with Lighting HSV Color Wheels open!
                vm.OverrideAlbumColor = true;
                vm.OpenPopover = StudioPopoverKind.Lighting;
                studioWin.Width = 1060;
                studioWin.Height = 644;
                studioWin.RenderDeterministicSnapshotAt(5.90);
                if (studioWin.Content is FrameworkElement contentCompact)
                {
                    CaptureElementToPng(contentCompact, 1060, 644, Path.Combine(outputDirectory, "studio_compact_150dpi_lighting.png"), dpiScale: 1.5);
                }

                // 3. 1366x768 / Screen routing popover verification still
                vm.OpenPopover = StudioPopoverKind.Screen;
                studioWin.RenderDeterministicSnapshotAt(5.90);
                if (studioWin.Content is FrameworkElement contentScreen)
                {
                    CaptureElementToPng(contentScreen, 1060, 680, Path.Combine(outputDirectory, "studio_screen_routing.png"));
                }

                // 4. AlbumPlayerWindow in expanded Motion Art view
                vm.ReducedMotionOverride = false;
                var playerWin = new AlbumPlayerWindow(vm)
                {
                    Width = 460,
                    Height = 520
                };
                playerWin.RenderDeterministicSnapshotAt(5.90, expandedMotionArt: true);
                if (playerWin.Content is FrameworkElement playerContent)
                {
                    CaptureElementToPng(playerContent, 460, 520, Path.Combine(outputDirectory, "album_player_motion_art.png"), dpiScale: 1.5);
                }

                playerWin.ClosePermanently();
                studioWin.ClosePermanently();
            }
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempProfileDir))
                {
                    Directory.Delete(tempProfileDir, recursive: true);
                }
            }
            catch
            {
                // Ignore temp cleanup race.
            }
        }
    }

    /// <summary>
    /// Captures the complete Stage 5A UI QA evidence pack (Bible Part III U1–U9):
    /// - Component Gallery at 100% and 150% DPI
    /// - All 6 Inspector tabs (Style, Type, Color, Light, Screens, Looks) at BOTH 1366×768 @ 100% (1366×728 work area)
    ///   AND 1920×1080 @ 150% (1280×672 work area)
    /// - Compact breakpoint (< 1040 DIP) with slide-over drawer closed & open
    /// - Restyled 260 px glass Tray Flyout
    /// </summary>
    public static void CaptureStage5AQaSuite(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        string tempProfileDir = Path.Combine(Path.GetTempPath(), $"AfterlightStage5AQa_{Guid.NewGuid():N}");

        try
        {
            // 1. Component Gallery at 100% and 150% DPI
            FrameworkElement gallery100 = ComponentGalleryWindow.BuildGalleryRoot();
            CaptureElementToPng(gallery100, 1280, 860, Path.Combine(outputDirectory, "gallery-100.png"), dpiScale: 1.0);
            FrameworkElement gallery150 = ComponentGalleryWindow.BuildGalleryRoot();
            CaptureElementToPng(gallery150, 1280, 860, Path.Combine(outputDirectory, "gallery-150.png"), dpiScale: 1.5);

            var settingsStore = new UserSettingsStore(tempProfileDir);
            using var vm = new StudioViewModel(settingsStore: settingsStore, enableBackgroundDiscovery: false);
            var studioWin = new StudioWindow(vm, ownsViewModel: false);

            // 2. All 6 Inspector tabs at 1366x768 @ 100% (1366x728 work area) AND 1920x1080 @ 150% (1280x672 DIP)
            (InspectorTab Tab, string Slug, StyleId Style, double SampleSec)[] tabShots =
            [
                (InspectorTab.Style,   "tab-style",   StyleId.Constellation,       5.90),
                (InspectorTab.Type,    "tab-type",    StyleId.ActionCrimeThriller, 5.90),
                (InspectorTab.Color,   "tab-color",   StyleId.Visual,              5.90),
                (InspectorTab.Light,   "tab-light",   StyleId.Mixed,               5.90),
                (InspectorTab.Screens, "tab-screens", StyleId.NativeDesign,        5.90),
                (InspectorTab.Looks,   "tab-looks",   StyleId.Branches,            5.90)
            ];

            foreach (var shot in tabShots)
            {
                vm.PreviewedStyle = shot.Style;
                studioWin.ActiveInspectorTab = shot.Tab;

                // 1366x768 @ 100% (work area 1366x728 -> Studio 1280x700 fits cleanly inside!)
                studioWin.Width = 1280;
                studioWin.Height = 700;
                studioWin.RenderDeterministicSnapshotAt(shot.SampleSec);
                if (studioWin.Content is FrameworkElement el1366)
                {
                    CaptureElementToPng(el1366, 1280, 700, Path.Combine(outputDirectory, $"studio-1366x768-{shot.Slug}.png"), dpiScale: 1.0);
                }

                // 1920x1080 @ 150% (work area 1280x672 DIP)
                studioWin.Width = 1240;
                studioWin.Height = 660;
                studioWin.RenderDeterministicSnapshotAt(shot.SampleSec);
                if (studioWin.Content is FrameworkElement el150)
                {
                    CaptureElementToPng(el150, 1240, 660, Path.Combine(outputDirectory, $"studio-1080p150-{shot.Slug}.png"), dpiScale: 1.5);
                }
            }

            // 3. Compact breakpoint (< 1040 DIP) drawer closed + open
            vm.PreviewedStyle = StyleId.Constellation;
            studioWin.ActiveInspectorTab = InspectorTab.Light;
            studioWin.Width = 960;
            studioWin.Height = 600;
            studioWin.SetCompactDrawerOpen(false);
            studioWin.RenderDeterministicSnapshotAt(5.90);
            if (studioWin.Content is FrameworkElement elCompClosed)
            {
                CaptureElementToPng(elCompClosed, 960, 600, Path.Combine(outputDirectory, "studio-compact-960x600-closed.png"), dpiScale: 1.0);
            }

            studioWin.SetCompactDrawerOpen(true);
            studioWin.RenderDeterministicSnapshotAt(5.90);
            if (studioWin.Content is FrameworkElement elCompOpen)
            {
                CaptureElementToPng(elCompOpen, 960, 600, Path.Combine(outputDirectory, "studio-compact-960x600-drawer.png"), dpiScale: 1.0);
            }

            // 4. Restyled 260 px glass Tray Flyout
            FrameworkElement flyout = TrayFlyoutWindow.BuildTrayFlyoutPanel(vm, static () => { }, static () => { }, null);
            flyout.Measure(new Size(280, 720));
            double fh = Math.Max(460, Math.Ceiling(flyout.DesiredSize.Height) + 16);
            Grid flyoutBackdrop = new() { Background = StudioTheme.Bg0 };
            flyout.HorizontalAlignment = HorizontalAlignment.Center;
            flyout.VerticalAlignment = VerticalAlignment.Center;
            flyoutBackdrop.Children.Add(flyout);
            CaptureElementToPng(flyoutBackdrop, 300, fh + 24, Path.Combine(outputDirectory, "tray-flyout.png"), dpiScale: 1.5);

            studioWin.ClosePermanently();
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempProfileDir))
                {
                    Directory.Delete(tempProfileDir, recursive: true);
                }
            }
            catch
            {
                // Ignore temp cleanup race.
            }
        }
    }
}
