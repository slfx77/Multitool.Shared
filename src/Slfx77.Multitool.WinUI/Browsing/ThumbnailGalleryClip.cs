// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Keeps the gallery's tiles inside the gallery when its scrolled extent is very tall.</summary>
/// <remarks>
///     Past about 2^21 pixels of scrolled extent the ScrollViewer inside GridView stops clipping its bottom edge, so
///     the rows it keeps realized below the viewport draw over whatever sits under the gallery. Microsoft documents
///     this as a DWM limit and does not plan to fix it (microsoft-ui-xaml issue 8028); a clip set on the ScrollViewer
///     itself does not help. A listing of 181,963 files at two tiles per row is about 12 million pixels tall, and the
///     owner saw BMT's tiles drawn under the Assets count line on December 7, 2026. This clip belongs to the gallery's
///     root, an ancestor of the ScrollViewer whose own coordinates stay small, and always equals the root's size; the
///     GridView is the root's last row, so the clip's bottom edge is the GridView's.
/// </remarks>
internal sealed class ThumbnailGalleryClip
{
    private readonly FrameworkElement _root;
    private readonly RectangleGeometry _geometry = new();

    private ThumbnailGalleryClip(FrameworkElement root)
    {
        _root = root;
        _root.Clip = _geometry;
        _root.SizeChanged += OnSizeChanged;
        Update(_root.ActualWidth, _root.ActualHeight);
    }

    /// <summary>Clips <paramref name="root" /> to its own bounds from now on.</summary>
    /// <remarks>The root's SizeChanged handler keeps the clip owner alive as long as the root.</remarks>
    /// <param name="root">The gallery's root element.</param>
    /// <exception cref="ArgumentNullException">The root is null.</exception>
    internal static void Attach(FrameworkElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        _ = new ThumbnailGalleryClip(root);
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args) =>
        Update(args.NewSize.Width, args.NewSize.Height);

    private void Update(double width, double height) =>
        _geometry.Rect = new Rect(0, 0, Math.Max(0, width), Math.Max(0, height));
}
