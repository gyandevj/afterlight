using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Afterlight.Core;
using Afterlight.Display;
using Afterlight.Rendering;
using Afterlight.Rendering.Lighting;
using Afterlight.Studio.Controls;
using Afterlight.Studio.Models;
using Afterlight.Studio.ViewModels;
using Microsoft.Win32;

namespace Afterlight.Studio.Views;

/// <summary>
/// Builds all 6 Part III U4 Inspector tabs (Style · Type · Color · Light · Screens · Looks)
/// using strictly custom glass controls from <see cref="StudioControls"/> — zero default WPF controls.
/// </summary>
internal static class StudioInspectorFactory
{
    public sealed record InspectorLiveHandles(
        PaletteStrip? PaletteStrip,
        LevelMeterWithDropLamp? LevelMeter,
        MonitorMap? MonitorMap,
        WeightSplit? WeightSplit);

    public static (FrameworkElement Content, InspectorLiveHandles Handles) BuildTab(
        StudioViewModel vm,
        InspectorTab tab,
        Action<string> showToast,
        Action requestRebuildTab)
    {
        ScrollViewer scroll = new()
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 0, 4, 0)
        };
        StudioTheme.AttachTokens(scroll);

        StackPanel body = new() { Margin = new Thickness(0, 2, 0, 12) };
        PaletteStrip? paletteStrip = null;
        LevelMeterWithDropLamp? levelMeter = null;
        MonitorMap? monitorMap = null;
        WeightSplit? weightSplit = null;

        switch (tab)
        {
            case InspectorTab.Style:
                BuildStyleTab(vm, body, showToast, requestRebuildTab);
                break;
            case InspectorTab.Type:
                BuildTypeTab(vm, body, showToast, requestRebuildTab);
                break;
            case InspectorTab.Color:
                paletteStrip = BuildColorTab(vm, body, showToast, requestRebuildTab);
                break;
            case InspectorTab.Light:
                (levelMeter, weightSplit) = BuildLightTab(vm, body, showToast, requestRebuildTab);
                break;
            case InspectorTab.Screens:
                monitorMap = BuildScreensTab(vm, body, showToast, requestRebuildTab);
                break;
            case InspectorTab.Looks:
                BuildLooksTab(vm, body, showToast, requestRebuildTab);
                break;
        }

        scroll.Content = body;
        return (scroll, new InspectorLiveHandles(paletteStrip, levelMeter, monitorMap, weightSplit));
    }

    private static void BuildStyleTab(StudioViewModel vm, StackPanel body, Action<string> showToast, Action rebuild)
    {
        StyleCatalogMetadata meta = vm.PreviewedMetadata;

        // Style identity card
        GlassPanel headerCard = new(14, new Thickness(12), background: StudioTheme.Glass);
        StackPanel hStack = new();
        DockPanel titleRow = new();
        BadgeChip familyChip = new(meta.FamilyName, isAccent: true);
        DockPanel.SetDock(familyChip, Dock.Right);
        titleRow.Children.Add(familyChip);
        titleRow.Children.Add(new TextBlock
        {
            Text = meta.DisplayName,
            FontFamily = StudioTheme.WordmarkSerifFont,
            FontSize = 22,
            Foreground = StudioTheme.Text1,
            VerticalAlignment = VerticalAlignment.Center
        });
        hStack.Children.Add(titleRow);

        hStack.Children.Add(new TextBlock
        {
            Text = meta.ShortDescription,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.5,
            Foreground = StudioTheme.Text2,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 10)
        });

        UniformGrid actions = new() { Rows = 1, Columns = 2 };
        PillButton selectBtn = new(
            vm.IsPreviewedAlreadyApplied ? "Active on stage" : "Select style",
            "Apply previewed style to live stage",
            vm.IsPreviewedAlreadyApplied ? PillButtonVariant.Glass : PillButtonVariant.Primary,
            PillButtonSize.Md36,
            iconGlyph: vm.IsPreviewedAlreadyApplied ? "✓" : "▶")
        {
            IsActive = vm.IsPreviewedAlreadyApplied,
            Margin = new Thickness(0, 0, 6, 0)
        };
        selectBtn.Click += (_, _) =>
        {
            vm.ApplyPreviewedStyleToLive();
            showToast($"Style: {vm.PreviewTitle}");
            rebuild();
        };

        PillButton pinBtn = new(
            vm.IsPreviewedPinned ? "Pinned" : "Pin to tray",
            "Pin or unpin style",
            PillButtonVariant.Glass,
            PillButtonSize.Md36,
            iconGlyph: vm.IsPreviewedPinned ? "★" : "☆")
        {
            IsActive = vm.IsPreviewedPinned
        };
        pinBtn.Click += (_, _) =>
        {
            vm.TogglePinStyle(vm.PreviewedStyle);
            showToast(vm.IsPreviewedPinned ? $"Pinned: {vm.PreviewTitle}" : $"Unpinned: {vm.PreviewTitle}");
            rebuild();
        };

        actions.Children.Add(selectBtn);
        actions.Children.Add(pinBtn);
        hStack.Children.Add(actions);
        headerCard.PanelContent = hStack;
        body.Children.Add(headerCard);

        // Contextual Style Options (Bible U4)
        body.Children.Add(StudioTheme.CreateSectionHeader($"{meta.DisplayName} options"));
        BuildContextualStyleOptions(vm, body, showToast, rebuild);

        body.Children.Add(StudioTheme.CreateDivider());
        body.Children.Add(StudioTheme.CreateSectionHeader("Lyric presentation"));
        string[] layerLabels = ["Together", "Lyrics only", "Light only"];
        int layerIdx = vm.LayerMode switch
        {
            StageLayerMode.LyricsOnly => 1,
            StageLayerMode.LightOnly => 2,
            _ => 0
        };
        body.Children.Add(new SegmentedControl("Stage layer mode", layerLabels, layerIdx, idx =>
        {
            vm.LayerMode = idx switch
            {
                1 => StageLayerMode.LyricsOnly,
                2 => StageLayerMode.LightOnly,
                _ => StageLayerMode.Together
            };
            showToast($"Stage: {layerLabels[idx]}");
        }));

        body.Children.Add(new ToggleRow(
            "Reduced motion",
            "Disables camera parallax and simplifies transitions.",
            vm.ReducedMotionOverride ?? false,
            on => { vm.ReducedMotionOverride = on; showToast(on ? "Reduced motion on" : "Reduced motion off"); }));
    }

    private static void BuildContextualStyleOptions(StudioViewModel vm, StackPanel body, Action<string> showToast, Action rebuild)
    {
        switch (vm.PreviewedStyle)
        {
            case StyleId.Branches:
            {
                string[] themes = ["Auto", "Sakura", "Wisteria", "Autumn Maple", "Winter Frost", "Emerald Moss", "Golden Willow"];
                RgbaColor[] dots =
                [
                    RgbaColor.FromHex("#FF8FA8"), RgbaColor.FromHex("#FFB7CE"), RgbaColor.FromHex("#B794FF"),
                    RgbaColor.FromHex("#FF8C5A"), RgbaColor.FromHex("#A5D8FF"), RgbaColor.FromHex("#5BE3A1"),
                    RgbaColor.FromHex("#FFD166")
                ];
                WrapPanel grid = new() { Margin = new Thickness(0, 2, 0, 6) };
                for (int i = 0; i < themes.Length; i++)
                {
                    string themeName = themes[i];
                    bool active = string.Equals(vm.BranchesThemeName, themeName, StringComparison.OrdinalIgnoreCase);
                    PillButton chip = new(themeName, $"Branch theme {themeName}", PillButtonVariant.Glass, PillButtonSize.Sm28, iconGlyph: "●")
                    {
                        IsActive = active,
                        Margin = new Thickness(0, 0, 6, 6)
                    };
                    chip.Click += (_, _) => { vm.BranchesThemeName = themeName; showToast($"Branch theme: {themeName}"); rebuild(); };
                    grid.Children.Add(chip);
                }
                body.Children.Add(grid);
                break;
            }

            case StyleId.Visual:
            case StyleId.FisheyeVisual:
            case StyleId.CodestyleVisual:
            {
                string[] iconStyles = ["Fluent 3D", "Color emoji", "Cute vector"];
                int icIdx = Array.IndexOf(iconStyles, vm.VisualIconStyleName);
                body.Children.Add(new SegmentedControl("Icon visual style", iconStyles, icIdx < 0 ? 0 : icIdx, idx =>
                {
                    vm.VisualIconStyleName = iconStyles[idx];
                    showToast($"Icons: {iconStyles[idx]}");
                }));
                body.Children.Add(new SliderPlus(
                    "Icon density", 0.5, 1.5, vm.VisualDensity, 1.0,
                    v => $"{(int)Math.Round(v * 100)}%",
                    v => vm.VisualDensity = (float)v,
                    hint: "Controls how frequently semantic icons accent key nouns."));
                body.Children.Add(new ToggleRow(
                    "Family-friendly icons",
                    "Uses playful, softened iconography across all tracks.",
                    vm.VisualFamilyFriendly,
                    on => vm.VisualFamilyFriendly = on));
                break;
            }

            case StyleId.Codestyle:
            {
                string[] varieties = ["All 10 languages", "Systems (C#/Rust/Go)", "Web & SQL", "Shaders & YAML"];
                int idx = Math.Max(0, Array.IndexOf(varieties, vm.CodestyleVariety));
                body.Children.Add(new GlassDropdown("Codestyle language variety", varieties, idx, i =>
                {
                    vm.CodestyleVariety = varieties[i];
                    showToast($"Codestyle: {varieties[i]}");
                }));
                break;
            }

            case StyleId.Constellation:
            {
                body.Children.Add(new SliderPlus(
                    "Star density", 0.5, 1.5, vm.ConstellationStarDensity, 1.0,
                    v => $"{(int)Math.Round(v * 100)}%",
                    v => vm.ConstellationStarDensity = (float)v));
                body.Children.Add(new SliderPlus(
                    "Line brightness", 0.4, 1.6, vm.ConstellationLineBrightness, 1.0,
                    v => $"{(int)Math.Round(v * 100)}%",
                    v => vm.ConstellationLineBrightness = (float)v));
                break;
            }

            case StyleId.NativeDesign:
            case StyleId.NativeDesignMoney:
            {
                body.Children.Add(new ToggleRow("Show reactions", "Pop tapback reactions on repeated chorus hooks.", vm.NativeShowReactions, on => vm.NativeShowReactions = on));
                body.Children.Add(new ToggleRow("Show rich cards", "Payment sheets, arcade cards, and 2.5D map pins.", vm.NativeShowRichCards, on => vm.NativeShowRichCards = on));
                string[] freqs = ["Subtle", "Balanced", "Frequent"];
                int fIdx = Math.Max(0, Array.IndexOf(freqs, vm.NativeCardFrequency));
                body.Children.Add(new SegmentedControl("Rich card frequency", freqs, fIdx, i => vm.NativeCardFrequency = freqs[i]) { Margin = new Thickness(0, 6, 0, 0) });
                break;
            }

            case StyleId.Mixed:
            {
                string[] modes = ["Adaptive (Morph + Depth)", "Depth Push", "Calm Fade"];
                int mIdx = Math.Max(0, Array.IndexOf(modes, vm.MixedTransitionStyle));
                body.Children.Add(new GlassDropdown("Mixed transition style", modes, mIdx, i =>
                {
                    vm.MixedTransitionStyle = modes[i];
                    showToast($"Transitions: {modes[i]}");
                }));
                body.Children.Add(new ToggleRow(
                    "Action Crime Thriller on drops",
                    "Allows brutalist dossier drop slams during peak energy.",
                    vm.MixedAllowThrillerOnDrops,
                    on => vm.MixedAllowThrillerOnDrops = on,
                    useAccentRose: true));
                break;
            }

            default:
            {
                body.Children.Add(new TextBlock
                {
                    Text = "Deterministic song-seeded choreography adapts automatically to verses, builds, drops, and bridges.",
                    FontFamily = StudioTheme.UiSansFont,
                    FontSize = 11.5,
                    Foreground = StudioTheme.Text2,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 6)
                });
                break;
            }
        }
    }

    private static void BuildTypeTab(StudioViewModel vm, StackPanel body, Action<string> showToast, Action rebuild)
    {
        body.Children.Add(StudioTheme.CreateSectionHeader("Scale & hierarchy"));
        body.Children.Add(new SliderPlus(
            "Text size", 0.50, 2.00, vm.TextSizeScale, 1.00,
            v => $"{(int)Math.Round(v * 100)}%",
            v => vm.TextSizeScale = (float)v,
            leftIcon: "A", rightIcon: "A",
            hint: "Double-click slider to reset to 100%."));

        body.Children.Add(new SliderPlus(
            "Text glow", 0.00, 1.00, vm.TextGlowIntensity, 0.00,
            v => v <= 0.01 ? "Off · Crisp" : $"{(int)Math.Round(v * 100)}%",
            v => vm.TextGlowIntensity = (float)v,
            hint: "Off (0%) by default for razor-sharp non-glowing lyrics."));

        body.Children.Add(new SliderPlus(
            "Hero scale", 0.80, 1.20, vm.HeroScale, 1.00,
            v => $"{v:0.00}×",
            v => vm.HeroScale = (float)v,
            hint: "Adjusts dramatic emphasis on peak keywords."));

        body.Children.Add(new SliderPlus(
            "Weight contrast", 0.60, 1.40, vm.WeightContrast, 1.00,
            v => $"{(int)Math.Round(v * 100)}%",
            v => vm.WeightContrast = (float)v));

        body.Children.Add(StudioTheme.CreateDivider());
        body.Children.Add(StudioTheme.CreateSectionHeader("Font pairing override"));

        foreach (TypographyPersonalitySlot slot in vm.TypographySlots)
        {
            TypographyPersonalitySlot captured = slot;
            bool isSel = string.Equals(vm.SelectedFontSlot.ReferenceName, captured.ReferenceName, StringComparison.OrdinalIgnoreCase);
            Border row = new()
            {
                Background = isSel ? StudioTheme.GlassHi : StudioTheme.Glass,
                BorderBrush = isSel ? StudioTheme.Accent : StudioTheme.Stroke,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 6),
                Cursor = Cursors.Hand
            };
            DockPanel dp = new();
            if (isSel)
            {
                BadgeChip active = new("Active", isAccent: true);
                DockPanel.SetDock(active, Dock.Right);
                dp.Children.Add(active);
            }
            StackPanel sp = new();
            sp.Children.Add(new TextBlock
            {
                Text = captured.ReferenceName,
                FontFamily = new FontFamily(captured.ResolvedWindowsFamily),
                FontSize = 13.0,
                FontWeight = FontWeights.SemiBold,
                Foreground = StudioTheme.Text1
            });
            sp.Children.Add(new TextBlock
            {
                Text = captured.ResolvedWindowsFamily,
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 10.5,
                Foreground = StudioTheme.Text3
            });
            dp.Children.Add(sp);
            row.Child = dp;
            row.MouseLeftButtonUp += (_, _) =>
            {
                vm.SelectedFontSlot = captured;
                showToast($"Font: {captured.ReferenceName}");
                rebuild();
            };
            body.Children.Add(row);
        }

        PillButton resetBtn = new("Reset typography", "Reset typography to defaults", PillButtonVariant.Glass, PillButtonSize.Sm28)
        {
            Margin = new Thickness(0, 6, 0, 0)
        };
        resetBtn.Click += (_, _) =>
        {
            vm.TextSizeScale = 1.0f;
            vm.HeroScale = 1.0f;
            vm.WeightContrast = 1.0f;
            vm.SelectedFontSlot = vm.TypographySlots[0];
            showToast("Typography reset");
            rebuild();
        };
        body.Children.Add(resetBtn);
    }

    private static PaletteStrip BuildColorTab(StudioViewModel vm, StackPanel body, Action<string> showToast, Action rebuild)
    {
        body.Children.Add(StudioTheme.CreateSectionHeader("Live song palette"));
        PaletteStrip strip = new();
        strip.UpdatePalette(vm.EvaluateLiveScenePalette(vm.DisplayRouting.SharedClock.Sample().RawPositionSeconds));
        body.Children.Add(strip);

        body.Children.Add(new SliderPlus(
            "Match album", 0.0, 1.0, vm.MatchAlbumAmount, 1.0,
            v => $"{(int)Math.Round(v * 100)}%",
            v => vm.MatchAlbumAmount = (float)v,
            hint: "Blends live OKLCH artwork accents into lyrics and glow."));

        body.Children.Add(StudioTheme.CreateSectionHeader("Base mood presets"));
        UniformGrid presets = new() { Rows = 1, Columns = 3, Margin = new Thickness(0, 0, 0, 8) };
        PillButton ember = new("Midnight", "Midnight Ember palette", PillButtonVariant.Glass, PillButtonSize.Sm28, command: vm.ApplyPresetMidnightEmberCommand) { Margin = new Thickness(0, 0, 4, 0) };
        PillButton violet = new("Violet", "Violet Thread palette", PillButtonVariant.Glass, PillButtonSize.Sm28, command: vm.ApplyPresetVioletThreadCommand) { Margin = new Thickness(2, 0, 2, 0) };
        PillButton blackout = new("Blackout", "OLED Blackout palette", PillButtonVariant.Glass, PillButtonSize.Sm28, command: vm.ApplyPresetBlackoutCommand) { Margin = new Thickness(4, 0, 0, 0) };
        ember.Click += (_, _) => { showToast("Palette: Midnight Ember"); rebuild(); };
        violet.Click += (_, _) => { showToast("Palette: Violet Thread"); rebuild(); };
        blackout.Click += (_, _) => { showToast("Palette: Blackout"); rebuild(); };
        presets.Children.Add(ember);
        presets.Children.Add(violet);
        presets.Children.Add(blackout);
        body.Children.Add(presets);

        body.Children.Add(StudioTheme.CreateDivider());
        body.Children.Add(StudioTheme.CreateSectionHeader("Custom color wells"));

        // Active well selector + 176px smooth 60fps HSV/OKLCH color wheel
        int activeWell = 0;
        string[] wellLabels = ["Lyric", "Highlight", "Secondary"];
        RgbaColor GetWellColor(int idx) => idx switch
        {
            1 => vm.CustomHighlight,
            2 => vm.CustomSecondaryText,
            _ => vm.CustomPrimaryText
        };

        TextBox hexBox = new()
        {
            Text = StudioTheme.ToHex(GetWellColor(0)),
            FontFamily = StudioTheme.MonoFont,
            FontSize = 12,
            Foreground = StudioTheme.Text1,
            Background = StudioTheme.Bg1,
            BorderBrush = StudioTheme.Stroke,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 4, 8, 4),
            Width = 96
        };
        AutomationProperties.SetName(hexBox, "Hex color input");

        HsvColorWheelControl wheel = new()
        {
            Width = 176,
            Height = 176,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 8, 0, 8)
        };
        wheel.SetFromRgba(GetWellColor(0));

        SliderPlus brightness = new(
            "Brightness", 0.25, 1.0, wheel.Brightness, 0.92,
            v => $"{(int)Math.Round(v * 100)}%",
            v =>
            {
                wheel.Brightness = v;
                RgbaColor adj = wheel.SelectedColor;
                ApplyWell(vm, activeWell, adj);
                hexBox.Text = StudioTheme.ToHex(adj);
            },
            leftIcon: "☀", rightIcon: "☀");

        SegmentedControl wellSeg = new("Active color well", wellLabels, 0, idx =>
        {
            activeWell = idx;
            RgbaColor c = GetWellColor(idx);
            wheel.SetFromRgba(c);
            brightness.SetValueSilently(wheel.Brightness);
            hexBox.Text = StudioTheme.ToHex(c);
        });
        body.Children.Add(wellSeg);

        wheel.SelectedColorChanged += (_, color) =>
        {
            ApplyWell(vm, activeWell, color);
            hexBox.Text = StudioTheme.ToHex(color);
            strip.UpdatePalette(vm.EvaluateLiveScenePalette(vm.DisplayRouting.SharedClock.Sample().RawPositionSeconds));
        };
        body.Children.Add(wheel);
        body.Children.Add(brightness);

        DockPanel hexRow = new() { Margin = new Thickness(0, 2, 0, 8) };
        PillButton resetColors = new("Reset colors", "Reset custom colors", PillButtonVariant.Glass, PillButtonSize.Sm28, command: vm.ResetColorsCommand);
        resetColors.Click += (_, _) => { showToast("Colors reset"); rebuild(); };
        DockPanel.SetDock(resetColors, Dock.Right);
        hexRow.Children.Add(resetColors);
        StackPanel hexWrap = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        hexWrap.Children.Add(new TextBlock { Text = "Hex", FontFamily = StudioTheme.UiSansFont, FontSize = 11.5, Foreground = StudioTheme.Text3, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        hexWrap.Children.Add(hexBox);
        hexRow.Children.Add(hexWrap);
        body.Children.Add(hexRow);

        hexBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                try
                {
                    RgbaColor parsed = RgbaColor.FromHex(hexBox.Text);
                    wheel.SetFromRgba(parsed);
                    ApplyWell(vm, activeWell, parsed);
                    showToast($"Applied {hexBox.Text.ToUpperInvariant()}");
                }
                catch { /* ignore invalid hex while typing */ }
            }
        };

        return strip;
    }

    private static void ApplyWell(StudioViewModel vm, int idx, RgbaColor c)
    {
        switch (idx)
        {
            case 1: vm.CustomHighlight = c; break;
            case 2: vm.CustomSecondaryText = c; break;
            default: vm.CustomPrimaryText = c; break;
        }
    }

    private static (LevelMeterWithDropLamp, WeightSplit) BuildLightTab(StudioViewModel vm, StackPanel body, Action<string> showToast, Action rebuild)
    {
        body.Children.Add(new ToggleRow(
            "Perimeter light",
            "Orbiting edge-light SDF glow around selected screens.",
            vm.MasterLightEnabled,
            on => { vm.MasterLightEnabled = on; showToast(on ? "Perimeter light on" : "Perimeter light off"); },
            useAccentRose: true));

        body.Children.Add(StudioTheme.CreateSectionHeader("Light presets"));
        (PerimeterLightPreset Preset, RgbaColor C1, RgbaColor C2)[] presetDefs =
        [
            (PerimeterLightPreset.Album, RgbaColor.FromHex("#FF8FA8"), RgbaColor.FromHex("#8A7BFF")),
            (PerimeterLightPreset.Aurora, RgbaColor.FromHex("#5BE3A1"), RgbaColor.FromHex("#62A8FF")),
            (PerimeterLightPreset.NeonRim, RgbaColor.FromHex("#FF4FA3"), RgbaColor.FromHex("#45E4FF")),
            (PerimeterLightPreset.Sunset, RgbaColor.FromHex("#FFB27A"), RgbaColor.FromHex("#FF5E7E")),
            (PerimeterLightPreset.Ice, RgbaColor.FromHex("#B8E1FF"), RgbaColor.FromHex("#7B93FF")),
            (PerimeterLightPreset.Ember, RgbaColor.FromHex("#FF5733"), RgbaColor.FromHex("#FFC857"))
        ];

        UniformGrid presetGrid = new() { Columns = 3, Margin = new Thickness(-3, 0, -3, 8) };
        foreach (var p in presetDefs)
        {
            presetGrid.Children.Add(new LightPresetCard(p.Preset, p.C1, p.C2, vm.LightPreset == p.Preset, chosen =>
            {
                vm.LightPreset = chosen;
                showToast($"Light preset: {chosen}");
                rebuild();
            }));
        }
        body.Children.Add(presetGrid);

        // Mode dropdown + Rotation + Seconds per revolution (log) + Direction + Lobes
        body.Children.Add(StudioTheme.CreateSectionHeader("Orbit & geometry"));
        string[] modeNames = Enum.GetNames<PerimeterLightMode>();
        int modeIdx = Array.IndexOf(modeNames, vm.LightMode.ToString());
        body.Children.Add(new GlassDropdown("Light mode", modeNames, Math.Max(0, modeIdx), idx =>
        {
            if (Enum.TryParse<PerimeterLightMode>(modeNames[idx], out PerimeterLightMode m))
            {
                vm.LightMode = m;
                showToast($"Light mode: {m}");
            }
        }));

        body.Children.Add(new ToggleRow("Rotation", "Continuously orbits lobes around screen edges.", vm.EnableRotation, on => vm.EnableRotation = on));

        body.Children.Add(new SliderPlus(
            "Seconds per revolution", 3.0, 60.0, vm.SecondsPerRevolution, 12.0,
            v => $"{v:0.0} s",
            v => vm.SecondsPerRevolution = (float)v,
            logScale: true,
            hint: "Lower values orbit faster (logarithmic 3–60 s)."));

        body.Children.Add(new SegmentedControl("Rotation direction", ["Clockwise ↻", "Counter-CW ↺"], vm.RotationDirection >= 0 ? 0 : 1, idx =>
            vm.RotationDirection = idx == 0 ? 1 : -1) { Margin = new Thickness(0, 4, 0, 6) });

        body.Children.Add(new Stepper("Lobes", 1, 6, vm.Lobes, v => vm.Lobes = v));

        PalettePreset curPal = vm.EvaluateEffectivePalette(vm.DisplayRouting.SharedClock.Sample().RawPositionSeconds);
        WeightSplit weightSplit = new("Primary", "Secondary", vm.PrimaryMixRatio, r => vm.PrimaryMixRatio = (float)r, curPal.EdgePrimary, curPal.EdgeSecondary);
        body.Children.Add(weightSplit);

        body.Children.Add(new SliderPlus("Thickness", 0.4, 2.0, vm.EdgeThickness, 1.0, v => $"{v:0.00}×", v => vm.EdgeThickness = (float)v));
        body.Children.Add(new SliderPlus("Glow", 0.0, 1.8, vm.EdgeGlow, 1.0, v => $"{(int)Math.Round(v * 100)}%", v => vm.EdgeGlow = (float)v));
        body.Children.Add(new SliderPlus("Intensity", 0.2, 1.6, vm.LightIntensity, 1.0, v => $"{(int)Math.Round(v * 100)}%", v => vm.LightIntensity = (float)v));

        body.Children.Add(StudioTheme.CreateDivider());
        body.Children.Add(StudioTheme.CreateSectionHeader("Drop & beat reactivity"));
        LevelMeterWithDropLamp meter = new();
        body.Children.Add(meter);

        body.Children.Add(new SliderPlus(
            "Drop emphasis", 0.0, 2.0, vm.DropEmphasis, 1.0,
            v => $"{(int)Math.Round(v * 100)}%",
            v => vm.DropEmphasis = (float)v,
            hint: "Higher values make drops hit harder."));

        body.Children.Add(new SliderPlus(
            "Drop timing offset", -150, 150, vm.DropTimingOffsetMs, 0,
            v => $"{(int)Math.Round(v):+0;-0;0} ms",
            v => vm.DropTimingOffsetMs = (int)Math.Round(v)));

        body.Children.Add(new SliderPlus(
            "Build response", 0.0, 2.0, vm.BuildResponse, 1.0,
            v => $"{(int)Math.Round(v * 100)}%",
            v => vm.BuildResponse = (float)v));

        body.Children.Add(new ToggleRow(
            "Flash safety",
            "Caps luminous flashes well below 3 Hz for photosensitivity comfort.",
            vm.ReduceFlashing,
            on => { vm.ReduceFlashing = on; showToast(on ? "Flash safety enabled" : "Flash safety standard"); }));

        return (meter, weightSplit);
    }

    private static MonitorMap BuildScreensTab(StudioViewModel vm, StackPanel body, Action<string> showToast, Action rebuild)
    {
        body.Children.Add(StudioTheme.CreateSectionHeader("Display topology"));
        MonitorMap map = new();
        map.RenderDisplays(
            vm.DisplayRouting.DisplayItems,
            stableId =>
            {
                DisplaySelectionItem? d = vm.DisplayRouting.DisplayItems.FirstOrDefault(x => string.Equals(x.StableId, stableId, StringComparison.OrdinalIgnoreCase));
                if (d is not null)
                {
                    vm.DisplayRouting.SetLyricsEnabled(d.StableId, !d.LyricsEnabled);
                    showToast($"{d.FriendlyName}: {(!d.LyricsEnabled ? "Lyrics on" : "Lyrics off")}");
                    rebuild();
                }
            },
            stableId =>
            {
                vm.DisplayRouting.RequestIdentifyDisplay(stableId);
                showToast("Identifying display…");
            });
        body.Children.Add(map);

        body.Children.Add(new TextBlock
        {
            Text = vm.DockingTopologySummary,
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 11.0,
            Foreground = StudioTheme.Text3,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 8)
        });

        // Per-display routing cards
        foreach (DisplaySelectionRowViewModel row in vm.DisplayRows)
        {
            DisplaySelectionRowViewModel r = row;
            GlassPanel card = new(12, new Thickness(10), background: StudioTheme.Glass) { Margin = new Thickness(0, 0, 0, 6) };
            StackPanel sp = new();
            DockPanel head = new();
            PillButton idBtn = new("Identify", $"Identify {r.FriendlyName}", PillButtonVariant.Ghost, PillButtonSize.Sm28, command: r.IdentifyCommand);
            DockPanel.SetDock(idBtn, Dock.Right);
            head.Children.Add(idBtn);

            StackPanel titleCol = new();
            titleCol.Children.Add(new TextBlock
            {
                Text = $"{r.DisplayNumber}. {r.FriendlyName}",
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 12.0,
                FontWeight = FontWeights.SemiBold,
                Foreground = StudioTheme.Text1
            });
            titleCol.Children.Add(new TextBlock
            {
                Text = r.SpecsBadge,
                FontFamily = StudioTheme.UiSansFont,
                FontSize = 10.5,
                Foreground = StudioTheme.Text3
            });
            head.Children.Add(titleCol);
            sp.Children.Add(head);

            sp.Children.Add(new ToggleRow("Lyrics", null, r.LyricsEnabled, on => { r.LyricsEnabled = on; rebuild(); }));
            sp.Children.Add(new ToggleRow("Perimeter light", null, r.EdgeLightEnabled, on => { r.EdgeLightEnabled = on; rebuild(); }));
            card.PanelContent = sp;
            body.Children.Add(card);
        }

        body.Children.Add(StudioTheme.CreateDivider());
        body.Children.Add(StudioTheme.CreateSectionHeader("Stage framing & power"));

        string[] posNames = ["Center", "Lower 3rd", "Left", "Right"];
        body.Children.Add(new SegmentedControl("Stage lyric position", posNames, (int)vm.StagePosition, idx =>
        {
            vm.StagePosition = (StagePositionPreset)idx;
            showToast($"Position: {posNames[idx]}");
        }));

        body.Children.Add(new SliderPlus("Safe margin", 0, 96, vm.StageMarginPx, 32, v => $"{(int)Math.Round(v)} px", v => vm.StageMarginPx = (int)Math.Round(v)));
        body.Children.Add(new ToggleRow("Keep awake", "Prevents display sleep while lyrics are live.", vm.KeepScreenAwakeWhilePlaying, on => vm.KeepScreenAwakeWhilePlaying = on));
        body.Children.Add(new ToggleRow("Start minimized in tray", "Keeps memory under ~60 MB until Studio opens.", vm.StartMinimizedInTray, on => vm.StartMinimizedInTray = on));

        PillButton fsBtn = new(vm.FullscreenButtonLabel, "Toggle Fullscreen (F11)", PillButtonVariant.Primary, PillButtonSize.Md36, iconGlyph: "⛶", command: vm.ToggleFullscreenCommand)
        {
            Margin = new Thickness(0, 8, 0, 0)
        };
        body.Children.Add(fsBtn);

        return map;
    }

    private static void BuildLooksTab(StudioViewModel vm, StackPanel body, Action<string> showToast, Action rebuild)
    {
        body.Children.Add(StudioTheme.CreateSectionHeader("Save current look"));
        DockPanel saveRow = new() { Margin = new Thickness(0, 0, 0, 10) };
        PillButton saveBtn = new("Save", "Save current look preset", PillButtonVariant.Primary, PillButtonSize.Sm28) { Margin = new Thickness(6, 0, 0, 0) };
        DockPanel.SetDock(saveBtn, Dock.Right);

        TextBox nameInput = new()
        {
            Text = $"{vm.PreviewTitle} Look",
            FontFamily = StudioTheme.UiSansFont,
            FontSize = 12.0,
            Foreground = StudioTheme.Text1,
            Background = StudioTheme.Bg1,
            BorderBrush = StudioTheme.Stroke,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 5, 10, 5)
        };
        AutomationProperties.SetName(nameInput, "New look preset name");
        saveBtn.Click += (_, _) =>
        {
            SavedLookPreset saved = vm.SaveCurrentLook(nameInput.Text);
            showToast($"Saved look: {saved.Name}");
            rebuild();
        };
        saveRow.Children.Add(saveBtn);
        saveRow.Children.Add(nameInput);
        body.Children.Add(saveRow);

        body.Children.Add(StudioTheme.CreateSectionHeader($"Saved looks ({vm.SavedLooks.Count})"));
        if (vm.SavedLooks.Count == 0)
        {
            body.Children.Add(new EmptyStateView("No saved looks", "Save your favorite style, type, color, and light combinations."));
        }
        else
        {
            foreach (SavedLookPreset look in vm.SavedLooks)
            {
                SavedLookPreset lk = look;
                GlassPanel card = new(12, new Thickness(10), background: StudioTheme.Glass) { Margin = new Thickness(0, 0, 0, 6) };
                StackPanel sp = new();

                DockPanel top = new();
                BadgeChip styleTag = new(lk.Style.ToString(), isAccent: lk.Style == vm.AppliedStyle);
                DockPanel.SetDock(styleTag, Dock.Right);
                top.Children.Add(styleTag);
                top.Children.Add(new TextBlock
                {
                    Text = lk.Name,
                    FontFamily = StudioTheme.UiSansFont,
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = StudioTheme.Text1,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                sp.Children.Add(top);

                sp.Children.Add(new TextBlock
                {
                    Text = $"{lk.LightPreset} · {lk.LightMode} · {lk.SecondsPerRevolution:0}s/rev · Drop {(int)Math.Round(lk.DropEmphasis * 100)}%",
                    FontFamily = StudioTheme.MonoFont,
                    FontSize = 10.0,
                    Foreground = StudioTheme.Text3,
                    Margin = new Thickness(0, 3, 0, 8)
                });

                StackPanel btnRow = new() { Orientation = Orientation.Horizontal };
                PillButton apply = new("Apply", $"Apply look {lk.Name}", PillButtonVariant.Glass, PillButtonSize.Sm28) { Margin = new Thickness(0, 0, 6, 0) };
                apply.Click += (_, _) => { vm.ApplyLook(lk); showToast($"Look: {lk.Name}"); rebuild(); };

                PillButton del = new("Delete", $"Delete look {lk.Name}", PillButtonVariant.Danger, PillButtonSize.Sm28);
                del.Click += (_, _) => { vm.DeleteLook(lk.Id); showToast($"Deleted: {lk.Name}"); rebuild(); };

                btnRow.Children.Add(apply);
                btnRow.Children.Add(del);
                sp.Children.Add(btnRow);
                card.PanelContent = sp;
                body.Children.Add(card);
            }
        }

        body.Children.Add(StudioTheme.CreateDivider());
        UniformGrid ioRow = new() { Rows = 1, Columns = 2 };
        PillButton exportBtn = new("Export JSON", "Export saved looks to JSON", PillButtonVariant.Glass, PillButtonSize.Sm28) { Margin = new Thickness(0, 0, 4, 0) };
        exportBtn.Click += (_, _) =>
        {
            SaveFileDialog dlg = new() { Filter = "JSON Files (*.json)|*.json", FileName = "afterlight-looks.json" };
            if (dlg.ShowDialog() == true)
            {
                File.WriteAllText(dlg.FileName, vm.ExportLooksJson());
                showToast("Exported looks JSON");
            }
        };
        PillButton importBtn = new("Import JSON", "Import saved looks from JSON", PillButtonVariant.Glass, PillButtonSize.Sm28) { Margin = new Thickness(4, 0, 0, 0) };
        importBtn.Click += (_, _) =>
        {
            OpenFileDialog dlg = new() { Filter = "JSON Files (*.json)|*.json" };
            if (dlg.ShowDialog() == true)
            {
                int added = vm.ImportLooksJson(File.ReadAllText(dlg.FileName));
                showToast($"Imported {added} look(s)");
                rebuild();
            }
        };
        ioRow.Children.Add(exportBtn);
        ioRow.Children.Add(importBtn);
        body.Children.Add(ioRow);
    }
}
