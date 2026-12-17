using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>Binds common settings text through the window's language selection and pseudo-localization policy.</summary>
internal static class SettingsTextBinding
{
    /// <summary>Captures a key and its arguments once.</summary>
    /// <param name="localization">The window's controller.</param>
    /// <param name="key">The complete common catalog key.</param>
    /// <param name="arguments">Formatting values copied before binding.</param>
    /// <returns>A pure renderer over the common settings catalog.</returns>
    public static Func<IStringCatalog, string> Renderer(LocalizationController localization, string key,
        params object?[] arguments)
    {
        var captured = (object?[])arguments.Clone();
        return Renderer(localization, catalog =>
            captured.Length == 0 ? catalog.GetString(key) : catalog.Format(key, captured));
    }

    /// <summary>Runs a formatter over the common settings catalog for the window's current culture.</summary>
    /// <param name="localization">The window's controller.</param>
    /// <param name="render">A presentation-only formatter.</param>
    /// <returns>The renderer the controller re-runs on a language change.</returns>
    public static Func<IStringCatalog, string> Renderer(LocalizationController localization,
        Func<IStringCatalog, string> render)
    {
        return catalog => render(SettingsStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized));
    }

    /// <summary>The common settings catalog for the window's current language, for one-off formatting.</summary>
    /// <param name="localization">The window's controller.</param>
    /// <returns>The catalog.</returns>
    public static IStringCatalog Current(LocalizationController localization)
    {
        return SettingsStrings.Create(localization.Language.Culture, localization.Language.IsPseudoLocalized);
    }

    /// <summary>Binds a key to a display property.</summary>
    /// <param name="localization">The window's controller.</param>
    /// <param name="target">The retained target.</param>
    /// <param name="property">The display property.</param>
    /// <param name="key">The complete common catalog key.</param>
    /// <param name="arguments">Immutable formatting values.</param>
    public static void Bind(LocalizationController localization, DependencyObject target, DependencyProperty property,
        string key, params object?[] arguments)
    {
        localization.Bind(target, property, Renderer(localization, key, arguments));
    }
}
