// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Dialogue;
using Xunit;
using static Slfx77.Multitool.Core.Tests.Dialogue.ConversationFixtures;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>Checks identity validation and the order of indexed conversation relationships.</summary>
public sealed class ConversationIndexTests
{
    /// <summary>Each lookup returns the original document instance.</summary>
    [Fact]
    public void IndexFindsEveryKind()
    {
        var index = SampleIndex();
        var document = index.Document;
        Assert.Same(document.Anchors[0], index.Anchor(Key(AnchorA)));
        Assert.Same(document.Topics[0], index.Topic(Key(Topic1)));
        Assert.Same(document.Topics[0].Lines[0], index.Line(Key("line-1a")));
        Assert.Same(document.Speakers[0], index.Speaker(Key(Speaker1)));
    }

    /// <summary>Duplicate line keys are refused across topics.</summary>
    [Fact]
    public void DuplicateKeyThrows()
    {
        Assert.Throws<ArgumentException>(() =>
            Index(Topic(Topic1, "First", Line("same", Topic1)), Topic(Topic2, "Second", Line("same", Topic2))));
    }

    /// <summary>Nested lines must name their containing topic.</summary>
    [Fact]
    public void LineTopicMismatchThrows()
    {
        Assert.Throws<ArgumentException>(() => Index(Topic(Topic1, "First", Line("line", Topic2))));
    }

    /// <summary>An anchor cannot list an unknown topic.</summary>
    [Fact]
    public void AnchorListsUnknownTopicThrows()
    {
        var document = Document([Anchor(AnchorA, "Anchor", "missing")], [], []);
        Assert.Throws<ArgumentException>(() => ConversationIndex.Create(document));
    }

    /// <summary>Inverse topic membership preserves depth-first anchor order.</summary>
    [Fact]
    public void AnchorsOfDerivesFromAnchorTopics()
    {
        Assert.Equal([AnchorA1, AnchorA2], SampleIndex().AnchorsOf(Key(Topic3)).Select(anchor => anchor.Key.Value));
    }

    /// <summary>Scoped reads keep lines shared across every anchor.</summary>
    [Fact]
    public void LinesOfScopesByAnchor()
    {
        var index = SampleIndex();
        Assert.Equal(["line-3a", "line-3b"], LineKeys(index.LinesOf(Key(Topic3), Key(AnchorA1))));
        Assert.Equal(["line-3b", "line-3c"], LineKeys(index.LinesOf(Key(Topic3), Key(AnchorA2))));
        Assert.Equal(["line-3a", "line-3b", "line-3c"], LineKeys(index.LinesOf(Key(Topic3))));
    }

    /// <summary>Speaker lines preserve document topic order followed by stored line order.</summary>
    [Fact]
    public void LinesByKeepStoredOrder()
    {
        Assert.Equal(["line-1b", "line-2a", "line-3b", "line-3c", "line-4a", "line-5a", "line-6a"],
            LineKeys(SampleIndex().LinesBy(Key(Speaker2))));
    }

    /// <summary>Indirect speaker matches keep the line and the stored reason.</summary>
    [Fact]
    public void SharesOfListsMatchedLines()
    {
        var index = SampleIndex();
        var share = Assert.Single(index.SharesOf(Key(Speaker3)));
        Assert.Same(index.Line(Key("line-2a")), share.Line);
        Assert.Equal(MatchReason, share.Match.Reason);
        Assert.Empty(index.SharesOf(Key(Speaker1)));
    }

    /// <summary>Speaker lookup uses scoped lines and returns speakers in document order.</summary>
    [Fact]
    public void SpeakersOfAnchor()
    {
        var index = SampleIndex();
        Assert.Equal([Speaker1, Speaker2], index.SpeakersOf(Key(AnchorA)).Select(speaker => speaker.Key.Value));
        Assert.Equal([Speaker2], index.SpeakersOf(Key(AnchorA2)).Select(speaker => speaker.Key.Value));
    }

    /// <summary>Only topics with no anchor membership appear as unassigned.</summary>
    [Fact]
    public void UnassignedAreUnlistedTopics()
    {
        Assert.Equal(Topic6, Assert.Single(SampleIndex().Unassigned).Key.Value);
    }

    private static IEnumerable<string> LineKeys(IEnumerable<ConversationLine> lines) =>
        lines.Select(line => line.Key.Value);
}
