// SPDX-License-Identifier: 0BSD
// Shared with Raw View. See Documents/Hex/NOTICE.md for source provenance.
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Documents.Hex;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Wraps visible controls at their measured widths, using the same rows for measure and arrange.</summary>
internal class WrappingRowPanel : Panel
{
    private double _inlineCommandsWidth;
    /// <summary>Reserve this much space for a flexible first child, or give it a row of its own.</summary>
    internal double MinimumLeadingWidth { get; init; }

    /// <summary>The gap between two items of a row: BMT's HorizontalSpacing.</summary>
    public const double DefaultHorizontalSpacing = 12;

    /// <summary>The gap between two rows: BMT's VerticalSpacing.</summary>
    public const double DefaultVerticalSpacing = 4;

    private double _horizontalSpacing = DefaultHorizontalSpacing;
    private double _verticalSpacing = DefaultVerticalSpacing;

    /// <summary>
    ///     The gap between two items of a row, in pixels; <see cref="DefaultHorizontalSpacing" /> at first.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, infinite or not a number.</exception>
    public double HorizontalSpacing
    {
        get => _horizontalSpacing;
        set
        {
            HexLegendFlow.RequireSpacing(value, nameof(value));
            _horizontalSpacing = value;
            InvalidateMeasure();
        }
    }

    /// <summary>The gap between two rows, in pixels; <see cref="DefaultVerticalSpacing" /> at first.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, infinite or not a number.</exception>
    public double VerticalSpacing
    {
        get => _verticalSpacing;
        set
        {
            HexLegendFlow.RequireSpacing(value, nameof(value));
            _verticalSpacing = value;
            InvalidateMeasure();
        }
    }

    /// <summary>Measures every item at the panel's width and the rows they take.</summary>
    /// <param name="availableSize">The row's constraint; an unbounded width keeps one row.</param>
    /// <returns>The widest row and the height of all rows with the gaps between them.</returns>
    protected override Size MeasureOverride(Size availableSize)
    {
        var constraint = new Size(availableSize.Width, double.PositiveInfinity);
        foreach (var child in Children)
        {
            child.Measure(constraint);
        }

        var sizes = DesiredSizes();
        if (HasLeadingField)
        {
            sizes[0].Width = WrappingRowSizing.LeadingWidth(sizes, availableSize.Width, _horizontalSpacing, MinimumLeadingWidth);
            Children[0].Measure(new Size(sizes[0].Width, double.PositiveInfinity));
            sizes[0].Height = Children[0].DesiredSize.Height;
        }

        var (width, height) = HexLegendFlow.Measure(sizes, availableSize.Width, _horizontalSpacing,
            _verticalSpacing);
        _inlineCommandsWidth = HasLeadingField ? Math.Max(0, width - sizes[0].Width) : 0;
        return new Size(width, height);
    }

    /// <summary>Places every item in its row, each at its own width and its row's height.</summary>
    /// <param name="finalSize">The allocated panel size.</param>
    /// <returns>The given size.</returns>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var sizes = DesiredSizes();
        if (HasLeadingField)
        {
            // Rounding a fractional device pixel must not introduce a row we never measured.
            sizes[0].Width = Math.Max(0, finalSize.Width - _inlineCommandsWidth);
        }
        var slots = HexLegendFlow.Arrange(sizes, finalSize.Width, _horizontalSpacing, _verticalSpacing);
        for (var index = 0; index < slots.Count; index++)
        {
            var (left, top, width, height) = slots[index];
            Children[index].Arrange(new Rect(left, top, width, height));
        }

        return finalSize;
    }

    /// <summary>The children's desired sizes from the last measure, in child order.</summary>
    private (double Width, double Height)[] DesiredSizes()
    {
        var sizes = new (double Width, double Height)[Children.Count];
        for (var index = 0; index < sizes.Length; index++)
        {
            var desired = Children[index].DesiredSize;
            sizes[index] = (desired.Width, desired.Height);
        }

        return sizes;
    }

    private bool HasLeadingField => MinimumLeadingWidth > 0 && Children.Count > 0 &&
                                    Children[0].Visibility != Visibility.Collapsed;
}
