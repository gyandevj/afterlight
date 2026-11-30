using System.Text;
using Afterlight.Core;
using Xunit;

namespace Afterlight.Display.Tests;

public sealed class SingleDisplayAndSettingsTests
{
    [Fact]
    public void CleanFirstLaunch_SingleLaptopDisplay_AutoTargetsLyricsAndLight_SkipsPicker_AndUsesClickThrough()
    {
        using var tempScope = new TempUserAppDataScope();
        UserSettingsStore store = tempScope.CreateStore();

        var laptop = DisplayMonitorInfo.Create(
            stableId: "path:DISPLAY#BOE0900#4&11223344&0&UID265988|edid:09E5-0900",
            deviceName: @"\\.\DISPLAY1",
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, 1920, 1080),
            workAreaPx: new ScreenRectPx(0, 0, 1920, 1008),
            dpiScale: 1.5,
            refreshRateHz: 60);

        var provider = new FakeDisplayTopologyProvider(laptop);
        using var controller = new DisplayRoutingController(provider, store);

        Assert.True(controller.LastSettingsLoadResult.WasCleanFirstLaunch);
        Assert.False(controller.LastSettingsLoadResult.WasRecoveredFromCorruption);
        Assert.False(controller.ShouldPromptForScreenSelection);

        AfterlightUserSettings snapshot = controller.GetSettingsSnapshot();
        Assert.Null(snapshot.PinnedMediaSourceAppId);
        Assert.Empty(snapshot.TrackLyricFileBindings);
        Assert.Equal(StyleId.Constellation, snapshot.SelectedStyle);

        DisplaySelectionItem item = Assert.Single(controller.DisplayItems);
        Assert.Equal(laptop.StableId, item.StableId);
        Assert.Equal("Built-in Display", item.FriendlyName);
        Assert.True(item.IsBuiltIn);
        Assert.True(item.LyricsEnabled);
        Assert.True(item.EdgeLightEnabled);
        Assert.False(item.IsTemporaryFallback);
        Assert.Equal(PresentationSurfaceMode.ClickThroughOverlay, item.EffectiveSurfaceMode);

        // Before clicking "Show lyrics", zero overlay HWNDs should be active.
        Assert.False(controller.IsShowActive);
        Assert.Empty(controller.ActiveOutputs);

        // User clicks "Show lyrics": single display immediately activates in transparent click-through mode.
        controller.ShowPresentation();
        Assert.True(controller.IsShowActive);

        ActiveDisplayOutput output = Assert.Single(controller.ActiveOutputs);
        Assert.Equal(laptop.StableId, output.StableId);
        Assert.True(output.RenderLyrics);
        Assert.True(output.RenderEdgeLight);
        Assert.False(output.IsTemporaryFallback);
        Assert.Equal(PresentationSurfaceMode.ClickThroughOverlay, output.SurfaceMode);
        Assert.True(output.IsClickThrough);
        Assert.False(output.TakesFocus);

        // Immersive fullscreen is ONLY entered via explicit user action.
        Assert.True(controller.SetSurfaceMode(laptop.StableId, PresentationSurfaceMode.ImmersiveFullscreen));
        ActiveDisplayOutput immersiveOutput = Assert.Single(controller.ActiveOutputs);
        Assert.Equal(PresentationSurfaceMode.ImmersiveFullscreen, immersiveOutput.SurfaceMode);
        Assert.False(immersiveOutput.IsClickThrough);
        Assert.True(immersiveOutput.TakesFocus);

        // Escape / Exit returns to click-through overlay while keeping presentation running.
        controller.ExitAllImmersiveFullscreen();
        Assert.Equal(PresentationSurfaceMode.ClickThroughOverlay, Assert.Single(controller.ActiveOutputs).SurfaceMode);
    }

    [Fact]
    public void SingleLaptopDisplay_DisablingEdgeLight_KeepsLyricsOnlyWithoutSpuriousFallback()
    {
        using var tempScope = new TempUserAppDataScope();
        UserSettingsStore store = tempScope.CreateStore();

        var laptop = DisplayMonitorInfo.Create(
            stableId: "path:DISPLAY#LGD065A#UID100",
            deviceName: @"\\.\DISPLAY1",
            friendlyName: "Built-in Display",
            isBuiltIn: true,
            isPrimary: true,
            boundsPx: new ScreenRectPx(0, 0, 1366, 768),
            workAreaPx: new ScreenRectPx(0, 0, 1366, 720),
            dpiScale: 1.0,
            refreshRateHz: 60);

        var provider = new FakeDisplayTopologyProvider(laptop);
        using var controller = new DisplayRoutingController(provider, store, startShowActive: true);

        controller.SetEdgeLightEnabled(laptop.StableId, false);

        ActiveDisplayOutput output = Assert.Single(controller.ActiveOutputs);
        Assert.True(output.RenderLyrics);
        Assert.False(output.RenderEdgeLight);
        Assert.False(output.IsTemporaryFallback);
        Assert.Equal(PresentationSurfaceMode.ClickThroughOverlay, output.SurfaceMode);
    }

    [Fact]
    public void UserSettingsStore_DefaultRootUsesLocalAppData_AndRejectsAppBinaryFolder()
    {
        string defaultRoot = UserSettingsStore.GetDefaultRootDirectory();
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        Assert.StartsWith(localAppData, defaultRoot, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("Afterlight", defaultRoot, StringComparison.OrdinalIgnoreCase);
        Assert.False(UserSettingsStore.IsPathInsideAppBinaryDirectory(defaultRoot, AppContext.BaseDirectory));

        string forbiddenInsideAppDir = Path.Combine(AppContext.BaseDirectory, "portable-user-state");
        Assert.True(UserSettingsStore.IsPathInsideAppBinaryDirectory(forbiddenInsideAppDir, AppContext.BaseDirectory));
        Assert.Throws<InvalidOperationException>(() => new UserSettingsStore(forbiddenInsideAppDir));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("null")]
    [InlineData("{\"schemaVersion\": 1, \"selectedStyle\": \"Constellation\", \"displayRoutings\": {")]
    [InlineData("<<<corrupt-binary-garbage>>>")]
    public void UserSettingsStore_RecoversGracefullyFromCorruptSettingsFile_AndLeavesZeroTempFiles(string corruptContent)
    {
        using var tempScope = new TempUserAppDataScope();
        UserSettingsStore store = tempScope.CreateStore();

        Directory.CreateDirectory(store.RootDirectory);
        File.WriteAllText(store.SettingsFilePath, corruptContent, Encoding.UTF8);

        SettingsLoadResult loadResult = store.LoadWithDiagnostics();
        Assert.False(loadResult.WasCleanFirstLaunch);
        Assert.True(loadResult.WasRecoveredFromCorruption);
        Assert.NotNull(loadResult.Settings);
        Assert.Equal(StyleId.Constellation, loadResult.Settings.SelectedStyle);
        Assert.Empty(loadResult.Settings.DisplayRoutings);

        // Save valid settings atomically and verify no leftover .tmp files remain.
        loadResult.Settings.PinnedMediaSourceAppId = "Spotify.exe";
        store.Save(loadResult.Settings);

        string[] tmpFiles = Directory.GetFiles(store.RootDirectory, "*.tmp", SearchOption.AllDirectories);
        Assert.Empty(tmpFiles);

        SettingsLoadResult reloaded = store.LoadWithDiagnostics();
        Assert.False(reloaded.WasCleanFirstLaunch);
        Assert.False(reloaded.WasRecoveredFromCorruption);
        Assert.Equal("Spotify.exe", reloaded.Settings.PinnedMediaSourceAppId);

        // Verify per-user lyric cache round-trip and clear.
        store.SaveCachedLyric("spotify:track:demo1", "[00:01.20]We fold the midnight");
        Assert.True(store.TryLoadCachedLyric("spotify:track:demo1", out string? cached));
        Assert.Equal("[00:01.20]We fold the midnight", cached);

        store.ClearLyricCache();
        Assert.False(store.TryLoadCachedLyric("spotify:track:demo1", out _));
    }
}
