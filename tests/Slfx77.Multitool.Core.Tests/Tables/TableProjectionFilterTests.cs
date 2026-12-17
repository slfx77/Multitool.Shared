// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>Checks that search, type and predicate filters keep the ancestors of matching rows as their context.</summary>
public sealed class TableProjectionFilterTests
{
    /// <summary>A search match deep in the tree keeps its ancestors; a matching parent brings its children.</summary>
    [Fact]
    public async Task SearchKeepsAncestorsOfMatches()
    {
        var (rows, textures, sounds) = CreateTree();
        using var projection = await ExpandedAsync(rows, textures, sounds);

        projection.SetSearch("GRASS");
        Assert.Equal(new[] { "textures", "grass.dds" }, TableTestRows.Names(projection));

        projection.SetSearch("sounds");
        Assert.Equal(new[] { "sounds", "wind.wav" }, TableTestRows.Names(projection));

        projection.SetSearch("grass");
        Assert.True(projection.Collapse(textures));
        Assert.Equal(new[] { "textures" }, TableTestRows.Names(projection));

        projection.SetSearch(" ");
        Assert.Equal(new[] { "textures", "sounds", "wind.wav" }, TableTestRows.Names(projection));
    }

    /// <summary>An application predicate keeps the ancestors of eligible rows even when it excludes the ancestors.</summary>
    [Fact]
    public async Task PredicateKeepsAncestorsOfEligibleRows()
    {
        var (rows, textures, sounds) = CreateTree();
        using var projection = await ExpandedAsync(rows, textures, sounds);

        projection.SetPredicate(row => row.Type == "audio");
        Assert.Equal(new[] { "sounds", "wind.wav" }, TableTestRows.Names(projection));

        projection.SetPredicate(null);
        Assert.Equal(new[] { "textures", "rock.dds", "grass.dds", "sounds", "wind.wav" },
            TableTestRows.Names(projection));
    }

    /// <summary>
    ///     The type filter hides rows of unchosen types and follows the selection. As in BMT's asset tree, a folder stays
    ///     only while a loaded row below it has a chosen type; a folder whose contents have not loaded stays.
    /// </summary>
    [Fact]
    public async Task TypeFilterFollowsTheSelectionAndHidesEmptiedFolders()
    {
        var (rows, textures, sounds) = CreateTree();
        using var projection = await ExpandedAsync(rows, textures, sounds);
        var types = new BrowserTypeFilterSelection();
        types.ReplaceOptions([new BrowserTypeFilterOption("image", "Type.Image", 2),
            new BrowserTypeFilterOption("audio", "Type.Audio", 1)]);
        projection.SetTypeFilter(types, row => row.Type);
        Assert.Equal(5, projection.Count);

        types.SetSelected("image", false);
        Assert.Equal(new[] { "sounds", "wind.wav" }, TableTestRows.Names(projection));

        rows.Roots = [textures, sounds, new TableTestRow("models") { Expandable = true }];
        rows.RaiseRowsChanged();
        Assert.Equal(new[] { "sounds", "wind.wav", "models" }, TableTestRows.Names(projection));

        projection.SetSearch("rock");
        types.SetSelected("image", true);
        Assert.Equal(new[] { "textures", "rock.dds" }, TableTestRows.Names(projection));

        projection.SetTypeFilter(null, null);
        projection.SetSearch(string.Empty);
        types.SetSelected("image", false);
        Assert.Equal(6, projection.Count);
    }

    /// <summary>Builds two folders: textures with two images, and sounds with one sound.</summary>
    /// <returns>The rows adapter and both folders.</returns>
    private static (TableTestRows Rows, TableTestRow Textures, TableTestRow Sounds) CreateTree()
    {
        var textures = new TableTestRow("textures").With(new TableTestRow("rock.dds", 10L, "image"),
            new TableTestRow("grass.dds", 20L, "image"));
        var sounds = new TableTestRow("sounds").With(new TableTestRow("wind.wav", 30L, "audio"));
        return (new TableTestRows(textures, sounds), textures, sounds);
    }

    /// <summary>Creates a tree projection with both folders expanded.</summary>
    /// <param name="rows">The rows adapter.</param>
    /// <param name="folders">The folders to expand.</param>
    /// <returns>The projection, which the caller disposes.</returns>
    private static async Task<TableProjection<TableTestRow>> ExpandedAsync(TableTestRows rows,
        params TableTestRow[] folders)
    {
        var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows });
        foreach (var folder in folders)
        {
            Assert.True(await projection.ExpandAsync(folder));
        }

        Assert.Equal(new[] { "textures", "rock.dds", "grass.dds", "sounds", "wind.wav" },
            TableTestRows.Names(projection));
        return projection;
    }
}
