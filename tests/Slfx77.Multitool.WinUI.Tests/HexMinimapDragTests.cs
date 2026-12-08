// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Documents/Hex/NOTICE.md in WinUI for source provenance.

using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins a minimap press and drag as BMT made them: beside the frame the view centers on the pointer, on the frame
///     it moves with the pointer, without XAML or a window.
/// </summary>
/// <remarks>
///     A 128 px canvas over 128 rows of 16 bytes with 16 visible rows, so a pixel is a row and every value is exact.
/// </remarks>
public sealed class HexMinimapDragTests
{
    private const long Length = 128 * HexRowLayout.BytesPerRow;
    private const long Rows = 128;
    private const int Visible = 16;
    private const double CanvasSize = 128;

    /// <summary>Catches a press beside the frame that does not center the visible rows on the pointer.</summary>
    [Fact]
    public void PressBesideTheFrameCentersThere()
    {
        var drag = new HexMinimapDrag();

        drag.Begin(64, Frame(0));

        Assert.True(drag.IsDragging);
        Assert.Equal(0d, drag.GrabOffset);
        Assert.Equal(56L, drag.RowAt(64, CanvasSize, Rows, Visible));
    }

    /// <summary>Catches a press on the frame that makes it jump, or a drag that does not follow the pointer.</summary>
    [Fact]
    public void PressOnTheFrameMovesItWithThePointer()
    {
        var frame = Frame(56);
        var drag = new HexMinimapDrag();

        drag.Begin(68, frame);

        Assert.Equal(64d, frame.Center);
        Assert.Equal(4d, drag.GrabOffset);
        Assert.Equal(56L, drag.RowAt(68, CanvasSize, Rows, Visible));
        Assert.Equal(88L, drag.RowAt(100, CanvasSize, Rows, Visible));
    }

    /// <summary>Catches a drag past either end of the strip asking for a row outside the scrollable rows.</summary>
    [Fact]
    public void DragStaysWithinTheRows()
    {
        var drag = new HexMinimapDrag();

        drag.Begin(64, null);

        Assert.Equal(Rows - Visible, drag.RowAt(500, CanvasSize, Rows, Visible));
        Assert.Equal(0L, drag.RowAt(-100, CanvasSize, Rows, Visible));
    }

    /// <summary>Catches a pointer that moves the view before a press or after the release.</summary>
    [Fact]
    public void NoRowOutsideADrag()
    {
        var drag = new HexMinimapDrag();

        Assert.Null(drag.RowAt(64, CanvasSize, Rows, Visible));
        drag.Begin(68, Frame(56));
        drag.End();

        Assert.False(drag.IsDragging);
        Assert.Equal(0d, drag.GrabOffset);
        Assert.Null(drag.RowAt(64, CanvasSize, Rows, Visible));
    }

    /// <summary>The frame Core places over the visible rows from a top row.</summary>
    private static HexMinimapViewport Frame(long topRow) =>
        HexMinimapSampler.Viewport(Length, topRow, Visible, CanvasSize, CanvasSize) ??
        throw new InvalidOperationException("The test canvas must show a frame.");
}
