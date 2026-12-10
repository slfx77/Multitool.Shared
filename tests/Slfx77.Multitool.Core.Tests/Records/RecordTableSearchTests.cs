// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Records;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Records;

public sealed class RecordTableSearchTests
{
    [Fact]
    public void SearchRevealsKnownRecordThroughCollapsedGroupsWithoutLoadingLazyRecords()
    {
        var target = new RecordNode("page-14", "Chimney Rock") { Id = "0x103A" };
        var chapter = new RecordNode("chapter", "Landmarks") { KnownChildren = [target] };
        var book = new RecordNode("book", "Guide Book") { KnownChildren = [chapter] };
        var lazyLoads = 0;
        var dialogs = new RecordNode("dialogs", "Dialogs")
        {
            LoadChildrenAsync = _ =>
            {
                lazyLoads++;
                return ValueTask.FromResult<IReadOnlyList<RecordNode>>([new("dialog", "Chimney Rock dialog")]);
            }
        };
        var unrelated = new RecordNode("other", "Other guide") { KnownChildren = [new("ford", "River crossings")] };
        var rows = new RecordTableRows();
        rows.Replace([book, dialogs, unrelated]);
        using var projection = CreateProjection(rows);

        Assert.False(projection.IsExpanded(book));
        projection.SetSearch("CHIMNEY ROCK");
        rows.RevealKnownMatches(projection, "CHIMNEY ROCK");

        Assert.Equal(3, projection.Count);
        Assert.Same(target, projection.RowAt(2).Item);
        Assert.True(projection.IsExpanded(book));
        Assert.True(projection.IsExpanded(chapter));
        Assert.False(projection.IsExpanded(unrelated));
        Assert.Equal(0, lazyLoads);

        Assert.True(projection.Collapse(book));
        projection.SetSearch("0x103a");
        rows.RevealKnownMatches(projection, "0x103a");
        Assert.Same(target, projection.RowAt(2).Item);
        Assert.Equal(0, lazyLoads);
    }

    [Fact]
    public void ReplacingRecordsRevealsNewMatchesAndRetiresTheOldSource()
    {
        var oldPage = new RecordNode("old-page", "Chimney Rock");
        var newPage = new RecordNode("new-page", "Chimney Rock");
        var unused = new RecordNode("unused", "Unused") { KnownChildren = [new("ford", "River crossing")] };
        var rows = new RecordTableRows();
        rows.Replace([new("old-guide", "Guide") { KnownChildren = [oldPage] }, unused]);
        using var projection = CreateProjection(rows);

        rows.RevealKnownMatches(projection, " ");
        Assert.False(projection.IsKnown(oldPage));
        projection.SetSearch("Chimney");
        rows.RevealKnownMatches(projection, "Chimney");
        Assert.Same(oldPage, projection.RowAt(1).Item);

        rows.Replace([new("new-guide", "Guide") { KnownChildren = [newPage] }]);
        rows.RevealKnownMatches(projection, "Chimney");
        Assert.Equal(2, projection.Count);
        Assert.Same(newPage, projection.RowAt(1).Item);
        Assert.False(projection.IsKnown(oldPage));
    }

    private static TableProjection<RecordNode> CreateProjection(RecordTableRows rows) =>
        new([new("name", "Name", TableColumnKind.Text, row => row.DisplayName)], rows,
            new TableOptions { Expansion = TableExpansion.Rows }, searchFields: RecordTableRows.SearchFields);
}
