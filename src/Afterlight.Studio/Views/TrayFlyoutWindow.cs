using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Afterlight.Core;
using Afterlight.Rendering.Lighting;
using Afterlight.Studio.Controls;
using Afterlight.Studio.ViewModels;

namespace Afterlight.Studio.Views;

/// <summary>
/// U6 Restyled 260 px glass tray flyout window (P-40):
/// - Matches Studio glass tokens with pulsing live-lyrics indicator glyph.
/// - Sections: Open Studio · Styles (pinned) · Show lyrics · Fullscreen · Lighting (on/off, preset)
///   · Keep awake · Start minimized · Quit.
/// - Full ↑ ↓ Enter Esc keyboard navigation + automatic dismiss on blur.
/// </summary>
public sealed class TrayFlyoutWindow : Window
{
    private readonly List<Button> _navItems = [];
    private int _focusedIndex;

    public TrayFlyoutWindow(StudioViewModel vm, Action onOpenStudio, Action onQuit)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        StudioTheme.AttachTokens(this);

        Content = BuildTrayFlyoutPanel(vm, onOpenStudio, onQuit, Close, _navItems);

        Deactivated += (_, _) => Close();
        PreviewKeyDown += OnFlyoutKeyDown;
    }

    public void PositionNearScreenPoint(double screenXDip, double screenYDip)
    {
        Measure(new Size(300, 600));
        double w = DesiredSize.Width > 10 ? DesiredSize.Width : 260;
        double h = DesiredSize.Height > 10 ? DesiredSize.Height : 440;
        Rect work = SystemParameters.WorkArea;
        Left = Math.Clamp(screenXDip - w * 0.5, work.Left + 8, Math.Max(work.Left + 8, work.Right - w - 8));
        Top = Math.Clamp(screenYDip - h - 10, work.Top + 8, Math.Max(work.Top + 8, work.Bottom - h - 8));
    }

    public static FrameworkElement BuildTrayFlyoutPanel(
        StudioViewModel vm,
        Action onOpenStudio,
        Action onQuit,
        Action? onClose,
        List<Button>? collectNavItems = null)
    {
        GlassPanel panel = new(16, new Thickness(12), isFloating: true, background: StudioTheme.GlassPop)
        {
            Width = 260
        };
        StudioTheme.AttachTokens(panel);

        StackPanel stack = new();

        // Header with pulsing glyph while lyrics are live
        DockPanel head = new() { Margin = new Thickness(2, 0, 2, 8) };
        BadgeChip liveChip = new(vm.IsShowActive ? "Live" : "Standby", isOk: vm.IsShowActive, isAccent: !vm.IsShowActive);
        DockPanel.SetDock(liveChip, Dock.Right);
        head.Children.Add(liveChip);

        StackPanel brand = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(new StatusDot(vm.IsShowActive ? StudioTheme.Ok : StudioTheme.Accent, 8) { Margin = new Thickness(0, 0, 7, 0) });
        brand.Children.Add(new TextBlock
        {
            Text = "afterlight",
            FontFamily = StudioTheme.WordmarkSerifFont,
            FontSize = 18,
            Foreground = StudioTheme.Text1,
            VerticalAlignment = VerticalAlignment.Center
        });
        head.Children.Add(brand);
        stack.Children.Add(head);

        // Open Studio primary action
        Button openBtn = CreateMenuRow("◐  Open Studio", "Open Afterlight Studio window", isPrimary: true, onClick: () => { onClose?.Invoke(); onOpenStudio(); });
        collectNavItems?.Add(openBtn);
        stack.Children.Add(openBtn);

        stack.Children.Add(StudioTheme.CreateDivider());
        stack.Children.Add(StudioTheme.CreateSectionHeader("Pinned styles"));

        List<StyleTileViewModel> pinned = vm.StyleTiles.Where(static t => t.IsPinned).Take(5).ToList();
        if (pinned.Count == 0)
        {
            pinned = vm.StyleTiles.Take(3).ToList();
        }
        foreach (StyleTileViewModel tile in pinned)
        {
            StyleId sid = tile.StyleId;
            bool active = vm.AppliedStyle == sid;
            Button sBtn = CreateMenuRow(
                active ? $"✓  {tile.DisplayName}" : $"    {tile.DisplayName}",
                $"Switch style to {tile.DisplayName}",
                isAccentActive: active,
                onClick: () => { vm.ApplyStyleLive(sid); onClose?.Invoke(); });
            collectNavItems?.Add(sBtn);
            stack.Children.Add(sBtn);
        }

        stack.Children.Add(StudioTheme.CreateDivider());

        Button lyricsBtn = CreateMenuRow(
            vm.IsShowActive ? "◉  Hide lyrics" : "○  Show lyrics",
            "Toggle live lyrics overlay",
            isAccentActive: vm.IsShowActive,
            onClick: () => { vm.ToggleShowPresentation(); onClose?.Invoke(); });
        collectNavItems?.Add(lyricsBtn);
        stack.Children.Add(lyricsBtn);

        Button fsBtn = CreateMenuRow(
            vm.IsFullscreenActive ? "⛶  Exit Fullscreen" : "⛶  Fullscreen (F11)",
            "Toggle Fullscreen stage",
            isAccentActive: vm.IsFullscreenActive,
            onClick: () => { vm.ToggleFullscreen(); onClose?.Invoke(); });
        collectNavItems?.Add(fsBtn);
        stack.Children.Add(fsBtn);

        stack.Children.Add(StudioTheme.CreateDivider());
        stack.Children.Add(StudioTheme.CreateSectionHeader("Perimeter lighting"));

        Button lightToggle = CreateMenuRow(
            vm.MasterLightEnabled ? "✦  Lighting: On" : "✦  Lighting: Off",
            "Toggle perimeter lighting",
            isAccentActive: vm.MasterLightEnabled,
            onClick: () => { vm.MasterLightEnabled = !vm.MasterLightEnabled; onClose?.Invoke(); });
        collectNavItems?.Add(lightToggle);
        stack.Children.Add(lightToggle);

        WrapPanel presetRow = new() { Margin = new Thickness(0, 4, 0, 2) };
        PerimeterLightPreset[] quickPresets = [PerimeterLightPreset.Album, PerimeterLightPreset.Aurora, PerimeterLightPreset.Sunset, PerimeterLightPreset.Ice];
        foreach (PerimeterLightPreset p in quickPresets)
        {
            PerimeterLightPreset preset = p;
            PillButton chip = new(preset.ToString(), $"Lighting preset {preset}", PillButtonVariant.Glass, PillButtonSize.Sm28)
            {
                Height = 24,
                MinHeight = 24,
                Padding = new Thickness(8, 0, 8, 0),
                IsActive = vm.LightPreset == preset,
                Margin = new Thickness(0, 0, 4, 4)
            };
            chip.Click += (_, _) => { vm.LightPreset = preset; onClose?.Invoke(); };
            presetRow.Children.Add(chip);
        }
        stack.Children.Add(presetRow);

        stack.Children.Add(StudioTheme.CreateDivider());

        Button awakeBtn = CreateMenuRow(
            vm.KeepScreenAwakeWhilePlaying ? "✓  Keep awake" : "    Keep awake",
            "Toggle keep screen awake",
            onClick: () => { vm.KeepScreenAwakeWhilePlaying = !vm.KeepScreenAwakeWhilePlaying; onClose?.Invoke(); });
        collectNavItems?.Add(awakeBtn);
        stack.Children.Add(awakeBtn);

        Button minBtn = CreateMenuRow(
            vm.StartMinimizedInTray ? "✓  Start minimized" : "    Start minimized",
            "Toggle start minimized in tray",
            onClick: () => { vm.StartMinimizedInTray = !vm.StartMinimizedInTray; onClose?.Invoke(); });
        collectNavItems?.Add(minBtn);
        stack.Children.Add(minBtn);

        stack.Children.Add(StudioTheme.CreateDivider());

        Button quitBtn = CreateMenuRow("×  Quit Afterlight", "Quit Afterlight completely", isDanger: true, onClick: () => { onClose?.Invoke(); onQuit(); });
        collectNavItems?.Add(quitBtn);
        stack.Children.Add(quitBtn);

        panel.PanelContent = stack;
        return panel;
    }

    private static Button CreateMenuRow(string label, string accessibleName, bool isPrimary = false, bool isAccentActive = false, bool isDanger = false, Action? onClick = null)
    {
        PillButtonVariant v = isPrimary
            ? PillButtonVariant.Primary
            : (isDanger ? PillButtonVariant.Danger : (isAccentActive ? PillButtonVariant.Glass : PillButtonVariant.Ghost));

        PillButton btn = new(label, accessibleName, v, PillButtonSize.Sm28)
        {
            Height = 30,
            MinHeight = 30,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            IsActive = isAccentActive,
            Margin = new Thickness(0, 1, 0, 1)
        };
        if (onClick is not null)
        {
            btn.Click += (_, _) => onClick();
        }
        return btn;
    }

    private void OnFlyoutKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }

        if (_navItems.Count == 0) return;

        if (e.Key == Key.Down)
        {
            _focusedIndex = (_focusedIndex + 1) % _navItems.Count;
            _navItems[_focusedIndex].Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            _focusedIndex = (_focusedIndex - 1 + _navItems.Count) % _navItems.Count;
            _navItems[_focusedIndex].Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            if (_focusedIndex >= 0 && _focusedIndex < _navItems.Count)
            {
                _navItems[_focusedIndex].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                e.Handled = true;
            }
        }
    }
}
