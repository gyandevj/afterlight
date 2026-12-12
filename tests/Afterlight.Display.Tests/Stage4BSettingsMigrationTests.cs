using Afterlight.Core;
using Afterlight.Display;
using Xunit;

namespace Afterlight.Display.Tests;

/// <summary>
/// Stage 4B persisted settings &amp; saved-Look migration tests (P-17, P-30):
/// verifies legacy Phase 1 <c>NativeDesignMap</c> and <c>NativeDesignNotifications</c> entries
/// in <c>settings.json</c> (string names OR legacy numeric ordinals) migrate seamlessly to
/// <see cref="StyleId.NativeDesign"/> without corruption quarantine and deduplicate pinned styles.
/// </summary>
public sealed class Stage4BSettingsMigrationTests
{
    [Fact]
    public void UserSettingsStore_MigratesLegacyMapAndNotificationsStrings_WithoutQuarantine_AndDeduplicatesPins()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "afterlight-stage4b-mig-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempRoot);
            string legacyJson = """
            {
              "schemaVersion": 1,
              "selectedStyle": "NativeDesignMap",
              "pinnedStyles": ["Constellation", "NativeDesignNotifications", "NativeDesignMap", "NativeDesign", "NativeDesignMoney"],
              "palettePresetName": "VioletThread",
              "textSizeScale": 1.0,
              "fontFamilyName": "Inter"
            }
            """;
            File.WriteAllText(Path.Combine(tempRoot, "settings.json"), legacyJson);

            var store = new UserSettingsStore(tempRoot);
            SettingsLoadResult loaded = store.LoadWithDiagnostics();

            Assert.False(loaded.WasCleanFirstLaunch);
            Assert.False(loaded.WasRecoveredFromCorruption);
            Assert.Null(loaded.QuarantinedCorruptFilePath);
            Assert.Equal(StyleId.NativeDesign, loaded.Settings.SelectedStyle);
            Assert.True(loaded.Settings.SchemaVersion >= StyleIdMigration.CurrentSettingsSchemaVersion);
            Assert.Equal(
                [StyleId.Constellation, StyleId.NativeDesign, StyleId.NativeDesignMoney],
                loaded.Settings.PinnedStyles);

            // Round-trip save & reload persists migrated SchemaVersion 2 cleanly
            store.Save(loaded.Settings);
            SettingsLoadResult reloaded = store.LoadWithDiagnostics();
            Assert.False(reloaded.WasRecoveredFromCorruption);
            Assert.Equal(StyleId.NativeDesign, reloaded.Settings.SelectedStyle);
            Assert.Equal([StyleId.Constellation, StyleId.NativeDesign, StyleId.NativeDesignMoney], reloaded.Settings.PinnedStyles);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void UserSettingsStore_MigratesLegacyNotificationsSelectedStyle_AndNumericOrdinals()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "afterlight-stage4b-num-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempRoot);
            string legacyJson = """
            {
              "schemaVersion": 1,
              "selectedStyle": "NativeDesignNotifications",
              "pinnedStyles": [12, 13, "Ship"]
            }
            """;
            File.WriteAllText(Path.Combine(tempRoot, "settings.json"), legacyJson);

            var store = new UserSettingsStore(tempRoot);
            SettingsLoadResult loaded = store.LoadWithDiagnostics();

            Assert.False(loaded.WasRecoveredFromCorruption);
            Assert.Equal(StyleId.NativeDesign, loaded.Settings.SelectedStyle);
            Assert.Equal([StyleId.NativeDesign, StyleId.Ship], loaded.Settings.PinnedStyles);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}
