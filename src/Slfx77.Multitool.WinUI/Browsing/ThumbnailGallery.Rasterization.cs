using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Browsing;

public sealed partial class ThumbnailGallery
{
    private readonly ThumbnailScaleState _thumbnailScale = new();
    private XamlRoot? _thumbnailRoot;

    /// <summary>Gets the current valid display scale, or the last known scale before attachment or while unmounted.</summary>
    /// <remarks>Read on the owning UI thread. An unattached gallery starts at one. Reading the actual root before
    /// Loaded does not suppress the subsequent change notification. This property does not resize or retire artwork.</remarks>
    public double ThumbnailScale => _thumbnailScale.Read(XamlRoot?.RasterizationScale);

    /// <summary>Reports an actual display-scale change while mounted, including a changed scale on remount.</summary>
    /// <remarks>Raised on the owning UI thread after the value changes. Consumers retain responsibility for serial
    /// thumbnail retirement and replacement; source identity, containers, selection and scrolling are unchanged.</remarks>
    public event EventHandler? ThumbnailScaleChanged;

    /// <summary>Observes the current root and publishes only a changed valid scale.</summary>
    private void ObserveThumbnailRoot()
    {
        if (_disposed)
        {
            return;
        }
        var root = XamlRoot;
        if (!ReferenceEquals(_thumbnailRoot, root))
        {
            DetachThumbnailRoot();
            _thumbnailRoot = root;
            if (root is not null)
            {
                root.Changed += OnThumbnailRootChanged;
            }
        }
        if (_thumbnailScale.Observe(root?.RasterizationScale))
        {
            ThumbnailScaleChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Rechecks the actual root after its display facts change; stale detached-root events are ignored.</summary>
    /// <param name="sender">The observed native root.</param>
    /// <param name="args">The native root-change notification.</param>
    private void OnThumbnailRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (!_disposed && ReferenceEquals(sender, _thumbnailRoot))
        {
            ObserveThumbnailRoot();
        }
    }

    /// <summary>Detaches native notifications without resetting the last valid scale or changing tile state.</summary>
    private void DetachThumbnailRoot()
    {
        if (_thumbnailRoot is not null)
        {
            _thumbnailRoot.Changed -= OnThumbnailRootChanged;
            _thumbnailRoot = null;
        }
    }
}
