// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Dialogue.Browse;

/// <summary>Builds the browse tree grouped by speaker.</summary>
public static class ConversationSpeakerTree
{
    /// <summary>The name of the bucket holding the lines a speaker may say through a stored filter.</summary>
    internal const string AlsoSaidKey = "Dialogue.Browse.AlsoSaid";

    /// <summary>
    ///     Builds the tree once: root, then the speakers in document order, each holding its topics grouped by kind
    ///     or by anchor; with <paramref name="includeShared" />, a bucket of the topics the speaker may also say, one
    ///     bucket per filter reason inside it; then one bucket per group the adapter made for the speaker.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A topic is listed under a speaker when it holds a line the speaker says. At the
    ///         <see cref="ConversationSpeakerLevel.TopicKind" /> level the topics sit under one category per distinct
    ///         kind word, in first-seen order, and a topic with no kind sits directly under the speaker; its detail is
    ///         its own detail only, since the category already names the kind. At the
    ///         <see cref="ConversationSpeakerLevel.Anchor" /> level they sit under the anchor chain, pruned to the
    ///         speaker's topics, followed by an unassigned node for the speaker's topics no anchor lists.
    ///     </para>
    ///     <para>
    ///         A group's members become speaker, line or topic nodes by target kind; a member of any other kind, or
    ///         one the index does not know, is skipped. A speaker's count is the distinct topics below it; a group's
    ///         count is its members.
    ///     </para>
    /// </remarks>
    /// <param name="index">The document's index.</param>
    /// <param name="level">What sits between a speaker and its topics.</param>
    /// <param name="includeShared">Whether to add the bucket of lines said through a stored filter.</param>
    /// <param name="strings">The display catalog for the bucket names.</param>
    /// <returns>The root node.</returns>
    /// <exception cref="ArgumentNullException">The index or the catalog is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The level is not defined.</exception>
    public static ConversationBrowseNode BySpeaker(ConversationIndex index, ConversationSpeakerLevel level,
        bool includeShared, IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(strings);
        if (!Enum.IsDefined(level))
        {
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        var root = ConversationBrowseTree.CreateRoot(index);
        foreach (var speaker in index.Document.Speakers)
        {
            var node = ConversationBrowseTree.SpeakerNode(speaker, ConversationBrowseCountRule.Topics);
            if (level == ConversationSpeakerLevel.TopicKind)
            {
                AddKindCategories(index, speaker, node);
            }
            else
            {
                AddAnchorChain(index, speaker, node, strings);
            }

            if (includeShared && SharedBucket(index, speaker, strings) is { } shared)
            {
                node.Add(shared);
            }

            foreach (var group in speaker.Groups)
            {
                node.Add(GroupBucket(index, group));
            }

            root.Add(node);
        }

        root.FinishCounts();
        return root;
    }

    /// <summary>
    ///     Lists the speaker's topics under one category per kind word; a topic with no kind sits under the speaker.
    /// </summary>
    /// <param name="index">The document's index.</param>
    /// <param name="speaker">The speaker.</param>
    /// <param name="node">The speaker's node.</param>
    private static void AddKindCategories(ConversationIndex index, ConversationSpeaker speaker,
        ConversationBrowseNode node)
    {
        var categories = new Dictionary<string, ConversationBrowseNode>(StringComparer.Ordinal);
        foreach (var topic in TopicsSaidBy(index, speaker.Key))
        {
            var topicNode = ConversationBrowseTree.TopicNode(index, topic, scope: null, topic.Detail,
                spokenDetail: null);
            if (topic.Kind is not { } kind)
            {
                node.Add(topicNode);
                continue;
            }

            if (!categories.TryGetValue(kind, out var category))
            {
                category = ConversationBrowseNode.Create(ConversationBrowseNodeKind.Category, kind, key: null,
                    ConversationBrowseCountRule.Topics);
                categories.Add(kind, category);
                node.Add(category);
            }

            category.Add(topicNode);
        }
    }

    /// <summary>
    ///     Lists the anchor chain pruned to the topics in which the speaker says a line in that anchor's scope, then
    ///     the speaker's topics no anchor lists.
    /// </summary>
    /// <param name="index">The document's index.</param>
    /// <param name="speaker">The speaker.</param>
    /// <param name="node">The speaker's node.</param>
    /// <param name="strings">The display catalog for the unassigned node's name.</param>
    private static void AddAnchorChain(ConversationIndex index, ConversationSpeaker speaker,
        ConversationBrowseNode node, IStringCatalog strings)
    {
        var key = speaker.Key;
        foreach (var anchor in index.Document.Anchors)
        {
            var anchorNode = ConversationBrowseTree.AnchorNode(index, anchor,
                (topic, scope) => SaysAny(index.LinesOf(topic.Key, scope), key));
            if (anchorNode is not null)
            {
                node.Add(anchorNode);
            }
        }

        var unassigned = ConversationBrowseTree.UnassignedNode(index, strings,
            topic => SaysAny(index.LinesOf(topic.Key), key));
        if (unassigned is not null)
        {
            node.Add(unassigned);
        }
    }

    /// <summary>
    ///     Builds the bucket of topics the speaker may say through a stored filter: one bucket per distinct reason in
    ///     first-seen order, each holding its topics once, detailed by the filter text of the topic's first share.
    /// </summary>
    /// <param name="index">The document's index.</param>
    /// <param name="speaker">The speaker.</param>
    /// <param name="strings">The display catalog for the bucket's name.</param>
    /// <returns>The detached bucket, or null when the speaker has no such line.</returns>
    private static ConversationBrowseNode? SharedBucket(ConversationIndex index, ConversationSpeaker speaker,
        IStringCatalog strings)
    {
        var shares = index.SharesOf(speaker.Key);
        if (shares.Count == 0)
        {
            return null;
        }

        var bucket = ConversationBrowseNode.Create(ConversationBrowseNodeKind.Bucket, strings.GetString(AlsoSaidKey),
            key: null, ConversationBrowseCountRule.Topics);
        var reasons = new Dictionary<string, (ConversationBrowseNode Node, HashSet<ConversationKey> Topics)>(
            StringComparer.Ordinal);
        foreach (var share in shares)
        {
            var reason = share.Match.Reason;
            if (!reasons.TryGetValue(reason, out var entry))
            {
                entry = (ConversationBrowseNode.Create(ConversationBrowseNodeKind.Bucket, reason, key: null,
                    ConversationBrowseCountRule.Topics), new HashSet<ConversationKey>());
                reasons.Add(reason, entry);
                bucket.Add(entry.Node);
            }

            if (entry.Topics.Add(share.Line.Topic) && index.Topic(share.Line.Topic) is { } topic)
            {
                entry.Node.Add(ConversationBrowseTree.TopicNode(index, topic, scope: null, share.Match.Text,
                    spokenDetail: null));
            }
        }

        return bucket;
    }

    /// <summary>Builds one bucket for a speaker's group: speaker, line and topic members in stored order.</summary>
    /// <param name="index">The document's index.</param>
    /// <param name="group">The group.</param>
    /// <returns>The detached bucket, counting its members.</returns>
    private static ConversationBrowseNode GroupBucket(ConversationIndex index, ConversationSpeakerGroup group)
    {
        var bucket = ConversationBrowseNode.Create(ConversationBrowseNodeKind.Bucket, group.Label, key: null,
            ConversationBrowseCountRule.Members);
        foreach (var member in group.Members)
        {
            if (MemberNode(index, member) is { } node)
            {
                bucket.Add(node);
            }
        }

        return bucket;
    }

    /// <summary>Builds the node for one group member by its target kind.</summary>
    /// <param name="index">The document's index.</param>
    /// <param name="member">The member's target.</param>
    /// <returns>The detached node, or null for another kind or an unknown key.</returns>
    private static ConversationBrowseNode? MemberNode(ConversationIndex index, ConversationTarget member) =>
        member.Kind switch
        {
            ConversationTargetKind.Speaker when index.Speaker(member.Key) is { } speaker =>
                ConversationBrowseTree.SpeakerNode(speaker, ConversationBrowseCountRule.None),
            ConversationTargetKind.Line when index.Line(member.Key) is { } line =>
                ConversationBrowseTree.LineNode(line),
            ConversationTargetKind.Topic when index.Topic(member.Key) is { } topic =>
                ConversationBrowseTree.TopicNode(index, topic, scope: null),
            _ => null,
        };

    /// <summary>The topics holding a line the speaker says, each once, in the order of the speaker's lines.</summary>
    /// <param name="index">The document's index.</param>
    /// <param name="speaker">The speaker's key.</param>
    /// <returns>The topics.</returns>
    private static List<ConversationTopic> TopicsSaidBy(ConversationIndex index, ConversationKey speaker)
    {
        var seen = new HashSet<ConversationKey>();
        var topics = new List<ConversationTopic>();
        foreach (var line in index.LinesBy(speaker))
        {
            if (seen.Add(line.Topic) && index.Topic(line.Topic) is { } topic)
            {
                topics.Add(topic);
            }
        }

        return topics;
    }

    /// <summary>Whether any of the lines names the speaker.</summary>
    /// <param name="lines">The lines.</param>
    /// <param name="speaker">The speaker's key.</param>
    /// <returns>True when a line's speaker key equals the key.</returns>
    internal static bool SaysAny(IReadOnlyList<ConversationLine> lines, ConversationKey speaker)
    {
        foreach (var line in lines)
        {
            if (line.Speaker?.Key == speaker)
            {
                return true;
            }
        }

        return false;
    }
}
