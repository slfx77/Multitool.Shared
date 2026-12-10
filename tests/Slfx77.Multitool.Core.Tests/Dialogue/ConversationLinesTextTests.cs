// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Dialogue.Lines;
using Slfx77.Multitool.Core.Tables;
using Xunit;
using static Slfx77.Multitool.Core.Tests.Dialogue.ConversationFixtures;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>Checks the neutral display text and media status used by Lines.</summary>
public sealed class ConversationLinesTextTests
{
    /// <summary>Each voice status has a caption and severity.</summary>
    [Theory]
    [InlineData(ConversationMediaStatus.Resolved, "Found", TableStatusSeverity.Success)]
    [InlineData(ConversationMediaStatus.Missing, "Missing", TableStatusSeverity.Warning)]
    [InlineData(ConversationMediaStatus.Ambiguous, "Ambiguous", TableStatusSeverity.Warning)]
    [InlineData(ConversationMediaStatus.Unsupported, "Unsupported", TableStatusSeverity.Warning)]
    [InlineData(ConversationMediaStatus.OtherSourceOnly, "Other source", TableStatusSeverity.None)]
    [InlineData(ConversationMediaStatus.VariantNotFound, "Variant missing", TableStatusSeverity.None)]
    public void VoiceSeverities(ConversationMediaStatus voice, string caption, TableStatusSeverity severity)
    {
        var status = ConversationLinesText.Voice(VoicedLine("line", Topic1, voice), Strings());
        Assert.NotNull(status);
        Assert.Equal(caption, status.Text);
        Assert.Equal(severity, status.Severity);
    }

    /// <summary>Worst severity wins and equal severities keep the first part.</summary>
    [Theory]
    [InlineData(ConversationMediaStatus.Resolved, ConversationMediaStatus.Missing,
        ConversationMediaStatus.Ambiguous, "Missing")]
    [InlineData(ConversationMediaStatus.Unsupported, ConversationMediaStatus.Missing,
        ConversationMediaStatus.Ambiguous, "Unsupported")]
    [InlineData(ConversationMediaStatus.OtherSourceOnly, ConversationMediaStatus.Missing,
        ConversationMediaStatus.Resolved, "Missing")]
    [InlineData(ConversationMediaStatus.Resolved, ConversationMediaStatus.VariantNotFound,
        ConversationMediaStatus.Resolved, "Variant missing")]
    public void VoiceIsWorstPart(ConversationMediaStatus first, ConversationMediaStatus second,
        ConversationMediaStatus third, string expected)
    {
        var line = VoicedLine("line", Topic1, first, second, third);
        Assert.Equal(expected, ConversationLinesText.Voice(line, Strings())?.Text);
    }

    /// <summary>Textless voice retains a status, while a line without voice has no status.</summary>
    [Fact]
    public void MediaOnlyLineShowsBlankWithVoice()
    {
        var line = MediaOnlyLine("line", Topic1);
        Assert.Empty(ConversationLinesText.LineText(line));
        Assert.NotNull(ConversationLinesText.Voice(line, Strings()));
        Assert.Null(ConversationLinesText.Voice(Line("unvoiced", Topic1), Strings()));
    }

    /// <summary>Media evidence remains available to the app without becoming Shared status help text.</summary>
    [Fact]
    public void VoiceDetailIsNull()
    {
        var line = Line("line", Topic1) with
        {
            Parts = [Part(0, "Text", Voice(ConversationMediaStatus.Missing, "Reader evidence"))]
        };
        var status = ConversationLinesText.Voice(line, Strings());
        Assert.NotNull(status);
        Assert.Null(status.Detail);
    }

    /// <summary>Each condition occupies a line and absent conditions have no text.</summary>
    [Fact]
    public void WhenOnePerCondition()
    {
        var line = Line("line", Topic1);
        Assert.Null(ConversationLinesText.When(line));
        Assert.Equal("First\nSecond",
            ConversationLinesText.When(line with { Conditions = [Condition("First"), Condition("Second")] }));
    }

    /// <summary>End, effect and navigation text keep their presentation order.</summary>
    [Fact]
    public void ThenListsEndsEffectsLinks()
    {
        var line = Line("line", Topic1) with
        {
            Flags = ConversationLineFlags.EndsConversation,
            Effects = [new ConversationEffect("Mark the result")],
            Links =
            [
                Link(ConversationLinkKind.Word, Topic2, "Word"),
                Link(ConversationLinkKind.Choice, Topic2, "Choose"),
                Link(ConversationLinkKind.Unlocks, Topic3, "More"),
                Link(ConversationLinkKind.From, Topic3, "Prior")
            ]
        };
        Assert.Equal("Ends the conversation\nMark the result\nChoice 1: Choose\nUnlocks More",
            ConversationLinesText.Then(line, Strings()));
    }

    /// <summary>Group details include kind, identity, localized line count and shared conditions.</summary>
    [Fact]
    public void GroupDetailInLineTooltip()
    {
        var topic = Topic(Topic1, "Topic") with
        {
            Kind = "Kind",
            EditorId = "Editor",
            SharedConditions = [Condition("Shared condition")]
        };
        var row = ConversationLinesRow.ForGroup(topic, 3, Strings());
        var column = Assert.Single(ConversationLinesColumns.Create(true), column => column.Id == "line");
        Assert.Equal("Kind · Editor · 3 lines\nShared condition", column.ToolTip!(row));
        Assert.Equal("Kind · Editor · 1 line\nShared condition",
            ConversationLinesText.GroupDetail(topic, 1, Strings()));
    }

    /// <summary>Group identity prefers the record label and then the editor id.</summary>
    [Fact]
    public void GroupIdPrefersRecordText()
    {
        var topic = Topic(Topic1, "Topic");
        Assert.Equal(Topic1, ConversationLinesText.GroupId(topic));
        topic = topic with { EditorId = "Editor" };
        Assert.Equal("Editor", ConversationLinesText.GroupId(topic));
        topic = topic with { Record = Target(ConversationTargetKind.Record, "rec", "Record") };
        Assert.Equal("Record", ConversationLinesText.GroupId(topic));
    }

    /// <summary>Displayed speaker names follow the explicit, indexed and raw fallback order.</summary>
    [Fact]
    public void SpeakerFallsBackToIndexThenRaw()
    {
        var line = Line("line", Topic1);
        var index = SampleIndex();
        Assert.Equal("Explicit", ConversationLinesText.Speaker(
            line with { Speaker = new ConversationSpeakerRef("Explicit", "Raw", Key(Speaker1)) }, index));
        Assert.Equal("Speaker 1", ConversationLinesText.Speaker(
            line with { Speaker = new ConversationSpeakerRef(null, "Raw", Key(Speaker1)) }, index));
        Assert.Equal("Raw", ConversationLinesText.Speaker(
            line with { Speaker = new ConversationSpeakerRef(null, "Raw", Key("unknown")) }, index));
        Assert.Null(ConversationLinesText.Speaker(line, index));
    }
}
