// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>
///     Checks the search order: rows whose own name matches (exact, prefix, every term) before rows that match only
///     through their detail, catalog order inside each rank, for groups, entries, child entries and the flat list.
/// </summary>
/// <remarks>
///     The fixture copies the shape of Arena's world catalog (November 24): a map-file group whose RANDOM1 entry matches
///     through its detail, and two provinces whose cities show only for wilderness dungeons that match through their
///     detail ("... of grid chunk ... RANDOM1.MIF chunks"), beside random dungeons named by their place among fourteen.
/// </remarks>
public sealed class WorldCatalogSearchOrderTests
{
    private const long Generation = 5;
    private const string Query = "Random dungeon 1 of 14";

    private static readonly string[] RootsBlank = ["maps", "world"];
    private static readonly string[] RootsRanked = ["world", "maps"];
    private static readonly string[] ProvincesBlank = ["world.p1", "world.p2"];
    private static readonly string[] ProvincesRanked = ["world.p2", "world.p1"];
    private static readonly string[] FirstProvinceBlank = ["city", "rd10", "rd1-levels"];
    private static readonly string[] FirstProvinceRanked = ["rd1-levels", "rd10", "city"];
    private static readonly string[] SecondProvinceRanked = ["rd1", "city2"];
    private static readonly string[] CityChildren = ["wild"];

    private static readonly string[] FlatRanked =
        ["rd1", "rd1-levels", "rd10", "random1", "city", "wild", "wild.d1", "city2", "wild2", "wild2.d1"];

    private static readonly string[] FlatBlank =
    [
        "random1", "city", "wild", "wild.d1", "rd10", "rd1-levels", "rd1-levels.l0", "city2", "wild2", "wild2.d1",
        "rd1"
    ];

    private static readonly string[] KeepFirst = ["keep", "tower", "notes"];
    private static readonly string[] KeepBlank = ["notes", "keep", "tower"];
    private static readonly string[] KeepLevel = ["keep.l2"];

    /// <summary>
    ///     A label ranks exact, then prefix, then every term in it, against the query's terms joined by single spaces,
    ///     ignoring case as the filter does; a match that needs its detail ranks last.
    /// </summary>
    /// <param name="label">The entry's label.</param>
    /// <param name="detail">The entry's detail.</param>
    /// <param name="query">The typed query.</param>
    /// <param name="expected">The rank's name.</param>
    [Theory]
    [InlineData("Random dungeon 1 of 14, 2 levels", null, "Random dungeon 1 of 14, 2 levels",
        nameof(WorldCatalogMatchRank.ExactName))]
    [InlineData("Random dungeon 1 of 14, 2 levels", null, "  random   DUNGEON 1 of 14,\t2 levels ",
        nameof(WorldCatalogMatchRank.ExactName))]
    [InlineData("Random dungeon 1 of 14", null, "Random dungeon 1 of 14", nameof(WorldCatalogMatchRank.ExactName))]
    [InlineData("Random dungeon 1 of 14, 2 levels", null, "Random dungeon 1 of 14",
        nameof(WorldCatalogMatchRank.NamePrefix))]
    [InlineData("ÉLAN Spire", null, "élan", nameof(WorldCatalogMatchRank.NamePrefix))]
    [InlineData("Random dungeon 1 of 14, 2 levels", null, "1 of 14", nameof(WorldCatalogMatchRank.NameContains))]
    [InlineData("Random dungeon 10 of 14", null, "Random dungeon 1 of 14",
        nameof(WorldCatalogMatchRank.NameContains))]
    [InlineData("Random dungeon 1 of 14, 2 levels", null, "levels dungeon",
        nameof(WorldCatalogMatchRank.NameContains))]
    [InlineData("Wilderness dungeon (chunk 30, 14), 2 levels",
        "door at voxel (1, 2) of grid chunk (30, 14); seed 0x0000BEEF, 2 level(s) from RANDOM1.MIF chunks",
        "Random dungeon 1 of 14", nameof(WorldCatalogMatchRank.Detail))]
    [InlineData("RANDOM1", "RANDOM1.MIF, the random dungeon chunks, 14 of them", "Random dungeon 1 of 14",
        nameof(WorldCatalogMatchRank.Detail))]
    public void LabelsRankExactThenPrefixThenEveryTermThenDetail(string label, string? detail, string query,
        string expected)
    {
        var entry = new WorldEntry("e", label, WorldEntryKind.Interior, "g", WorldCapabilities.Map2D, 0)
        {
            Detail = detail
        };
        var terms = WorldCatalogFilter.ParseTerms(query);
        Assert.True(WorldCatalogFilter.IsMatch(entry, terms));

        var rank = WorldCatalogSearchOrder.Rank(entry, terms, WorldCatalogSearchOrder.Phrase(terms));

        Assert.Equal(expected, rank.ToString());
    }

    /// <summary>
    ///     Searching "Random dungeon 1 of 14" lists, at every level of the tree, the group or entry holding the best name
    ///     match first: the world map before the map files, the province with the exact name before the one with only a
    ///     prefix, and in a province the prefix, then the name holding every term, then the city shown only for its
    ///     wilderness dungeon's detail.
    /// </summary>
    /// <remarks>
    ///     Control: a blank query keeps catalog order everywhere, the order the search used to keep, which put the
    ///     cities first.
    /// </remarks>
    [Fact]
    public void NameMatchesListBeforeDetailMatchesAtEveryLevel()
    {
        var catalog = ArenaLikeCatalog();
        var filter = new WorldCatalogFilter(catalog, Query);
        Assert.Equal(6, filter.MatchCount);
        Assert.Equal(RootsRanked, filter.GetVisibleSubgroups(null).Select(static group => group.Id));
        Assert.Equal(ProvincesRanked, filter.GetVisibleSubgroups("world").Select(static group => group.Id));
        Assert.Equal(FirstProvinceRanked, filter.GetVisibleEntries("world.p1").Select(static entry => entry.Id));
        Assert.Equal(SecondProvinceRanked, filter.GetVisibleEntries("world.p2").Select(static entry => entry.Id));
        Assert.Equal(CityChildren, filter.GetVisibleChildren("city").Select(static entry => entry.Id));
        Assert.Empty(filter.GetVisibleChildren("rd1-levels"));

        var blank = new WorldCatalogFilter(catalog, null);
        Assert.Equal(RootsBlank, blank.GetVisibleSubgroups(null).Select(static group => group.Id));
        Assert.Equal(ProvincesBlank, blank.GetVisibleSubgroups("world").Select(static group => group.Id));
        Assert.Equal(FirstProvinceBlank, blank.GetVisibleEntries("world.p1").Select(static entry => entry.Id));
    }

    /// <summary>
    ///     The flat list (the thumbnail gallery's) takes the same order: the exact name, the prefix, every term, then
    ///     the detail matches and the parents shown for them, in catalog order; the hidden level stays out.
    /// </summary>
    /// <remarks>Control: a blank query lists every entry in catalog order.</remarks>
    [Fact]
    public void FlatListTakesTheSameOrder()
    {
        var catalog = ArenaLikeCatalog();
        Assert.Equal(FlatRanked, new WorldCatalogFilter(catalog, Query).GetAllVisibleEntries()
            .Select(static entry => entry.Id));
        Assert.Equal(FlatBlank, new WorldCatalogFilter(catalog, " ").GetAllVisibleEntries()
            .Select(static entry => entry.Id));
    }

    /// <summary>
    ///     A parent entry shown only for a child named exactly as the query lists before a sibling that matches by
    ///     name containment and before one that matches through its detail, though both come first in the catalog.
    /// </summary>
    /// <remarks>Control: the blank query's catalog order, and the child list holds the exact match alone.</remarks>
    [Fact]
    public void AParentTakesTheBestRankBelowIt()
    {
        var catalog = new WorldCatalog(Generation, [new WorldCatalogGroup("g", "Dungeons")],
        [
            Entry("notes", "Notes", "g", "level 2 plans"),
            Entry("keep", "Privateer's Hold", "g", "DUNGEON_01"),
            Entry("keep.l1", "Level 1", "g", null, "keep"),
            Entry("keep.l2", "Level 2", "g", null, "keep"),
            Entry("tower", "Tower level 2 stair", "g", null)
        ]);

        var filter = new WorldCatalogFilter(catalog, "level 2");

        Assert.False(filter.Matches(Entry(catalog, "keep")));
        Assert.Equal(KeepFirst, filter.GetVisibleEntries("g").Select(static entry => entry.Id));
        Assert.Equal(KeepLevel, filter.GetVisibleChildren("keep").Select(static entry => entry.Id));
        Assert.Equal(KeepBlank, new WorldCatalogFilter(catalog, "").GetVisibleEntries("g")
            .Select(static entry => entry.Id));
    }

    /// <summary>
    ///     Builds the Arena-like fixture: map files, then a world map of two provinces. Province 1: a city whose
    ///     wilderness dungeon matches through its detail, "Random dungeon 10 of 14" (every term) and "Random dungeon 1
    ///     of 14, 2 levels" (prefix) with a level that does not match. Province 2: a second such city, then "Random
    ///     dungeon 1 of 14" (exact).
    /// </summary>
    /// <returns>A new catalog.</returns>
    private static WorldCatalog ArenaLikeCatalog()
    {
        const string wildDetail =
            "door at voxel (1, 2) of grid chunk (30, 14); seed 0x0000BEEF, 2 level(s) from RANDOM1.MIF chunks";
        return new WorldCatalog(Generation,
            [
                new WorldCatalogGroup("maps", "Map files"), new WorldCatalogGroup("world", "World map"),
                new WorldCatalogGroup("world.p1", "Province 1", "world"),
                new WorldCatalogGroup("world.p2", "Province 2", "world")
            ],
            [
                Entry("random1", "RANDOM1", "maps", "RANDOM1.MIF, the random dungeon chunks, 14 of them"),
                Entry("city", "Rihad", "world.p1", "City-state"),
                Entry("wild", "Rihad wilderness", "world.p1", "the 2 x 2 chunk window", "city"),
                Entry("wild.d1", "Wilderness dungeon (chunk 30, 14), 2 levels", "world.p1", wildDetail, "wild"),
                Entry("rd10", "Random dungeon 10 of 14", "world.p1", "Random dungeon, seed 0x00C0FFEE"),
                Entry("rd1-levels", "Random dungeon 1 of 14, 2 levels", "world.p1", "Random dungeon, seed 0x0BADF00D"),
                Entry("rd1-levels.l0", "Level 0", "world.p1", "Random dungeon 3:34 L00, RD1.INF", "rd1-levels"),
                Entry("city2", "Sentinel", "world.p2", "City-state"),
                Entry("wild2", "Sentinel wilderness", "world.p2", "the 2 x 2 chunk window", "city2"),
                Entry("wild2.d1", "Wilderness dungeon (chunk 30, 14)", "world.p2", wildDetail, "wild2"),
                Entry("rd1", "Random dungeon 1 of 14", "world.p2", "Random dungeon, seed 0x00FACADE")
            ]);
    }

    /// <summary>Creates an entry offering a map.</summary>
    /// <param name="id">The identity.</param>
    /// <param name="label">The label.</param>
    /// <param name="groupId">The group.</param>
    /// <param name="detail">The detail, or null.</param>
    /// <param name="parentId">The parent entry, or null.</param>
    /// <returns>The entry.</returns>
    private static WorldEntry Entry(string id, string label, string groupId, string? detail, string? parentId = null)
    {
        return new WorldEntry(id, label, WorldEntryKind.Interior, groupId, WorldCapabilities.Map2D, Generation)
        {
            Detail = detail, ParentId = parentId
        };
    }

    /// <summary>Finds an entry the fixture is known to contain.</summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="id">The entry identity.</param>
    /// <returns>The entry.</returns>
    private static WorldEntry Entry(WorldCatalog catalog, string id)
    {
        Assert.True(catalog.TryGetEntry(id, out var entry));
        return entry;
    }
}
