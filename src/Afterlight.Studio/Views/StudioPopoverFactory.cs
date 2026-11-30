using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Afterlight.Core;
using Afterlight.Media;
using Afterlight.Rendering;
using Afterlight.Rendering.Lighting;
using Afterlight.Studio.Controls;
using Afterlight.Studio.Models;
using Afterlight.Studio.ViewModels;

namespace Afterlight.Studio.Views;

/// <summary>
/// Builds the compact, accessible dark material popover cards for Size, Font, Screen,
/// Aesthetics, Lighting (with dual HSV color wheels + brightness sliders), Spotify,
/// Apple Music, More overflow, and About/Acknowledgments.
/// </summary>
internal static class StudioPopoverFactory
{
    public static FrameworkElement? BuildPopoverCard(StudioViewModel vm, StudioPopoverKind kind)
    {
        if (kind == StudioPopoverKind.None)
        {
            return null;
        }

        StackPanel body = new() { Margin = new Thickness(14, 12, 14, 12) };
        double width = kind switch
        {
            StudioPopoverKind.Lighting => 302,
            StudioPopoverKind.Screen => 360,
            StudioPopoverKind.Spotify or StudioPopoverKind.AppleMusic => 332,
            StudioPopoverKind.About => 380,
            _ => 296
        };

        switch (kind)
        {
            case StudioPopoverKind.Size:
                PopulateSizePopover(vm, body);
                break;
            case StudioPopoverKind.Font:
                PopulateFontPopover(vm, body);
                break;
            case StudioPopoverKind.Screen:
                PopulateScreenPopover(vm, body);
                break;
            case StudioPopoverKind.Aesthetics:
                PopulateAestheticsPopover(vm, body);
                break;
            case StudioPopoverKind.Lighting:
                PopulateLightingPopover(vm, body);
                break;
            case StudioPopoverKind.Spotify:
                PopulateServicePopover(vm, body, isSpotify: true);
                break;
            case StudioPopoverKind.AppleMusic:
                PopulateServicePopover(vm, body, isSpotify: false);
                break;
            case StudioPopoverKind.Overflow:
                PopulateOverflowPopover(vm, body);
                break;
            case StudioPopoverKind.About:
                PopulateAboutPopover(vm, body);
                break;
        }

        ScrollViewer scroller = new()
        {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = 525,
            Focusable = false,
            Resources = StudioTheme.CreateMinimalScrollViewerResources()
        };

        Border card = new()
        {
            Width = width,
            Background = StudioTheme.FrozenBrush(16, 19, 27, 248),
            BorderBrush = StudioTheme.BorderStrong,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Child = scroller,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 22,
                ShadowDepth = 8,
                Opacity = 0.62,
                Color = Colors.Black
            }
        };
        AutomationProperties.SetName(card, $"{kind} Settings Popover");
        return card;
    }

    private static void PopulateSizePopover(StudioViewModel vm, StackPanel root)
    {
        AddPopoverTitleRow(vm, root, "Text Size");

        DockPanel row = new() { Margin = new Thickness(0, 6, 0, 6) };
        TextBlock pctText = new()
        {
            Text = vm.TextSizePercentLabel,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = StudioTheme.TextPrimary,
            Width = 48,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(pctText, Dock.Left);

        Button resetBtn = StudioTheme.CreatePillButton("Reset", "Reset text size to 100 percent", vm.ResetTextSizeCommand, cornerRadius: 8, padding: new Thickness(10, 4, 10, 4));
        DockPanel.SetDock(resetBtn, Dock.Right);
        resetBtn.Margin = new Thickness(8, 0, 0, 0);

        Slider slider = StudioTheme.CreateSleekSlider(0.50, 1.80, vm.TextSizeScale, "Lyric text size scale");
        slider.SmallChange = 0.05;
        slider.LargeChange = 0.15;
        slider.VerticalAlignment = VerticalAlignment.Center;
        slider.ValueChanged += (_, e) =>
        {
            vm.TextSizeScale = (float)e.NewValue;
            pctText.Text = vm.TextSizePercentLabel;
        };
        resetBtn.Click += (_, _) =>
        {
            slider.Value = 1.0;
            pctText.Text = "100%";
        };

        row.Children.Add(pctText);
        row.Children.Add(resetBtn);
        row.Children.Add(slider);
        root.Children.Add(row);

        root.Children.Add(StudioTheme.CreateDivider());
        root.Children.Add(StudioTheme.CreateSectionHeader("Accessibility & Motion"));

        StackPanel motionRow = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
        motionRow.Children.Add(StudioTheme.CreatePillButton("Follow Windows", "Follow Windows reduced motion setting",
            new RelayCommand(_ => vm.ReducedMotionOverride = null),
            isPrimaryLight: vm.ReducedMotionOverride is null, cornerRadius: 8, padding: new Thickness(8, 4, 8, 4), fontSize: 11));
        Button reduceOn = StudioTheme.CreatePillButton("Reduced On", "Enable reduced motion",
            new RelayCommand(_ => { vm.ReducedMotionOverride = true; vm.OpenPopover = StudioPopoverKind.Size; }),
            isPrimaryLight: vm.ReducedMotionOverride == true, cornerRadius: 8, padding: new Thickness(8, 4, 8, 4), fontSize: 11);
        reduceOn.Margin = new Thickness(5, 0, 5, 0);
        motionRow.Children.Add(reduceOn);
        motionRow.Children.Add(StudioTheme.CreatePillButton("Full Motion", "Enable full motion",
            new RelayCommand(_ => { vm.ReducedMotionOverride = false; vm.OpenPopover = StudioPopoverKind.Size; }),
            isPrimaryLight: vm.ReducedMotionOverride == false, cornerRadius: 8, padding: new Thickness(8, 4, 8, 4), fontSize: 11));
        root.Children.Add(motionRow);

        TextBlock currentLineBox = new()
        {
            Text = string.IsNullOrEmpty(vm.OnDemandCurrentLineText) ? "Click below to read current line text on demand (screen-reader friendly)." : vm.OnDemandCurrentLineText,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            Foreground = StudioTheme.TextSecondary,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 6)
        };
        AutomationProperties.SetLiveSetting(currentLineBox, AutomationLiveSetting.Polite);
        Button readLineBtn = StudioTheme.CreatePillButton("Read current line now", "Read current lyric line on demand",
            new RelayCommand(_ =>
            {
                vm.UpdateOnDemandCurrentLineText();
                currentLineBox.Text = vm.OnDemandCurrentLineText;
            }), cornerRadius: 8, padding: new Thickness(10, 4, 10, 4), fontSize: 11.5);
        root.Children.Add(readLineBtn);
        root.Children.Add(currentLineBox);
    }

    private static void PopulateFontPopover(StudioViewModel vm, StackPanel root)
    {
        AddPopoverTitleRow(vm, root, "Typography");

        TextBlock subtitle = new()
        {
            Text = $"Active Windows face: {vm.SelectedFontSlot.ResolvedWindowsFamily}",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            Foreground = StudioTheme.TextSecondary,
            Margin = new Thickness(0, 0, 0, 6)
        };
        root.Children.Add(subtitle);

        foreach (TypographyPersonalitySlot slot in vm.TypographySlots)
        {
            bool selected = slot.SlotId == vm.SelectedFontSlot.SlotId;
            Border itemBd = new()
            {
                Background = selected ? StudioTheme.SurfacePillHover : Brushes.Transparent,
                BorderBrush = selected ? StudioTheme.BorderStrong : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 6, 9, 6),
                Margin = new Thickness(0, 1, 0, 1),
                Cursor = Cursors.Hand,
                Focusable = true,
                FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(8)
            };
            AutomationProperties.SetName(itemBd, $"{slot.ReferenceName}, using {slot.ResolvedWindowsFamily}");

            DockPanel row = new();
            TextBlock check = new()
            {
                Text = selected ? "✓" : " ",
                Width = 18,
                Foreground = StudioTheme.TextPrimary,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(check, Dock.Left);

            TextBlock actualBadge = new()
            {
                Text = slot.ResolvedWindowsFamily,
                FontSize = 10.5,
                Foreground = StudioTheme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(actualBadge, Dock.Right);

            TextBlock title = new()
            {
                Text = slot.ReferenceName,
                FontFamily = new FontFamily(slot.ResolvedWindowsFamily),
                FontSize = 13.5,
                Foreground = StudioTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };

            row.Children.Add(check);
            row.Children.Add(actualBadge);
            row.Children.Add(title);
            itemBd.Child = row;

            TypographyPersonalitySlot captured = slot;
            itemBd.MouseLeftButtonDown += (_, e) =>
            {
                vm.SelectedFontSlot = captured;
                vm.OpenPopover = StudioPopoverKind.None;
                vm.OpenPopover = StudioPopoverKind.Font;
                e.Handled = true;
            };
            itemBd.KeyDown += (_, e) =>
            {
                if (e.Key is Key.Enter or Key.Space)
                {
                    vm.SelectedFontSlot = captured;
                    vm.OpenPopover = StudioPopoverKind.None;
                    vm.OpenPopover = StudioPopoverKind.Font;
                    e.Handled = true;
                }
            };
            root.Children.Add(itemBd);
        }

        root.Children.Add(StudioTheme.CreateDivider());
        root.Children.Add(new TextBlock
        {
            Text = "Codestyle scenes preserve a monospace code role; Native Design scenes preserve native platform UI legibility.",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 10.8,
            Foreground = StudioTheme.TextMuted,
            TextWrapping = TextWrapping.Wrap
        });
    }

    private static void PopulateScreenPopover(StudioViewModel vm, StackPanel root)
    {
        AddPopoverTitleRow(vm, root, "Screen & Output Routing");

        // Primary Show/Hide + Presentation mode banner
        DockPanel showBanner = new() { Margin = new Thickness(0, 2, 0, 6) };
        Button showBtn = StudioTheme.CreatePillButton(
            vm.IsShowActive ? "Hide show" : "Show lyrics",
            vm.IsShowActive ? "Hide live presentation" : "Show lyrics in click-through overlay",
            new RelayCommand(_ =>
            {
                vm.ToggleShowPresentation();
                vm.OpenPopover = StudioPopoverKind.None;
                vm.OpenPopover = StudioPopoverKind.Screen;
            }),
            isPrimaryLight: !vm.IsShowActive,
            cornerRadius: 10,
            padding: new Thickness(12, 5, 12, 5));
        DockPanel.SetDock(showBtn, Dock.Right);

        TextBlock summary = new()
        {
            Text = vm.ScreenModeSummary,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.2,
            Foreground = StudioTheme.TextSecondary,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        showBanner.Children.Add(showBtn);
        showBanner.Children.Add(summary);
        root.Children.Add(showBanner);

        // Together / Lyrics only / Light only mode selector
        root.Children.Add(StudioTheme.CreateSectionHeader("Composition Layer Mode"));
        StackPanel layerSeg = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
        AddSegmentChoice(layerSeg, "Together", vm.LayerMode == StageLayerMode.Together, () => RefreshPopoverAfter(vm, StudioPopoverKind.Screen, () => vm.LayerMode = StageLayerMode.Together));
        AddSegmentChoice(layerSeg, "Lyrics only", vm.LayerMode == StageLayerMode.LyricsOnly, () => RefreshPopoverAfter(vm, StudioPopoverKind.Screen, () => vm.LayerMode = StageLayerMode.LyricsOnly));
        AddSegmentChoice(layerSeg, "Light only", vm.LayerMode == StageLayerMode.LightOnly, () => RefreshPopoverAfter(vm, StudioPopoverKind.Screen, () => vm.LayerMode = StageLayerMode.LightOnly));
        root.Children.Add(layerSeg);

        root.Children.Add(StudioTheme.CreateDivider());
        root.Children.Add(StudioTheme.CreateSectionHeader("Active Displays (Deduplicated)"));

        foreach (DisplaySelectionRowViewModel rowVm in vm.DisplayRows)
        {
            Border monitorCard = new()
            {
                Background = StudioTheme.SurfaceElevated,
                BorderBrush = StudioTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 3, 0, 3)
            };

            StackPanel cardStack = new();

            DockPanel header = new();
            Button idBtn = StudioTheme.CreatePillButton("Identify", $"Identify {rowVm.FriendlyName}", rowVm.IdentifyCommand,
                cornerRadius: 7, padding: new Thickness(8, 3, 8, 3), fontSize: 11);
            DockPanel.SetDock(idBtn, Dock.Right);

            StackPanel titleCol = new();
            titleCol.Children.Add(new TextBlock
            {
                Text = rowVm.FriendlyName,
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 12.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = StudioTheme.TextPrimary
            });
            titleCol.Children.Add(new TextBlock
            {
                Text = rowVm.SpecsBadge,
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 10.8,
                Foreground = StudioTheme.TextMuted
            });
            header.Children.Add(idBtn);
            header.Children.Add(titleCol);
            cardStack.Children.Add(header);

            // Independent Lyrics & Edge light toggles per display
            DisplaySelectionRowViewModel captured = rowVm;
            cardStack.Children.Add(StudioTheme.CreateToggleSwitch(
                "Lyrics on this display",
                $"Enable lyrics on {rowVm.FriendlyName}",
                rowVm.LyricsEnabled,
                val => captured.LyricsEnabled = val));
            cardStack.Children.Add(StudioTheme.CreateToggleSwitch(
                "Edge light on this display",
                $"Enable edge light on {rowVm.FriendlyName}",
                rowVm.EdgeLightEnabled,
                val => captured.EdgeLightEnabled = val));

            // Click-through overlay (default) vs explicit Immersive Fullscreen (#000000)
            StackPanel surfaceRow = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            AddSegmentChoice(surfaceRow, "Click-through overlay", !rowVm.IsImmersiveFullscreen, () =>
                RefreshPopoverAfter(vm, StudioPopoverKind.Screen, () => captured.SetClickThroughCommand.Execute(null)));
            AddSegmentChoice(surfaceRow, "Fullscreen (#000000)", rowVm.IsImmersiveFullscreen, () =>
                RefreshPopoverAfter(vm, StudioPopoverKind.Screen, () => captured.SetImmersiveCommand.Execute(null)));
            cardStack.Children.Add(surfaceRow);

            monitorCard.Child = cardStack;
            root.Children.Add(monitorCard);
        }
    }

    private static void PopulateAestheticsPopover(StudioViewModel vm, StackPanel root)
    {
        AddPopoverTitleRow(vm, root, "Aesthetics & Colors");

        if (vm.CuratedPaletteExplanationVisible)
        {
            Border noteCard = new()
            {
                Background = StudioTheme.FrozenBrush(36, 28, 22),
                BorderBrush = StudioTheme.FrozenBrush(88, 64, 44),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 6, 9, 6),
                Margin = new Thickness(0, 2, 0, 8),
                Child = new TextBlock
                {
                    Text = vm.CuratedPaletteExplanationText,
                    FontFamily = StudioTheme.UiSansFont,
                    FontSize = 11.0,
                    Foreground = StudioTheme.FrozenBrush(236, 216, 192),
                    TextWrapping = TextWrapping.Wrap
                }
            };
            root.Children.Add(noteCard);
        }

        root.Children.Add(StudioTheme.CreateSectionHeader("Instant Reversible Presets"));
        StackPanel presetRow = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
        presetRow.Children.Add(StudioTheme.CreatePillButton("Midnight Ember", "Apply Midnight Ember preset",
            new RelayCommand(_ => RefreshPopoverAfter(vm, StudioPopoverKind.Aesthetics, () => vm.ApplyPresetMidnightEmberCommand.Execute(null))),
            cornerRadius: 8, padding: new Thickness(8, 4, 8, 4), fontSize: 11));
        Button vtBtn = StudioTheme.CreatePillButton("Violet Thread", "Apply Violet Thread preset",
            new RelayCommand(_ => RefreshPopoverAfter(vm, StudioPopoverKind.Aesthetics, () => vm.ApplyPresetVioletThreadCommand.Execute(null))),
            cornerRadius: 8, padding: new Thickness(8, 4, 8, 4), fontSize: 11);
        vtBtn.Margin = new Thickness(5, 0, 5, 0);
        presetRow.Children.Add(vtBtn);
        presetRow.Children.Add(StudioTheme.CreatePillButton("Blackout", "Apply OLED Blackout preset",
            new RelayCommand(_ => RefreshPopoverAfter(vm, StudioPopoverKind.Aesthetics, () => vm.ApplyPresetBlackoutCommand.Execute(null))),
            cornerRadius: 8, padding: new Thickness(8, 4, 8, 4), fontSize: 11));
        root.Children.Add(presetRow);

        root.Children.Add(StudioTheme.CreateToggleSwitch(
            "Match album cover (Auto Sync)",
            "Automatically match palette to album cover",
            vm.MatchAlbumCover,
            val => vm.MatchAlbumCover = val));

        root.Children.Add(StudioTheme.CreateDivider());
        root.Children.Add(StudioTheme.CreateSectionHeader("Manual Color Roles (Live Preview)"));

        AddColorSwatchRow(root, "Lyric text", vm.CustomPrimaryText,
            ["#EAE6EC", "#FFFFFF", "#F4E4D0", "#D6E6FF", "#D8F2E4"],
            c => RefreshPopoverAfter(vm, StudioPopoverKind.Aesthetics, () => vm.CustomPrimaryText = c));
        AddColorSwatchRow(root, "Highlight", vm.CustomHighlight,
            ["#D89AA2", "#F27258", "#7480C4", "#E254B8", "#68C4A8"],
            c => RefreshPopoverAfter(vm, StudioPopoverKind.Aesthetics, () => vm.CustomHighlight = c));
        AddColorSwatchRow(root, "Secondary text", vm.CustomSecondaryText,
            ["#9A96A2", "#B2B4C2", "#A8988C", "#8496B0", "#7E8E88"],
            c => RefreshPopoverAfter(vm, StudioPopoverKind.Aesthetics, () => vm.CustomSecondaryText = c));

        Button resetBtn = StudioTheme.CreatePillButton("Reset colors", "Reset manual color overrides",
            new RelayCommand(_ => RefreshPopoverAfter(vm, StudioPopoverKind.Aesthetics, () => vm.ResetColorsCommand.Execute(null))),
            cornerRadius: 8, padding: new Thickness(10, 5, 10, 5), fontSize: 11.5);
        resetBtn.Margin = new Thickness(0, 8, 0, 0);
        root.Children.Add(resetBtn);
    }

    private static void PopulateLightingPopover(StudioViewModel vm, StackPanel root)
    {
        AddPopoverTitleRow(vm, root, "Perimeter Lighting");

        // Gradient: 1 Color / 2 Colors (60/40 mix)
        DockPanel gradRow = new() { Margin = new Thickness(0, 2, 0, 5) };
        gradRow.Children.Add(new TextBlock
        {
            Text = "Gradient",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12,
            Foreground = StudioTheme.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center
        });
        StackPanel gradSeg = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(gradSeg, Dock.Right);
        AddSegmentChoice(gradSeg, "2 Colors", vm.GradientMode == PerimeterGradientMode.TwoColor, () =>
            RefreshPopoverAfter(vm, StudioPopoverKind.Lighting, () => vm.GradientMode = PerimeterGradientMode.TwoColor));
        AddSegmentChoice(gradSeg, "1 Color", vm.GradientMode == PerimeterGradientMode.OneColor, () =>
            RefreshPopoverAfter(vm, StudioPopoverKind.Lighting, () => vm.GradientMode = PerimeterGradientMode.OneColor));
        gradRow.Children.Add(gradSeg);
        root.Children.Add(gradRow);

        // Animation: Default, Music Sync, Idle, No Animation
        root.Children.Add(StudioTheme.CreateSectionHeader("Animation Behavior"));
        WrapPanel animWrap = new() { Margin = new Thickness(0, 0, 0, 4) };
        AddSegmentChoice(animWrap, "Default", vm.AnimationMode == PerimeterAnimationMode.Default, () =>
            RefreshPopoverAfter(vm, StudioPopoverKind.Lighting, () => vm.AnimationMode = PerimeterAnimationMode.Default));
        AddSegmentChoice(animWrap, "Music Sync", vm.AnimationMode == PerimeterAnimationMode.MusicSync, () =>
            RefreshPopoverAfter(vm, StudioPopoverKind.Lighting, () => vm.AnimationMode = PerimeterAnimationMode.MusicSync));
        AddSegmentChoice(animWrap, "Idle", vm.AnimationMode == PerimeterAnimationMode.Idle, () =>
            RefreshPopoverAfter(vm, StudioPopoverKind.Lighting, () => vm.AnimationMode = PerimeterAnimationMode.Idle));
        AddSegmentChoice(animWrap, "No Animation", vm.AnimationMode == PerimeterAnimationMode.NoAnimation, () =>
            RefreshPopoverAfter(vm, StudioPopoverKind.Lighting, () => vm.AnimationMode = PerimeterAnimationMode.NoAnimation));
        root.Children.Add(animWrap);

        root.Children.Add(StudioTheme.CreateToggleSwitch(
            "Sound-reactive output loopback",
            "Enable Windows output loopback for Music Sync",
            vm.EnableAudioLoopback,
            val => RefreshPopoverAfter(vm, StudioPopoverKind.Lighting, () => vm.EnableAudioLoopback = val)));

        root.Children.Add(new TextBlock
        {
            Text = vm.LoopbackStatusNote,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 10.5,
            Foreground = StudioTheme.TextMuted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 5)
        });

        root.Children.Add(StudioTheme.CreateToggleSwitch(
            "Top-edge notch / camera inset",
            "Exclude top-center camera notch from edge lighting",
            vm.NotchCompatibility,
            val => vm.NotchCompatibility = val));

        // Thickness & Glow sliders
        AddLabeledSlider(root, "Thickness", vm.EdgeThickness, 0.40, 2.20, val => vm.EdgeThickness = (float)val);
        AddLabeledSlider(root, "Glow", vm.EdgeGlow, 0.0, 2.0, val => vm.EdgeGlow = (float)val);

        root.Children.Add(StudioTheme.CreateDivider());

        // Override album color + Dual Primary 60% / Secondary 40% HSV Color Wheels + Brightness Sliders!
        root.Children.Add(StudioTheme.CreateToggleSwitch(
            "Override album color",
            "Override album color with dual HSV color wheels",
            vm.OverrideAlbumColor,
            val => RefreshPopoverAfter(vm, StudioPopoverKind.Lighting, () => vm.OverrideAlbumColor = val)));

        Grid wheelsGrid = new()
        {
            Margin = new Thickness(0, 6, 0, 4),
            Opacity = vm.OverrideAlbumColor ? 1.0 : 0.78
        };
        wheelsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        wheelsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        wheelsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        wheelsGrid.Children.Add(BuildWheelColumn(
            "Primary · 60%",
            "Primary edge color wheel",
            vm.ManualEdgePrimary,
            c => { vm.OverrideAlbumColor = true; vm.ManualEdgePrimary = c; },
            colIndex: 0));

        wheelsGrid.Children.Add(BuildWheelColumn(
            "Secondary · 40%",
            "Secondary edge color wheel",
            vm.ManualEdgeSecondary,
            c => { vm.OverrideAlbumColor = true; vm.ManualEdgeSecondary = c; },
            colIndex: 2));

        root.Children.Add(wheelsGrid);

        root.Children.Add(StudioTheme.CreateDivider());
        root.Children.Add(StudioTheme.CreateSectionHeader("Stage, Power & Window"));

        root.Children.Add(StudioTheme.CreateToggleSwitch(
            "Idle stage (unlocked desktop)",
            "Enable optional Idle stage on unlocked desktop",
            vm.EnableIdleStage,
            val => vm.EnableIdleStage = val));
        root.Children.Add(StudioTheme.CreateToggleSwitch(
            "Keep screen awake while playing",
            "Keep screen awake while presentation is visible and music is playing",
            vm.KeepScreenAwakeWhilePlaying,
            val => vm.KeepScreenAwakeWhilePlaying = val));
        root.Children.Add(StudioTheme.CreateToggleSwitch(
            "Show Album Player window",
            "Show floating Album Player and motion-art window",
            vm.ShowAlbumPlayerWindow,
            val => vm.ShowAlbumPlayerWindow = val));
        root.Children.Add(StudioTheme.CreateToggleSwitch(
            "Show Studio in taskbar",
            "Show Studio window in Windows taskbar",
            vm.ShowStudioInTaskbar,
            val => vm.ShowStudioInTaskbar = val));
        root.Children.Add(StudioTheme.CreateToggleSwitch(
            "30 fps battery mode",
            "Cap animations at 30 frames per second to save battery",
            vm.BatteryMode30Fps,
            val => vm.BatteryMode30Fps = val));

        root.Children.Add(StudioTheme.CreateDivider());

        // Version, Check for Updates, Acknowledgments & Quit
        DockPanel verRow = new() { Margin = new Thickness(0, 2, 0, 4) };
        Button updBtn = StudioTheme.CreatePillButton("Check for Updates...", "Check for updates",
            new RelayCommand(_ => RefreshPopoverAfter(vm, StudioPopoverKind.Lighting, () => vm.CheckUpdatesCommand.Execute(null))),
            cornerRadius: 7, padding: new Thickness(8, 3, 8, 3), fontSize: 10.8);
        DockPanel.SetDock(updBtn, Dock.Right);
        verRow.Children.Add(updBtn);
        verRow.Children.Add(new TextBlock
        {
            Text = "Version 1.0.0",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            Foreground = StudioTheme.TextSecondary,
            VerticalAlignment = VerticalAlignment.Center
        });
        root.Children.Add(verRow);

        root.Children.Add(new TextBlock
        {
            Text = vm.UpdateStatusText,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 10.5,
            Foreground = StudioTheme.TextMuted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 6)
        });

        StackPanel bottomBtns = new() { Orientation = Orientation.Horizontal };
        bottomBtns.Children.Add(StudioTheme.CreatePillButton("Acknowledgments...", "Open third-party acknowledgments and licenses",
            new RelayCommand(_ => vm.OpenPopover = StudioPopoverKind.About),
            cornerRadius: 8, padding: new Thickness(10, 4, 10, 4), fontSize: 11));
        Button quitBtn = StudioTheme.CreatePillButton("Quit Afterlight", "Quit Afterlight completely",
            vm.QuitApplicationCommand, cornerRadius: 8, padding: new Thickness(10, 4, 10, 4), fontSize: 11);
        quitBtn.Margin = new Thickness(6, 0, 0, 0);
        bottomBtns.Children.Add(quitBtn);
        root.Children.Add(bottomBtns);
    }

    private static void PopulateServicePopover(StudioViewModel vm, StackPanel root, bool isSpotify)
    {
        DedicatedMusicServicePopoverStatus svc = isSpotify ? vm.SpotifyStatus : vm.AppleMusicStatus;
        string serviceName = isSpotify ? "Spotify" : "Apple Music";
        AddPopoverTitleRow(vm, root, $"{serviceName} & Lyrics");

        // Detection + Show on display CTA
        Border statusBox = new()
        {
            Background = StudioTheme.SurfaceElevated,
            BorderBrush = StudioTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 2, 0, 8)
        };
        StackPanel sbStack = new();
        sbStack.Children.Add(new TextBlock
        {
            Text = svc.IsDetected
                ? $"{serviceName} detected · {svc.PlaybackState}"
                : $"{serviceName} not currently playing (Local demo active)",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = svc.IsDetected ? StudioTheme.AccentSpotify : StudioTheme.TextSecondary
        });
        sbStack.Children.Add(new TextBlock
        {
            Text = svc.IsDetected && !string.IsNullOrWhiteSpace(svc.TrackTitle)
                ? $"{svc.TrackTitle} — {svc.Artist}"
                : $"{vm.CurrentTrackTitle} — {vm.CurrentTrackArtist}",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12,
            Foreground = StudioTheme.TextPrimary,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 6)
        });

        StackPanel ctaRow = new() { Orientation = Orientation.Horizontal };
        ctaRow.Children.Add(StudioTheme.CreatePillButton("Show on display", "Show presentation on target display",
            vm.ShowOnDisplayCommand, isPrimaryLight: true, cornerRadius: 8, padding: new Thickness(10, 4, 10, 4), fontSize: 11.5));
        if (!vm.MediaService.IsDemoMode)
        {
            Button demoBtn = StudioTheme.CreatePillButton("Preview Demo", "Switch to local 20s demo",
                vm.SwitchToDemoCommand, cornerRadius: 8, padding: new Thickness(9, 4, 9, 4), fontSize: 11);
            demoBtn.Margin = new Thickness(6, 0, 0, 0);
            ctaRow.Children.Add(demoBtn);
        }
        sbStack.Children.Add(ctaRow);
        statusBox.Child = sbStack;
        root.Children.Add(statusBox);

        // Source Picker & Pinning
        if (vm.AvailableSources.Count > 0)
        {
            root.Children.Add(StudioTheme.CreateSectionHeader("Compatible Windows Media Sessions"));
            foreach (MediaSessionSnapshot s in vm.AvailableSources)
            {
                DockPanel sRow = new() { Margin = new Thickness(0, 2, 0, 2) };
                string capturedId = s.SessionAppId;
                Button pinBtn = StudioTheme.CreatePillButton("Pin source", $"Pin {s.DisplaySourceName} as preferred source",
                    new RelayCommand(_ => _ = vm.PinSelectedSourceAsync(capturedId)),
                    cornerRadius: 7, padding: new Thickness(8, 2, 8, 2), fontSize: 10.5);
                DockPanel.SetDock(pinBtn, Dock.Right);
                sRow.Children.Add(pinBtn);
                sRow.Children.Add(new TextBlock
                {
                    Text = $"{s.DisplaySourceName}: {s.Title}",
                    FontFamily = StudioTheme.UiSansFont,
                    FontSize = 11.2,
                    Foreground = StudioTheme.TextSecondary,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                });
                root.Children.Add(sRow);
            }
            root.Children.Add(StudioTheme.CreateDivider());
        }

        // Timing Nudge (-1.0s to +1.0s in 0.1s steps)
        root.Children.Add(StudioTheme.CreateSectionHeader("Timing Nudge (-1.0s to +1.0s)"));
        DockPanel nudgeRow = new() { Margin = new Thickness(0, 2, 0, 4) };
        TextBlock nudgeVal = new()
        {
            Text = vm.TimingNudgeLabel,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = StudioTheme.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center
        };
        StackPanel nudgeBtns = new() { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(nudgeBtns, Dock.Right);
        nudgeBtns.Children.Add(StudioTheme.CreatePillButton("−0.1 Earlier", "Nudge lyrics 0.1 second earlier",
            new RelayCommand(_ => { vm.NudgeEarlierCommand.Execute(null); nudgeVal.Text = vm.TimingNudgeLabel; }),
            cornerRadius: 7, padding: new Thickness(8, 3, 8, 3), fontSize: 11));
        Button laterBtn = StudioTheme.CreatePillButton("+0.1 Later", "Nudge lyrics 0.1 second later",
            new RelayCommand(_ => { vm.NudgeLaterCommand.Execute(null); nudgeVal.Text = vm.TimingNudgeLabel; }),
            cornerRadius: 7, padding: new Thickness(8, 3, 8, 3), fontSize: 11);
        laterBtn.Margin = new Thickness(4, 0, 4, 0);
        nudgeBtns.Children.Add(laterBtn);
        nudgeBtns.Children.Add(StudioTheme.CreatePillButton("Reset", "Reset timing nudge to zero",
            new RelayCommand(_ => { vm.ResetNudgeCommand.Execute(null); nudgeVal.Text = vm.TimingNudgeLabel; }),
            cornerRadius: 7, padding: new Thickness(8, 3, 8, 3), fontSize: 11));
        nudgeRow.Children.Add(nudgeBtns);
        nudgeRow.Children.Add(nudgeVal);
        root.Children.Add(nudgeRow);

        root.Children.Add(new TextBlock
        {
            Text = $"{vm.TimingNudgeSignConvention} Resets automatically on track change.",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 10.5,
            Foreground = StudioTheme.TextMuted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 6)
        });

        root.Children.Add(StudioTheme.CreateDivider());
        root.Children.Add(StudioTheme.CreateSectionHeader("Lyric Pipeline & Local Import"));

        root.Children.Add(StudioTheme.CreateToggleSwitch(
            "Animate between line timestamps (Estimated words)",
            "Estimate word cues within synced line windows",
            vm.AnimateBetweenLineTimestamps,
            val => vm.AnimateBetweenLineTimestamps = val));

        // Ambiguous edition picker if multiple plausible matches exist
        if (vm.AmbiguousCandidates.Count > 1)
        {
            root.Children.Add(StudioTheme.CreateSectionHeader("Choose Plausible Recording Edition"));
            foreach (ScoredLyricCandidate cand in vm.AmbiguousCandidates)
            {
                string cid = cand.Candidate.CandidateId;
                Button pickBtn = StudioTheme.CreatePillButton(
                    $"{cand.Candidate.TrackName} · {cand.Candidate.AlbumName} ({cand.Candidate.DurationSeconds:F0}s)",
                    $"Select lyric edition {cand.Candidate.AlbumName}",
                    new RelayCommand(_ => _ = vm.ChooseEditionAsync(cid)),
                    cornerRadius: 7, padding: new Thickness(8, 4, 8, 4), fontSize: 10.8);
                pickBtn.Margin = new Thickness(0, 2, 0, 2);
                root.Children.Add(pickBtn);
            }
        }

        // Import LRC/TTML + Retry + Clear Cache
        WrapPanel fileActions = new() { Margin = new Thickness(0, 5, 0, 4) };
        Button importBtn = StudioTheme.CreatePillButton("Import .lrc / .ttml...", "Import local LRC or TTML timed lyric file",
            new RelayCommand(_ =>
            {
                OpenFileDialog dlg = new()
                {
                    Title = "Link Timed Lyric File to Track",
                    Filter = "Lyric Files (*.lrc;*.ttml;*.xml)|*.lrc;*.ttml;*.xml|All Files (*.*)|*.*"
                };
                if (dlg.ShowDialog() == true)
                {
                    StudioPopoverKind reopen = isSpotify ? StudioPopoverKind.Spotify : StudioPopoverKind.AppleMusic;
                    RefreshPopoverAfter(vm, reopen, () => vm.ImportLocalLyricFile(dlg.FileName));
                }
            }), cornerRadius: 8, padding: new Thickness(9, 4, 9, 4), fontSize: 11);
        importBtn.Margin = new Thickness(0, 0, 5, 4);
        fileActions.Children.Add(importBtn);

        Button retryBtn = StudioTheme.CreatePillButton("Retry lookup", "Retry automatic lyric lookup",
            vm.RetryLyricsLookupCommand, cornerRadius: 8, padding: new Thickness(9, 4, 9, 4), fontSize: 11);
        retryBtn.Margin = new Thickness(0, 0, 5, 4);
        fileActions.Children.Add(retryBtn);

        Button clearBtn = StudioTheme.CreatePillButton("Clear cache", "Clear local cached lyrics",
            new RelayCommand(_ =>
            {
                StudioPopoverKind reopen = isSpotify ? StudioPopoverKind.Spotify : StudioPopoverKind.AppleMusic;
                RefreshPopoverAfter(vm, reopen, () => vm.ClearLyricsCacheCommand.Execute(null));
            }), cornerRadius: 8, padding: new Thickness(9, 4, 9, 4), fontSize: 11);
        clearBtn.Margin = new Thickness(0, 0, 0, 4);
        fileActions.Children.Add(clearBtn);
        root.Children.Add(fileActions);

        if (!string.IsNullOrEmpty(vm.ImportFeedbackMessage))
        {
            root.Children.Add(new TextBlock
            {
                Text = vm.ImportFeedbackMessage,
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 11.0,
                Foreground = StudioTheme.AccentCoral,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 4)
            });
        }

        if (vm.IsPlainTextReadingVisible)
        {
            root.Children.Add(StudioTheme.CreateSectionHeader("Plain Text Reading View (Untimed)"));
            root.Children.Add(new TextBlock
            {
                Text = vm.PlainTextManualReadingContent,
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 11.2,
                Foreground = StudioTheme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 4)
            });
        }
    }

    private static void PopulateOverflowPopover(StudioViewModel vm, StackPanel root)
    {
        AddPopoverTitleRow(vm, root, "More Controls");
        AddMenuRedirectButton(root, "Aesthetics & Colors...", () => vm.OpenPopover = StudioPopoverKind.Aesthetics);
        AddMenuRedirectButton(root, "Perimeter Lighting...", () => vm.OpenPopover = StudioPopoverKind.Lighting);
        AddMenuRedirectButton(root, "Spotify Status & Nudge...", () => vm.OpenPopover = StudioPopoverKind.Spotify);
        AddMenuRedirectButton(root, "Apple Music Status...", () => vm.OpenPopover = StudioPopoverKind.AppleMusic);
        AddMenuRedirectButton(root, "Open Album Player", () => { vm.ShowAlbumPlayerWindow = true; vm.OpenPopover = StudioPopoverKind.None; });
        AddMenuRedirectButton(root, "Acknowledgments & About...", () => vm.OpenPopover = StudioPopoverKind.About);
    }

    private static void PopulateAboutPopover(StudioViewModel vm, StackPanel root)
    {
        AddPopoverTitleRow(vm, root, "About & Acknowledgments");
        root.Children.Add(new TextBlock
        {
            Text = vm.AcknowledgmentsText,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            Foreground = StudioTheme.TextSecondary,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 17
        });
    }

    private static FrameworkElement BuildWheelColumn(
        string title,
        string accessibleName,
        RgbaColor initialColor,
        Action<RgbaColor> onChanged,
        int colIndex)
    {
        StackPanel col = new() { HorizontalAlignment = HorizontalAlignment.Center };
        Grid.SetColumn(col, colIndex);

        col.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.0,
            FontWeight = FontWeights.Medium,
            Foreground = StudioTheme.TextSecondary,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 4)
        });

        HsvColorWheelControl wheel = new() { Width = 92, Height = 92 };
        AutomationProperties.SetName(wheel, accessibleName);
        wheel.SetFromRgba(initialColor);

        Slider brightSlider = StudioTheme.CreateSleekSlider(0.12, 1.0, wheel.Brightness, $"{accessibleName} brightness");
        brightSlider.Width = 92;
        brightSlider.Margin = new Thickness(0, 4, 0, 0);

        wheel.SelectedColorChanged += (_, c) => onChanged(c);
        brightSlider.ValueChanged += (_, e) => wheel.Brightness = e.NewValue;

        col.Children.Add(wheel);
        col.Children.Add(brightSlider);
        return col;
    }

    private static void AddColorSwatchRow(StackPanel root, string label, RgbaColor current, string[] hexChoices, Action<RgbaColor> onPick)
    {
        DockPanel row = new() { Margin = new Thickness(0, 3, 0, 3) };
        StackPanel swatches = new() { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(swatches, Dock.Right);

        foreach (string hex in hexChoices)
        {
            RgbaColor c = RgbaColor.FromHex(hex);
            bool match = MathF.Abs(c.R - current.R) < 0.04f && MathF.Abs(c.G - current.G) < 0.04f && MathF.Abs(c.B - current.B) < 0.04f;
            Border dot = new()
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = StudioTheme.ToWpfBrush(c),
                BorderBrush = match ? Brushes.White : StudioTheme.BorderSubtle,
                BorderThickness = new Thickness(match ? 2 : 1),
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = Cursors.Hand,
                Focusable = true,
                FocusVisualStyle = StudioTheme.CreateFocusVisualStyle(9)
            };
            AutomationProperties.SetName(dot, $"{label} {hex}");
            RgbaColor captured = c;
            dot.MouseLeftButtonDown += (_, e) => { onPick(captured); e.Handled = true; };
            dot.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Space) { onPick(captured); e.Handled = true; } };
            swatches.Children.Add(dot);
        }

        row.Children.Add(swatches);
        row.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12,
            Foreground = StudioTheme.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center
        });
        root.Children.Add(row);
    }

    private static void AddLabeledSlider(StackPanel root, string label, double initialValue, double min, double max, Action<double> onChanged)
    {
        StackPanel sp = new() { Margin = new Thickness(0, 3, 0, 4) };
        DockPanel top = new();
        TextBlock valTxt = new()
        {
            Text = string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(initialValue * 100)}%"),
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11,
            Foreground = StudioTheme.TextMuted
        };
        DockPanel.SetDock(valTxt, Dock.Right);
        top.Children.Add(valTxt);
        top.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.8,
            Foreground = StudioTheme.TextPrimary
        });

        Slider sl = StudioTheme.CreateSleekSlider(min, max, initialValue, label);
        sl.Margin = new Thickness(0, 1, 0, 0);
        sl.ValueChanged += (_, e) =>
        {
            valTxt.Text = string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(e.NewValue * 100)}%");
            onChanged(e.NewValue);
        };

        sp.Children.Add(top);
        sp.Children.Add(sl);
        root.Children.Add(sp);
    }

    private static void AddSegmentChoice(Panel container, string text, bool active, Action onClick)
    {
        Button btn = StudioTheme.CreatePillButton(
            text,
            text,
            new RelayCommand(_ => onClick()),
            isPrimaryLight: active,
            cornerRadius: 7,
            padding: new Thickness(9, 3, 9, 3),
            fontSize: 11);
        btn.Margin = new Thickness(0, 0, 4, 4);
        container.Children.Add(btn);
    }

    private static void AddMenuRedirectButton(StackPanel root, string label, Action action)
    {
        Button b = StudioTheme.CreatePillButton(label, label, new RelayCommand(_ => action()), cornerRadius: 8, padding: new Thickness(10, 6, 10, 6));
        b.HorizontalContentAlignment = HorizontalAlignment.Left;
        b.Margin = new Thickness(0, 2, 0, 2);
        root.Children.Add(b);
    }

    private static void AddPopoverTitleRow(StudioViewModel vm, StackPanel root, string title)
    {
        DockPanel header = new() { Margin = new Thickness(0, 0, 0, 6) };
        Button closeBtn = StudioTheme.CreatePillButton("✕", "Close popover", vm.ClosePopoverCommand, cornerRadius: 7, padding: new Thickness(7, 2, 7, 2), fontSize: 11);
        DockPanel.SetDock(closeBtn, Dock.Right);
        header.Children.Add(closeBtn);
        header.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = StudioTheme.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center
        });
        root.Children.Add(header);
    }

    private static void RefreshPopoverAfter(StudioViewModel vm, StudioPopoverKind kind, Action mutation)
    {
        mutation();
        vm.OpenPopover = StudioPopoverKind.None;
        vm.OpenPopover = kind;
    }
}
