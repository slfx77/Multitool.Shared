using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Publishes the visible item range after each layout pass so the tiles in view are served first.</summary>
/// <remarks>
///     A pass reads only the current panel's first and last visible index and writes the shared range when it changed.
///     Tiles record their own item index when they are realized; after items are added, removed or moved, the next pass
///     reads the realized containers' indices again, once.
/// </remarks>
internal sealed class ThumbnailGalleryViewOrder
{
    private readonly ThumbnailGallery _gallery;
    private bool _attached;
    private bool _placementsStale;

    /// <summary>Creates the view-order owner of one gallery.</summary>
    /// <param name="gallery">The owning gallery.</param>
    internal ThumbnailGalleryViewOrder(ThumbnailGallery gallery) => _gallery = gallery;

    /// <summary>The live range shared by every tile this gallery places.</summary>
    internal ThumbnailViewRange Range { get; } = new();

    /// <summary>Observes layout passes while the native view is loaded and publishes the range at once.</summary>
    internal void Attach()
    {
        if (_attached)
        {
            return;
        }

        _attached = true;
        _gallery.ItemsView.LayoutUpdated += OnLayoutUpdated;
        PublishRange();
    }

    /// <summary>Stops observing layout passes; the last published range stays in effect for waiting work.</summary>
    internal void Detach()
    {
        if (!_attached)
        {
            return;
        }

        _attached = false;
        _gallery.ItemsView.LayoutUpdated -= OnLayoutUpdated;
    }

    /// <summary>Asks the next layout pass to read the realized tiles' indices again after positions shifted.</summary>
    internal void InvalidatePlacements()
    {
        _placementsStale = true;
    }

    /// <summary>Publishes the range of the layout pass just completed and refreshes shifted placements once.</summary>
    private void OnLayoutUpdated(object? sender, object args)
    {
        if (_gallery.IsDisposed)
        {
            return;
        }

        PublishRange();
        if (!_placementsStale)
        {
            return;
        }

        _placementsStale = false;
        _gallery.Realization.RefreshPlacements(Range);
    }

    /// <summary>Reads the current panel's visible indices; without a panel the range is published as unknown.</summary>
    private void PublishRange()
    {
        switch (_gallery.ItemsView.ItemsPanelRoot)
        {
            case ItemsWrapGrid grid:
                Range.Update(grid.FirstVisibleIndex, grid.LastVisibleIndex);
                break;
            case ItemsStackPanel stack:
                Range.Update(stack.FirstVisibleIndex, stack.LastVisibleIndex);
                break;
            default:
                Range.Update(-1, -1);
                break;
        }
    }
}
