// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Dialogue.Lines;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.Core.Tables;
using Xunit;
using static Slfx77.Multitool.Core.Tests.Dialogue.ConversationFixtures;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>Checks the Lines column contract and extensibility.</summary>
public sealed class ConversationLinesColumnsTests
{
    /// <summary>Column IDs, kinds and captions are stable and valid settings keys.</summary>
    [Fact]
    public void ColumnIdsKindsAndKeys()
    {
        var columns = ConversationLinesColumns.Create(true);
        Assert.Equal(["number", "line", "speaker", "when", "then", "voice", "id"], columns.Select(column => column.Id));
        Assert.Equal(
            [TableColumnKind.Number, TableColumnKind.Text, TableColumnKind.Text, TableColumnKind.Text,
                TableColumnKind.Text, TableColumnKind.Status, TableColumnKind.Text],
            columns.Select(column => column.Kind));
        Assert.Equal(
            ["Number", "Line", "Speaker", "When", "Then", "Voice", "Id"],
            columns.Select(column => column.CaptionKey["Dialogue.Column.".Length..]));
        Assert.All(columns, column => Assert.True(TableViewSettings.IsValidColumnId(column.Id)));
        Assert.True(columns[^1].Monospace);
        Assert.False(columns[^1].Visible);
    }

    /// <summary>The speaker field can be hidden by the caller.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SpeakerColumnFollowsFlag(bool showSpeaker)
    {
        var speaker = Assert.Single(ConversationLinesColumns.Create(showSpeaker), column => column.Id == "speaker");
        Assert.Equal(showSpeaker, speaker.Visible);
    }

    /// <summary>An app column can sort by source fields while values absent from some lines stay last.</summary>
    [Fact]
    public async Task AppendedColumnReadsLine()
    {
        var topic = Topic(Topic1, "Topic",
            Line("missing", Topic1),
            Line("second", Topic1) with { Sections = [new RecordSection("B", [])] },
            Line("first", Topic1) with { Sections = [new RecordSection("A", [])] });
        var rows = new ConversationLinesRows(Index(topic), [topic.Key], null, Strings());
        var section = new TableColumn<ConversationLinesRow>("section", "App.Section", TableColumnKind.Text,
            row => row.Line?.Sections.FirstOrDefault()?.Title);
        using var table = new TableProjection<ConversationLinesRow>(
            [.. ConversationLinesColumns.Create(true), section], rows, ConversationLinesColumns.Options(null));
        await table.ExpandAsync(rows.Roots[0]);
        table.SetSort(new TableSort(section.Id, true));
        Assert.Equal(["first", "second", "missing"], table.Rows.Skip(1).Select(row => row.Item.Line!.Key.Value));
    }

    /// <summary>The ordinary sort keeps authored numbering and retains the original script and resource link.</summary>
    [Fact]
    public async Task StoryOrderUsesTheTableSortAndRetainsLineDetails()
    {
        var resource = new ConversationTarget(ConversationTargetKind.Resource, Key("sound\\quest.wav"));
        var script = new ConversationEffect("Journal Quest 10", resource, IsCode: true);
        var topic = Topic(Topic1, "Topic",
            Line("late", Topic1) with { NumberText = "1", StoryOrder = 20 },
            Line("unordered", Topic1) with { NumberText = "2" },
            Line("early", Topic1) with { NumberText = "3", StoryOrder = 10, Effects = [script] });
        var rows = new ConversationLinesRows(Index(topic), [topic.Key], null, Strings());
        var columns = ConversationLinesColumns.Create(true, showStoryOrder: true);
        using var table = new TableProjection<ConversationLinesRow>(columns, rows,
            ConversationLinesColumns.Options(null, new TableSort(ConversationLinesColumns.StoryOrderId, true)));
        await table.ExpandAsync(rows.Roots[0]);

        Assert.Equal(["early", "late", "unordered"], table.Rows.Skip(1).Select(row => row.Item.Line!.Key.Value));
        var early = table.Rows[1].Item;
        Assert.Equal("3", early.NumberText);
        Assert.Equal(script.Text, early.Then);
        var retained = Assert.Single(early.Line!.Effects);
        Assert.Same(script, retained);
        Assert.True(retained.IsCode);
        Assert.Same(resource, retained.Target);
        Assert.Null(Index(topic).Resolve(resource));

        table.ToggleSort(ConversationLinesColumns.StoryOrderId);
        Assert.Equal(["late", "early", "unordered"], table.Rows.Skip(1).Select(row => row.Item.Line!.Key.Value));
        table.ToggleSort(ConversationLinesColumns.NumberId);
        Assert.Equal(["late", "unordered", "early"], table.Rows.Skip(1).Select(row => row.Item.Line!.Key.Value));
    }

    /// <summary>Lines use topic groups and preserve their stored order until sorted.</summary>
    [Fact]
    public void OptionsAreGroupsNoChecks()
    {
        var options = ConversationLinesColumns.Options("dialogue-lines");
        Assert.Equal(TableExpansion.Groups, options.Expansion);
        Assert.Equal(TableCheckMode.None, options.Checks);
        Assert.Equal(TableSort.None, options.DefaultSort);
        Assert.Equal("number", options.TieBreakColumnId);
        Assert.Equal("dialogue-lines", options.SettingsKey);
    }
}
