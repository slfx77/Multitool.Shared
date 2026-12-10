// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Dialogue.Browse;

/// <summary>
///     Builds the browse tree that follows the document's own anchors, and the node pieces both groupings share.
/// </summary>
public static class ConversationBrowseTree
{
    /// <summary>The name of the node that holds the topics no anchor lists.</summary>
    internal const string UnassignedKey = "Dialogue.Browse.Unassigned";

    /// <summary>
    ///     Builds the tree once: root, then the top anchors in document order with child anchors nested under them,
    ///     then an unassigned node last when any topic is listed by no anchor.
    /// </summary>
    /// <remarks>
    ///     Under each anchor its child anchors come first, then its topics in stored order. A topic node's scope is
    ///     that anchor and its count is the lines in that scope, so a topic listed by two anchors is two nodes with one
    ///     key.
    ///     An anchor's count is the distinct topics under it, its children's included.
    /// </remarks>
    /// <param name="index">The document's index.</param>
    /// <param name="strings">The display catalog for the unassigned node's name.</param>
    /// <returns>The root node.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static ConversationBrowseNode ByScript(ConversationIndex index, IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(strings);
        var root = CreateRoot(index);
        foreach (var anchor in index.Document.Anchors)
        {
            if (AnchorNode(index, anchor, keep: null) is { } node)
            {
                root.Add(node);
            }
        }

        if (UnassignedNode(index, strings, keep: null) is { } unassigned)
        {
            root.Add(unassigned);
        }

        root.FinishCounts();
        return root;
    }

    /// <summary>Creates the root node, named by the document's title.</summary>
    /// <param name="index">The document's index.</param>
    /// <returns>The detached root.</returns>
    internal static ConversationBrowseNode CreateRoot(ConversationIndex index) =>
        ConversationBrowseNode.Create(ConversationBrowseNodeKind.Root, index.Document.Title, key: null,
            ConversationBrowseCountRule.Topics);

    /// <summary>
    ///     Builds an anchor node with its child anchors and topics. With a keep rule, topics it rejects are left out,
    ///     and an anchor left with no topic below it is left out too.
    /// </summary>
    /// <param name="index">The document's index.</param>
    /// <param name="anchor">The anchor.</param>
    /// <param name="keep">Which topics to list under which anchor key, or null for every topic.</param>
    /// <returns>The detached node, or null when the keep rule leaves nothing under it.</returns>
    internal static ConversationBrowseNode? AnchorNode(ConversationIndex index, ConversationAnchor anchor,
        Func<ConversationTopic, ConversationKey, bool>? keep)
    {
        var node = ConversationBrowseNode.Create(ConversationBrowseNodeKind.Anchor, anchor.Name, anchor.Key,
            ConversationBrowseCountRule.Topics, editorId: anchor.EditorId);
        foreach (var child in anchor.Children)
        {
            if (AnchorNode(index, child, keep) is { } childNode)
            {
                node.Add(childNode);
            }
        }

        foreach (var topic in index.TopicsOf(anchor.Key))
        {
            if (keep is null || keep(topic, anchor.Key))
            {
                node.Add(TopicNode(index, topic, anchor.Key));
            }
        }

        return keep is not null && node.Children.Count == 0 ? null : node;
    }

    /// <summary>Builds the node holding the topics no anchor lists, each counting every line.</summary>
    /// <param name="index">The document's index.</param>
    /// <param name="strings">The display catalog for the node's name.</param>
    /// <param name="keep">Which topics to list, or null for every one.</param>
    /// <returns>The detached node, or null when it would hold no topic.</returns>
    internal static ConversationBrowseNode? UnassignedNode(ConversationIndex index, IStringCatalog strings,
        Func<ConversationTopic, bool>? keep)
    {
        ConversationBrowseNode? node = null;
        foreach (var topic in index.Unassigned)
        {
            if (keep is not null && !keep(topic))
            {
                continue;
            }

            node ??= ConversationBrowseNode.Create(ConversationBrowseNodeKind.Unassigned,
                strings.GetString(UnassignedKey), key: null, ConversationBrowseCountRule.Topics);
            node.Add(TopicNode(index, topic, scope: null));
        }

        return node;
    }

    /// <summary>
    ///     Builds a topic node outside a kind category: the detail is the topic's own detail, else its kind when the
    ///     kind is drawn; a kind that is not drawn is kept as the spoken detail.
    /// </summary>
    /// <param name="index">The document's index.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="scope">The anchor scope, or null for every line.</param>
    /// <returns>The detached node.</returns>
    internal static ConversationBrowseNode TopicNode(ConversationIndex index, ConversationTopic topic,
        ConversationKey? scope) =>
        TopicNode(index, topic, scope, topic.Detail ?? (topic.ShowsKind ? topic.Kind : null),
            topic.ShowsKind ? null : topic.Kind);

    /// <summary>Builds a topic node with the given detail texts.</summary>
    /// <param name="index">The document's index.</param>
    /// <param name="topic">The topic.</param>
    /// <param name="scope">The anchor scope, or null for every line.</param>
    /// <param name="detail">The detail drawn beside the name, or null.</param>
    /// <param name="spokenDetail">The kind said but not drawn, or null.</param>
    /// <returns>The detached node.</returns>
    internal static ConversationBrowseNode TopicNode(ConversationIndex index, ConversationTopic topic,
        ConversationKey? scope, string? detail, string? spokenDetail) =>
        ConversationBrowseNode.CreateTopic(topic, scope, index.LinesOf(topic.Key, scope).Count, detail,
            spokenDetail);

    /// <summary>Builds a line node, named by the line's editor id, its record's text or its key.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The detached node, with no count.</returns>
    internal static ConversationBrowseNode LineNode(ConversationLine line) =>
        ConversationBrowseNode.Create(ConversationBrowseNodeKind.Line,
            line.EditorId ?? line.Origin?.Record?.Text ?? line.Key.Value, line.Key, ConversationBrowseCountRule.None,
            editorId: line.EditorId);

    /// <summary>Builds a speaker node with its detail and editor id.</summary>
    /// <param name="speaker">The speaker.</param>
    /// <param name="rule">How the count is made: topics for a grouping's speaker, none for a group member.</param>
    /// <returns>The detached node.</returns>
    internal static ConversationBrowseNode SpeakerNode(ConversationSpeaker speaker, ConversationBrowseCountRule rule) =>
        ConversationBrowseNode.Create(ConversationBrowseNodeKind.Speaker, speaker.Name, speaker.Key, rule,
            speaker.Detail, speaker.EditorId);
}
