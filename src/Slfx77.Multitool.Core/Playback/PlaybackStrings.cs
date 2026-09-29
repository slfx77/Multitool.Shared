using System.Globalization;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Playback;

/// <summary>Exposes playback captions from the common embedded resource catalog.</summary>
public static class PlaybackStrings
{
    /// <summary>Creates a lightweight catalog for the requested display culture.</summary>
    /// <param name="culture">The explicit display culture, defaulting to the current UI culture.</param>
    /// <param name="pseudoLocalize">Whether to expand text for layout testing.</param>
    /// <returns>A view of the common cached resources.</returns>
    public static IStringCatalog Create(CultureInfo? culture = null, bool pseudoLocalize = false)
    {
        return SharedStrings.Create(culture, pseudoLocalize);
    }
}
