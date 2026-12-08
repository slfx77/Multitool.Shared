// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     One press-and-drag on the minimap: a press beside the viewport frame centers the view on the pointer, a press on
///     the frame keeps the pointer's distance from the frame's center, so the frame moves with the pointer instead of
///     jumping to it.
/// </summary>
/// <remarks>
///     <para>
///         Ported from BMT HexMinimapRenderer (HandlePointerPressed, GetRowFromPositionWithOffset and
///         HandlePointerReleased), with the arithmetic in Core's <see cref="HexMinimapSampler" />. The minimap holds
///         one drag; it captures the pointer while <see cref="IsDragging" /> is true.
///     </para>
///     <para>
///         This file depends only on the base class library and Core, so it is linked into the WinUI test project. A
///         drag is not thread-safe; use it on the view's UI thread.
///     </para>
/// </remarks>
internal sealed class HexMinimapDrag
{
    /// <summary>Whether a press started a drag that has not ended.</summary>
    public bool IsDragging { get; private set; }

    /// <summary>
    ///     The distance from the frame's center to the press, kept for the whole drag; zero for a press beside the
    ///     frame or when no drag runs.
    /// </summary>
    public double GrabOffset { get; private set; }

    /// <summary>Starts a drag at a press.</summary>
    /// <param name="pointerY">The press's height on the canvas.</param>
    /// <param name="viewport">The viewport frame shown now, or null when none is shown.</param>
    public void Begin(double pointerY, HexMinimapViewport? viewport)
    {
        IsDragging = true;
        GrabOffset = HexMinimapSampler.GrabOffset(pointerY, viewport);
    }

    /// <summary>The top row for the pointer's height during the drag, the press included.</summary>
    /// <param name="pointerY">The pointer's height on the canvas.</param>
    /// <param name="canvasHeight">The canvas height in pixels.</param>
    /// <param name="totalRows">The source's rows.</param>
    /// <param name="visibleRows">The rows the hex view shows.</param>
    /// <returns>
    ///     The row that centers the visible rows under the pointer less the grab offset, kept within the scrollable
    ///     rows; null when no drag runs, or there are no rows or no canvas.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The total or the visible rows are negative.</exception>
    public long? RowAt(double pointerY, double canvasHeight, long totalRows, int visibleRows) =>
        IsDragging ? HexMinimapSampler.RowAt(pointerY - GrabOffset, canvasHeight, totalRows, visibleRows) : null;

    /// <summary>Ends the drag (release, lost capture or a cleared source). Idempotent.</summary>
    public void End()
    {
        IsDragging = false;
        GrabOffset = 0;
    }
}
