using System.Text.Json;
using System.Text.Json.Serialization;

namespace Afterlight.Core;

/// <summary>
/// Stage 4B roster migration helpers (P-17, P-30):
/// Maps removed Phase 1 standalone styles (<c>NativeDesignMap</c>, <c>NativeDesignNotifications</c>)
/// cleanly to <see cref="StyleId.NativeDesign"/> across persisted settings, pinned styles,
/// saved Looks, and CLI arguments.
/// </summary>
public static class StyleIdMigration
{
    public const int CurrentSettingsSchemaVersion = 2;

    /// <summary>
    /// Parses a modern or legacy style name/alias into a valid <see cref="StyleId"/>.
    /// Legacy <c>NativeDesignMap</c> and <c>NativeDesignNotifications</c> migrate to <see cref="StyleId.NativeDesign"/>.
    /// </summary>
    public static bool TryMigrateStyleName(string? rawName, out StyleId migrated, out bool wasMigrated)
    {
        migrated = StyleId.Constellation;
        wasMigrated = false;

        if (string.IsNullOrWhiteSpace(rawName))
        {
            return false;
        }

        string normalized = Normalize(rawName);
        if (normalized is "nativedesignmap" or "nativedesignnotifications"
            or "nativemap" or "nativenotifications"
            or "map" or "notifications")
        {
            migrated = StyleId.NativeDesign;
            wasMigrated = true;
            return true;
        }

        if (normalized is "nativethread" or "messagethread" or "thread" or "messages")
        {
            migrated = StyleId.NativeDesign;
            return true;
        }

        if (normalized is "thriller" or "actionthriller" or "crimethriller" or "crime" or "s10")
        {
            migrated = StyleId.ActionCrimeThriller;
            return true;
        }

        if (normalized is "mixed" or "adaptive" or "multistyle" or "s13")
        {
            migrated = StyleId.Mixed;
            return true;
        }

        foreach (StyleId candidate in Enum.GetValues<StyleId>())
        {
            if (Normalize(candidate.ToString()) == normalized)
            {
                migrated = candidate;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Migrates a legacy Phase 1 integer enum value if an older file persisted numeric enum ordinals.
    /// </summary>
    public static bool TryMigrateLegacyOrdinal(int rawOrdinal, out StyleId migrated, out bool wasMigrated)
    {
        if (Enum.IsDefined(typeof(StyleId), rawOrdinal))
        {
            migrated = (StyleId)rawOrdinal;
            wasMigrated = false;
            return true;
        }

        // Legacy Phase 1 / pre-4B out-of-range ordinals (13, 14) for removed Map/Notifications
        if (rawOrdinal is 13 or 14)
        {
            migrated = StyleId.NativeDesign;
            wasMigrated = true;
            return true;
        }

        migrated = StyleId.Constellation;
        wasMigrated = false;
        return false;
    }

    /// <summary>
    /// Migrates a saved Look's style identifier string, returning <see cref="StyleId.NativeDesign"/>
    /// for removed Map/Notifications entries or <paramref name="fallback"/> if unrecognized.
    /// </summary>
    public static StyleId MigrateSavedLookStyle(string? styleName, StyleId fallback = StyleId.Constellation)
    {
        return TryMigrateStyleName(styleName, out StyleId migrated, out _) ? migrated : fallback;
    }

    /// <summary>
    /// Deduplicates a pinned-styles list while preserving original order after migration.
    /// </summary>
    public static List<StyleId> DeduplicatePinnedStyles(IEnumerable<StyleId>? pinned)
    {
        List<StyleId> result = [];
        if (pinned is null)
        {
            return [StyleId.Constellation, StyleId.NativeDesign];
        }

        HashSet<StyleId> seen = [];
        foreach (StyleId id in pinned)
        {
            StyleId clean = Enum.IsDefined(id) ? id : StyleId.NativeDesign;
            if (seen.Add(clean))
            {
                result.Add(clean);
            }
        }

        return result;
    }

    private static string Normalize(string input)
    {
        Span<char> buffer = stackalloc char[input.Length];
        int len = 0;
        foreach (char c in input)
        {
            if (char.IsLetterOrDigit(c))
            {
                buffer[len++] = char.ToLowerInvariant(c);
            }
        }

        return new string(buffer[..len]);
    }
}

/// <summary>
/// JSON converter for <see cref="StyleId"/> that serializes enum names as strings and seamlessly
/// migrates legacy <c>NativeDesignMap</c> and <c>NativeDesignNotifications</c> values to
/// <see cref="StyleId.NativeDesign"/> without triggering settings-corruption quarantine.
/// </summary>
public sealed class StyleIdMigrationJsonConverter : JsonConverter<StyleId>
{
    public override StyleId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            string? text = reader.GetString();
            if (StyleIdMigration.TryMigrateStyleName(text, out StyleId migrated, out _))
            {
                return migrated;
            }

            throw new JsonException($"Unrecognized StyleId value '{text}'.");
        }

        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int ordinal))
        {
            if (StyleIdMigration.TryMigrateLegacyOrdinal(ordinal, out StyleId migrated, out _))
            {
                return migrated;
            }

            throw new JsonException($"Unrecognized numeric StyleId value '{ordinal}'.");
        }

        throw new JsonException($"Unexpected token {reader.TokenType} when reading StyleId.");
    }

    public override void Write(Utf8JsonWriter writer, StyleId value, JsonSerializerOptions options)
    {
        StyleId safe = Enum.IsDefined(value) ? value : StyleId.NativeDesign;
        writer.WriteStringValue(safe.ToString());
    }
}
