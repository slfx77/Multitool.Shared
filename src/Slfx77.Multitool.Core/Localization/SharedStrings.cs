using System.Globalization;
using System.Resources;
using System.Text.Json;

namespace Slfx77.Multitool.Core.Localization;

/// <summary>Loads the shared application's invariant resource catalog.</summary>
public static class SharedStrings
{
    /// <summary>Creates a shared catalog with en-US fallback.</summary>
    /// <param name="culture">The display culture; defaults to the current UI culture.</param>
    /// <param name="pseudoLocalize">Whether to expand text for layout checks.</param>
    /// <returns>The shared string catalog.</returns>
    public static IStringCatalog Create(CultureInfo? culture = null, bool pseudoLocalize = false)
    {
        using var stream =
            typeof(SharedStrings).Assembly.GetManifestResourceStream("Slfx77.Multitool.Core.Resources.en-US.json")
            ?? throw new MissingManifestResourceException("The shared en-US catalog was not embedded.");
        using var document = JsonDocument.Parse(stream);
        var strings = document.RootElement.EnumerateObject().ToDictionary(static entry => entry.Name,
            static entry => entry.Value.GetString() ?? string.Empty, StringComparer.Ordinal);
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalogs =
            new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                { ["en-US"] = strings };
        return new StringCatalog(catalogs, culture ?? CultureInfo.CurrentUICulture, pseudoLocalize);
    }
}
