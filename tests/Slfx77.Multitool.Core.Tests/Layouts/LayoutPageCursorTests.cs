// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Layouts;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Layouts;

public sealed class LayoutPageCursorTests
{
    [Theory]
    [InlineData(-3, 17, 0)]
    [InlineData(40, 17, 16)]
    [InlineData(0, 0, 0)]
    [InlineData(2, -4, 0)]
    public void RestoringACursorClampsToTheDocument(int requested, int pageCount, int expected)
    {
        var cursor = LayoutPageCursor.At(requested, pageCount);

        Assert.Equal(expected, cursor.Page);
        Assert.Equal(Math.Max(pageCount, 0), cursor.PageCount);
    }

    [Fact]
    public void TurningPagesStopsAtBothEnds()
    {
        var first = LayoutPageCursor.At(0, 2);
        var last = LayoutPageCursor.At(1, 2);

        Assert.Equal(1, first.Number);
        Assert.True(first.CanGoNext);
        Assert.False(first.CanGoPrevious);
        Assert.Equal(last, first.Step(1));
        Assert.Null(first.Step(-1));
        Assert.Equal(2, last.Number);
        Assert.False(last.CanGoNext);
        Assert.True(last.CanGoPrevious);
        Assert.Null(last.Step(1));
        Assert.Equal(first, last.Step(-1));
        Assert.Null(last.Step(int.MaxValue));
    }
}
