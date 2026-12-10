// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Dialogue.Lines;
using Slfx77.Multitool.Core.Tables;
using Xunit;
using static Slfx77.Multitool.Core.Tests.Dialogue.ConversationFixtures;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>Exercises the Lines source through the table's grouping, sorting and search entry points.</summary>
public sealed class ConversationLinesRowsTests
{
    /// <summary>Groups keep the requested order and expanded children keep their identities.</summary>
    [Fact]
    public async Task GroupsAreRootsLinesAreChildren()
    {
        ITableRows<ConversationLinesRow> rows = new ConversationLinesRows(SampleIndex(), [Key(Topic2), Key(Topic1)],
            null, Strings());
        Assert.Equal(["Topic 2", "Topic 1"], rows.Roots.Select(row => row.Text));
        var root = rows.Roots[0];
        var lines = await rows.ChildrenAsync(root, TestContext.Current.CancellationToken);
        Assert.Same(lines, await rows.ChildrenAsync(root, TestContext.Current.CancellationToken));
        Assert.Equal(ConversationLinesRowKind.Line, Assert.Single(lines).Kind);
        Assert.Equal("Kind A · topic-2 · 1 line", rows.GroupDetail(root));
        Assert.Null(rows.GroupDetail(lines[0]));
    }

    /// <summary>Groups with no scoped lines do not expand.</summary>
    [Fact]
    public void EmptyTopicHasNoExpander()
    {
        var rows = Rows(Index(Topic(Topic1, "Empty")), Topic1);
        Assert.False(rows.CanExpand(Assert.Single(rows.Roots)));
    }

    /// <summary>Shared topics show the anchor's own and common lines.</summary>
    [Theory]
    [InlineData(AnchorA1, "line-3a", "line-3b")]
    [InlineData(AnchorA2, "line-3b", "line-3c")]
    public async Task SharedTopicShowsOnlyOwnLinesPerAnchor(string anchor, string first, string second)
    {
        var rows = new ConversationLinesRows(SampleIndex(), [Key(Topic3)], Key(anchor), Strings());
        var lines = await rows.ChildrenAsync(Assert.Single(rows.Roots), TestContext.Current.CancellationToken);
        Assert.Equal([first, second], lines.Select(row => row.Line!.Key.Value));
    }

    /// <summary>Sorting a column reorders members within a group and leaves the supplied group order.</summary>
    [Fact]
    public async Task ProjectionSortsInsideGroupsOnly()
    {
        var rows = Rows(Index(
            Topic(Topic1, "First"),
            Topic(Topic2, "Second",
                Line("z", Topic2) with { Conditions = [Condition("Zulu")] },
                Line("a", Topic2) with { Conditions = [Condition("Alpha")] })), Topic2, Topic1);
        using var projection = Project(rows);
        await projection.ExpandAsync(rows.Roots[0]);
        Assert.Equal(["z", "a"], LineKeys(projection));
        projection.SetSort(new TableSort(ConversationLinesColumns.WhenId, true));
        Assert.Equal(["a", "z"], LineKeys(projection));
        Assert.Equal(["Second", "First"], projection.Rows.Where(row => row.Depth == 0).Select(row => row.Item.Text));
    }

    /// <summary>Custom response labels do not affect numeric position or stored order.</summary>
    [Fact]
    public async Task NumberTextShowsAndSortsByPosition()
    {
        var rows = Rows(Index(Topic(Topic1, "Topic",
            Line("first", Topic1) with { NumberText = "10b" },
            Line("second", Topic1) with { NumberText = "1a" })), Topic1);
        using var projection = Project(rows);
        await projection.ExpandAsync(rows.Roots[0]);
        Assert.Equal(TableSort.None, projection.Sort);
        Assert.Equal(["first", "second"], LineKeys(projection));
        var number = projection.Columns[0];
        Assert.Equal("10b", number.GetText(projection.Rows[1].Item));
        projection.SetSort(new TableSort(number.Id, false));
        Assert.Equal(["second", "first"], LineKeys(projection));
    }

    /// <summary>Search finds each configured field, including a hidden identifier.</summary>
    [Theory]
    [InlineData("TextNeedle")]
    [InlineData("SpeakerNeedle")]
    [InlineData("WhenNeedle")]
    [InlineData("ThenNeedle")]
    [InlineData("IdNeedle")]
    public async Task SearchMatchesEachField(string query)
    {
        var line = Line("first", Topic1, "TextNeedle") with
        {
            EditorId = "IdNeedle",
            Speaker = new ConversationSpeakerRef("SpeakerNeedle"),
            Conditions = [Condition("WhenNeedle")],
            Effects = [new ConversationEffect("ThenNeedle")]
        };
        var rows = Rows(Index(Topic(Topic1, "Topic", line, Line("second", Topic1))), Topic1);
        using var projection = Project(rows);
        await projection.ExpandAsync(rows.Roots[0]);
        projection.SetSearch(query);
        Assert.Equal("first", Assert.Single(LineKeys(projection)));
    }

    /// <summary>Group and line rows have no checks, and voice cells use the source's status.</summary>
    [Fact]
    public async Task VoiceStatusIsTheRowStatus()
    {
        var rows = Rows(Index(Topic(Topic1, "Topic",
            VoicedLine("line", Topic1, ConversationMediaStatus.Missing))), Topic1);
        var group = Assert.Single(rows.Roots);
        var line = Assert.Single(await rows.ChildrenAsync(group, TestContext.Current.CancellationToken));
        Assert.False(rows.CanCheck(group));
        Assert.False(rows.CanCheck(line));
        Assert.Null(rows.CheckBlockedReason(line));
        Assert.Null(rows.Status(group));
        Assert.NotNull(rows.Status(line));
        var voice = Assert.Single(ConversationLinesColumns.Create(true),
            column => column.Kind == TableColumnKind.Status);
        Assert.Same(rows.Status(line), voice.Value(line));
    }

    private static ConversationLinesRows Rows(ConversationIndex index, params string[] topics) =>
        new(index, topics.Select(Key), null, Strings());

    private static TableProjection<ConversationLinesRow> Project(ConversationLinesRows rows) =>
        new(ConversationLinesColumns.Create(true), rows, ConversationLinesColumns.Options(null),
            searchFields: ConversationLinesColumns.SearchFields);

    private static IEnumerable<string> LineKeys(TableProjection<ConversationLinesRow> projection) =>
        projection.Rows.Where(row => row.Depth > 0).Select(row => row.Item.Line!.Key.Value);
}
