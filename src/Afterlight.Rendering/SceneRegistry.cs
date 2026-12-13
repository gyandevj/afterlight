using System.Reflection;
using Afterlight.Core;

namespace Afterlight.Rendering;

/// <summary>
/// Automatically discovers all concrete <see cref="ISceneRenderer"/> implementations in
/// <c>Afterlight.Rendering</c> via reflection so scene authors never need to edit this file.
/// </summary>
public sealed class SceneRegistry
{
    private readonly Dictionary<StyleId, ISceneRenderer> _byId = [];
    private readonly List<ISceneRenderer> _ordered = [];

    private Scenes.Diagnostics.FoundationsShowcaseRenderer? _foundationsShowcase;
    private Scenes.Diagnostics.PaletteSamplerRenderer? _paletteSampler;

    public SceneRegistry()
        : this(Assembly.GetExecutingAssembly())
    {
    }

    public SceneRegistry(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        Type interfaceType = typeof(ISceneRenderer);
        Type[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            types = ex.Types.Where(t => t is not null).Cast<Type>().ToArray();
        }

        foreach (Type type in types)
        {
            if (type.IsAbstract || type.IsInterface || !interfaceType.IsAssignableFrom(type) ||
                type.Namespace?.EndsWith(".Diagnostics", StringComparison.Ordinal) == true)
            {
                continue;
            }

            ConstructorInfo? ctor = type.GetConstructor(Type.EmptyTypes);
            if (ctor is null)
            {
                continue;
            }

            if (Activator.CreateInstance(type) is ISceneRenderer renderer)
            {
                _byId[renderer.StyleId] = renderer;
            }
        }

        _ordered.AddRange(_byId.Values.OrderBy(r => (int)r.StyleId));
    }

    public IReadOnlyList<ISceneRenderer> All => _ordered;

    public bool TryGet(StyleId styleId, out ISceneRenderer renderer) =>
        _byId.TryGetValue(styleId, out renderer!);

    public ISceneRenderer GetRequired(StyleId styleId)
    {
        if (_byId.TryGetValue(styleId, out ISceneRenderer? renderer))
        {
            return renderer;
        }

        throw new KeyNotFoundException($"No ISceneRenderer implementation registered for StyleId.{styleId}.");
    }

    public bool TryGetByName(string nameOrSlug, out ISceneRenderer renderer)
    {
        renderer = null!;
        if (string.IsNullOrWhiteSpace(nameOrSlug))
        {
            return false;
        }

        string normalized = NormalizeToken(nameOrSlug);

        if (normalized == "foundations")
        {
            renderer = _foundationsShowcase ??= new Scenes.Diagnostics.FoundationsShowcaseRenderer();
            return true;
        }
        if (normalized == "palettesampler")
        {
            renderer = _paletteSampler ??= new Scenes.Diagnostics.PaletteSamplerRenderer();
            return true;
        }

        // Friendly aliases and Stage 4B legacy roster migration (NativeDesignMap / NativeDesignNotifications -> NativeDesign)
        if (StyleIdMigration.TryMigrateStyleName(nameOrSlug, out StyleId migratedId, out bool wasMigrated) && wasMigrated)
        {
            return _byId.TryGetValue(migratedId, out renderer!);
        }

        if (normalized is "nativethread" or "messagethread" or "thread" or "messages")
        {
            return _byId.TryGetValue(StyleId.NativeDesign, out renderer!);
        }
        if (normalized is "thriller" or "actionthriller" or "crimethriller" or "crime" or "s10")
        {
            return _byId.TryGetValue(StyleId.ActionCrimeThriller, out renderer!);
        }
        if (normalized is "mixed" or "adaptive" or "multistyle" or "s13")
        {
            return _byId.TryGetValue(StyleId.Mixed, out renderer!);
        }

        foreach (ISceneRenderer candidate in _ordered)
        {
            if (NormalizeToken(candidate.StyleId.ToString()) == normalized ||
                NormalizeToken(candidate.DisplayName) == normalized)
            {
                renderer = candidate;
                return true;
            }
        }

        if (Enum.TryParse<StyleId>(nameOrSlug, ignoreCase: true, out StyleId parsed))
        {
            return _byId.TryGetValue(parsed, out renderer!);
        }

        return false;
    }

    public static bool TryParseStyleId(string? value, out StyleId styleId)
    {
        styleId = StyleId.Constellation;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (StyleIdMigration.TryMigrateStyleName(value, out styleId, out _))
        {
            return true;
        }

        string normalized = NormalizeToken(value);
        if (normalized is "nativethread" or "messagethread" or "thread" or "messages")
        {
            styleId = StyleId.NativeDesign;
            return true;
        }
        if (normalized is "thriller" or "actionthriller" or "crimethriller" or "crime" or "s10")
        {
            styleId = StyleId.ActionCrimeThriller;
            return true;
        }

        foreach (StyleId candidate in Enum.GetValues<StyleId>())
        {
            if (NormalizeToken(candidate.ToString()) == normalized)
            {
                styleId = candidate;
                return true;
            }
        }

        return false;
    }

    private static string NormalizeToken(string input)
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
