// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Decides which cell grid lines and "column,row" labels a view draws this frame.</summary>
/// <remarks>
///     <para>
///         Lines. Along each axis the range is every edge of the visible area plus one cell of padding on each side,
///         intersected with the grid's <see cref="MapGrid.CellBounds" /> when it has them, so a bounded grid draws its
///         outer border and nothing beyond it. Lines are drawn all or nothing: none when neighboring lines would be closer
///         than <see cref="MinimumLineSpacing" /> DIPs (they would read as a tint, not as cells), none when an axis could
///         need more than <see cref="MaximumLinesPerAxis" /> lines, otherwise every unit line of the range. A partial grid
///         is never drawn, so the edge of a capped block can never read as map content.
///     </para>
///     <para>
///         Both all-or-nothing decisions, the line cap and the label stride, depend on the zoom and the view's size, never
///         on where the view is panned. Where an axis's edges fall inside a cell changes its padded range by one line and
///         its visible cells by one, so counting the current range would switch the whole grid, or three quarters of the
///         labels, on and off while the user pans by a fraction of a cell. Each axis therefore decides with the largest
///         count any pan can give at this zoom: for a view spanning <c>s</c> cells, <c>ceil(s) + 4</c> lines and
///         <c>ceil(s) + 1</c> visible cells, or the bounds' own line and cell counts when those are smaller. The two
///         edges are rounded separately, so where <c>s</c> lies a rounding step short of a whole number a frame can show
///         one cell more than that; the frame's own count then decides, so neither limit is ever exceeded.
///     </para>
///     <para>
///         Labels. Planned strictly above <see cref="MapGrid.LabelMinimumScale" /> when both projected cell sides are at
///         least <see cref="MinimumLabeledCellSize" /> DIPs. The candidates are the cells that intersect the viewport and
///         lie inside the cell bounds. When they could number more than <see cref="MaximumLabels" /> at this zoom, only the
///         cells whose displayed column and row are both multiples of a power of two are kept (floor modulo, so negative
///         numbers align too): the smallest one whose bound keeps every pan at this zoom within the budget, a bounded
///         axis counting no more aligned numbers than its bounds hold. The kept labels spread over the whole view instead
///         of stopping partway down, and zooming in only adds labels. Labels are appended in row order (line index, then
///         column index). The view measures each label's text and draws it only when it fits
///         <see cref="MapGridLayout.LabelWidth" /> by <see cref="MapGridLayout.LabelHeight" />.
///     </para>
/// </remarks>
public static class MapGridDrawPlan
{
    /// <summary>
    ///     The closest spacing, in DIPs, at which unit lines are drawn. A one-DIP antialiased line lights up to two device
    ///     pixels at 100% scale, so four DIPs is the first spacing whose unlit gap is as wide as the line.
    /// </summary>
    public const double MinimumLineSpacing = 4;

    /// <summary>The most grid lines drawn along one axis; a view that needs more draws no line.</summary>
    public const int MaximumLinesPerAxis = 401;

    /// <summary>
    ///     The smallest projected cell side in DIPs that still gets a label, so dense grids never flood the view.
    /// </summary>
    public const double MinimumLabeledCellSize = 24;

    /// <summary>The most cell labels planned in one frame.</summary>
    public const int MaximumLabels = 1024;

    /// <summary>
    ///     The label inset as a fraction of the smaller cell side: the World tab's 50 units of a 4,096-unit cell.
    /// </summary>
    public const double LabelInsetFraction = 50.0 / 4096;

    /// <summary>The largest label stride: at it, an axis of representable numbers holds at most five labels.</summary>
    private const int MaximumStride = 1 << 30;

    /// <summary>Plans one frame of a grid: its line range and state, and the labels to measure.</summary>
    /// <param name="grid">The grid.</param>
    /// <param name="view">The current viewport.</param>
    /// <param name="labels">
    ///     The caller's reusable collection; the planned labels are appended in row order and existing items are kept.
    /// </param>
    /// <returns>The line range, its state and the label geometry.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static MapGridLayout Build(MapGrid grid, MapViewportState view, ICollection<MapGridLabel> labels)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(labels);
        var topLeft = view.ToMap(new MapPoint(0, 0));
        var bottomRight = view.ToMap(new MapPoint(view.ViewportWidth, view.ViewportHeight));
        (int First, int Last)? columnBounds = null;
        (int First, int Last)? rowBounds = null;
        if (grid.CellBounds is { } bounds)
        {
            columnBounds = (bounds.FirstColumn, bounds.LastColumn);
            rowBounds = (bounds.FirstRow, bounds.LastRow);
        }

        // The spans in cells come from the view's size alone, so no pan can move them by a rounding step.
        var columnSpan = view.ViewportWidth / (view.Scale * grid.CellWidth);
        var rowSpan = view.ViewportHeight / (view.Scale * grid.CellHeight);
        if (!Axis.TryCreate(topLeft.X, bottomRight.X, columnSpan, grid.Origin.X, grid.CellWidth, grid.InvertColumns,
                columnBounds, out var columns) ||
            !Axis.TryCreate(topLeft.Y, bottomRight.Y, rowSpan, grid.Origin.Y, grid.CellHeight, grid.InvertRows,
                rowBounds, out var rows))
        {
            return new MapGridLayout(MapGridLineState.Unrepresentable, 0, 0, 0, 0, 0, 0, 0);
        }

        if (!columns.HasLines || !rows.HasLines)
        {
            return new MapGridLayout(MapGridLineState.OutsideBounds, 0, 0, 0, 0, 0, 0, 0);
        }

        var state = LineState(grid, view, columns, rows);
        var stride = 0;
        double labelWidth = 0, labelHeight = 0;
        if (view.Scale > grid.LabelMinimumScale && grid.CellWidth * view.Scale >= MinimumLabeledCellSize &&
            grid.CellHeight * view.Scale >= MinimumLabeledCellSize && columns.HasCells && rows.HasCells)
        {
            var inset = Math.Min(grid.CellWidth, grid.CellHeight) * LabelInsetFraction;
            labelWidth = (grid.CellWidth - inset * 2) * view.Scale;
            labelHeight = (grid.CellHeight - inset * 2) * view.Scale;
            stride = Stride(columns, rows);
            AddLabels(grid, view, columns, rows, stride, inset, labels);
        }

        return new MapGridLayout(state, columns.FirstLine, columns.LastLine, rows.FirstLine, rows.LastLine, stride,
            labelWidth, labelHeight);
    }

    /// <summary>Decides whether the lines of a nonempty range are drawn, by the most lines any pan gives.</summary>
    /// <param name="grid">The grid.</param>
    /// <param name="view">The viewport.</param>
    /// <param name="columns">The column axis.</param>
    /// <param name="rows">The row axis.</param>
    /// <returns>The state.</returns>
    private static MapGridLineState LineState(MapGrid grid, MapViewportState view, Axis columns, Axis rows)
    {
        if (Math.Min(grid.CellWidth, grid.CellHeight) * view.Scale < MinimumLineSpacing)
        {
            return MapGridLineState.Unresolved;
        }

        return columns.MaximumLines > MaximumLinesPerAxis || rows.MaximumLines > MaximumLinesPerAxis
            ? MapGridLineState.OverLineCap
            : MapGridLineState.Drawn;
    }

    /// <summary>
    ///     Finds the smallest power of two whose bound on the aligned candidate cells, at any pan at this zoom, stays
    ///     within the label budget.
    /// </summary>
    /// <param name="columns">The column axis.</param>
    /// <param name="rows">The row axis.</param>
    /// <returns>The stride, at least one.</returns>
    private static int Stride(Axis columns, Axis rows)
    {
        var stride = 1;
        while (stride < MaximumStride && Exceeds(columns.MaximumAligned(stride), rows.MaximumAligned(stride)))
        {
            stride *= 2;
        }

        return stride;
    }

    /// <summary>Tests whether labeled columns times labeled rows exceeds the label budget, without overflow.</summary>
    /// <param name="columns">The number of labeled columns, a whole number.</param>
    /// <param name="rows">The number of labeled rows, a whole number.</param>
    /// <returns>True when <c>columns * rows</c> exceeds <see cref="MaximumLabels" />.</returns>
    private static bool Exceeds(double columns, double rows)
    {
        return columns > 0 && rows > 0 && columns > MaximumLabels / rows;
    }

    /// <summary>Appends the aligned candidate cells in row order with their inset top-left anchors.</summary>
    /// <param name="grid">The grid.</param>
    /// <param name="view">The viewport.</param>
    /// <param name="columns">The column axis.</param>
    /// <param name="rows">The row axis.</param>
    /// <param name="stride">The label stride.</param>
    /// <param name="inset">The label inset in map units.</param>
    /// <param name="labels">The output collection.</param>
    private static void AddLabels(MapGrid grid, MapViewportState view, Axis columns, Axis rows, int stride,
        double inset, ICollection<MapGridLabel> labels)
    {
        var labeledColumns = columns.CountAligned(stride);
        var labeledRows = rows.CountAligned(stride);
        if (labeledColumns == 0 || labeledRows == 0 || Exceeds(labeledColumns, labeledRows))
        {
            return;
        }

        var firstColumn = columns.FirstAligned(stride);
        for (var row = rows.FirstAligned(stride); row <= rows.LastCell; row += stride)
        {
            var y = (grid.Origin.Y + row * grid.CellHeight + inset - view.Center.Y) * view.Scale +
                    view.ViewportHeight * .5;
            for (var column = firstColumn; column <= columns.LastCell; column += stride)
            {
                var x = (grid.Origin.X + column * grid.CellWidth + inset - view.Center.X) * view.Scale +
                        view.ViewportWidth * .5;
                labels.Add(new MapGridLabel(new MapGridCell((int)columns.Number(column), (int)rows.Number(row)),
                    new MapPoint(x, y)));
            }
        }
    }

    /// <summary>Divides rounding toward negative infinity.</summary>
    /// <param name="value">The dividend.</param>
    /// <param name="divisor">The positive divisor.</param>
    /// <returns>The floor of the quotient.</returns>
    private static long FloorDiv(long value, long divisor)
    {
        var quotient = value / divisor;
        return value % divisor < 0 ? quotient - 1 : quotient;
    }

    /// <summary>
    ///     One axis of a frame in line indices: the padded line range and the visible cells, both clipped to the bounds.
    ///     The cell between lines <c>i</c> and <c>i + 1</c> is numbered <c>i</c>, or <c>-i - 1</c> on an inverted axis.
    /// </summary>
    private readonly struct Axis
    {
        /// <summary>Retains the clipped ranges.</summary>
        /// <param name="firstLine">The first line index.</param>
        /// <param name="lastLine">The last line index.</param>
        /// <param name="firstCell">The first visible cell index.</param>
        /// <param name="lastCell">The last visible cell index.</param>
        /// <param name="inverted">Whether numbers increase toward negative map coordinates.</param>
        /// <param name="maximumLines">The most lines any pan gives at this zoom, within the bounds.</param>
        /// <param name="maximumCells">The most visible cells any pan gives at this zoom, within the bounds.</param>
        /// <param name="bounds">The first and last cell numbers of the bounds, or null when unbounded.</param>
        private Axis(long firstLine, long lastLine, long firstCell, long lastCell, bool inverted, double maximumLines,
            double maximumCells, (int First, int Last)? bounds)
        {
            FirstLine = firstLine;
            LastLine = lastLine;
            FirstCell = firstCell;
            LastCell = lastCell;
            Inverted = inverted;
            MaximumLines = maximumLines;
            MaximumCells = maximumCells;
            Bounds = bounds;
        }

        /// <summary>Gets the first line index of the range.</summary>
        internal long FirstLine { get; }

        /// <summary>Gets the last line index of the range, inclusive.</summary>
        internal long LastLine { get; }

        /// <summary>Gets the first visible cell index inside the bounds.</summary>
        private long FirstCell { get; }

        /// <summary>Gets the last visible cell index inside the bounds, inclusive.</summary>
        internal long LastCell { get; }

        /// <summary>Gets whether numbers increase toward negative map coordinates.</summary>
        private bool Inverted { get; }

        /// <summary>Gets whether the range holds at least one line.</summary>
        internal bool HasLines => FirstLine <= LastLine;

        /// <summary>Gets whether at least one visible cell lies inside the bounds.</summary>
        internal bool HasCells => FirstCell <= LastCell;

        /// <summary>
        ///     Gets the most lines any pan gives at this zoom, or this frame's count where rounding makes it larger: the
        ///     line cap's count.
        /// </summary>
        internal double MaximumLines { get; }

        /// <summary>
        ///     Gets the most visible cells any pan gives at this zoom, or this frame's count where rounding makes it
        ///     larger: the label budget's count.
        /// </summary>
        private double MaximumCells { get; }

        /// <summary>Gets the first and last cell numbers of the bounds, or null when unbounded.</summary>
        private (int First, int Last)? Bounds { get; }

        /// <summary>Clips the padded visible range and the visible cells of one axis to the bounds.</summary>
        /// <param name="near">The map coordinate at one viewport edge.</param>
        /// <param name="far">The map coordinate at the other viewport edge.</param>
        /// <param name="span">The viewport's extent in cells, from its size and the zoom only.</param>
        /// <param name="origin">The grid origin along the axis.</param>
        /// <param name="cell">The cell size along the axis.</param>
        /// <param name="inverted">Whether numbers increase toward negative map coordinates.</param>
        /// <param name="bounds">The first and last cell numbers of the bounds, or null when unbounded.</param>
        /// <param name="axis">The axis on success.</param>
        /// <returns>False when a padded line index does not fit a 32-bit cell number.</returns>
        internal static bool TryCreate(double near, double far, double span, double origin, double cell, bool inverted,
            (int First, int Last)? bounds, out Axis axis)
        {
            axis = default;
            var low = Math.Floor((Math.Min(near, far) - origin) / cell) - 1;
            var high = Math.Ceiling((Math.Max(near, far) - origin) / cell) + 1;
            const double limit = int.MaxValue;
            if (!(low >= -limit && high <= limit))
            {
                return false;
            }

            var firstLine = (long)low;
            var lastLine = (long)high;
            var firstCell = firstLine + 1;
            var lastCell = lastLine - 2;
            // A span of s cells covers ceil(s) or ceil(s) + 1 partial cells, depending on the pan; their edges and one
            // padding line beyond each outer edge make three lines more than cells.
            var visibleCells = Math.Ceiling(span) + 1;
            var maximumLines = visibleCells + 3;
            var maximumCells = visibleCells;
            if (bounds is { } range)
            {
                // Number n is the cell between edges n and n + 1 upright, between -n - 1 and -n inverted.
                var firstEdge = inverted ? -((long)range.Last + 1) : range.First;
                var lastEdge = inverted ? -(long)range.First : (long)range.Last + 1;
                firstLine = Math.Max(firstLine, firstEdge);
                lastLine = Math.Min(lastLine, lastEdge);
                firstCell = Math.Max(firstCell, firstEdge);
                lastCell = Math.Min(lastCell, lastEdge - 1);
                maximumLines = Math.Min(maximumLines, lastEdge - firstEdge + 1);
                maximumCells = Math.Min(maximumCells, lastEdge - firstEdge);
            }

            // Each edge is rounded on its own, so where the span lies a rounding step short of a whole number a frame can
            // show one cell more than the bound; that frame's own count then decides, so neither limit is ever exceeded.
            maximumLines = Math.Max(maximumLines, lastLine - firstLine + 1);
            maximumCells = Math.Max(maximumCells, lastCell - firstCell + 1);
            axis = new Axis(firstLine, lastLine, firstCell, lastCell, inverted, maximumLines, maximumCells, bounds);
            return true;
        }

        /// <summary>Gets the displayed number of the cell at an index.</summary>
        /// <param name="index">The cell index.</param>
        /// <returns><paramref name="index" />, or <c>-index - 1</c> on an inverted axis.</returns>
        internal long Number(long index)
        {
            return Inverted ? -index - 1 : index;
        }

        /// <summary>Counts the visible cells whose displayed number is a multiple of the stride.</summary>
        /// <param name="stride">The positive stride.</param>
        /// <returns>The count; zero without visible cells.</returns>
        internal long CountAligned(long stride)
        {
            if (!HasCells)
            {
                return 0;
            }

            var low = Math.Min(Number(FirstCell), Number(LastCell));
            var high = Math.Max(Number(FirstCell), Number(LastCell));
            return FloorDiv(high, stride) - FloorDiv(low - 1, stride);
        }

        /// <summary>
        ///     Gets a bound on the cells whose displayed number is a multiple of the stride that any pan shows at this
        ///     zoom: at most <c>ceil(n / stride)</c> of any <c>n</c> consecutive numbers are, and on a bounded axis no
        ///     more than the bounds' own numbers hold.
        /// </summary>
        /// <param name="stride">The positive stride.</param>
        /// <returns>The bound; zero without visible cells.</returns>
        internal double MaximumAligned(long stride)
        {
            if (!HasCells)
            {
                return 0;
            }

            var bound = Math.Ceiling(MaximumCells / stride);
            return Bounds is { } numbers
                ? Math.Min(bound, FloorDiv(numbers.Last, stride) - FloorDiv(numbers.First - 1L, stride))
                : bound;
        }

        /// <summary>Gets the smallest visible cell index whose displayed number is a multiple of the stride.</summary>
        /// <param name="stride">The positive stride.</param>
        /// <returns>The index; past <see cref="LastCell" /> when no visible cell is aligned.</returns>
        internal long FirstAligned(long stride)
        {
            // Upright, the first index has the smallest number: round it up. Inverted, it has the largest: round down.
            var number = Number(FirstCell);
            var aligned = Inverted ? FloorDiv(number, stride) * stride : -FloorDiv(-number, stride) * stride;
            return Inverted ? -aligned - 1 : aligned;
        }
    }
}
