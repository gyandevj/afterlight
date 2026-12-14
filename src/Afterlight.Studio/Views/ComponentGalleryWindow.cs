using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Afterlight.Core;
using Afterlight.Core.Color;
using Afterlight.Display;
using Afterlight.Rendering.Lighting;
using Afterlight.Studio.Controls;
using Afterlight.Studio.Models;

namespace Afterlight.Studio.Views;

/// <summary>
/// Dev-only Part III U3 Component Gallery window (<c>--gallery</c>) showcasing every custom control
/// in default, active, hover, disabled, and loading states so UI polish can be screenshot-verified
/// at 100% and 150% DPI.
/// </summary>
public sealed class ComponentGalleryWindow : Window
{
    public ComponentGalleryWindow()
    {
        Title = "Afterlight — Component Gallery (Part III U3)";
        Width = 1280;
        Height = 860;
        Background = StudioTheme.Bg0;
        Foreground = StudioTheme.Text1;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        StudioTheme.AttachTokens(this);

        Content = BuildGalleryRoot();
    }

    public static FrameworkElement BuildGalleryRoot()
    {
        Grid root = new() { Background = StudioTheme.Bg0 };
        StudioTheme.AttachTokens(root);

        AmbientSpillCanvas spill = new();
        spill.UpdateColors(RgbaColor.FromHex("#FF8FA8"), RgbaColor.FromHex("#8A7BFF"), animate: false);
        root.Children.Add(spill);

        ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(24, 20, 24, 24) };
        StackPanel page = new();

        // Header
        DockPanel header = new() { Margin = new Thickness(0, 0, 0, 16) };
        StackPanel badges = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(badges, Dock.Right);
        badges.Children.Add(new BadgeChip("Part III · U1–U3", isAccent: true) { Margin = new Thickness(0, 0, 6, 0) });
        badges.Children.Add(new BadgeChip("Zero default WPF chrome", isOk: true));
        header.Children.Add(badges);

        StackPanel titleCol = new();
        titleCol.Children.Add(new TextBlock
        {
            Text = "◐ afterlight component gallery",
            FontFamily = StudioTheme.WordmarkSerifFont,
            FontSize = 30,
            Foreground = StudioTheme.Text1
        });
        titleCol.Children.Add(new TextBlock
        {
            Text = "Dark glass tokens, typography scale, interactive controls, and live media widgets.",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.5,
            Foreground = StudioTheme.Text2
        });
        header.Children.Add(titleCol);
        page.Children.Add(header);

        // 3-column showcase grid
        UniformGrid grid = new() { Columns = 3 };

        // Column 1: Buttons, Toggles, Badges, Kbd, Toast
        GlassPanel col1 = new(18, new Thickness(16), background: StudioTheme.GlassPop) { Margin = new Thickness(0, 0, 10, 10) };
        StackPanel c1 = new();
        c1.Children.Add(StudioTheme.CreateSectionHeader("Buttons & pills"));
        WrapPanel btnRow1 = new() { Margin = new Thickness(0, 0, 0, 8) };
        btnRow1.Children.Add(new PillButton("Primary", "Primary button", PillButtonVariant.Primary, PillButtonSize.Md36, iconGlyph: "▶") { Margin = new Thickness(0, 0, 6, 6) });
        btnRow1.Children.Add(new PillButton("Glass", "Glass button", PillButtonVariant.Glass, PillButtonSize.Md36, iconGlyph: "✦") { Margin = new Thickness(0, 0, 6, 6) });
        btnRow1.Children.Add(new PillButton("Ghost", "Ghost button", PillButtonVariant.Ghost, PillButtonSize.Md36) { Margin = new Thickness(0, 0, 6, 6) });
        btnRow1.Children.Add(new PillButton("Danger", "Danger button", PillButtonVariant.Danger, PillButtonSize.Md36) { Margin = new Thickness(0, 0, 6, 6) });
        btnRow1.Children.Add(new PillButton("Loading", "Loading button", PillButtonVariant.Glass, PillButtonSize.Sm28) { IsLoading = true, Margin = new Thickness(0, 0, 6, 6) });
        btnRow1.Children.Add(new PillButton("Disabled", "Disabled button", PillButtonVariant.Glass, PillButtonSize.Sm28) { IsEnabled = false, Margin = new Thickness(0, 0, 6, 6) });
        c1.Children.Add(btnRow1);

        StackPanel iconRow = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 10) };
        iconRow.Children.Add(new IconButton("◀", "Previous", "Previous", "←") { Margin = new Thickness(0, 0, 8, 0) });
        iconRow.Children.Add(new IconButton("★", "Active icon", "Pinned") { IsActive = true, Margin = new Thickness(0, 0, 8, 0) });
        iconRow.Children.Add(new FullscreenButton() { Margin = new Thickness(0, 0, 8, 0) });
        c1.Children.Add(iconRow);

        c1.Children.Add(StudioTheme.CreateSectionHeader("Switches, chips & toast"));
        c1.Children.Add(new ToggleRow("Show lyrics", "Live presentation active on secondary screen.", true, _ => { }, useAccentRose: true));
        c1.Children.Add(new ToggleRow("Flash safety", "Caps bright flashes under 3 Hz.", false, _ => { }));

        StackPanel chipRow = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 10) };
        chipRow.Children.Add(new StatusDot(StudioTheme.Ok) { Margin = new Thickness(0, 0, 6, 0) });
        chipRow.Children.Add(new BadgeChip("On screen", isOk: true) { Margin = new Thickness(0, 0, 6, 0) });
        chipRow.Children.Add(new BadgeChip("Pinned", isAccent: true) { Margin = new Thickness(0, 0, 6, 0) });
        chipRow.Children.Add(new KbdChip("F11") { Margin = new Thickness(0, 0, 6, 0) });
        chipRow.Children.Add(new KbdChip("Ctrl+1"));
        c1.Children.Add(chipRow);

        ToastBanner toast = new() { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 0) };
        toast.ShowMessage("Style: Constellation", reducedMotion: true);
        c1.Children.Add(toast);
        col1.PanelContent = c1;
        grid.Children.Add(col1);

        // Column 2: Sliders, Stepper, Dropdown, Segmented, Tabs, WeightSplit
        GlassPanel col2 = new(18, new Thickness(16), background: StudioTheme.GlassPop) { Margin = new Thickness(5, 0, 5, 10) };
        StackPanel c2 = new();
        c2.Children.Add(StudioTheme.CreateSectionHeader("Tabs & selectors"));
        c2.Children.Add(new TabStrip(["Style", "Type", "Color", "Light"], 0, _ => { }));
        c2.Children.Add(new SegmentedControl("Direction", ["Clockwise ↻", "Counter-CW ↺"], 0, _ => { }) { Margin = new Thickness(0, 0, 0, 8) });
        c2.Children.Add(new GlassDropdown("Mode", ["Orbit", "Pulse", "Chase", "Cinematic"], 0, _ => { }) { Margin = new Thickness(0, 0, 0, 8) });
        c2.Children.Add(new Stepper("Lobes", 1, 6, 4, _ => { }));

        c2.Children.Add(StudioTheme.CreateSectionHeader("Sliders & mix split"));
        c2.Children.Add(new SliderPlus("Seconds per revolution", 3, 60, 12, 12, v => $"{v:0.0} s", _ => { }, logScale: true));
        c2.Children.Add(new SliderPlus("Drop emphasis", 0, 2.0, 1.35, 1.0, v => $"{(int)Math.Round(v * 100)}%", _ => { }, leftIcon: "☀", rightIcon: "☀"));
        c2.Children.Add(new WeightSplit("Primary", "Secondary", 0.62, _ => { }));
        col2.PanelContent = c2;
        grid.Children.Add(col2);

        // Column 3: ColorWheel, PaletteStrip, LightPresets, LevelMeter, MonitorMap, Transport, Empty/Skeleton
        GlassPanel col3 = new(18, new Thickness(16), background: StudioTheme.GlassPop) { Margin = new Thickness(10, 0, 0, 10) };
        StackPanel c3 = new();
        c3.Children.Add(StudioTheme.CreateSectionHeader("Color & palette"));
        PaletteStrip strip = new();
        strip.UpdatePalette(OklchColorEngine.FromPreset(PalettePreset.MidnightEmber, StyleId.Constellation, 0, 42u));
        c3.Children.Add(strip);

        DockPanel wheelRow = new() { Margin = new Thickness(0, 8, 0, 8) };
        HsvColorWheelControl wheel = new() { Width = 128, Height = 128 };
        wheel.SetFromRgba(RgbaColor.FromHex("#FF8FA8"));
        DockPanel.SetDock(wheel, Dock.Left);
        wheelRow.Children.Add(wheel);

        UniformGrid lpGrid = new() { Columns = 2, Margin = new Thickness(10, 0, 0, 0) };
        lpGrid.Children.Add(new LightPresetCard(PerimeterLightPreset.Album, RgbaColor.FromHex("#FF8FA8"), RgbaColor.FromHex("#8A7BFF"), true, _ => { }));
        lpGrid.Children.Add(new LightPresetCard(PerimeterLightPreset.Aurora, RgbaColor.FromHex("#5BE3A1"), RgbaColor.FromHex("#62A8FF"), false, _ => { }));
        lpGrid.Children.Add(new LightPresetCard(PerimeterLightPreset.Sunset, RgbaColor.FromHex("#FFB27A"), RgbaColor.FromHex("#FF5E7E"), false, _ => { }));
        lpGrid.Children.Add(new LightPresetCard(PerimeterLightPreset.Ice, RgbaColor.FromHex("#B8E1FF"), RgbaColor.FromHex("#7B93FF"), false, _ => { }));
        wheelRow.Children.Add(lpGrid);
        c3.Children.Add(wheelRow);

        c3.Children.Add(StudioTheme.CreateSectionHeader("Audio & topology"));
        LevelMeterWithDropLamp meter = new() { Margin = new Thickness(0, 0, 0, 8) };
        meter.UpdateLevels(0.86f, 0.64f, 0.52f, 0.72f, true, 0.90f);
        c3.Children.Add(meter);

        MonitorMap map = new() { Height = 96 };
        var rPx = new ScreenRectPx(0, 0, 1920, 1080);
        var rDip = new ScreenRectDip(0, 0, 1280, 720);
        map.RenderDisplays(
        [
            new DisplaySelectionItem(1, "d1", @"\\.\DISPLAY1", "Main 240Hz OLED", false, true, 240, 1.5, rPx, rDip, rDip, false, false, false, false, false, PresentationSurfaceMode.ClickThroughOverlay),
            new DisplaySelectionItem(2, "d2", @"\\.\DISPLAY2", "Studio Display", false, false, 60, 1.0, rPx, rDip, rDip, true, true, true, true, false, PresentationSurfaceMode.ClickThroughOverlay),
            new DisplaySelectionItem(3, "d3", @"\\.\DISPLAY3", "Built-in Laptop", true, false, 60, 1.25, rPx, rDip, rDip, false, true, false, true, false, PresentationSurfaceMode.ClickThroughOverlay)
        ], null, null);
        c3.Children.Add(map);
        col3.PanelContent = c3;
        grid.Children.Add(col3);

        page.Children.Add(grid);

        // Bottom strip: Transport + SeekBar + Skeleton + EmptyState
        GlassPanel bottom = new(18, new Thickness(16), background: StudioTheme.GlassPop);
        Grid bGrid = new();
        bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });

        RelayCommand noop = new(_ => { });
        TransportControls transport = new(noop, noop, noop, noop, noop, 44);
        bGrid.Children.Add(transport);

        StackPanel seekWrap = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 20, 0) };
        SeekBar seek = new(_ => { });
        seek.UpdatePosition(68, 135);
        seekWrap.Children.Add(seek);
        StackPanel skelRow = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        skelRow.Children.Add(new SkeletonShimmer(120, 10, 5) { Margin = new Thickness(0, 0, 8, 0) });
        skelRow.Children.Add(new SkeletonShimmer(80, 10, 5));
        seekWrap.Children.Add(skelRow);
        Grid.SetColumn(seekWrap, 1);
        bGrid.Children.Add(seekWrap);

        EmptyStateView empty = new("Play something in Spotify.", "Afterlight syncs automatically when playback starts.") { Margin = new Thickness(0) };
        Grid.SetColumn(empty, 2);
        bGrid.Children.Add(empty);

        bottom.PanelContent = bGrid;
        page.Children.Add(bottom);

        scroll.Content = page;
        root.Children.Add(scroll);
        return root;
    }
}
