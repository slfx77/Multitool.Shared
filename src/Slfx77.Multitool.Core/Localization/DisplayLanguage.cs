using System.Globalization;

namespace Slfx77.Multitool.Core.Localization;

/// <summary>Owns a live display catalog without changing process or thread formatting cultures.</summary>
/// <remarks>Callers serialize selection changes and handle notifications on their presentation thread.</remarks>
public sealed class DisplayLanguage : IStringCatalog
{
    /// <summary>The explicit layout-test selection; formatting uses en-US while display strings expand.</summary>
    public const string PseudoLanguage = "qps-ploc";

    private readonly Func<CultureInfo, bool, IStringCatalog> _createCatalog;
    private readonly CultureInfo _systemCulture;
    private DisplayLanguageState _state;

    /// <summary>Creates the initial catalog from a saved selection and a captured system display culture.</summary>
    /// <param name="createCatalog">Creates an application catalog for the requested culture and pseudo-localization flag.</param>
    /// <param name="systemCulture">The system display culture to retain; defaults to the current UI culture.</param>
    /// <param name="language">An empty system selection, culture name, or <see cref="PseudoLanguage" />.</param>
    /// <exception cref="ArgumentException">The selection is invalid or the factory is null.</exception>
    /// <exception cref="InvalidOperationException">The factory returns no catalog.</exception>
    public DisplayLanguage(Func<CultureInfo, bool, IStringCatalog> createCatalog,
        CultureInfo? systemCulture = null, string language = "")
    {
        ArgumentNullException.ThrowIfNull(createCatalog);
        _createCatalog = createCatalog;
        _systemCulture = CultureInfo.ReadOnly((CultureInfo)(systemCulture ?? CultureInfo.CurrentUICulture).Clone());
        _state = CreateState(Normalize(language));
    }

    /// <summary>The normalized saved selection; an empty string continues to mean the captured system culture.</summary>
    public string Language => _state.Language;

    /// <summary>The current immutable catalog snapshot, suitable for one coherent refresh pass.</summary>
    public IStringCatalog Catalog => _state.Catalog;

    /// <summary>Whether the layout-test selection is active.</summary>
    public bool IsPseudoLocalized => _state.Language == PseudoLanguage;

    /// <summary>The explicit culture used to format display text.</summary>
    public CultureInfo Culture => _state.Catalog.Culture;

    /// <summary>Resolves display text through the current catalog without changing the resource identifier.</summary>
    /// <param name="key">The invariant resource key.</param>
    /// <returns>The catalog's localized value or explicit fallback.</returns>
    public string GetString(string key)
    {
        return _state.Catalog.GetString(key);
    }

    /// <summary>Formats display text using the current catalog's explicit culture.</summary>
    /// <param name="key">The invariant composite-format resource key.</param>
    /// <param name="arguments">Values inserted into the localized message.</param>
    /// <returns>The formatted display message.</returns>
    public string Format(string key, params object?[] arguments)
    {
        return _state.Catalog.Format(key, arguments);
    }

    /// <summary>Raised synchronously after a different selection and its catalog are published together.</summary>
    public event EventHandler? Changed;

    /// <summary>Applies a language immediately; an unchanged selection performs no load or notification.</summary>
    /// <param name="language">An empty system selection, culture name, or <see cref="PseudoLanguage" />.</param>
    /// <exception cref="ArgumentException">The language is null, whitespace, or an invalid culture name.</exception>
    /// <exception cref="InvalidOperationException">The factory returns no catalog.</exception>
    /// <remarks>Factory failures retain the old selection. Subscriber exceptions propagate after publication.</remarks>
    public void SetLanguage(string language)
    {
        var normalized = Normalize(language);
        if (string.Equals(_state.Language, normalized, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var next = CreateState(normalized);
        _state = next;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Validates and canonicalizes a selection without loading any application resources.</summary>
    /// <param name="language">The requested selection.</param>
    /// <returns>The system marker, canonical pseudo marker, or resolved culture name.</returns>
    private static string Normalize(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (language.Length == 0)
        {
            return string.Empty;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        return string.Equals(language, PseudoLanguage, StringComparison.OrdinalIgnoreCase)
            ? PseudoLanguage
            : CultureInfo.GetCultureInfo(language).Name;
    }

    /// <summary>Prepares a complete replacement before exposing it to observers.</summary>
    /// <param name="language">The already normalized selection.</param>
    /// <returns>The selected name and its new application catalog.</returns>
    private DisplayLanguageState CreateState(string language)
    {
        var pseudo = language == PseudoLanguage;
        var culture = language.Length == 0
            ? _systemCulture
            : CultureInfo.GetCultureInfo(pseudo ? "en-US" : language);
        var catalog = _createCatalog(culture, pseudo)
                      ?? throw new InvalidOperationException("The display catalog factory returned no catalog.");
        return new DisplayLanguageState(language, catalog);
    }
}
