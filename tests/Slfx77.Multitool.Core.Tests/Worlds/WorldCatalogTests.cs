// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>Checks world catalog navigation and every admission rule: identities, parents, cycles, depth and generations.</summary>
public sealed class WorldCatalogTests
{
    private const long Generation = 5;
    private static readonly string[] RootGroupOrder = ["worldspaces", "interiors"];
    private static readonly string[] InteriorSubgroups = ["interiors.a"];
    private static readonly string[] WorldspaceEntries = ["wrld:1"];
    private static readonly string[] WorldChildren = ["cell:2", "cell:1"];
    private static readonly string[] InteriorGroupPath = ["interiors", "interiors.a"];

    /// <summary>
    ///     Groups and entries are linked by identity in any declaration order; navigation keeps catalog order and lists
    ///     nested entries only under their parent.
    /// </summary>
    [Fact]
    public void CatalogBuildsGroupsChildrenAndPaths()
    {
        var catalog = new WorldCatalog(Generation,
            [
                new WorldCatalogGroup("interiors.a", "A", "interiors"),
                new WorldCatalogGroup("worldspaces", "Worldspaces", labelResourceKey: "World.Worldspaces"),
                new WorldCatalogGroup("interiors", "Interiors")
            ],
            [
                Entry("cell:2", "worldspaces", "wrld:1"),
                Entry("wrld:1", "worldspaces", kind: WorldEntryKind.Exterior,
                    capabilities: WorldCapabilities.Map2D | WorldCapabilities.Scene3D),
                Entry("cell:1", "worldspaces", "wrld:1"),
                Entry("interior:1", "interiors.a", kind: WorldEntryKind.Interior, capabilities: WorldCapabilities.None)
            ]);

        Assert.Equal(Generation, catalog.SourceGeneration);
        Assert.Equal(RootGroupOrder, catalog.RootGroups.Select(static group => group.Id));
        Assert.Equal(InteriorSubgroups, catalog.GetSubgroups("interiors").Select(static group => group.Id));
        Assert.Empty(catalog.GetSubgroups("worldspaces"));
        Assert.Equal(WorldspaceEntries, catalog.GetEntries("worldspaces").Select(static entry => entry.Id));
        Assert.Empty(catalog.GetEntries("interiors"));
        Assert.Equal(WorldChildren, catalog.GetChildren("wrld:1").Select(static entry => entry.Id));
        Assert.Equal(InteriorGroupPath, catalog.GetGroupPath("interior:1").Select(static group => group.Id));
        Assert.True(catalog.TryGetEntry("wrld:1", out var world));
        Assert.True(world.HasMap2D && world.HasScene3D);
        Assert.True(catalog.TryGetEntry("interior:1", out var interior));
        Assert.False(interior.HasMap2D || interior.HasScene3D);
        Assert.True(catalog.TryGetGroup("worldspaces", out var group));
        Assert.Equal("World.Worldspaces", group.LabelResourceKey);
        Assert.False(catalog.TryGetEntry("WRLD:1", out var missing));
        Assert.Null(missing);
        Assert.Throws<ArgumentException>(() => catalog.GetChildren("missing"));
        Assert.Throws<ArgumentException>(() => catalog.GetEntries("missing"));
    }

    /// <summary>Group and entry identities must be unique.</summary>
    [Fact]
    public void CatalogRejectsRepeatedIdentities()
    {
        var group = new WorldCatalogGroup("g", "G");
        Assert.Throws<ArgumentException>(() =>
            new WorldCatalog(Generation, [group, new WorldCatalogGroup("g", "H")], []));
        Assert.Throws<ArgumentException>(() =>
            new WorldCatalog(Generation, [group], [Entry("e", "g"), Entry("e", "g")]));
        Assert.Throws<ArgumentException>(() => new WorldCatalog(Generation, [group, null!], []));
    }

    /// <summary>Parents and groups must resolve, and a child entry must share its parent's group.</summary>
    /// <remarks>Control: the same entries pass once the child moves into its parent's group.</remarks>
    [Fact]
    public void CatalogRejectsUnresolvedParentsAndForeignGroups()
    {
        WorldCatalogGroup[] groups = [new("g", "G"), new("h", "H")];
        Assert.Throws<ArgumentException>(() => new WorldCatalog(Generation, groups, [Entry("e", "missing")]));
        Assert.Throws<ArgumentException>(() => new WorldCatalog(Generation, groups, [Entry("e", "g", "missing")]));
        Assert.Throws<ArgumentException>(() =>
            new WorldCatalog(Generation, [new WorldCatalogGroup("g", "G", "missing")], []));
        Assert.Throws<ArgumentException>(() =>
            new WorldCatalog(Generation, groups, [Entry("dungeon", "g"), Entry("level1", "h", "dungeon")]));
        var catalog = new WorldCatalog(Generation, groups, [Entry("dungeon", "g"), Entry("level1", "g", "dungeon")]);
        Assert.Single(catalog.GetChildren("dungeon"));
    }

    /// <summary>Cycles are rejected for groups and entries; nesting is admitted up to the depth limit and refused past it.</summary>
    /// <remarks>Control: a 32-deep chain passes, so the walk is not rejecting legitimate depth.</remarks>
    [Fact]
    public void CatalogRejectsCyclesButAdmitsChainsUpToTheDepthLimit()
    {
        WorldCatalogGroup[] groups = [new("g", "G")];
        Assert.Throws<ArgumentException>(() =>
            new WorldCatalog(Generation, groups, [Entry("a", "g", "b"), Entry("b", "g", "a")]));
        Assert.Throws<ArgumentException>(() => new WorldCatalog(Generation,
            [new WorldCatalogGroup("g1", "1", "g2"), new WorldCatalogGroup("g2", "2", "g1")], []));
        Assert.Throws<ArgumentException>(() => Entry("a", "g", "a"));
        Assert.Throws<ArgumentException>(() => new WorldCatalogGroup("g", "G", "g"));

        var chain = Chain(WorldLimits.MaximumDepth);
        var catalog = new WorldCatalog(Generation, groups, chain);
        Assert.Equal(WorldLimits.MaximumDepth - 1, Depth(catalog, "e0"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldCatalog(Generation, groups, Chain(WorldLimits.MaximumDepth + 1)));
    }

    /// <summary>Every entry must carry the catalog's generation, and collection limits are enforced.</summary>
    [Fact]
    public void CatalogRejectsStaleGenerationsAndOversizedCollections()
    {
        WorldCatalogGroup[] groups = [new("g", "G")];
        var stale = new WorldEntry("e", "E", WorldEntryKind.Level, "g", WorldCapabilities.Map2D, Generation - 1);
        Assert.Throws<ArgumentException>(() => new WorldCatalog(Generation, groups, [stale]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorldCatalog(-1, groups, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorldCatalog(Generation,
            Enumerable.Range(0, WorldLimits.MaximumGroups + 1).Select(static index =>
                new WorldCatalogGroup("g" + index, "G")).ToArray(), []));
    }

    /// <summary>Entry fields are validated when set.</summary>
    [Fact]
    public void EntryValidatesItsFields()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldEntry("e", "E", (WorldEntryKind)99, "g", WorldCapabilities.None, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldEntry("e", "E", WorldEntryKind.Zone, "g", (WorldCapabilities)4, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldEntry("e", "E", WorldEntryKind.Zone, "g", WorldCapabilities.None, -1));
        Assert.Throws<ArgumentException>(() =>
            new WorldEntry(" ", "E", WorldEntryKind.Zone, "g", WorldCapabilities.None, 0));
        var entry = new WorldEntry("cell:3", "Goodsprings", WorldEntryKind.Exterior, "g", WorldCapabilities.Map2D, 0)
        {
            Detail = "GoodspringsExterior", GridCell = new MapGridCell(-19, 2), ContentCount = 37,
            DefaultFrame = new MapRectangle(-77824, -12288, 4096, 4096),
            Coordinates = new MapCoordinateSpace("wrld:1", null, "units")
        };
        Assert.Equal("GoodspringsExterior", entry.Detail);
        Assert.Equal(new MapGridCell(-19, 2), entry.GridCell);
        Assert.Equal(37, entry.ContentCount);
        Assert.Null(entry.UnavailableReason);
        Assert.Equal("no map linked",
            new WorldEntry("e", "E", WorldEntryKind.Zone, "g", WorldCapabilities.None, 0)
                { UnavailableReason = "no map linked" }.UnavailableReason);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldEntry("e", "E", WorldEntryKind.Zone, "g", WorldCapabilities.None, 0)
            {
                UnavailableReason = new string('x', MapLimits.MaximumTextLength + 1)
            });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldEntry("e", "E", WorldEntryKind.Zone, "g", WorldCapabilities.None, 0) { ContentCount = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldEntry("e", "E", WorldEntryKind.Zone, "g", WorldCapabilities.None, 0)
            {
                DefaultFrame = default(MapRectangle)
            });
    }

    /// <summary>Creates an entry of the test generation.</summary>
    /// <param name="id">The identity.</param>
    /// <param name="groupId">The group.</param>
    /// <param name="parentId">The optional parent entry.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="capabilities">The capabilities.</param>
    /// <returns>An entry.</returns>
    private static WorldEntry Entry(string id, string groupId, string? parentId = null,
        WorldEntryKind kind = WorldEntryKind.Level, WorldCapabilities capabilities = WorldCapabilities.Map2D)
    {
        return new WorldEntry(id, id, kind, groupId, capabilities, Generation) { ParentId = parentId };
    }

    /// <summary>Creates a chain of nested entries, each the parent of the next.</summary>
    /// <param name="length">The number of entries.</param>
    /// <returns>Entries e0 (deepest) to e(length - 1) (root).</returns>
    private static WorldEntry[] Chain(int length)
    {
        return Enumerable.Range(0, length)
            .Select(index => Entry("e" + index, "g", index == length - 1 ? null : "e" + (index + 1)))
            .ToArray();
    }

    /// <summary>Counts the ancestors of an entry by searching each level's children.</summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="id">The entry identity.</param>
    /// <returns>The number of ancestors.</returns>
    private static int Depth(WorldCatalog catalog, string id)
    {
        var depth = 0;
        Assert.True(catalog.TryGetEntry(id, out var entry));
        while (entry.ParentId is { } parent)
        {
            Assert.Contains(entry, catalog.GetChildren(parent));
            Assert.True(catalog.TryGetEntry(parent, out entry));
            depth++;
        }

        return depth;
    }
}
