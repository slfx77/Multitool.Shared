using System.Collections.Frozen;
using System.Globalization;
using System.Resources;
using System.Text.Json;

namespace Slfx77.Multitool.Core.Localization;

/// <summary>Loads the shared application's invariant resource catalog.</summary>
public static class SharedStrings
{
    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> Catalogs =
        new(LoadCatalogs);

    /// <summary>Embedded Foundation strings shared by application display catalogs.</summary>
    internal static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Resources => Catalogs.Value;

    /// <summary>Creates a shared catalog with en-US fallback.</summary>
    /// <param name="culture">The display culture; defaults to the current UI culture.</param>
    /// <param name="pseudoLocalize">Whether to expand text for layout checks.</param>
    /// <returns>The shared string catalog.</returns>
    public static IStringCatalog Create(CultureInfo? culture = null, bool pseudoLocalize = false)
    {
        return new StringCatalog(Catalogs.Value, culture ?? CultureInfo.CurrentUICulture, pseudoLocalize);
    }

    /// <summary>Reads and freezes the embedded common vocabulary once for all window catalog snapshots.</summary>
    /// <returns>Immutable resource dictionaries shared by lightweight culture-specific wrappers.</returns>
    /// <exception cref="MissingManifestResourceException">The required fallback resource is missing.</exception>
    private static FrozenDictionary<string, IReadOnlyDictionary<string, string>> LoadCatalogs()
    {
        using var stream =
            typeof(SharedStrings).Assembly.GetManifestResourceStream("Slfx77.Multitool.Core.Resources.en-US.json")
            ?? throw new MissingManifestResourceException("The shared en-US catalog was not embedded.");
        using var document = JsonDocument.Parse(stream);
        var strings = document.RootElement.EnumerateObject().ToFrozenDictionary(static entry => entry.Name,
            static entry => entry.Value.GetString() ?? string.Empty, StringComparer.Ordinal);
        return new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
            { ["en-US"] = strings }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }
}
