// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;
using Windows.Foundation;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A column of a <see cref="PageTable" />.</summary>
/// <param name="Name">The localized heading.</param>
/// <param name="AlignsRight">Whether its values are numbers, which end at the column's right edge.</param>
/// <param name="IsLink">Whether its texts lead to what they name; the table then raises <see cref="PageTable.LinkInvoked" />.</param>
public sealed record PageTableColumn(string Name, bool AlignsRight = false, bool IsLink = false);

/// <summary>
///     A table between the other sections of a scrolling page. It is as long as its rows, shares the page's width
///     among its columns by their contents and draws only the rows in view. A table that fills a page, sorts or has
///     checks belongs in an item table instead.
/// </summary>
public sealed partial class PageTable : UserControl
{
    private const double HeadingHeight = 34;

    // A last column narrower than this reads as a ladder of words; then every column gives way.
    private const double LeastLastColumn = 140;

    // The longest texts by letters are measured, a few because letters differ in width.
    private const int Measured = 6;

    private readonly IReadOnlyList<PageTableColumn> _columns;
    private readonly Grid _heading;
    private readonly PageTableRows _rows;
    private readonly ItemsRepeater _list;
    private double[] _natural;

    /// <summary>Creates an empty table.</summary>
    /// <param name="columns">The columns from the left.</param>
    public PageTable(params PageTableColumn[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentOutOfRangeException.ThrowIfZero(columns.Length);
        _columns = [.. columns];
        _natural = new double[columns.Length];
        _rows = new PageTableRows(_columns, ThemeBrush.Create(this, LinkText.BrushKey), (row, column) => LinkInvoked?.Invoke(this, new PageTableLinkInvokedEventArgs(row, column)));
        _heading = new Grid { MinHeight = HeadingHeight }.Paint(Panel.BackgroundProperty, "ExploreBarBrush");
        for (int i = 0; i < _columns.Count; i++)
        {
            _heading.Children.Add(Heading(i));
        }
        _list = new ItemsRepeater { ItemTemplate = _rows };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = new StackPanel { Children = { _heading, _list } };
        SizeChanged += (_, args) => Fit(args.NewSize.Width);
    }

    /// <summary>Raised when the person opens a link.</summary>
    public event EventHandler<PageTableLinkInvokedEventArgs>? LinkInvoked;

    /// <summary>Replaces the rows.</summary>
    /// <param name="rows">Each row's texts in column order.</param>
    public void Show(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var ruler = new TextBlock { Style = (Style)Application.Current.Resources["ExplorePropertyValueStyle"], TextWrapping = TextWrapping.NoWrap };
        _natural = [.. _columns.Select((column, at) => Math.Max(Width(column.Name, at), rows.Select(row => at < row.Count ? row[at] : string.Empty)
            .OrderByDescending(static text => text.Length).Take(Measured).Select(text => Width(text, at)).DefaultIfEmpty().Max()))];
        _list.ItemsSource = rows.Select(static (cells, index) => new PageTableRow(index, cells)).ToArray();
        Fit(ActualWidth);

        double Width(string text, int at)
        {
            ruler.Text = text;
            ruler.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var margin = PageTableRows.CellMargin(_columns, at);
            return Math.Ceiling(ruler.DesiredSize.Width) + margin.Left + margin.Right;
        }
    }

    private TextBlock Heading(int at)
    {
        var name = new TextBlock
        {
            Text = _columns[at].Name,
            Style = (Style)Application.Current.Resources["ExplorePropertyValueStyle"],
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            IsTextSelectionEnabled = false,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = _columns[at].AlignsRight ? HorizontalAlignment.Right : HorizontalAlignment.Left
        };
        var margin = PageTableRows.CellMargin(_columns, at);
        name.Margin = new Thickness(margin.Left, 0, margin.Right, 0);
        name.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
        AutomationProperties.SetHeadingLevel(name, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level4);
        Grid.SetColumn(name, at);
        return name;
    }

    // Every column shares the spare width by its contents. Without spare width the last one wraps, and in a page too narrow for that all do.
    private void Fit(double width)
    {
        if (width <= 0)
        {
            return;
        }
        double others = _natural.Sum() - _natural[^1];
        bool lastWraps = others + _natural[^1] > width && width - others >= LeastLastColumn;
        GridLength[] widths = [.. _natural.Select((natural, at) => !lastWraps ? new GridLength(Math.Max(natural, 1), GridUnitType.Star)
            : at == _natural.Length - 1 ? new GridLength(1, GridUnitType.Star) : new GridLength(natural))];
        PageTableRows.Lay(_heading, widths);
        _rows.Lay(widths);
    }
}
