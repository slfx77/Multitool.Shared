// SPDX-License-Identifier: 0BSD
// Owned NMT adaptation; see NOTICE.md in this folder for source provenance.

using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Browsing;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The realized rows' geometry: each row takes the header's laid-out column widths and a finite width, and the
///     gallery takes the table's minimum extent and the rows' cell insets, so header and rows share their column edges
///     and a wide table scrolls sideways with its header.
/// </summary>
/// <remarks>
///     Lifted from Shared <c>TableState</c> (row widths, TableState.cs:680-738; gallery geometry, :836-901). The rows
///     are the table's own, built from the same columns, so a row of another column set is rebuilt before it is laid
///     out and no row discovery or column-count matching is needed. Use on the UI thread.
/// </remarks>
internal sealed class ItemTableRowLayout
{
    private const double Tolerance = 0.01;
    private readonly ThumbnailGallery _gallery;
    private readonly Grid _header;

    /// <summary>Lays out rows under one header in one gallery.</summary>
    /// <param name="gallery">The presenter.</param>
    /// <param name="header">The header strip.</param>
    internal ItemTableRowLayout(ThumbnailGallery gallery, Grid header)
    {
        _gallery = gallery;
        _header = header;
    }

    /// <summary>The realized rows: each container in the list panel with its row template root.</summary>
    /// <returns>A snapshot, in panel order.</returns>
    internal (GridViewItem Container, Grid Row)[] RealizedRows()
    {
        if (_gallery.ItemsView.ItemsPanelRoot is not Panel panel)
        {
            return [];
        }

        var rows = new List<(GridViewItem, Grid)>(panel.Children.Count);
        foreach (var child in panel.Children)
        {
            if (child is GridViewItem { ContentTemplateRoot: Grid row } container)
            {
                rows.Add((container, row));
            }
        }

        return rows.ToArray();
    }

    /// <summary>The header's laid-out column widths, or null while any column has not been laid out.</summary>
    /// <returns>The widths in display order, or null.</returns>
    internal double[]? LaidOutWidths()
    {
        var definitions = _header.ColumnDefinitions;
        if (definitions.Count == 0)
        {
            return null;
        }

        var widths = new double[definitions.Count];
        for (var index = 0; index < widths.Length; index++)
        {
            widths[index] = definitions[index].ActualWidth;
            if (widths[index] <= 0)
            {
                return null;
            }
        }

        return widths;
    }

    /// <summary>
    ///     Gives every realized row of the current column set the header's widths and the finite width they add up to,
    ///     then gives the gallery the table's minimum extent and the measured cell insets.
    /// </summary>
    /// <param name="rows">The realized rows, already built for the current column set.</param>
    /// <param name="minimumExtent">The narrowest the cells can be, with the spacing between them.</param>
    internal void Apply((GridViewItem Container, Grid Row)[] rows, double minimumExtent)
    {
        if (LaidOutWidths() is not { } widths)
        {
            return;
        }

        var cells = widths.Sum();
        foreach (var (_, row) in rows)
        {
            var definitions = row.ColumnDefinitions;
            if (definitions.Count != widths.Length)
            {
                continue;
            }

            for (var index = 0; index < widths.Length; index++)
            {
                var width = new GridLength(widths[index], GridUnitType.Pixel);
                if (!definitions[index].Width.Equals(width))
                {
                    definitions[index].Width = width;
                }
            }

            // The GridView stays viewport-sized; only the row gets a finite width, so a horizontal scroll never
            // stretches the vertical viewport.
            var rowWidth = cells + row.Padding.Left + row.Padding.Right + row.ColumnSpacing * (widths.Length - 1);
            if (double.IsNaN(row.Width) || Math.Abs(row.Width - rowWidth) > Tolerance)
            {
                row.Width = rowWidth;
            }
        }

        var (leading, trailing) = MeasureInsets(rows);
        // Without rows the header starts where rows would.
        if (_gallery.ItemsView.Items.Count == 0)
        {
            leading = _header.Padding.Left;
        }
        _gallery.UpdateTableLayout(_header, minimumExtent, leading, trailing);
    }

    /// <summary>The widest realized cell of one column, measured without a width limit; a section header spans every column and is left out.</summary>
    /// <param name="index">The column.</param>
    /// <returns>The desired width in DIPs, with the cell's margin.</returns>
    internal double MeasureColumn(int index)
    {
        var width = 0d;
        foreach (var (_, row) in RealizedRows())
        {
            foreach (var child in row.Children)
            {
                if (child is not FrameworkElement cell || Grid.GetColumn(cell) != index ||
                    Grid.GetColumnSpan(cell) != 1 || cell.Visibility != Visibility.Visible)
                {
                    continue;
                }

                cell.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                width = Math.Max(width, cell.DesiredSize.Width);
            }
        }

        return width;
    }

    /// <summary>
    ///     Reads a visible row's cell origin within the table's scroll extent and the padding beyond its last cell, or
    ///     nulls while no row is visible, in which case the gallery keeps its previous insets.
    /// </summary>
    /// <param name="rows">The realized rows.</param>
    private (double? Leading, double? Trailing) MeasureInsets((GridViewItem Container, Grid Row)[] rows)
    {
        var view = _gallery.ItemsView;
        if (!_gallery.IsLoaded || !view.IsLoaded ||
            view.ItemsPanelRoot is not ItemsStackPanel { FirstVisibleIndex: >= 0 } panel)
        {
            return (null, null);
        }

        foreach (var (container, row) in rows)
        {
            if (!container.IsLoaded || row.ActualWidth <= 0 || row.ActualHeight <= 0 ||
                !ReferenceEquals(row.XamlRoot, view.XamlRoot))
            {
                continue;
            }

            var index = view.IndexFromContainer(container);
            if (index < panel.FirstVisibleIndex || index > panel.LastVisibleIndex)
            {
                continue;
            }

            var leading = Math.Max(0, row.TransformToVisual(view).TransformPoint(new Point(row.Padding.Left, 0)).X +
                                      _gallery.TableHorizontalOffset);
            var trailing = view.Padding.Right + container.Margin.Right + container.Padding.Right +
                           container.BorderThickness.Right + row.Margin.Right + row.Padding.Right;
            return (leading, trailing);
        }

        return (null, null);
    }
}
