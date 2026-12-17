// SPDX-License-Identifier: 0BSD

using Windows.Foundation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>The legend's flow panel: its swatch and label items in rows that wrap at the legend bar's width.</summary>
/// <remarks>
///     <para>
///         Replaces the Community Toolkit WrapPanel of BMT Raw View's legend (LegendPanel in HexViewerControl.xaml, 12
///         px across and 4 px down), so Shared WinUI takes no further package. The rule itself is
///         <see cref="HexLegendFlow" />, which HexLegendPanelTests pin without XAML. Children are measured at the
///         panel's width, so a label longer than the pane is clipped instead of widening it, and collapsed children
///         take no place.
///     </para>
///     <para>
///         The panel is a named group for UI Automation (<see cref="HexLegendPanelAutomationPeer" />); the legend bar
///         names it with the HexView.Legend key, so a screen reader announces the group before its labels. Use on the
///         window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexLegendPanel : Panel
{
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

    /// <summary>
    ///     Makes the legend a named group in the UI Automation tree; a plain panel has no peer of its own.
    /// </summary>
    /// <returns>The legend's group peer.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new HexLegendPanelAutomationPeer(this);
    }

    /// <summary>Measures every item at the panel's width and the rows they take.</summary>
    /// <param name="availableSize">The legend bar's constraint; an unbounded width keeps one row.</param>
    /// <returns>The widest row and the height of all rows with the gaps between them.</returns>
    protected override Size MeasureOverride(Size availableSize)
    {
        var constraint = new Size(availableSize.Width, double.PositiveInfinity);
        foreach (var child in Children)
        {
            child.Measure(constraint);
        }

        var (width, height) = HexLegendFlow.Measure(DesiredSizes(), availableSize.Width, _horizontalSpacing,
            _verticalSpacing);
        return new Size(width, height);
    }

    /// <summary>Places every item in its row, each at its own width and its row's height.</summary>
    /// <param name="finalSize">The size the legend bar gives the panel.</param>
    /// <returns>The given size.</returns>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var slots = HexLegendFlow.Arrange(DesiredSizes(), finalSize.Width, _horizontalSpacing, _verticalSpacing);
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
}
