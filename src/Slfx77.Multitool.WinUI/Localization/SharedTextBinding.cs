// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Localization;

/// <summary>Binds a control to one of the shared library's own texts, whatever the application's catalog holds.</summary>
internal static class SharedTextBinding
{
    /// <summary>Reads a shared text in the catalog's language.</summary>
    internal static Func<IStringCatalog, string> Shared(this LocalizationController localization, string key) =>
        catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key);

    /// <summary>Reads a shared text with its arguments in the catalog's language.</summary>
    internal static Func<IStringCatalog, string> SharedFormat(this LocalizationController localization, string key, params object?[] arguments) =>
        catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).Format(key, arguments);

    /// <summary>Keeps a property at a shared text as the display language changes.</summary>
    internal static void BindShared(this LocalizationController localization, DependencyObject target, DependencyProperty property,
        string key) => localization.Bind(target, property, localization.Shared(key));
}
