using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Afterlight.Display;
using System.Runtime.InteropServices;

namespace Afterlight.Host.Stage;

/// <summary>
/// Temporary click-through identify flash banner displayed on a target physical monitor
/// so the user can visually confirm which Windows display corresponds to each Screen item without losing focus.
/// </summary>
public sealed class IdentifyFlashOverlayManager : IDisposable
{
    private const int GWL_EXSTYLE = -20;
    private const uint WS_EX_TRANSPARENT = 0x00000020u;
    private const uint WS_EX_TOOLWINDOW = 0x00000080u;
    private const uint WS_EX_NOACTIVATE = 0x08000000u;

    private readonly List<(Window Window, DispatcherTimer Timer)> _openOverlays = [];
    private bool _disposed;

    public int ActiveFlashCount => _openOverlays.Count;

    public void ShowIdentifyFlash(DisplayMonitorInfo monitor, int displayNumber, TimeSpan duration)
    {
        if (_disposed || Application.Current is null)
        {
            return;
        }

        Application.Current.Dispatcher.Invoke(() =>
        {
            if (_disposed)
            {
                return;
            }

            const double cardW = 360.0;
            const double cardH = 132.0;

            ScreenRectDip work = monitor.WorkAreaDip;
            double left = work.X + ((work.Width - cardW) * 0.5);
            double top = work.Y + ((work.Height - cardH) * 0.5);

            var cardBorder = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = new SolidColorBrush(Color.FromArgb(235, 12, 14, 20)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 242, 106, 78)),
                BorderThickness = new Thickness(1.5),
                Padding = new Thickness(24, 18, 24, 18),
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = $"Display {displayNumber}",
                            FontSize = 13,
                            Foreground = new SolidColorBrush(Color.FromRgb(242, 130, 106)),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Margin = new Thickness(0, 0, 0, 4)
                        },
                        new TextBlock
                        {
                            Text = monitor.FriendlyName,
                            FontSize = 24,
                            FontWeight = FontWeights.SemiBold,
                            Foreground = new SolidColorBrush(Color.FromRgb(242, 239, 246)),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = $"{monitor.BoundsPx.Width}×{monitor.BoundsPx.Height} · {monitor.RefreshRateHz} Hz · {(int)Math.Round(monitor.DpiScale * 100)}%",
                            FontSize = 12,
                            Foreground = new SolidColorBrush(Color.FromRgb(156, 152, 166)),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Margin = new Thickness(0, 6, 0, 0)
                        }
                    }
                }
            };

            var win = new Window
            {
                Width = cardW,
                Height = cardH,
                Left = left,
                Top = top,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Topmost = true,
                ShowActivated = false,
                ShowInTaskbar = false,
                ResizeMode = ResizeMode.NoResize,
                Focusable = false,
                Content = cardBorder
            };

            win.SourceInitialized += (_, _) =>
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    uint ex = (uint)GetWindowLongPtrW(hwnd, GWL_EXSTYLE);
                    SetWindowLongPtrW(hwnd, GWL_EXSTYLE, (IntPtr)(ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE));
                }
            };

            var timer = new DispatcherTimer
            {
                Interval = duration.TotalMilliseconds > 100 ? duration : TimeSpan.FromSeconds(2.0)
            };

            timer.Tick += (_, _) =>
            {
                timer.Stop();
                _openOverlays.RemoveAll(entry => ReferenceEquals(entry.Window, win));
                try { win.Close(); } catch { }
            };

            _openOverlays.Add((win, timer));
            win.Show();
            timer.Start();
        });
    }

    public void CloseAll()
    {
        foreach (var (win, timer) in _openOverlays.ToArray())
        {
            try { timer.Stop(); } catch { }
            try { win.Close(); } catch { }
        }
        _openOverlays.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CloseAll();
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtrW(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtrW(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
}
