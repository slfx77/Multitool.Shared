// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>Verifies how chosen bytes move and grow.</summary>
public sealed class HexSelectionTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(4, 4)]
    public void AChoiceAlwaysHoldsAByte(long count, long expected)
    {
        var chosen = HexSelection.Of(16, count);

        Assert.Equal(16, chosen.Cursor);
        Assert.Equal(16, chosen.Start);
        Assert.Equal(expected, chosen.Count);
    }

    [Fact]
    public void ExtendingKeepsTheByteItStartedFrom()
    {
        var chosen = HexSelection.Of(32, 1).MoveTo(20, 100, extends: true);

        Assert.Equal(20, chosen.Start);
        Assert.Equal(13, chosen.Count);
        Assert.Equal(new HexSelection(40, 32), chosen.MoveTo(40, 100, extends: true));
        Assert.Equal(new HexSelection(40, 40), chosen.MoveTo(40, 100, extends: false));
    }

    [Theory]
    [InlineData(-5, 10, 0)]
    [InlineData(99, 10, 9)]
    [InlineData(3, 0, 0)]
    public void MovingStaysInsideTheContent(long offset, long length, long expected) =>
        Assert.Equal(expected, default(HexSelection).MoveTo(offset, length, extends: false).Cursor);
}
