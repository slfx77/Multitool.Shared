// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     How the hex view and its parts show the shared catalog's strings (the HexView.* and AssetContent.* keys) through
///     the window's <see cref="LocalizationController" />, the way AssetContentView binds them.
/// </summary>
/// <remarks>
///     A binding renders from <see cref="SharedStrings" /> in the window's display culture and pseudo-localization, and
///     renders again when the window's language changes; no read or search runs for it. Arguments are copied when
///     bound. Use on the window's UI thread.
/// </remarks>
internal static class HexViewStrings
{
    /// <summary>Binds a display property to a shared key and copied format arguments.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="target">The existing element or item.</param>
    /// <param name="property">The display property, such as TextBlock.Text or AutomationProperties.Name.</param>
    /// <param name="key">The shared catalog key.</param>
    /// <param name="arguments">The format arguments; none for a key without placeholders.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    public static void Bind(LocalizationController localization, DependencyObject target, DependencyProperty property,
        string key, params object?[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(arguments);
        var captured = (object?[])arguments.Clone();
        Bind(localization, target, property, catalog => captured.Length == 0
            ? catalog.GetString(key)
            : catalog.Format(key, captured));
    }

    /// <summary>Binds a display property to a formatter over the shared catalog of the window's culture.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="target">The existing element or item.</param>
    /// <param name="property">The display property.</param>
    /// <param name="render">
    ///     A pure formatter; it receives the shared catalog, whose Culture is the display culture.
    /// </param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static void Bind(LocalizationController localization, DependencyObject target, DependencyProperty property,
        Func<IStringCatalog, string> render)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(render);
        localization.Bind(target, property, catalog => render(Shared(localization, catalog)));
    }

    /// <summary>Binds a selector item's caption and accessible name to a shared key, keeping its tag.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="item">An item with plain or no content.</param>
    /// <param name="key">The shared catalog key.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    public static void BindChoice(LocalizationController localization, ComboBoxItem item, string key)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        localization.BindChoice(item, catalog => Shared(localization, catalog).GetString(key));
    }

    /// <summary>
    ///     Gives an interactive element its automation id (the host's prefix, a dot and a suffix) and binds its
    ///     accessible name, and by default its tooltip, to a shared key.
    /// </summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="element">The element.</param>
    /// <param name="automationPrefix">The host's automation prefix, such as "HexView" or "Archive.Contents".</param>
    /// <param name="suffix">The invariant id suffix, such as "Previous".</param>
    /// <param name="nameKey">The shared key of the accessible name.</param>
    /// <param name="toolTip">Whether the same text is the tooltip.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The prefix, suffix or key is blank.</exception>
    public static void Identify(LocalizationController localization, FrameworkElement element, string automationPrefix,
        string suffix, string nameKey, bool toolTip = true)
    {
        ArgumentNullException.ThrowIfNull(element);
        AutomationProperties.SetAutomationId(element, AutomationId(automationPrefix, suffix));
        Bind(localization, element, AutomationProperties.NameProperty, nameKey);
        if (toolTip)
        {
            Bind(localization, element, ToolTipService.ToolTipProperty, nameKey);
        }
    }

    /// <summary>An automation id under the host's prefix.</summary>
    /// <param name="automationPrefix">The host's automation prefix.</param>
    /// <param name="suffix">The invariant suffix.</param>
    /// <returns>The prefix, a dot and the suffix.</returns>
    /// <exception cref="ArgumentException">The prefix or the suffix is blank.</exception>
    public static string AutomationId(string automationPrefix, string suffix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        ArgumentException.ThrowIfNullOrWhiteSpace(suffix);
        return automationPrefix + "." + suffix;
    }

    /// <summary>The shared catalog in a window catalog's culture and the window's pseudo-localization.</summary>
    /// <param name="localization">The window's localization owner.</param>
    /// <param name="catalog">The window's current catalog.</param>
    /// <returns>The shared catalog that holds the HexView.* and AssetContent.* keys.</returns>
    private static IStringCatalog Shared(LocalizationController localization, IStringCatalog catalog) =>
        SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized);
}
