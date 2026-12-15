using System.IO;
using Vortice.DirectWrite;

namespace Afterlight.Rendering.Text;

/// <summary>
/// Loads the bundled OFL font pack from Assets/Fonts/ into a DirectWrite IDWriteFontCollection1
/// via IDWriteFactory5, with clean fallback to the system font collection when a family is not bundled.
/// </summary>
public sealed class BundledFontRegistry : IDisposable
{
    private readonly IDWriteFontCollection1? _collection;
    private readonly List<string> _loadedFamilies = [];
    private bool _disposed;

    public BundledFontRegistry(IDWriteFactory writeFactory, string? fontsDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(writeFactory);
        string dir = fontsDirectory ?? Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");
        if (!Directory.Exists(dir))
        {
            return;
        }

        using IDWriteFactory5? factory5 = writeFactory.QueryInterfaceOrNull<IDWriteFactory5>();
        if (factory5 is null)
        {
            return;
        }

        string[] files = Directory.GetFiles(dir, "*.ttf")
            .Concat(Directory.GetFiles(dir, "*.otf"))
            .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (files.Length == 0)
        {
            return;
        }

        using IDWriteFontSetBuilder1 builder = factory5.CreateFontSetBuilder();
        foreach (string path in files)
        {
            using IDWriteFontFile fontFile = factory5.CreateFontFileReference(path);
            builder.AddFontFile(fontFile);
        }

        using IDWriteFontSet fontSet = builder.CreateFontSet();
        _collection = factory5.CreateFontCollectionFromFontSet(fontSet);

        uint count = _collection.FontFamilyCount;
        for (uint i = 0; i < count; i++)
        {
            using IDWriteFontFamily1 family = _collection.GetFontFamily(i);
            using IDWriteLocalizedStrings names = family.FamilyNames;
            if (names.Count > 0)
            {
                _loadedFamilies.Add(names.GetString(0));
            }
        }
    }

    public IDWriteFontCollection1? Collection => _collection;
    public IReadOnlyList<string> LoadedFamilies => _loadedFamilies;

    public IDWriteFontCollection? ResolveCollectionForFamily(string familyName)
    {
        if (_collection is null || string.IsNullOrWhiteSpace(familyName))
        {
            return null;
        }

        return _collection.FindFamilyName(familyName, out _) ? _collection : null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _collection?.Dispose();
    }
}
