using System.Globalization;

namespace Slfx77.Multitool.Core.Localization;

/// <summary>Resolves localized display text without changing invariant operation identifiers.</summary>
public interface IStringCatalog
{
    /// <summary>The selected display culture.</summary>
    CultureInfo Culture { get; }

    /// <summary>Resolves a key with neutral-culture and en-US fallback.</summary>
    /// <param name="key">The invariant resource identifier.</param>
    /// <returns>The localized string, or the visible key when absent from every catalog.</returns>
    string GetString(string key);

    /// <summary>Formats a localized message using the display culture.</summary>
    /// <param name="key">The resource key containing a composite format string.</param>
    /// <param name="arguments">The format arguments.</param>
    /// <returns>The formatted display text.</returns>
    string Format(string key, params object?[] arguments);
}
