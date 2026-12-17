using System.Globalization;

namespace Slfx77.Multitool.Core.Localization;

/// <summary>Provides explicit culture fallback and expanded pseudo-localized UI text.</summary>
public sealed class StringCatalog : IStringCatalog
{
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _catalogs;

    /// <summary>Creates a catalog with one selected display culture.</summary>
    /// <param name="catalogs">Resource dictionaries keyed by culture name, including en-US.</param>
    /// <param name="culture">The display culture.</param>
    /// <param name="pseudoLocalize">Whether to expand localized output for layout checks.</param>
    public StringCatalog(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalogs,
        CultureInfo culture, bool pseudoLocalize = false)
    {
        ArgumentNullException.ThrowIfNull(catalogs);
        ArgumentNullException.ThrowIfNull(culture);
        if (!catalogs.ContainsKey("en-US"))
        {
            throw new ArgumentException("An en-US fallback catalog is required.", nameof(catalogs));
        }

        _catalogs = catalogs;
        Culture = culture;
        PseudoLocalize = pseudoLocalize;
    }

    /// <summary>Whether display text is expanded for layout validation.</summary>
    public bool PseudoLocalize { get; }

    /// <summary>Gets the display and formatting culture without changing the process culture.</summary>
    public CultureInfo Culture { get; }

    /// <summary>Resolves a key through the selected culture, its parents, and en-US, then optionally expands the display text.</summary>
    /// <param name="key">The nonempty resource key to resolve.</param>
    /// <returns>The resolved text, or the key itself when every catalog lacks it, with optional pseudo-localization.</returns>
    /// <exception cref="ArgumentException">The key is null, empty, or whitespace.</exception>
    public string GetString(string key)
    {
        var text = Resolve(key);
        return PseudoLocalize ? Expand(text) : text;
    }

    /// <summary>Formats the resolved resource using the selected culture before applying optional pseudo-localization.</summary>
    /// <param name="key">The nonempty composite-format resource key.</param>
    /// <param name="arguments">Values substituted into the resolved resource's placeholders.</param>
    /// <returns>The formatted display text with optional expansion.</returns>
    /// <exception cref="ArgumentException">The key is null, empty, or whitespace.</exception>
    /// <exception cref="FormatException">The resolved format string or its placeholder indices are invalid.</exception>
    public string Format(string key, params object?[] arguments)
    {
        var text = string.Format(Culture, Resolve(key), arguments);
        return PseudoLocalize ? Expand(text) : text;
    }

    /// <summary>Tries application resources first, then the Foundation vocabulary, before formatting or expansion.</summary>
    private string Resolve(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var text = FindResource(_catalogs, key);
        if (text is not null)
        {
            return text;
        }

        var shared = SharedStrings.Resources;
        return ReferenceEquals(_catalogs, shared) ? key : FindResource(shared, key) ?? key;
    }

    /// <summary>Searches one resource owner's selected culture, its parents, then its English fallback.</summary>
    private string? FindResource(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalogs, string key)
    {
        for (var culture = Culture; !culture.Equals(CultureInfo.InvariantCulture); culture = culture.Parent)
        {
            if (catalogs.TryGetValue(culture.Name, out var resources) && resources.TryGetValue(key, out var text))
            {
                return text;
            }
        }

        return catalogs["en-US"].GetValueOrDefault(key);
    }

    /// <summary>Expands final display text without modifying composite-format placeholders.</summary>
    private static string Expand(string text)
    {
        return "[" + text + new string('~', Math.Max(4, text.Length / 3)) + "]";
    }
}
