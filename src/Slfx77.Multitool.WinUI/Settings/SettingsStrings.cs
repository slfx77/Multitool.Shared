using System.Globalization;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>Uses the common embedded settings vocabulary without duplicating resource dictionaries.</summary>
internal static class SettingsStrings
{
    /// <summary>Creates a lightweight window-specific view of the cached common catalog.</summary>
    /// <param name="culture">The display-formatting culture.</param>
    /// <param name="pseudo">Whether to expand layout-test strings.</param>
    /// <returns>The common settings catalog.</returns>
    internal static IStringCatalog Create(CultureInfo culture, bool pseudo)
    {
        return SharedStrings.Create(culture, pseudo);
    }
}
