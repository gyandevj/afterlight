using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Afterlight.Core;

namespace Afterlight.Display;

/// <summary>
/// Per-display saved routing configuration keyed by <see cref="DisplayMonitorInfo.StableId"/>.
/// </summary>
public sealed record SavedDisplayRouting(
    string StableId,
    string LastKnownFriendlyName,
    bool IsBuiltIn,
    bool LyricsEnabled,
    bool EdgeLightEnabled);

/// <summary>
/// Named user Look preset persisted in <see cref="AfterlightUserSettings.SavedLooks"/>
/// capturing style + typography + color + perimeter lighting settings (Bible U4 Looks tab).
/// </summary>
public sealed record SavedLookPreset(
    string Id,
    string Name,
    StyleId Style,
    float TextSizeScale = 1.0f,
    float HeroScale = 1.0f,
    string FontFamilyName = "Inter",
    string PalettePresetName = "MidnightEmber",
    string LightPreset = "Album",
    string LightMode = "Orbit",
    bool EnableRotation = true,
    float SecondsPerRevolution = 12.0f,
    int RotationDirection = 1,
    int Lobes = 4,
    float DropEmphasis = 1.0f,
    float BuildResponse = 1.0f,
    bool ReduceFlashing = false);

/// <summary>
/// Shareable per-Windows-user settings model persisted strictly under <c>%LOCALAPPDATA%\Afterlight\</c>.
/// Contains zero hardcoded paths inside the portable app distribution directory.
/// </summary>
public sealed class AfterlightUserSettings
{
    public int SchemaVersion { get; set; } = StyleIdMigration.CurrentSettingsSchemaVersion;

    public StyleId SelectedStyle { get; set; } = StyleId.Constellation;

    public List<StyleId> PinnedStyles { get; set; } =
    [
        StyleId.Constellation,
        StyleId.NativeDesign
    ];

    public string PalettePresetName { get; set; } = "MidnightEmber";

    public float TextSizeScale { get; set; } = 1.0f;

    /// <summary>
    /// Opt-in text glow intensity (0.0 = crisp non-glowing editorial typography by default; 1.0 = full bloom).
    /// </summary>
    public float TextGlowIntensity { get; set; } = 0.0f;

    public string FontFamilyName { get; set; } = "Segoe UI Variable";

    public bool KeepScreenAwakeWhilePlaying { get; set; }

    public bool StartMinimizedInTray { get; set; }

    public bool? ReducedMotionOverride { get; set; }

    public bool ReduceFlashing { get; set; }

    public List<SavedLookPreset> SavedLooks { get; set; } = [];

    /// <summary>
    /// Optional user-pinned GSMTC app identifier (e.g. Spotify). Null on first launch so any machine
    /// automatically discovers its own local active music session.
    /// </summary>
    public string? PinnedMediaSourceAppId { get; set; }

    /// <summary>
    /// True once the user has explicitly selected or toggled multi-monitor routing at least once.
    /// </summary>
    public bool HasCompletedMultiDisplaySelection { get; set; }

    public SavedStudioPlacement? StudioPlacement { get; set; }

    public Dictionary<string, SavedDisplayRouting> DisplayRoutings { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> TrackLyricFileBindings { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> ChosenLyricCandidateIds { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public void NormalizeAfterDeserialize()
    {
        SchemaVersion = Math.Max(SchemaVersion, StyleIdMigration.CurrentSettingsSchemaVersion);
        if (!Enum.IsDefined(SelectedStyle))
        {
            SelectedStyle = StyleId.NativeDesign;
        }
        PinnedStyles = StyleIdMigration.DeduplicatePinnedStyles(PinnedStyles);
        PalettePresetName = string.IsNullOrWhiteSpace(PalettePresetName) ? "MidnightEmber" : PalettePresetName.Trim();
        FontFamilyName = string.IsNullOrWhiteSpace(FontFamilyName) ? "Segoe UI Variable" : FontFamilyName.Trim();
        TextSizeScale = float.IsFinite(TextSizeScale) ? Math.Clamp(TextSizeScale, 0.5f, 2.5f) : 1.0f;
        TextGlowIntensity = float.IsFinite(TextGlowIntensity) ? Math.Clamp(TextGlowIntensity, 0.0f, 1.0f) : 0.0f;

        var normalizedRoutings = new Dictionary<string, SavedDisplayRouting>(StringComparer.OrdinalIgnoreCase);
        if (DisplayRoutings is not null)
        {
            foreach ((string key, SavedDisplayRouting? value) in DisplayRoutings)
            {
                string id = !string.IsNullOrWhiteSpace(value?.StableId) ? value.StableId.Trim() : key?.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(id) && value is not null)
                {
                    normalizedRoutings[id] = value with { StableId = id };
                }
            }
        }
        DisplayRoutings = normalizedRoutings;

        TrackLyricFileBindings = TrackLyricFileBindings is not null
            ? new Dictionary<string, string>(TrackLyricFileBindings, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        ChosenLyricCandidateIds = ChosenLyricCandidateIds is not null
            ? new Dictionary<string, string>(ChosenLyricCandidateIds, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (SavedLooks is null)
        {
            SavedLooks = [];
        }
        else
        {
            for (int i = 0; i < SavedLooks.Count; i++)
            {
                SavedLookPreset lk = SavedLooks[i];
                if (!Enum.IsDefined(lk.Style))
                {
                    SavedLooks[i] = lk with { Style = StyleId.NativeDesign };
                }
            }
        }
    }
}

public sealed record SettingsLoadResult(
    AfterlightUserSettings Settings,
    bool WasCleanFirstLaunch,
    bool WasRecoveredFromCorruption,
    string? QuarantinedCorruptFilePath);

/// <summary>
/// Atomic per-user settings and lyric-cache store rooted under <c>%LOCALAPPDATA%\Afterlight\</c>
/// (with optional constructor directory override for isolated tests).
/// Never writes inside <see cref="AppContext.BaseDirectory"/>, ensuring portable ZIP builds remain 100% clean.
/// </summary>
public sealed class UserSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new StyleIdMigrationJsonConverter(), new JsonStringEnumConverter() }
    };

    private readonly object _ioGate = new();

    public UserSettingsStore(string? customRootDirectory = null)
    {
        string rawRoot = string.IsNullOrWhiteSpace(customRootDirectory)
            ? GetDefaultRootDirectory()
            : customRootDirectory.Trim();

        string resolvedRoot = Path.GetFullPath(rawRoot);
        if (IsPathInsideAppBinaryDirectory(resolvedRoot, AppContext.BaseDirectory))
        {
            throw new InvalidOperationException(
                $"UserSettingsStore root '{resolvedRoot}' must not reside inside the application binary directory '{AppContext.BaseDirectory}'.");
        }

        RootDirectory = resolvedRoot;
        SettingsFilePath = Path.Combine(RootDirectory, "settings.json");
        LyricsCacheDirectory = Path.Combine(RootDirectory, "cache", "lyrics");
        MediaCacheDirectory = Path.Combine(RootDirectory, "cache", "media");
    }

    public string RootDirectory { get; }

    public string SettingsFilePath { get; }

    public string LyricsCacheDirectory { get; }

    public string MediaCacheDirectory { get; }

    public static string GetDefaultRootDirectory()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            localAppData = Path.Combine(userProfile, "AppData", "Local");
        }

        return Path.Combine(localAppData, "Afterlight");
    }

    public static bool IsPathInsideAppBinaryDirectory(string candidatePath, string? appBinaryDirectory = null)
    {
        string baseDir = string.IsNullOrWhiteSpace(appBinaryDirectory)
            ? AppContext.BaseDirectory
            : appBinaryDirectory;

        if (string.IsNullOrWhiteSpace(baseDir) || string.IsNullOrWhiteSpace(candidatePath))
        {
            return false;
        }

        string fullCandidate = EnsureTrailingSeparator(Path.GetFullPath(candidatePath));
        string fullBase = EnsureTrailingSeparator(Path.GetFullPath(baseDir));

        return fullCandidate.StartsWith(fullBase, StringComparison.OrdinalIgnoreCase);
    }

    public AfterlightUserSettings Load() => LoadWithDiagnostics().Settings;

    public SettingsLoadResult LoadWithDiagnostics()
    {
        lock (_ioGate)
        {
            if (!File.Exists(SettingsFilePath))
            {
                var fresh = new AfterlightUserSettings();
                fresh.NormalizeAfterDeserialize();
                return new SettingsLoadResult(
                    Settings: fresh,
                    WasCleanFirstLaunch: true,
                    WasRecoveredFromCorruption: false,
                    QuarantinedCorruptFilePath: null);
            }

            try
            {
                string json = File.ReadAllText(SettingsFilePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    throw new JsonException("Settings file is empty.");
                }

                AfterlightUserSettings? parsed = JsonSerializer.Deserialize<AfterlightUserSettings>(json, SerializerOptions);
                if (parsed is null)
                {
                    throw new JsonException("Settings JSON deserialized to null.");
                }

                parsed.NormalizeAfterDeserialize();
                return new SettingsLoadResult(
                    Settings: parsed,
                    WasCleanFirstLaunch: false,
                    WasRecoveredFromCorruption: false,
                    QuarantinedCorruptFilePath: null);
            }
            catch
            {
                string? backupPath = TryQuarantineCorruptSettingsFile();
                var recovered = new AfterlightUserSettings();
                recovered.NormalizeAfterDeserialize();
                return new SettingsLoadResult(
                    Settings: recovered,
                    WasCleanFirstLaunch: false,
                    WasRecoveredFromCorruption: true,
                    QuarantinedCorruptFilePath: backupPath);
            }
        }
    }

    public void Save(AfterlightUserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        lock (_ioGate)
        {
            settings.NormalizeAfterDeserialize();
            Directory.CreateDirectory(RootDirectory);

            string json = JsonSerializer.Serialize(settings, SerializerOptions);
            byte[] utf8Bytes = Encoding.UTF8.GetBytes(json);
            AtomicWriteBytes(SettingsFilePath, utf8Bytes);
        }
    }

    public void SaveCachedLyric(string cacheKey, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheKey);
        ArgumentNullException.ThrowIfNull(content);

        lock (_ioGate)
        {
            Directory.CreateDirectory(LyricsCacheDirectory);
            string filePath = GetLyricCacheFilePath(cacheKey);
            AtomicWriteBytes(filePath, Encoding.UTF8.GetBytes(content));
        }
    }

    public bool TryLoadCachedLyric(string cacheKey, out string? content)
    {
        content = null;
        if (string.IsNullOrWhiteSpace(cacheKey))
        {
            return false;
        }

        lock (_ioGate)
        {
            string filePath = GetLyricCacheFilePath(cacheKey);
            if (!File.Exists(filePath))
            {
                return false;
            }

            try
            {
                content = File.ReadAllText(filePath, Encoding.UTF8);
                return true;
            }
            catch
            {
                content = null;
                return false;
            }
        }
    }

    public void ClearLyricCache()
    {
        lock (_ioGate)
        {
            if (!Directory.Exists(LyricsCacheDirectory))
            {
                return;
            }

            foreach (string file in Directory.EnumerateFiles(LyricsCacheDirectory, "*.cache", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    File.Delete(file);
                }
                catch
                {
                    // Best-effort cache eviction.
                }
            }
        }
    }

    private string GetLyricCacheFilePath(string cacheKey)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(cacheKey.Trim()));
        string hex = Convert.ToHexStringLower(hash);
        return Path.Combine(LyricsCacheDirectory, $"v1_{hex}.cache");
    }

    private string? TryQuarantineCorruptSettingsFile()
    {
        try
        {
            Directory.CreateDirectory(RootDirectory);
            string stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff");
            string backupPath = Path.Combine(RootDirectory, $"settings.corrupt.{stamp}.bak");
            File.Move(SettingsFilePath, backupPath, overwrite: true);
            return backupPath;
        }
        catch
        {
            try
            {
                File.Delete(SettingsFilePath);
            }
            catch
            {
                // Ignore if locked.
            }

            return null;
        }
    }

    private static void AtomicWriteBytes(string destinationPath, ReadOnlySpan<byte> payload)
    {
        string directory = Path.GetDirectoryName(destinationPath)
            ?? throw new InvalidOperationException($"Invalid destination path '{destinationPath}'.");

        Directory.CreateDirectory(directory);
        string tempPath = Path.Combine(directory, $"{Path.GetFileName(destinationPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (var stream = new FileStream(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.WriteThrough))
            {
                stream.Write(payload);
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, destinationPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Ignore leftover temp delete errors.
                }
            }
        }
    }

    private static string EnsureTrailingSeparator(string path) =>
        path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar)
            ? path
            : path + Path.DirectorySeparatorChar;
}
