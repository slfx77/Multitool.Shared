// SPDX-License-Identifier: 0BSD

using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The search bar's layout: the search row (the search field, Search, the match count and Cancel), laid out by
///     <see cref="HexSearchRowFlow" /> so Search and the count stay in view in a narrow pane, and under it the options
///     line with the progress bar under the count, as in BMT's bar.
/// </summary>
/// <remarks>
///     <para>
///         The panel gives the query box its width: <see cref="HexSearchRowFlow.QueryWidth" /> (BMT's 220 px) while the
///         bar has room, narrower to keep one line, and beside Search on a line of its own below that, with the count
///         and Cancel on the next line. The rest of the field (its border, divider and Find buttons) keeps its width,
///         measured each pass as the field's width less the box's. The width is set during measure and only when it
///         changes, so the next pass finds it set and the layout settles.
///     </para>
///     <para>
///         The options line follows the row's lines: the Text and Hex choices and Match case at the left, and the
///         progress bar where <see cref="HexSearchRowFlow.ProgressLeft" /> puts it, so a wide bar looks as BMT's grid
///         drew it. The panel is the search bar's content, which the view places below the rows, beside them rather
///         than in them: when the columns scroll sideways the bar stays where it is. Use on the window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexSearchRow : Panel
{
    /// <summary>The children after the row's parts: the options, then the progress bar.</summary>
    private const int Options = HexSearchRowFlow.PartCount;

    private const int Progress = Options + 1;

    /// <summary>The row parts' desired sizes from the last measure, the field at its box's set width.</summary>
    private readonly (double Width, double Height)[] _parts =
        new (double Width, double Height)[HexSearchRowFlow.PartCount];

    private readonly TextBox _query;

    /// <summary>Builds the bar's layout over its parts, in reading order.</summary>
    /// <param name="field">The search field: a border around the query box and the Find buttons.</param>
    /// <param name="query">The query box inside the field, whose width the panel sets.</param>
    /// <param name="search">The Search button.</param>
    /// <param name="count">The result line, which shows the match count.</param>
    /// <param name="cancel">The Cancel button.</param>
    /// <param name="options">The Text and Hex choices and Match case, on the line under the row.</param>
    /// <param name="progress">The progress bar, on the options line under the count.</param>
    /// <exception cref="ArgumentNullException">A part is null.</exception>
    public HexSearchRow(FrameworkElement field, TextBox query, FrameworkElement search, FrameworkElement count,
        FrameworkElement cancel, FrameworkElement options, FrameworkElement progress)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(count);
        ArgumentNullException.ThrowIfNull(cancel);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(progress);
        _query = query;
        Children.Add(field);
        Children.Add(search);
        Children.Add(count);
        Children.Add(cancel);
        Children.Add(options);
        Children.Add(progress);
    }

    /// <summary>
    ///     Sets the query box's width for the bar's width, then measures the row's lines and the options line under
    ///     them.
    /// </summary>
    /// <param name="availableSize">The bar's constraint; an unbounded width keeps one line at BMT's width.</param>
    /// <returns>The widest line, and the lines' heights with the gaps between them and the options line.</returns>
    protected override Size MeasureOverride(Size availableSize)
    {
        var unbounded = new Size(double.PositiveInfinity, double.PositiveInfinity);
        foreach (var child in Children)
        {
            child.Measure(unbounded);
        }

        var field = Children[0];
        var chrome = Math.Max(0, field.DesiredSize.Width - _query.DesiredSize.Width);
        var queryWidth = HexSearchRowFlow.QueryWidthFor(chrome, Children[1].DesiredSize.Width,
            Children[2].DesiredSize.Width, Children[3].DesiredSize.Width, availableSize.Width);
        if (!_query.Width.Equals(queryWidth))
        {
            _query.Width = queryWidth;
            field.Measure(unbounded);
        }

        for (var index = 0; index < _parts.Length; index++)
        {
            var desired = Children[index].DesiredSize;
            _parts[index] = (desired.Width, desired.Height);
        }

        var (width, height) = HexSearchRowFlow.Measure(_parts, availableSize.Width);
        var options = Children[Options].DesiredSize;
        var progress = Children[Progress].DesiredSize;
        var progressLeft = HexSearchRowFlow.ProgressLeft(HexSearchRowFlow.Arrange(_parts, availableSize.Width),
            options.Width);
        var lineWidth = progress.Width > 0 ? progressLeft + progress.Width : options.Width;
        return new Size(Math.Max(width, lineWidth), height + Math.Max(options.Height, progress.Height));
    }

    /// <summary>
    ///     Places the row's parts in their lines, the count stretched so Cancel ends at the right edge, and the options
    ///     line under them with the progress bar under the count.
    /// </summary>
    /// <param name="finalSize">The size the bar gives the panel.</param>
    /// <returns>The given size.</returns>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var slots = HexSearchRowFlow.Arrange(_parts, finalSize.Width);
        var top = 0.0;
        for (var index = 0; index < slots.Count; index++)
        {
            var (left, slotTop, width, height) = slots[index];
            Children[index].Arrange(new Rect(left, slotTop, width, height));
            top = Math.Max(top, slotTop + height);
        }

        var options = Children[Options].DesiredSize;
        var progress = Children[Progress].DesiredSize;
        var lineHeight = Math.Max(options.Height, progress.Height);
        Children[Options].Arrange(new Rect(0, top, options.Width, lineHeight));
        Children[Progress].Arrange(new Rect(HexSearchRowFlow.ProgressLeft(slots, options.Width), top,
            progress.Width, lineHeight));
        return finalSize;
    }
}
