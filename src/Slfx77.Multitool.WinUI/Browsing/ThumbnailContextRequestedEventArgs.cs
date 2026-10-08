// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Collects an application's menu commands for a context gesture on one current gallery tile.</summary>
/// <remarks>
///     <see cref="ThumbnailGallery.ItemContextRequested" /> raises this on the UI thread after the tile passes the
///     gallery's current-membership and recycled-container checks. Handlers add their entries before returning; the
///     gallery then shows one menu, or none when no entry exists. The gesture never selects, previews or checks the tile.
/// </remarks>
public sealed class ThumbnailContextRequestedEventArgs : EventArgs
{
    /// <summary>Describes one validated gesture with an empty command list.</summary>
    /// <param name="tile">The exact current tile under the gesture.</param>
    /// <param name="viewMode">The gallery presentation the gesture occurred in.</param>
    internal ThumbnailContextRequestedEventArgs(ThumbnailTile tile, BrowserViewMode viewMode)
    {
        Tile = tile;
        ViewMode = viewMode;
    }

    /// <summary>The exact tile object under the gesture; a repeated display name does not identify it.</summary>
    public ThumbnailTile Tile { get; }

    /// <summary>The presentation, List or Thumbnails, in which the gesture occurred.</summary>
    public BrowserViewMode ViewMode { get; }

    /// <summary>The application's menu entries for this gesture, in display order.</summary>
    /// <remarks>
    ///     Add new, unparented, non-null items synchronously; entries added after the handler returns are ignored.
    ///     Each item's text is its accessible name, so give icon-only entries an AutomationProperties.Name. Leave the list
    ///     empty to offer no application command for this tile.
    /// </remarks>
    public IList<MenuFlyoutItemBase> Items { get; } = [];
}
