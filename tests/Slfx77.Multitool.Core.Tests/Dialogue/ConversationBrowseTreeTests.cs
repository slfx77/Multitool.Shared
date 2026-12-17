// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Dialogue.Browse;
using Xunit;
using static Slfx77.Multitool.Core.Tests.Dialogue.ConversationFixtures;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>Checks the stored shapes for script and speaker browsing.</summary>
public sealed class ConversationBrowseTreeTests
{
    /// <summary>Script grouping preserves anchors and scoped topic occurrences.</summary>
    [Fact]
    public void ByScriptNestsAnchorsThenTopics()
    {
        var root = ConversationBrowseTree.ByScript(SampleIndex(), Strings());
        var outer = Child(root, AnchorA);
        var first = Child(outer, AnchorA1);
        var second = Child(outer, AnchorA2);
        Assert.Equal([Topic1, Topic2, Topic3], first.Children.Select(child => child.Key!.Value));
        var left = Child(first, Topic3);
        var right = Child(second, Topic3);
        Assert.NotSame(left, right);
        Assert.Equal(left.Key, right.Key);
        Assert.Equal(Key(AnchorA1), left.Scope);
        Assert.Equal(Key(AnchorA2), right.Scope);
        Assert.Equal(2, left.Count);
        Assert.Equal(2, right.Count);
    }

    /// <summary>Unassigned topics are grouped last and media-only anchors remain navigable.</summary>
    [Fact]
    public void UnassignedLastAndMediaOnlyAnchorRetained()
    {
        var root = ConversationBrowseTree.ByScript(SampleIndex(), Strings());
        Assert.Empty(Child(root, AnchorB).Children);
        Assert.Equal(ConversationBrowseNodeKind.Unassigned, root.Children[^1].Kind);
        Assert.Equal("Unassigned topics", root.Children[^1].Name);
        Assert.Equal(Key(Topic6), Assert.Single(root.Children[^1].Children).Key);
        Assert.Empty(ConversationBrowseTree.ByScript(Index(), Strings()).Children);
    }

    /// <summary>Visible kinds, spoken kinds and custom topic details retain their roles.</summary>
    [Fact]
    public void KindDrawnUnlessPlain()
    {
        var root = ConversationBrowseTree.ByScript(SampleIndex(), Strings());
        var outer = Child(root, AnchorA);
        var first = Child(outer, AnchorA1);
        Assert.Equal("Kind A", Child(first, Topic1).Detail);
        Assert.Null(Child(first, Topic2).Detail);
        Assert.Equal("Kind A", Child(first, Topic2).SpokenDetail);
        Assert.Equal("Own detail", Child(Child(outer, AnchorA2), Topic4).Detail);
    }

    /// <summary>Speaker categories collect the corresponding topics and avoid repeating the kind.</summary>
    [Fact]
    public void BySpeakerCategoriesByKind()
    {
        var root = ConversationSpeakerTree.BySpeaker(SampleIndex(), ConversationSpeakerLevel.TopicKind, false,
            Strings());
        var speaker = Child(root, Speaker2);
        var kindA = Assert.Single(speaker.Children, child => child.Name == "Kind A");
        Assert.Equal([Topic1, Topic2], kindA.Children.Select(child => child.Key!.Value));
        Assert.Null(Child(kindA, Topic2).SpokenDetail);
        var kindB = Assert.Single(speaker.Children, child => child.Name == "Kind B");
        Assert.Equal("Own detail", Child(kindB, Topic4).Detail);
        Assert.Equal(ConversationBrowseNodeKind.Topic, Child(speaker, Topic5).Kind);
    }

    /// <summary>The anchor level only keeps paths to topics with lines spoken by that speaker.</summary>
    [Fact]
    public void BySpeakerAnchorLevel()
    {
        var root = ConversationSpeakerTree.BySpeaker(SampleIndex(), ConversationSpeakerLevel.Anchor, false, Strings());
        var outer = Child(Child(root, Speaker1), AnchorA);
        var inner = Assert.Single(outer.Children);
        Assert.Equal(Key(AnchorA1), inner.Key);
        Assert.Equal([Topic1, Topic3], inner.Children.Select(child => child.Key!.Value));
    }

    /// <summary>Shared dialogue buckets are optional and app groups preserve their target types.</summary>
    [Fact]
    public void SharedBucketsOnlyWhenAsked()
    {
        var index = SampleIndex();
        var hidden = ConversationSpeakerTree.BySpeaker(index, ConversationSpeakerLevel.TopicKind, false, Strings());
        Assert.Empty(Child(hidden, Speaker3).Children);
        var shown = ConversationSpeakerTree.BySpeaker(index, ConversationSpeakerLevel.TopicKind, true, Strings());
        var shared = Assert.Single(Child(shown, Speaker3).Children);
        Assert.Equal("Lines also said", shared.Name);
        Assert.Equal(MatchReason, Assert.Single(shared.Children).Name);
        var group = Assert.Single(Child(shown, Speaker1).Children, child => child.Name == GroupLabel);
        Assert.Equal([ConversationBrowseNodeKind.Speaker, ConversationBrowseNodeKind.Line],
            group.Children.Select(child => child.Kind));
    }

    private static ConversationBrowseNode Child(ConversationBrowseNode parent, string key) =>
        Assert.Single(parent.Children, child => child.Key == Key(key));
}
