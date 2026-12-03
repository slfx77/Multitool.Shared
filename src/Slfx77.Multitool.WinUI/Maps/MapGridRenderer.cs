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
///     The look is the World tab's (Bethesda Multitool <c>WorldMapOverviewRenderer.DrawCellGrid</c>): lines white at
///     alpha 40, one DIP wide; labels in Consolas 10 at alpha 100, drawn only when their measured text fits inside the
///     projected cell's inset. What is drawn is decided by <see cref="MapGridDrawPlan" />: every unit line of the padded
///     visible range, clipped to the grid's cell bounds, or no line at all when cells are closer than four DIPs or an axis
///     would need more than 401 lines (the World tab clamps cells to -200..200 instead); labels on the visible cells
///     inside the bounds, thinned by a power-of-two stride when more than 1,024 would be drawn. The line geometry is built
///     in coordinates local to the first line and reused while the line range is unchanged; panning inside it only
///     changes the drawing transform.
/// </remarks>
internal sealed class MapGridRenderer : IDisposable
{
    /// <summary>The most cached label layouts before the cache is cleared.</summary>
    private const int MaximumCachedLabels = 4096;

    private static readonly Color LabelColor = Color.FromArgb(100, 255, 255, 255);
    private static readonly Color LineColor = Color.FromArgb(40, 255, 255, 255);
    private readonly List<MapGridLabel> _candidates = [];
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
        _candidates.Clear();
        _labelFormat?.Dispose();
        _labelFormat = null;
    }

    /// <summary>Draws the grid lines and labels the draw plan decides for the visible area.</summary>
    /// <param name="device">The canvas's current device.</param>
    /// <param name="drawing">The active drawing session in viewport DIPs.</param>
    /// <param name="grid">The document's grid.</param>
    /// <param name="view">The current viewport.</param>
    internal void Draw(CanvasDevice device, CanvasDrawingSession drawing, MapGrid grid, MapViewportState view)
    {
        _candidates.Clear();
        var plan = MapGridDrawPlan.Build(grid, view, _candidates);
        if (plan.Lines == MapGridLineState.Drawn)
        {
            DrawLines(device, drawing, grid, view, plan);
        }

        DrawLabels(device, drawing, plan);
    }

    /// <summary>Builds the open-figure line path in coordinates local to the first lines.</summary>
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

    /// <summary>Strokes the planned line range from the cached geometry, rebuilding it when the range changed.</summary>
    /// <param name="device">The device.</param>
    /// <param name="drawing">The drawing session.</param>
    /// <param name="grid">The grid.</param>
    /// <param name="view">The viewport.</param>
    /// <param name="plan">The frame's plan, whose lines are drawn.</param>
    private void DrawLines(CanvasDevice device, CanvasDrawingSession drawing, MapGrid grid, MapViewportState view,
        MapGridLayout plan)
    {
        var key = (grid, plan.FirstColumnLine, plan.LastColumnLine, plan.FirstRowLine, plan.LastRowLine);
        if (_lines is null || _linesKey != key)
        {
            _lines?.Dispose();
            _lines = BuildLines(device, grid, plan.LastColumnLine - plan.FirstColumnLine,
                plan.LastRowLine - plan.FirstRowLine);
            _linesKey = key;
        }

        var scale = view.Scale;
        var originX = grid.Origin.X + plan.FirstColumnLine * grid.CellWidth;
        var originY = grid.Origin.Y + plan.FirstRowLine * grid.CellHeight;
        var transform = Matrix3x2.CreateScale((float)scale) * Matrix3x2.CreateTranslation(
            (float)((originX - view.Center.X) * scale + view.ViewportWidth * .5),
            (float)((originY - view.Center.Y) * scale + view.ViewportHeight * .5));
        var previous = drawing.Transform;
        drawing.Transform = transform * previous;
        drawing.DrawGeometry(_lines, LineColor, (float)(1 / scale));
        drawing.Transform = previous;
    }

    /// <summary>Draws the planned "column,row" labels whose measured bounds fit inside the projected inset.</summary>
    /// <param name="device">The device.</param>
    /// <param name="drawing">The drawing session.</param>
    /// <param name="plan">The frame's plan, whose label size bounds the text.</param>
    private void DrawLabels(CanvasDevice device, CanvasDrawingSession drawing, MapGridLayout plan)
    {
        foreach (var candidate in _candidates)
        {
            var layout = GetLayout(device, candidate.Cell);
            var bounds = layout.LayoutBounds;
            var ink = layout.DrawBounds;
            var left = Math.Min(bounds.Left, ink.Left);
            var top = Math.Min(bounds.Top, ink.Top);
            var width = Math.Max(bounds.Right, ink.Right) - left;
            var height = Math.Max(bounds.Bottom, ink.Bottom) - top;
            if (width > plan.LabelWidth || height > plan.LabelHeight)
            {
                continue;
            }

            drawing.DrawTextLayout(layout,
                new Vector2((float)(candidate.Anchor.X - left), (float)(candidate.Anchor.Y - top)), LabelColor);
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
