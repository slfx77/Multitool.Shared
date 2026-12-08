// SPDX-License-Identifier: 0BSD

using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The window onto the hex view's columns: it lays the offset, hex and ASCII columns out at their full width, shows
///     the part its own width holds from <see cref="Offset" />, and clips the rest.
/// </summary>
/// <remarks>
///     <para>
///         The owner's choice for a pane narrower than the columns (BMT review update 141, "Scroll sideways"): both
///         byte columns keep their full width and move sideways under a slider (<see cref="HexSideScrollBar" />). The
///         columns are measured with an unbounded width, so they never shrink, wrap or cut. In a pane at least as wide
///         as they are they are arranged at the pane's width, so the hex column takes the spare width and the ASCII
///         column stays at the right edge, as before.
///     </para>
///     <para>
///         The panel moves its one child by arranging it to the left, not with a ScrollViewer: a scroller here would
///         take the vertical wheel that the view turns into rows, and the overlay bar of its template would cover the
///         last row. The vertical scroll stays the view's own: only the visible rows are ever laid out, and the
///         sideways offset is kept while rows, pages and sources change, within the overflow
///         (<see cref="HexSideScroll.Clamp" />). <see cref="ExtentChanged" /> reports a new full width or pane width
///         after an arrange, so the slider follows. Use on the window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexColumnsViewport : Panel
{
    private readonly RectangleGeometry _clip = new();
    private double _offset;
    private (double Extent, double Viewport)? _reported;

    /// <summary>Shows a columns element, which the panel owns as its only child.</summary>
    /// <param name="columns">The offset, hex and ASCII columns.</param>
    /// <exception cref="ArgumentNullException">The columns are null.</exception>
    public HexColumnsViewport(UIElement columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        Children.Add(columns);
        Clip = _clip;
    }

    /// <summary>Raised after an arrange that found a new full width or a new pane width.</summary>
    public event EventHandler? ExtentChanged;

    /// <summary>The columns' full width, from the last measure.</summary>
    public double ExtentWidth { get; private set; }

    /// <summary>The width the panel shows, from the last arrange.</summary>
    public double ViewportWidth { get; private set; }

    /// <summary>How far the columns can move: their full width less the pane's, zero when they fit.</summary>
    public double MaximumOffset => HexSideScroll.MaximumOffset(ExtentWidth, ViewportWidth);

    /// <summary>
    ///     How far the columns are moved to the left, in pixels; kept within <see cref="MaximumOffset" />.
    /// </summary>
    public double Offset
    {
        get => _offset;
        set
        {
            var offset = HexSideScroll.Clamp(value, MaximumOffset);
            if (offset.Equals(_offset))
            {
                return;
            }

            _offset = offset;
            InvalidateArrange();
        }
    }

    /// <summary>Measures the columns at their full width and asks for no more than the pane gives.</summary>
    /// <param name="availableSize">The rows area inside its padding.</param>
    /// <returns>The columns' size, no wider and no taller than the area.</returns>
    protected override Size MeasureOverride(Size availableSize)
    {
        var columns = Children[0];
        columns.Measure(new Size(double.PositiveInfinity, availableSize.Height));
        var desired = columns.DesiredSize;
        ExtentWidth = desired.Width;
        return new Size(Math.Min(desired.Width, availableSize.Width), Math.Min(desired.Height, availableSize.Height));
    }

    /// <summary>
    ///     Places the columns at their full width (or the pane's, when that is wider) moved left by the offset, clips
    ///     them to the pane and reports a changed width.
    /// </summary>
    /// <param name="finalSize">The pane.</param>
    /// <returns>The pane.</returns>
    protected override Size ArrangeOverride(Size finalSize)
    {
        ViewportWidth = finalSize.Width;
        _offset = HexSideScroll.Clamp(_offset, MaximumOffset);
        Children[0].Arrange(new Rect(-_offset, 0, Math.Max(ExtentWidth, finalSize.Width), finalSize.Height));
        _clip.Rect = new Rect(0, 0, finalSize.Width, finalSize.Height);
        var extent = (Extent: ExtentWidth, Viewport: ViewportWidth);
        if (!Nullable.Equals(_reported, extent))
        {
            _reported = extent;
            ExtentChanged?.Invoke(this, EventArgs.Empty);
        }

        return finalSize;
    }
}
