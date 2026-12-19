// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>
/// The search and filter header above a thumbnail gallery: <see cref="BrowserFilterToolbar" /> or the asset browser's
/// <see cref="Layout.AssetResultsPanel" />, so a page's filtering code works with either.
/// </summary>
public interface IGalleryFilterHeader : IAsyncDisposable
{
    /// <summary>The search text.</summary>
    string Query { get; set; }

    /// <summary>The application's filter controls shown in the Filters menu, or null.</summary>
    UIElement? Filters { get; set; }

    /// <summary>Raised when the search text changes.</summary>
    event EventHandler? SearchChanged;

    /// <summary>Raised when the gallery's view settings could not be read or saved.</summary>
    event EventHandler<Exception>? SettingsFailed;

    /// <summary>Connects the header to its gallery and the window's language, with optional view persistence.</summary>
    /// <param name="gallery">The gallery the header controls.</param>
    /// <param name="localization">The window's localization controller.</param>
    /// <param name="settings">Optional view persistence.</param>
    /// <returns>Completion after the saved view settings are applied.</returns>
    Task InitializeAsync(ThumbnailGallery gallery, LocalizationController localization, BrowserViewSettings? settings = null);
}
