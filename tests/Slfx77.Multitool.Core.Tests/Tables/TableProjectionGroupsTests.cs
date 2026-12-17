// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>
///     Checks a list in sections, when a table counts as filtered, and which rows the table knows while rows load,
///     collapse and refresh.
/// </summary>
public sealed class TableProjectionGroupsTests
{
    /// <summary>
    ///     Section headers keep the source order under every sort while the entries sort within each section; only the
    ///     headers expand, so Expand all opens every section and loads nothing below it.
    /// </summary>
    [Fact]
    public async Task SectionHeadersKeepTheirOrderAndAloneExpand()
    {
        var nested = new TableTestRow("b-entry", 1).With(new TableTestRow("deep"));
        var zebra = new TableTestRow("zebra").With(new TableTestRow("z2", 2), new TableTestRow("z1", 1));
        var alpha = new TableTestRow("alpha").With(nested, new TableTestRow("a-entry", 5));
        var rows = new TableTestRows(zebra, alpha);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Groups });

        projection.SetSort(new TableSort("name", true));
        Assert.Equal(new[] { "zebra", "alpha" }, TableTestRows.Names(projection));
        Assert.True(projection.RowAt(0).CanExpand);

        await projection.ExpandAllAsync(TestContext.Current.CancellationToken);
        Assert.Equal(new[] { "zebra", "z1", "z2", "alpha", "a-entry", "b-entry" }, TableTestRows.Names(projection));
        Assert.Equal(new[] { 0, 1, 1, 0, 1, 1 }, projection.Rows.Select(row => row.Depth));
        Assert.False(projection.RowAt(projection.IndexOfItem(nested)).CanExpand);
        Assert.False(await projection.ExpandAsync(nested));
        Assert.Equal(0, rows.LoadCount(nested));
        Assert.Equal(2, rows.TotalLoads);

        projection.SetSort(new TableSort("size", false));
        Assert.Equal(new[] { "zebra", "z2", "z1", "alpha", "a-entry", "b-entry" }, TableTestRows.Names(projection));
        projection.SetSort(new TableSort("name", false));
        Assert.Equal(new[] { "zebra", "z2", "z1", "alpha", "b-entry", "a-entry" }, TableTestRows.Names(projection));

        projection.CollapseAll();
        Assert.Equal(new[] { "zebra", "alpha" }, TableTestRows.Names(projection));
    }

    /// <summary>
    ///     A search that matches an entry keeps its section header as context, and a matching header brings its
    ///     entries; a header whose section matches nothing leaves the list.
    /// </summary>
    [Fact]
    public async Task SearchKeepsTheHeaderOfAMatchingEntry()
    {
        var lights = new TableTestRow("lights").With(new TableTestRow("lamp"), new TableTestRow("torch"));
        var props = new TableTestRow("props").With(new TableTestRow("crate"));
        var rows = new TableTestRows(lights, props);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Groups });
        await projection.ExpandAllAsync(TestContext.Current.CancellationToken);

        projection.SetSearch("torch");
        Assert.Equal(new[] { "lights", "torch" }, TableTestRows.Names(projection));
        projection.SetSearch("props");
        Assert.Equal(new[] { "props", "crate" }, TableTestRows.Names(projection));
        projection.SetSearch(string.Empty);
        Assert.Equal(5, projection.Count);
    }

    /// <summary>
    ///     The table is filtered while a search that is not blank, the application's predicate or a type selection that
    ///     leaves a type out narrows its rows, which Select all and the header check-all read.
    /// </summary>
    [Fact]
    public void FilteredWhileASearchPredicateOrTypeSelectionNarrowsTheRows()
    {
        var rows = new TableTestRows(new TableTestRow("rock.dds", 10L, "image"),
            new TableTestRow("wind.wav", null, "audio"));
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows, new TableOptions());
        Assert.False(projection.IsFiltered);

        projection.SetSearch("  ");
        Assert.False(projection.IsFiltered);
        projection.SetSearch("rock");
        Assert.True(projection.IsFiltered);
        projection.SetSearch(string.Empty);

        projection.SetPredicate(row => row.Size is not null);
        Assert.True(projection.IsFiltered);
        projection.SetPredicate(null);
        Assert.False(projection.IsFiltered);

        var types = new BrowserTypeFilterSelection();
        types.ReplaceOptions([new BrowserTypeFilterOption("image", "Type.Image", 1),
            new BrowserTypeFilterOption("audio", "Type.Audio", 1)]);
        projection.SetTypeFilter(types, row => row.Type);
        Assert.False(projection.IsFiltered);
        types.SetSelected("audio", false);
        Assert.True(projection.IsFiltered);
        Assert.Equal(new[] { "rock.dds" }, TableTestRows.Names(projection));
    }

    /// <summary>
    ///     The table knows a root at once and a child once it has loaded, also while a collapse hides it; a refresh that
    ///     drops a row forgets it, and a row from elsewhere is never known.
    /// </summary>
    [Fact]
    public async Task KnownRowsFollowLoadsAndRefreshes()
    {
        var child = new TableTestRow("child");
        var parent = new TableTestRow("parent").With(child);
        var other = new TableTestRow("other");
        var rows = new TableTestRows(parent, other);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows });

        Assert.True(projection.IsKnown(parent));
        Assert.False(projection.IsKnown(child));
        Assert.True(await projection.ExpandAsync(parent));
        Assert.True(projection.Collapse(parent));
        Assert.True(projection.IsKnown(child));
        Assert.Equal(-1, projection.IndexOfItem(child));
        Assert.False(projection.IsKnown(new TableTestRow("stranger")));

        rows.Roots = [other];
        rows.RaiseRowsChanged();
        Assert.False(projection.IsKnown(parent));
        Assert.False(projection.IsKnown(child));
        Assert.True(projection.IsKnown(other));
        Assert.Throws<ArgumentNullException>(() => projection.IsKnown(null!));
    }
}
