// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Data;

/// <summary>
///     The text a Data tab's placeholder shows: a Shared resource, or the application's text from its spec or its fill.
///     Two values are equal when they name the same Shared key or the same application text instance.
/// </summary>
/// <param name="SharedKey">The Shared resource key, or null for application text.</param>
/// <param name="Text">The application's text, or null for a Shared resource.</param>
internal readonly record struct DataTabPlaceholderText(string? SharedKey, DocumentText? Text)
{
    /// <summary>A Shared resource, such as <c>Data.Placeholder.Loading</c>.</summary>
    /// <param name="key">The Shared resource key.</param>
    /// <returns>The text.</returns>
    internal static DataTabPlaceholderText Shared(string key)
    {
        return new DataTabPlaceholderText(key, null);
    }

    /// <summary>The application's text: a resource of the window's catalog, or raw text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text.</returns>
    internal static DataTabPlaceholderText Of(DocumentText text)
    {
        return new DataTabPlaceholderText(null, text);
    }

    /// <summary>Renders the text in the window's current catalog, for a live binding.</summary>
    /// <param name="owner">The window's localization owner.</param>
    /// <returns>The formatter.</returns>
    internal Func<IStringCatalog, string> Renderer(LocalizationController owner)
    {
        if (SharedKey is { } key)
        {
            return catalog => SharedStrings.Create(catalog.Culture, owner.Language.IsPseudoLocalized).GetString(key);
        }

        var text = Text!;
        return catalog => text.Resolve(catalog);
    }
}
