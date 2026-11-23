// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Windows.UI;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Draws a document's cell grid: one cached path of lines and, zoomed in, "column,row" cell labels.</summary>
/// <remarks>
///     The look is the World tab's (Bethesda Multitool <c>WorldMapOverviewRenderer.DrawCellGrid</c>): every line of the
///     visible range plus one cell of padding in a single geometry, white at alpha 40, one DIP wide; labels in Consolas
///     10 at alpha 100, inset from each cell's top-left corner, only strictly above the grid's label scale and when
///     their measured text fits inside the projected cell. The World
///     tab clamps the cell range to -200..200; this view instead keeps at most 401 lines per axis around the view
///     center, which is the same range for every World tab world and stays bounded for any grid. The line geometry is
///     built in coordinates local to the first visible line and reused while the visible range is unchanged; panning
///     inside it only changes the drawing transform.
/// </remarks>
internal sealed class MapGridRenderer : IDisposable
{
    /// <summary>The most grid lines drawn along one axis.</summary>
    internal const int MaximumLinesPerAxis = 401;

    /// <summary>The label inset as a fraction of the cell size: the World tab's 50 units of a 4,096-unit cell.</summary>
    private const double LabelInsetFraction = 50.0 / 4096;

    /// <summary>The smallest cell edge in DIPs that still gets a label, so dense grids never flood the view with text.</summary>
    private const double MinimumLabeledCellSize = 24;

    /// <summary>The most cell labels measured or drawn in one frame.</summary>
    private const int MaximumLabels = 1024;

    /// <summary>The most cached label layouts before the cache is cleared.</summary>
    private const int MaximumCachedLabels = 4096;

    private static readonly Color LabelColor = Color.FromArgb(100, 255, 255, 255);
    private static readonly Color LineColor = Color.FromArgb(40, 255, 255, 255);
    private readonly Dictionary<MapGridCell, CanvasTextLayout> _labels = [];
    private CanvasTextFormat? _labelFormat;
    private CanvasGeometry? _lines;
    private (MapGrid Grid, long FirstColumn, long LastColumn, long FirstLine, long LastLine) _linesKey;

    /// <summary>Releases the cached geometry, layouts and format.</summary>
    public void Dispose()
    {
        _lines?.Dispose();
        _lines = null;
        foreach (var layout in _labels.Values)
        {
            layout.Dispose();
        }

        _labels.Clear();
        _labelFormat?.Dispose();
        _labelFormat = null;
    }

    /// <summary>Draws the grid lines and labels over the visible area.</summary>
    /// <param name="device">The canvas's current device.</param>
    /// <param name="drawing">The active drawing session in viewport DIPs.</param>
    /// <param name="grid">The document's grid.</param>
    /// <param name="view">The current viewport.</param>
    internal void Draw(CanvasDevice device, CanvasDrawingSession drawing, MapGrid grid, MapViewportState view)
    {
        var topLeft = view.ToMap(new MapPoint(0, 0));
        var bottomRight = view.ToMap(new MapPoint(view.ViewportWidth, view.ViewportHeight));
        if (!TryRange(topLeft.X, bottomRight.X, view.Center.X, grid.Origin.X, grid.CellWidth, out var firstColumn,
                out var lastColumn) ||
            !TryRange(topLeft.Y, bottomRight.Y, view.Center.Y, grid.Origin.Y, grid.CellHeight, out var firstLine,
                out var lastLine))
        {
            return;
        }

        var key = (grid, firstColumn, lastColumn, firstLine, lastLine);
        if (_lines is null || _linesKey != key)
        {
            _lines?.Dispose();
            _lines = BuildLines(device, grid, lastColumn - firstColumn, lastLine - firstLine);
            _linesKey = key;
        }

        var scale = view.Scale;
        var originX = grid.Origin.X + firstColumn * grid.CellWidth;
        var originY = grid.Origin.Y + firstLine * grid.CellHeight;
        var transform = Matrix3x2.CreateScale((float)scale) * Matrix3x2.CreateTranslation(
            (float)((originX - view.Center.X) * scale + view.ViewportWidth * .5),
            (float)((originY - view.Center.Y) * scale + view.ViewportHeight * .5));
        var previous = drawing.Transform;
        drawing.Transform = transform * previous;
        drawing.DrawGeometry(_lines, LineColor, (float)(1 / scale));
        drawing.Transform = previous;
        if (scale > grid.LabelMinimumScale && grid.CellWidth * scale >= MinimumLabeledCellSize &&
            grid.CellHeight * scale >= MinimumLabeledCellSize)
        {
            DrawLabels(device, drawing, grid, view, (firstColumn, lastColumn, firstLine, lastLine));
        }
    }

    /// <summary>Finds the visible line indices along one axis, padded by one cell and bounded around the view center.</summary>
    /// <param name="near">The map coordinate at one viewport edge.</param>
    /// <param name="far">The map coordinate at the other viewport edge.</param>
    /// <param name="center">The map coordinate at the viewport center.</param>
    /// <param name="origin">The grid origin along the axis.</param>
    /// <param name="cell">The cell size along the axis.</param>
    /// <param name="first">The first line index.</param>
    /// <param name="last">The last line index.</param>
    /// <returns>False when the indices are not representable.</returns>
    private static bool TryRange(double near, double far, double center, double origin, double cell, out long first,
        out long last)
    {
        var low = Math.Floor((Math.Min(near, far) - origin) / cell) - 1;
        var high = Math.Ceiling((Math.Max(near, far) - origin) / cell) + 1;
        var middle = Math.Floor((center - origin) / cell);
        const double limit = int.MaxValue;
        first = last = 0;
        if (!(low >= -limit && high <= limit && middle >= -limit && middle <= limit))
        {
            return false;
        }

        first = (long)low;
        last = (long)high;
        const long half = MaximumLinesPerAxis / 2;
        if (last - first + 1 <= MaximumLinesPerAxis)
        {
            return true;
        }

        first = Math.Max(first, (long)middle - half);
        last = Math.Min(last, (long)middle + half);
        return last > first;
    }

    /// <summary>Builds the open-figure line path in coordinates local to the first visible lines.</summary>
    /// <param name="device">The device.</param>
    /// <param name="grid">The grid.</param>
    /// <param name="columns">The number of cells between the first and last vertical line.</param>
    /// <param name="rows">The number of cells between the first and last horizontal line.</param>
    /// <returns>The owned geometry.</returns>
    private static CanvasGeometry BuildLines(CanvasDevice device, MapGrid grid, long columns, long rows)
    {
        var width = (float)(columns * grid.CellWidth);
        var height = (float)(rows * grid.CellHeight);
        using var builder = new CanvasPathBuilder(device);
        for (var column = 0L; column <= columns; column++)
        {
            var x = (float)(column * grid.CellWidth);
            builder.BeginFigure(x, 0);
            builder.AddLine(x, height);
            builder.EndFigure(CanvasFigureLoop.Open);
        }

        for (var row = 0L; row <= rows; row++)
        {
            var y = (float)(row * grid.CellHeight);
            builder.BeginFigure(0, y);
            builder.AddLine(width, y);
            builder.EndFigure(CanvasFigureLoop.Open);
        }

        return CanvasGeometry.CreatePath(builder);
    }

    /// <summary>Draws "column,row" labels only when their measured bounds fit inside the cell's projected inset.</summary>
    /// <param name="device">The device.</param>
    /// <param name="drawing">The drawing session.</param>
    /// <param name="grid">The grid.</param>
    /// <param name="view">The viewport.</param>
    /// <param name="range">The visible line indices along both axes.</param>
    private void DrawLabels(CanvasDevice device, CanvasDrawingSession drawing, MapGrid grid, MapViewportState view,
        (long FirstColumn, long LastColumn, long FirstLine, long LastLine) range)
    {
        var inset = Math.Min(grid.CellWidth, grid.CellHeight) * LabelInsetFraction;
        var availableWidth = (grid.CellWidth - inset * 2) * view.Scale;
        var availableHeight = (grid.CellHeight - inset * 2) * view.Scale;
        var examined = 0;
        for (var line = range.FirstLine; line < range.LastLine; line++)
        {
            for (var column = range.FirstColumn; column < range.LastColumn && examined < MaximumLabels; column++)
            {
                var row = grid.InvertRows ? -line - 1 : line;
                var number = grid.InvertColumns ? -column - 1 : column;
                var cell = new MapGridCell((int)number, (int)row);
                var layout = GetLayout(device, cell);
                var bounds = layout.LayoutBounds;
                var ink = layout.DrawBounds;
                var left = Math.Min(bounds.Left, ink.Left);
                var top = Math.Min(bounds.Top, ink.Top);
                var width = Math.Max(bounds.Right, ink.Right) - left;
                var height = Math.Max(bounds.Bottom, ink.Bottom) - top;
                examined++;
                if (width > availableWidth || height > availableHeight)
                {
                    continue;
                }

                var x = (grid.Origin.X + column * grid.CellWidth + inset - view.Center.X) * view.Scale +
                        view.ViewportWidth * .5;
                var y = (grid.Origin.Y + line * grid.CellHeight + inset - view.Center.Y) * view.Scale +
                        view.ViewportHeight * .5;
                drawing.DrawTextLayout(layout, new Vector2((float)(x - left), (float)(y - top)), LabelColor);
            }
        }
    }

    /// <summary>Returns the cached layout of a cell label, creating it on first use.</summary>
    /// <param name="device">The device.</param>
    /// <param name="cell">The cell.</param>
    /// <returns>The layout, owned by this renderer.</returns>
    private CanvasTextLayout GetLayout(CanvasDevice device, MapGridCell cell)
    {
        if (_labels.TryGetValue(cell, out var layout))
        {
            return layout;
        }

        if (_labels.Count >= MaximumCachedLabels)
        {
            foreach (var cached in _labels.Values)
            {
                cached.Dispose();
            }

            _labels.Clear();
        }

        _labelFormat ??= new CanvasTextFormat
        {
            FontFamily = "Consolas", FontSize = 10, WordWrapping = CanvasWordWrapping.NoWrap
        };
        layout = new CanvasTextLayout(device,
            string.Create(CultureInfo.InvariantCulture, $"{cell.Column},{cell.Row}"), _labelFormat, 0, 0);
        _labels.Add(cell, layout);
        return layout;
    }
}
