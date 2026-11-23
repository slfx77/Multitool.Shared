using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Observes the mounted root while retaining its last valid thumbnail scale.</summary>
internal sealed class ThumbnailGalleryScale : IDisposable
{
    private readonly ThumbnailGallery _gallery;

    private readonly ThumbnailScaleState _thumbnailScale = new();
    private XamlRoot? _thumbnailRoot;

    internal ThumbnailGalleryScale(ThumbnailGallery gallery) => _gallery = gallery;

    /// <summary>Gets the current valid display scale, or the last known scale before attachment or while unmounted.</summary>
    /// <remarks>
    ///     Read on the owning UI thread. An unattached gallery starts at one. Reading the actual root before
    ///     Loaded does not suppress the subsequent change notification. This property does not resize or retire artwork.
    /// </remarks>
    internal double Value => _thumbnailScale.Read(_gallery.XamlRoot?.RasterizationScale);

    /// <summary>Observes the current root and publishes only a changed valid scale.</summary>
    internal void Observe()
    {
        if (_gallery.IsDisposed)
        {
            return;
        }

        var root = _gallery.XamlRoot;
        if (!ReferenceEquals(_thumbnailRoot, root))
        {
            Detach();
            _thumbnailRoot = root;
            if (root is not null)
            {
                root.Changed += OnThumbnailRootChanged;
            }
        }

        if (_thumbnailScale.Observe(root?.RasterizationScale))
        {
            _gallery.RaiseThumbnailScaleChanged();
        }
    }

    /// <summary>Rechecks the actual root after its display facts change; stale detached-root events are ignored.</summary>
    /// <param name="sender">The observed native root.</param>
    /// <param name="args">The native root-change notification.</param>
    private void OnThumbnailRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (!_gallery.IsDisposed && ReferenceEquals(sender, _thumbnailRoot))
        {
            Observe();
        }
    }

    /// <summary>Detaches native notifications without resetting the last valid scale or changing tile state.</summary>
    internal void Detach()
    {
        if (_thumbnailRoot is not null)
        {
            _thumbnailRoot.Changed -= OnThumbnailRootChanged;
            _thumbnailRoot = null;
        }
    }

    public void Dispose() => Detach();
}
