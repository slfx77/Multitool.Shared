// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>Checks lazy expansion, Expand all, Collapse all, and refreshes that keep expansion.</summary>
public sealed class TableProjectionExpansionTests
{
    /// <summary>
    ///     A row's children are asked for only on first expansion, once, however often it is expanded while loading or
    ///     collapsed and expanded again; the row reports loading meanwhile.
    /// </summary>
    [Fact]
    public async Task LazyExpansionLoadsChildrenOnce()
    {
        var bank = new TableTestRow("bank") { Expandable = true }.With(new TableTestRow("one"), new TableTestRow("two"));
        var rows = new TableTestRows(bank, new TableTestRow("other"));
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows });
        Assert.Equal(0, rows.TotalLoads);
        Assert.Equal(2, projection.KnownRowCount);
        Assert.True(projection.RowAt(0).CanExpand);

        var gate = new TaskCompletionSource();
        rows.Gate = gate;
        var first = projection.ExpandAsync(bank);
        var second = projection.ExpandAsync(bank);
        Assert.Equal(1, rows.LoadCount(bank));
        Assert.True(projection.RowAt(0).IsExpanded);
        Assert.True(projection.RowAt(0).IsLoading);
        Assert.Equal(new[] { "bank", "other" }, TableTestRows.Names(projection));

        gate.SetResult();
        Assert.True(await first);
        Assert.True(await second);
        Assert.Equal(new[] { "bank", "one", "two", "other" }, TableTestRows.Names(projection));
        Assert.False(projection.RowAt(0).IsLoading);

        Assert.True(projection.Collapse(bank));
        Assert.Equal(new[] { "bank", "other" }, TableTestRows.Names(projection));
        Assert.True(await projection.ExpandAsync(bank));
        Assert.Equal(new[] { "bank", "one", "two", "other" }, TableTestRows.Names(projection));
        Assert.Equal(1, rows.LoadCount(bank));
        Assert.Equal(1, rows.TotalLoads);
    }

    /// <summary>
    ///     Expand all opens every depth and loads each row once; a row that loads no children loses its expander.
    ///     Collapse all keeps what loaded, so a second Expand all loads nothing.
    /// </summary>
    [Fact]
    public async Task ExpandAllAndCollapseAllCoverEveryDepth()
    {
        var a1 = new TableTestRow("a1").With(new TableTestRow("a11"));
        var a = new TableTestRow("a").With(a1, new TableTestRow("a2"));
        var empty = new TableTestRow("empty") { Expandable = true };
        var rows = new TableTestRows(a, new TableTestRow("b"), empty);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows });

        await projection.ExpandAllAsync(TestContext.Current.CancellationToken);
        Assert.Equal(new[] { "a", "a1", "a11", "a2", "b", "empty" }, TableTestRows.Names(projection));
        Assert.Equal(new[] { 0, 1, 2, 1, 0, 0 }, projection.Rows.Select(row => row.Depth));
        Assert.Equal(3, rows.TotalLoads);
        Assert.Equal(1, rows.LoadCount(a1));
        Assert.False(projection.RowAt(projection.IndexOfItem(empty)).CanExpand);

        projection.CollapseAll();
        Assert.Equal(new[] { "a", "b", "empty" }, TableTestRows.Names(projection));
        Assert.False(projection.IsExpanded(a));

        await projection.ExpandAllAsync(TestContext.Current.CancellationToken);
        Assert.Equal(6, projection.Count);
        Assert.Equal(3, rows.TotalLoads);
    }

    /// <summary>
    ///     Expand all opens a row only when its turn comes: while the first row loads it shows expanded and loading and
    ///     the next row still shows collapsed, and a cancelled Expand all leaves the rows it did not reach collapsed.
    /// </summary>
    [Fact]
    public async Task CancelledExpandAllLeavesUnreachedRowsCollapsed()
    {
        var first = new TableTestRow("first").With(new TableTestRow("first-child"));
        var second = new TableTestRow("second").With(new TableTestRow("second-child"));
        var rows = new TableTestRows(first, second);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows });
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var gate = new TaskCompletionSource();
        rows.Gate = gate;

        var expanding = projection.ExpandAllAsync(cancellation.Token);
        Assert.True(projection.RowAt(0).IsExpanded);
        Assert.True(projection.RowAt(0).IsLoading);
        Assert.False(projection.RowAt(1).IsExpanded);
        Assert.False(projection.IsExpanded(second));

        cancellation.Cancel();
        gate.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => expanding);
        Assert.Equal(new[] { "first", "first-child", "second" }, TableTestRows.Names(projection));
        Assert.False(projection.IsExpanded(second));
        Assert.Equal(0, rows.LoadCount(second));
    }

    /// <summary>
    ///     RowsChanged re-reads the roots and reloads the children of expanded rows, so expansion survives at every
    ///     depth and a new root appears in place.
    /// </summary>
    [Fact]
    public async Task RowsChangedRefreshKeepsExpansion()
    {
        var a1 = new TableTestRow("a1").With(new TableTestRow("a11"));
        var a = new TableTestRow("a").With(a1, new TableTestRow("a2"));
        var b = new TableTestRow("b").With(new TableTestRow("b1"));
        var rows = new TableTestRows(a, b);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows });
        Assert.True(await projection.ExpandAsync(a));
        Assert.True(await projection.ExpandAsync(a1));
        Assert.Equal(new[] { "a", "a1", "a11", "a2", "b" }, TableTestRows.Names(projection));
        var shownA = projection.RowAt(0);

        rows.Roots = [new TableTestRow("c"), a, b];
        rows.RaiseRowsChanged();
        Assert.Equal(new[] { "c", "a", "a1", "a11", "a2", "b" }, TableTestRows.Names(projection));
        Assert.True(projection.IsExpanded(a));
        Assert.True(projection.IsExpanded(a1));
        Assert.False(projection.IsExpanded(b));
        Assert.Same(shownA, projection.RowAt(1));
        Assert.Equal(2, rows.LoadCount(a));
        Assert.Equal(2, rows.LoadCount(a1));
        Assert.Equal(0, rows.LoadCount(b));
    }

    /// <summary>A failed load collapses its row and is reported; the next expansion asks again.</summary>
    [Fact]
    public async Task FailedLoadCollapsesAndIsReported()
    {
        var bank = new TableTestRow("bank") { Expandable = true }.With(new TableTestRow("one"));
        var rows = new TableTestRows(bank);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows });
        var failures = new List<TableLoadFailedEventArgs<TableTestRow>>();
        projection.LoadFailed += (_, args) => failures.Add(args);

        var gate = new TaskCompletionSource();
        rows.Gate = gate;
        var expanding = projection.ExpandAsync(bank);
        gate.SetException(new InvalidOperationException("unreadable bank"));
        Assert.False(await expanding);
        var failure = Assert.Single(failures);
        Assert.Same(bank, failure.Row);
        Assert.Equal("unreadable bank", failure.Error.Message);
        Assert.False(projection.IsExpanded(bank));

        rows.Gate = null;
        Assert.True(await projection.ExpandAsync(bank));
        Assert.Equal(2, rows.LoadCount(bank));
        Assert.Equal(new[] { "bank", "one" }, TableTestRows.Names(projection));
    }
}
