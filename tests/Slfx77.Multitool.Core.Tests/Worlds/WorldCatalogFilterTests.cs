// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>Checks catalog search: terms over label and detail, ancestors kept, catalog order, labels and identity.</summary>
public sealed class WorldCatalogFilterTests
{
    private const long Generation = 9;

    private static readonly string[] AllEntries =
        ["town", "plain", "keep", "keep-l1", "keep-l2", "crypt", "nowhere", "spire"];

    private static readonly string[] RootGroups = ["worlds", "dungeons"];
    private static readonly string[] KeepOnly = ["keep"];
    private static readonly string[] SecondLevel = ["keep-l2"];
    private static readonly string[] DeepGroup = ["dungeons.deep"];
    private static readonly string[] DungeonsOnly = ["dungeons"];
    private static readonly string[] Terms = ["a", "b", "c"];

    /// <summary>A blank query shows every entry and every group that holds one, in catalog order.</summary>
    /// <remarks>Control: the group without entries stays hidden even for a blank query.</remarks>
    [Fact]
    public void BlankQueryShowsEveryEntryAndEveryOccupiedGroup()
    {
        var catalog = Catalog();
        var filter = new WorldCatalogFilter(catalog, " \t ");
        Assert.False(filter.IsActive);
        Assert.Empty(filter.Terms);
        Assert.Equal(catalog.Entries.Count, filter.MatchCount);
        Assert.Equal(AllEntries, catalog.Entries.Where(filter.IsVisible).Select(static entry => entry.Id));
        Assert.Equal(RootGroups, filter.GetVisibleSubgroups(null).Select(static group => group.Id));
        Assert.True(catalog.TryGetGroup("empty", out var empty));
        Assert.False(filter.IsVisible(empty));
    }

    /// <summary>
    ///     Every term must occur in the label or the detail; a match keeps its parent entry and group visible, while its
    ///     sibling and unrelated groups are hidden.
    /// </summary>
    /// <remarks>Control: "level 3" matches neither level, so the dungeon group disappears as well.</remarks>
    [Fact]
    public void TermsMatchTogetherAndKeepAncestorsVisible()
    {
        var catalog = Catalog();
        var filter = new WorldCatalogFilter(catalog, "level 2");
        Assert.True(filter.IsActive);
        Assert.Equal(1, filter.MatchCount);
        var keep = Entry(catalog, "keep");
        Assert.False(filter.Matches(keep));
        Assert.True(filter.IsVisible(keep));
        Assert.False(filter.IsVisible(Entry(catalog, "keep-l1")));
        Assert.True(filter.Matches(Entry(catalog, "keep-l2")));
        Assert.Equal(KeepOnly, filter.GetVisibleEntries("dungeons").Select(static entry => entry.Id));
        Assert.Equal(SecondLevel, filter.GetVisibleChildren("keep").Select(static entry => entry.Id));
        Assert.Equal(DungeonsOnly, filter.GetVisibleSubgroups(null).Select(static group => group.Id));
        Assert.Empty(filter.GetVisibleSubgroups("dungeons"));

        var none = new WorldCatalogFilter(catalog, "level 3");
        Assert.Equal(0, none.MatchCount);
        Assert.Empty(none.GetVisibleSubgroups(null));
        Assert.False(none.IsVisible(keep));
    }

    /// <summary>Terms may match the label and the detail separately, ignoring case; group labels are not searched.</summary>
    /// <remarks>
    ///     Control: "dungeons" occurs only as a group label, so nothing matches, while "dungeon" matches the keep's
    ///     detail "DUNGEON_01".
    /// </remarks>
    [Fact]
    public void TermsSearchLabelAndDetailButNotGroups()
    {
        var catalog = Catalog();
        Assert.True(new WorldCatalogFilter(catalog, "dfcity").Matches(Entry(catalog, "town")));
        Assert.True(new WorldCatalogFilter(catalog, "DAGGERFALL dfc").Matches(Entry(catalog, "town")));
        Assert.False(new WorldCatalogFilter(catalog, "daggerfall bay").Matches(Entry(catalog, "town")));
        Assert.Equal(0, new WorldCatalogFilter(catalog, "dungeons").MatchCount);
        var dungeon = new WorldCatalogFilter(catalog, "dungeon");
        Assert.Equal(1, dungeon.MatchCount);
        Assert.True(dungeon.Matches(Entry(catalog, "keep")));
    }

    /// <summary>Case folding is ordinal and invariant: it folds accented capitals but never removes accents.</summary>
    /// <remarks>Control: the unaccented "elan" does not match "ÉLAN".</remarks>
    [Fact]
    public void CaseFoldingIsOrdinalAndKeepsAccents()
    {
        var catalog = Catalog();
        Assert.True(new WorldCatalogFilter(catalog, "élan").Matches(Entry(catalog, "spire")));
        Assert.False(new WorldCatalogFilter(catalog, "elan").Matches(Entry(catalog, "spire")));
    }

    /// <summary>A match in a nested group reveals the whole group path and nothing else.</summary>
    [Fact]
    public void NestedMatchesRevealTheirGroupPath()
    {
        var catalog = Catalog();
        var filter = new WorldCatalogFilter(catalog, "crypt");
        Assert.Equal(DungeonsOnly, filter.GetVisibleSubgroups(null).Select(static group => group.Id));
        Assert.Equal(DeepGroup, filter.GetVisibleSubgroups("dungeons").Select(static group => group.Id));
        Assert.Empty(filter.GetVisibleEntries("dungeons"));
        Assert.Single(filter.GetVisibleEntries("dungeons.deep"));
        Assert.True(catalog.TryGetGroup("worlds", out var worlds));
        Assert.False(filter.IsVisible(worlds));
    }

    /// <summary>Entries and groups of another catalog are never matched or shown, even with equal identities.</summary>
    [Fact]
    public void ObjectsOfAnotherCatalogAreRejected()
    {
        var catalog = Catalog();
        var other = Catalog();
        var filter = new WorldCatalogFilter(catalog, null);
        Assert.True(filter.IsVisible(Entry(catalog, "town")));
        Assert.False(filter.Matches(Entry(other, "town")));
        Assert.False(filter.IsVisible(Entry(other, "town")));
        Assert.True(other.TryGetGroup("worlds", out var foreignGroup));
        Assert.False(filter.IsVisible(foreignGroup));
        Assert.Throws<ArgumentException>(() => filter.GetVisibleEntries("missing"));
    }

    /// <summary>Queries split on any white space and keep their order.</summary>
    [Fact]
    public void QueriesSplitOnWhiteSpace()
    {
        Assert.Equal(Terms, WorldCatalogFilter.ParseTerms("  a \t b\nc "));
        Assert.Empty(WorldCatalogFilter.ParseTerms(null));
        Assert.Empty(WorldCatalogFilter.ParseTerms("   "));
    }

    /// <summary>
    ///     Entry labels read "Label (Detail), N" with the count in the display culture, skip a detail that repeats the
    ///     label, fall back to the detail and the identity, and mark entries that offer no view.
    /// </summary>
    [Fact]
    public void EntryLabelsFollowTheWorldTabFormat()
    {
        var strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var catalog = Catalog();
        Assert.Equal("Daggerfall City (DFCITY), 4,096",
            WorldCatalogFilter.FormatEntryLabel(Entry(catalog, "town"), strings));
        Assert.Equal("Iliac Bay", WorldCatalogFilter.FormatEntryLabel(Entry(catalog, "plain"), strings));
        Assert.Equal("Privateer's Hold (DUNGEON_01)",
            WorldCatalogFilter.FormatEntryLabel(Entry(catalog, "keep"), strings));
        Assert.Equal("Unlinked place: no map linked",
            WorldCatalogFilter.FormatEntryLabel(Entry(catalog, "nowhere"), strings));
        var refused = new WorldEntry("refused", "Random dungeon", WorldEntryKind.Other, "g", WorldCapabilities.None, 0)
            { UnavailableReason = "random dungeons are not generated" };
        Assert.Equal("Random dungeon: random dungeons are not generated",
            WorldCatalogFilter.FormatEntryLabel(refused, strings));
        var viewable = new WorldEntry("viewable", "Viewable", WorldEntryKind.Other, "g", WorldCapabilities.Map2D, 0)
            { UnavailableReason = "no 3D scene yet" };
        Assert.Equal("Viewable", WorldCatalogFilter.FormatEntryLabel(viewable, strings));
        var repeated = new WorldEntry("same", "Same", WorldEntryKind.Other, "g", WorldCapabilities.Map2D, 0)
            { Detail = "Same", ContentCount = 12 };
        Assert.Equal("Same, 12", WorldCatalogFilter.FormatEntryLabel(repeated, strings));
        var unnamed = new WorldEntry("id:7", "", WorldEntryKind.Other, "g", WorldCapabilities.Map2D, 0)
            { Detail = "EDITOR_ID" };
        Assert.Equal("EDITOR_ID", WorldCatalogFilter.FormatEntryLabel(unnamed, strings));
        var bare = new WorldEntry("id:8", " ", WorldEntryKind.Other, "g", WorldCapabilities.Map2D, 0);
        Assert.Equal("id:8", WorldCatalogFilter.FormatEntryLabel(bare, strings));
    }

    /// <summary>GUI captions omit source details while those same details still participate in search.</summary>
    [Fact]
    public void EntryCaptionsKeepDetailsSearchableWithoutDisplayingThem()
    {
        var strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var catalog = Catalog();
        var town = Entry(catalog, "town");
        Assert.Equal("Daggerfall City, 4,096", WorldCatalogFilter.FormatEntryCaption(town, strings));
        Assert.Equal("Privateer's Hold", WorldCatalogFilter.FormatEntryCaption(Entry(catalog, "keep"), strings));
        var filter = new WorldCatalogFilter(catalog, "DFCITY");
        Assert.True(filter.Matches(town));
        Assert.Same(town, Assert.Single(catalog.Entries, filter.Matches));
        Assert.Equal("DFCITY", town.Detail);
    }

    /// <summary>A blank authored name uses the identity even when the entry has detailed source text.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void EntryCaptionsFallBackToIdentity(string name)
    {
        var entry = new WorldEntry("id:7", name, WorldEntryKind.Other, "g", WorldCapabilities.Map2D, 0)
            { Detail = "Source filename and generation information" };
        Assert.Equal("id:7", WorldCatalogFilter.FormatEntryCaption(entry, SharedStrings.Create()));
    }

    /// <summary>Counts use the selected display culture without changing the authored name.</summary>
    [Theory]
    [InlineData("en-US", "Place, 4,096")]
    [InlineData("de-DE", "Place, 4.096")]
    public void EntryCaptionCountsUseTheDisplayCulture(string culture, string expected)
    {
        var entry = new WorldEntry("id:8", "Place", WorldEntryKind.Other, "g", WorldCapabilities.Map2D, 0)
            { ContentCount = 4096 };
        Assert.Equal(expected, WorldCatalogFilter.FormatEntryCaption(entry,
            SharedStrings.Create(CultureInfo.GetCultureInfo(culture))));
    }

    /// <summary>Unavailable entries keep a short marker while their original diagnostic remains in the source.</summary>
    [Fact]
    public void EntryCaptionsKeepUnavailableReasonsOutOfTheCaption()
    {
        const string reason = "The source file could not be read because its header is incomplete.";
        var entry = new WorldEntry("id:9", "Place", WorldEntryKind.Other, "g", WorldCapabilities.None, 0)
            { UnavailableReason = reason };
        var strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        Assert.Equal("Place: no map linked", WorldCatalogFilter.FormatEntryCaption(entry, strings));
        Assert.Equal(reason, entry.UnavailableReason);
        Assert.Equal("Place: " + reason, WorldCatalogFilter.FormatEntryLabel(entry, strings));
    }

    /// <summary>
    ///     An entry's name is its label, else its identity: the name its catalog caption shows, never its detail.
    /// </summary>
    /// <remarks>
    ///     Control: the diagnostic label (<see cref="WorldCatalogFilter.FormatEntryLabel" />) still falls back to the
    ///     detail for the same entries.
    /// </remarks>
    [Theory]
    [InlineData("Region 58", "Region 58", "Region 58 (MAPTABLE.058), 6")]
    [InlineData("", "region:58", "MAPTABLE.058, 6")]
    [InlineData(" ", "region:58", "MAPTABLE.058, 6")]
    [InlineData("\t", "region:58", "MAPTABLE.058, 6")]
    public void EntryNamesAreTheCaptionNameAndNeverTheDetail(string label, string name, string diagnostic)
    {
        const string detail = "MAPTABLE.058";
        var strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var counted = new WorldEntry("region:58", label, WorldEntryKind.Other, "g", WorldCapabilities.Map2D, 0)
            { Detail = detail, ContentCount = 6 };
        var uncounted = new WorldEntry("region:58", label, WorldEntryKind.Other, "g", WorldCapabilities.Map2D, 0)
            { Detail = detail };
        Assert.Equal(name, WorldCatalogFilter.GetEntryName(counted));
        Assert.DoesNotContain(detail, WorldCatalogFilter.GetEntryName(counted), StringComparison.Ordinal);
        Assert.Equal(WorldCatalogFilter.GetEntryName(counted) + ", 6",
            WorldCatalogFilter.FormatEntryCaption(counted, strings));
        Assert.Equal(WorldCatalogFilter.GetEntryName(uncounted),
            WorldCatalogFilter.FormatEntryCaption(uncounted, strings));
        Assert.Equal(diagnostic, WorldCatalogFilter.FormatEntryLabel(counted, strings));
    }

    /// <summary>
    ///     An entry that offers no view is named in its status as its catalog row names it, followed by its stated
    ///     reason; the source detail and the count stay out of the sentence.
    /// </summary>
    /// <remarks>
    ///     The December 3 Daggerfall case put the whole diagnostic label, reason included, in the sentence's name.
    ///     Control: the caption and the diagnostic label still carry their parts.
    /// </remarks>
    [Fact]
    public void NoViewsStatusNamesTheEntryAndStatesItsReason()
    {
        const string reason = "its locations lie outside this install's world map";
        var entry = new WorldEntry("region:58", "Region 58", WorldEntryKind.Other, "g", WorldCapabilities.None, 0)
            { Detail = "MAPTABLE.058", ContentCount = 6, UnavailableReason = reason };
        var strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var (key, arguments) = WorldCatalogFilter.GetNoViewsMessage(entry);
        object?[] expected = ["Region 58", reason];
        Assert.Equal("World.NoViewsReason", key);
        Assert.Equal(expected, arguments);
        var status = strings.Format(key, arguments);
        Assert.Equal("Region 58 has no map or scene to show: " + reason, status);
        Assert.DoesNotContain("MAPTABLE.058", status, StringComparison.Ordinal);
        Assert.DoesNotContain("6", status, StringComparison.Ordinal);
        Assert.Equal("Region 58, 6: no map linked", WorldCatalogFilter.FormatEntryCaption(entry, strings));
        Assert.Equal("Region 58 (MAPTABLE.058), 6: " + reason, WorldCatalogFilter.FormatEntryLabel(entry, strings));
    }

    /// <summary>An entry that states no reason gets the plain sentence, with its name as the only argument.</summary>
    /// <remarks>
    ///     Control: a blank reason counts as none, as in the diagnostic label; a blank label names the identity.
    /// </remarks>
    [Theory]
    [InlineData("Unlinked place", null, "Unlinked place")]
    [InlineData("Unlinked place", "", "Unlinked place")]
    [InlineData("Unlinked place", " ", "Unlinked place")]
    [InlineData("", null, "id:9")]
    [InlineData(" ", "\t", "id:9")]
    public void NoViewsStatusWithoutAReasonNamesTheEntryOnly(string label, string? reason, string name)
    {
        var entry = new WorldEntry("id:9", label, WorldEntryKind.Other, "g", WorldCapabilities.None, 0)
            { Detail = "UNLINKED", ContentCount = 3, UnavailableReason = reason };
        var strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var (key, arguments) = WorldCatalogFilter.GetNoViewsMessage(entry);
        Assert.Equal("World.NoViews", key);
        Assert.Equal(name, Assert.Single(arguments));
        Assert.Equal(name + " has no map or scene to show.", strings.Format(key, arguments));
        Assert.EndsWith(": no map linked", WorldCatalogFilter.FormatEntryLabel(entry, strings),
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     An entry without a name is called by its identity in the status, as in its row, never by its detail.
    /// </summary>
    /// <remarks>Control: the diagnostic label still falls back to the detail.</remarks>
    [Fact]
    public void NoViewsStatusOfAnUnnamedEntryNamesItsIdentity()
    {
        const string reason = "its locations lie outside this install's world map";
        var entry = new WorldEntry("region:58", " ", WorldEntryKind.Other, "g", WorldCapabilities.None, 0)
            { Detail = "MAPTABLE.058", ContentCount = 6, UnavailableReason = reason };
        var strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var (key, arguments) = WorldCatalogFilter.GetNoViewsMessage(entry);
        Assert.Equal("region:58 has no map or scene to show: " + reason, strings.Format(key, arguments));
        Assert.Equal("region:58, 6: no map linked", WorldCatalogFilter.FormatEntryCaption(entry, strings));
        Assert.Equal("MAPTABLE.058, 6: " + reason, WorldCatalogFilter.FormatEntryLabel(entry, strings));
    }

    /// <summary>Group labels prefer their shared resource, then their label, then their identity.</summary>
    [Fact]
    public void GroupLabelsResolveResourcesFirst()
    {
        var strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        Assert.Equal("Worlds", WorldCatalogFilter.FormatGroupLabel(
            new WorldCatalogGroup("g", "Ignored", labelResourceKey: "World.Catalog"), strings));
        Assert.Equal("Caves", WorldCatalogFilter.FormatGroupLabel(new WorldCatalogGroup("g", "Caves"), strings));
        Assert.Equal("g", WorldCatalogFilter.FormatGroupLabel(new WorldCatalogGroup("g", ""), strings));
    }

    /// <summary>Builds the fixture: two root groups (one nested), a dungeon with two levels, a listing-only entry.</summary>
    /// <returns>A new catalog.</returns>
    private static WorldCatalog Catalog()
    {
        const WorldCapabilities both = WorldCapabilities.Map2D | WorldCapabilities.Scene3D;
        return new WorldCatalog(Generation,
            [
                new WorldCatalogGroup("worlds", "Worlds"), new WorldCatalogGroup("dungeons", "Dungeons"),
                new WorldCatalogGroup("dungeons.deep", "Deep", "dungeons"),
                new WorldCatalogGroup("empty", "Empty", "worlds")
            ],
            [
                new WorldEntry("town", "Daggerfall City", WorldEntryKind.Exterior, "worlds", both, Generation)
                    { Detail = "DFCITY", ContentCount = 4096 },
                new WorldEntry("plain", "Iliac Bay", WorldEntryKind.Wilderness, "worlds", WorldCapabilities.Map2D,
                    Generation),
                new WorldEntry("keep", "Privateer's Hold", WorldEntryKind.Interior, "dungeons", both, Generation)
                    { Detail = "DUNGEON_01" },
                new WorldEntry("keep-l1", "Level 1", WorldEntryKind.Level, "dungeons", WorldCapabilities.Map2D,
                    Generation) { ParentId = "keep" },
                new WorldEntry("keep-l2", "Level 2", WorldEntryKind.Level, "dungeons", WorldCapabilities.Map2D,
                    Generation) { ParentId = "keep" },
                new WorldEntry("crypt", "Crypt of Hearts", WorldEntryKind.Interior, "dungeons.deep",
                    WorldCapabilities.Map2D, Generation),
                new WorldEntry("nowhere", "Unlinked place", WorldEntryKind.Other, "worlds", WorldCapabilities.None,
                    Generation),
                new WorldEntry("spire", "ÉLAN Spire", WorldEntryKind.Exterior, "worlds", WorldCapabilities.Map2D,
                    Generation)
            ]);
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
