// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>Checks the status column: its sort by severity and caption with unknown statuses last, and its text.</summary>
public sealed class TableStatusOrderTests
{
    /// <summary>
    ///     Statuses sort by severity (none, working, success, warning, error), reversed descending, while a row without
    ///     a status and a row whose status has a blank caption and no severity follow every known status in BOTH
    ///     directions, in source order.
    /// </summary>
    [Fact]
    public void StatusesSortBySeverityWithUnknownStatusesLastInBothDirections()
    {
        var rows = new TableTestRows(
            new TableTestRow("failed", new TableStatus("Failed", TableStatusSeverity.Error, "Bad header")),
            new TableTestRow("none"),
            new TableTestRow("done", new TableStatus("Done", TableStatusSeverity.Success)),
            new TableTestRow("waiting", new TableStatus(" ", TableStatusSeverity.None)),
            new TableTestRow("skipped", new TableStatus("Skipped", TableStatusSeverity.Warning)),
            new TableTestRow("queued", new TableStatus("Queued", TableStatusSeverity.None)),
            new TableTestRow("working", new TableStatus("Extracting...", TableStatusSeverity.Working)));
        using var projection = new TableProjection<TableTestRow>(StatusColumns(), rows, new TableOptions());

        projection.SetSort(new TableSort("status", true));
        Assert.Equal(new[] { "queued", "working", "done", "skipped", "failed", "none", "waiting" },
            TableTestRows.Names(projection));

        projection.SetSort(new TableSort("status", false));
        Assert.Equal(new[] { "failed", "skipped", "done", "working", "queued", "none", "waiting" },
            TableTestRows.Names(projection));
    }

    /// <summary>Statuses of one severity order by caption naturally, ignoring case, so "Error 9" comes before "error 10".</summary>
    [Fact]
    public void EqualSeveritiesSortByCaptionNaturally()
    {
        var rows = new TableTestRows(
            new TableTestRow("ten", new TableStatus("error 10", TableStatusSeverity.Error)),
            new TableTestRow("nine", new TableStatus("Error 9", TableStatusSeverity.Error)),
            new TableTestRow("ok", new TableStatus("OK", TableStatusSeverity.Success)));
        using var projection = new TableProjection<TableTestRow>(StatusColumns(), rows, new TableOptions());

        projection.SetSort(new TableSort("status", true));
        Assert.Equal(new[] { "ok", "nine", "ten" }, TableTestRows.Names(projection));
    }

    /// <summary>Captions given as text in a status column sort naturally, with blank captions last in both directions.</summary>
    [Fact]
    public void TextStatusesSortNaturallyWithBlankCaptionsLast()
    {
        var rows = new TableTestRows(new TableTestRow("pending", ""), new TableTestRow("skipped", "SKIPPED"),
            new TableTestRow("error", "ERROR"), new TableTestRow("ok", "OK"));
        using var projection = new TableProjection<TableTestRow>(StatusColumns(), rows, new TableOptions());

        projection.SetSort(new TableSort("status", true));
        Assert.Equal(new[] { "error", "ok", "skipped", "pending" }, TableTestRows.Names(projection));

        projection.SetSort(new TableSort("status", false));
        Assert.Equal(new[] { "skipped", "ok", "error", "pending" }, TableTestRows.Names(projection));
    }

    /// <summary>A status column reads a status's caption as its text, which Copy copies, and nothing for no status.</summary>
    [Fact]
    public void StatusTextIsTheCaption()
    {
        var column = StatusColumns()[1];

        Assert.Equal("Failed",
            column.GetText(new TableTestRow("failed", new TableStatus("Failed", TableStatusSeverity.Error, "Bad"))));
        Assert.Equal(string.Empty, column.GetText(new TableTestRow("none")));
        Assert.True(column.CanSort);
    }

    /// <summary>A name column and a status column whose value is the test row's size field.</summary>
    /// <returns>The columns in display order.</returns>
    private static TableColumn<TableTestRow>[] StatusColumns() =>
    [
        new TableColumn<TableTestRow>("name", "Table.Name", TableColumnKind.Text, row => row.Name),
        new TableColumn<TableTestRow>("status", "Table.Status", TableColumnKind.Status, row => row.Size)
    ];
}
