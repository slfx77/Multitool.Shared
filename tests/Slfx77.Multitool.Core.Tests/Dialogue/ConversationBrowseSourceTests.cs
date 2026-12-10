// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Dialogue.Browse;
using Xunit;
using static Slfx77.Multitool.Core.Tests.Dialogue.ConversationFixtures;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>Exercises Browse through the same source interface the pane reads.</summary>
public sealed class ConversationBrowseSourceTests
{
    /// <summary>Children and parent links agree, and rows supply names without annotations.</summary>
    [Fact]
    public void ContractWalk()
    {
        IBrowserTreeSource<ConversationBrowseNode> source = Script();
        Assert.True(source.StartsExpanded);
        Assert.Equal("Source A", source.SourceLabel);
        Assert.Equal("Document A", source.Name(source.Root));
        Assert.Null(source.Parent(source.Root));
        foreach (var node in Nodes(source.Root))
        {
            Assert.True(source.Contains(node));
            Assert.Equal(node.Name, source.Name(node));
            Assert.Equal(node.Children.Count > 0, source.HasChildren(node));
            Assert.All(source.Children(node), child => Assert.Same(node, source.Parent(child)));
            Assert.False(source.CanOpen(node));
            Assert.False(source.CanCheck(node));
            Assert.False(source.IsLevel(node));
        }

        Assert.Null(source.Checks);
        Assert.Null(source.ListedLevel);
    }

    /// <summary>A matching ancestor keeps its branch and hidden row identities survive clearing the filter.</summary>
    [Fact]
    public void FilterOwnMatchKeepsAllChildren()
    {
        var source = Script();
        var outer = source.Root.Children[0];
        var anchor = outer.Children[0];
        var formerlyHidden = outer.Children[1];
        source.SetFilter("Anchor A1");
        Assert.Same(anchor, Assert.Single(source.Children(outer)));
        Assert.Equal(anchor.Children, source.Children(anchor));
        Assert.True(source.Contains(formerlyHidden));
        source.SetFilter(null);
        Assert.Same(formerlyHidden, source.Children(outer)[1]);
    }

    /// <summary>A descendant match retains only the paths to that match.</summary>
    [Fact]
    public void FilterDescendantMatchKeepsPath()
    {
        var source = Script();
        source.SetFilter("Own detail");
        var outer = Assert.Single(source.Children(source.Root));
        var anchor = Assert.Single(source.Children(outer));
        Assert.Equal(Key(AnchorA2), anchor.Key);
        Assert.Equal(Key(Topic4), Assert.Single(source.Children(anchor)).Key);
    }

    /// <summary>Speaker filtering updates details and counts without changing cached names.</summary>
    [Fact]
    public void SpeakerCountsKeptOfAll()
    {
        var browse = Script();
        IBrowserTreeSource<ConversationBrowseNode> source = browse;
        var anchor = source.Children(source.Root)[0];
        var name = source.Name(anchor);
        Assert.Equal("Anchor A", name);
        Assert.Equal("(5)", source.Detail(anchor));
        Assert.Equal("6 topics", source.CountLine(Strings()));
        browse.SetSpeaker(Key(Speaker1));
        Assert.Equal(name, source.Name(anchor));
        Assert.Equal(2, browse.KeptCount(anchor));
        Assert.Equal("(2 of 5)", source.Detail(anchor));
        Assert.Equal(4, browse.AnchorCount);
        Assert.Equal(2, browse.ShownAnchorCount);
        Assert.Same(anchor, Assert.Single(source.Children(source.Root)));
        Assert.Equal("2 of 6 topics", source.CountLine(Strings()));
    }

    /// <summary>The topic status handles singular, plural and zero visible topics.</summary>
    [Fact]
    public void FileCountsAreTopicCounts()
    {
        var index = Index(Topic(Topic1, "Only"));
        var source = NewSource(ConversationBrowseTree.ByScript(index, Strings()), index);
        Assert.Equal(1, source.FileCount);
        Assert.Equal("1 topic", source.CountLine(Strings()));
        source.SetFilter("Nothing");
        Assert.Equal(0, source.ShownFileCount);
        Assert.Equal("0 of 1 topics", source.CountLine(Strings()));
    }

    /// <summary>The optional editor label and spoken kind do not appear in the visible detail.</summary>
    [Fact]
    public void ShowIdsUsesEditorId()
    {
        var index = SampleIndex();
        var root = ConversationBrowseTree.ByScript(index, Strings());
        var source = NewSource(root, index, showIds: true);
        var first = source.Find(Key(Topic1), ConversationBrowseNodeKind.Topic)!;
        var second = source.Find(Key(Topic2), ConversationBrowseNodeKind.Topic)!;
        Assert.Equal("TopicOne", source.Name(first));
        Assert.Equal("Topic 1", NewSource(root, index).Name(first));
        Assert.Equal("Kind A · (2)", source.Detail(first));
        Assert.Equal("Topic 2", source.Name(second));
        Assert.Equal("(1)", source.Detail(second));
        Assert.Equal("Kind A", source.SpokenDetail(second));
    }

    /// <summary>Find prefers a kept occurrence and works for the speaker grouping.</summary>
    [Fact]
    public void FindAcrossGroupings()
    {
        var index = SampleIndex();
        var source = NewSource(ConversationBrowseTree.ByScript(index, Strings()), index);
        var key = Key(Topic3);
        Assert.Equal(Key(AnchorA1), source.Find(key, ConversationBrowseNodeKind.Topic)?.Scope);
        source.SetFilter("Anchor A2");
        Assert.Equal(Key(AnchorA2), source.Find(key, ConversationBrowseNodeKind.Topic)?.Scope);
        var root = ConversationSpeakerTree.BySpeaker(index, ConversationSpeakerLevel.TopicKind, false, Strings());
        Assert.Equal(key, NewSource(root, index).Find(key, ConversationBrowseNodeKind.Topic)?.Key);
    }

    /// <summary>A retired source rejects events for all of its old nodes.</summary>
    [Fact]
    public void RetireStopsContains()
    {
        var source = Script();
        source.Retire();
        Assert.All(Nodes(source.Root), node => Assert.False(source.Contains(node)));
    }

    private static ConversationBrowseSource Script()
    {
        var index = SampleIndex();
        return NewSource(ConversationBrowseTree.ByScript(index, Strings()), index);
    }

    private static ConversationBrowseSource NewSource(ConversationBrowseNode root, ConversationIndex index,
        bool showIds = false) => new(root, index, "Source A", true, showIds, Strings());

    private static IEnumerable<ConversationBrowseNode> Nodes(ConversationBrowseNode node)
    {
        yield return node;
        foreach (var descendant in node.Children.SelectMany(Nodes))
        {
            yield return descendant;
        }
    }
}
