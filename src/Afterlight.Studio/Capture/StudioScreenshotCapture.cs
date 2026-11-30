using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
}
