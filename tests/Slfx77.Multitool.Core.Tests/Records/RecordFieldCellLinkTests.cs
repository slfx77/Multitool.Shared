// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Records;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Records;

/// <summary>A table row's columns link by their own entries; the first column falls back to the row's link.</summary>
public sealed class RecordFieldCellLinkTests
{
    [Fact]
    public void EachColumnTakesItsOwnLink()
    {
        var row = new RecordField("Placed", "x") { Cells = ["Chair", "0, 0", "Whiterun"], LinkTarget = "row", CellLinks = [null, null, "cell"] };

        Assert.Equal("row", row.CellLink(0));
        Assert.Null(row.CellLink(1));
        Assert.Equal("cell", row.CellLink(2));
    }

    [Fact]
    public void AFirstColumnEntryOverridesTheRowsLink()
    {
        var row = new RecordField("Placed", "x") { Cells = ["Chair"], LinkTarget = "row", CellLinks = ["own"] };

        Assert.Equal("own", row.CellLink(0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(7)]
    public void AColumnWithoutAnEntryHasNoLink(int column)
    {
        var row = new RecordField("Placed", "x") { Cells = ["a", "b", "c"], LinkTarget = "row", CellLinks = [null, "b"] };

        Assert.Null(row.CellLink(column));
    }

    [Fact]
    public void WithoutCellLinksOnlyTheFirstColumnLinks()
    {
        var row = new RecordField("Placed", "x") { Cells = ["a", "b"], LinkTarget = "row" };

        Assert.Equal("row", row.CellLink(0));
        Assert.Null(row.CellLink(1));
    }
}
