// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Data;

/// <summary>
///     Binds the Data views' display text live: through the window's controller once the view has one, else through
///     the localization context of the view's window, which the text picks up when it is loaded.
/// </summary>
internal static class DataText
{
    /// <summary>Binds a resource the application or Shared supplies, looked up in the window's catalog.</summary>
    /// <param name="localization">The view's controller, or null to wait for the window's context.</param>
    /// <param name="target">The retained element.</param>
    /// <param name="property">Its display-only property.</param>
    /// <param name="key">The resource key.</param>
    internal static void Bind(LocalizationController? localization, DependencyObject target,
        DependencyProperty property, string key)
    {
        if (localization is null)
        {
            Localization.Localization.Bind(target, property, key);
            return;
        }

        localization.Bind(target, property, key);
    }

    /// <summary>Binds a Shared resource, looked up in the Shared catalog in the window's display language.</summary>
    /// <param name="localization">The view's controller, or null to wait for the window's context.</param>
    /// <param name="target">The retained element.</param>
    /// <param name="property">Its display-only property.</param>
    /// <param name="key">The Shared resource key.</param>
    internal static void BindShared(LocalizationController? localization, DependencyObject target,
        DependencyProperty property, string key)
    {
        if (localization is null)
        {
            Localization.Localization.BindShared(target, property, key);
            return;
        }

        localization.Bind(target, property,
            catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key));
    }
}
