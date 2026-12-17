// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Dialogue.Browse;

/// <summary>What a browse node stands for.</summary>
public enum ConversationBrowseNodeKind
{
    /// <summary>The tree's only top node: the document.</summary>
    Root,

    /// <summary>An anchor: what runs the lines.</summary>
    Anchor,

    /// <summary>A speaker.</summary>
    Speaker,

    /// <summary>A category that groups topics by their kind word.</summary>
    Category,

    /// <summary>A topic, with the lines in its scope counted.</summary>
    Topic,

    /// <summary>A single line, named by its id.</summary>
    Line,

    /// <summary>A named group of nodes the document does not nest itself.</summary>
    Bucket,

    /// <summary>The topics no anchor lists.</summary>
    Unassigned,
}

/// <summary>What sits between a speaker and its topics in the grouping by speaker.</summary>
public enum ConversationSpeakerLevel
{
    /// <summary>One category per topic kind word.</summary>
    TopicKind,

    /// <summary>The anchor chain, pruned to the speaker's topics.</summary>
    Anchor,
}

/// <summary>How a node's count is made, and how a filter state recomputes it.</summary>
internal enum ConversationBrowseCountRule
{
    /// <summary>The node has no count.</summary>
    None,

    /// <summary>The lines of a topic in the node's scope.</summary>
    Lines,

    /// <summary>The distinct topics below the node.</summary>
    Topics,

    /// <summary>The node's children.</summary>
    Members,
}

/// <summary>
///     One node of a browse tree over a conversation document. The tree is built once per grouping and never changes;
///     a browse source decides which children are shown.
/// </summary>
/// <remarks>Nodes are compared by reference. A topic listed under two anchors is two nodes with the same key.</remarks>
public sealed class ConversationBrowseNode
{
    /// <summary>The children in tree order, filled while the tree is built.</summary>
    private readonly List<ConversationBrowseNode> _children = [];

    /// <summary>Creates a detached node; the tree builders attach it to a parent.</summary>
    /// <param name="kind">What the node stands for.</param>
    /// <param name="name">The node's own name.</param>
    /// <param name="key">The anchor, speaker, topic or line key, or null.</param>
    /// <param name="rule">How the count is made.</param>
    /// <exception cref="ArgumentNullException">The name is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The kind or the rule is not defined.</exception>
    internal ConversationBrowseNode(ConversationBrowseNodeKind kind, string name, ConversationKey? key,
        ConversationBrowseCountRule rule)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (!Enum.IsDefined(rule))
        {
            throw new ArgumentOutOfRangeException(nameof(rule));
        }

        ArgumentNullException.ThrowIfNull(name);
        Kind = kind;
        Name = name;
        Key = key;
        CountRule = rule;
        Children = new ReadOnlyCollection<ConversationBrowseNode>(_children);
    }

    /// <summary>Gets what the node stands for.</summary>
    public ConversationBrowseNodeKind Kind { get; }

    /// <summary>Gets the node's own name, without detail or count.</summary>
    public string Name { get; }

    /// <summary>Gets the detail drawn beside the name, or null.</summary>
    public string? Detail { get; private init; }

    /// <summary>Gets the editor id, shown in place of the name when a source shows ids.</summary>
    public string? EditorId { get; private init; }

    /// <summary>Gets a kind word included in the accessible name but absent from the visible detail, or null.</summary>
    public string? SpokenDetail { get; private init; }

    /// <summary>Gets the anchor, speaker, topic or line key, or null for the root, a category or a bucket.</summary>
    public ConversationKey? Key { get; }

    /// <summary>Gets a topic node's anchor scope, or null when the node counts every line of the topic.</summary>
    public ConversationKey? Scope { get; private init; }

    /// <summary>
    ///     Gets the unfiltered count: the lines in scope for a topic, the distinct topics below any other node, the
    ///     members of a speaker's group; null when the node has none.
    /// </summary>
    public int? Count { get; private set; }

    /// <summary>Gets the children in tree order: the full, unfiltered tree.</summary>
    public IReadOnlyList<ConversationBrowseNode> Children { get; }

    /// <summary>Gets the parent node, or null for the root.</summary>
    public ConversationBrowseNode? Parent { get; private set; }

    /// <summary>Gets how the count is made.</summary>
    internal ConversationBrowseCountRule CountRule { get; }

    /// <inheritdoc />
    public override string ToString() => Name;

    /// <summary>Creates a detached node with its texts.</summary>
    /// <param name="kind">What the node stands for.</param>
    /// <param name="name">The node's own name.</param>
    /// <param name="key">The key, or null.</param>
    /// <param name="rule">How the count is made.</param>
    /// <param name="detail">The detail drawn beside the name, or null.</param>
    /// <param name="editorId">The editor id, or null.</param>
    /// <returns>The node.</returns>
    internal static ConversationBrowseNode Create(ConversationBrowseNodeKind kind, string name, ConversationKey? key,
        ConversationBrowseCountRule rule, string? detail = null, string? editorId = null) =>
        new(kind, name, key, rule) { Detail = detail, EditorId = editorId };

    /// <summary>Creates a detached topic node with its line count.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="scope">The anchor scope, or null for every line.</param>
    /// <param name="lines">The lines in scope.</param>
    /// <param name="detail">The detail drawn beside the name, or null.</param>
    /// <param name="spokenDetail">The kind said but not drawn, or null.</param>
    /// <returns>The node.</returns>
    /// <exception cref="ArgumentNullException">The topic is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line count is negative.</exception>
    internal static ConversationBrowseNode CreateTopic(ConversationTopic topic, ConversationKey? scope, int lines,
        string? detail, string? spokenDetail)
    {
        ArgumentNullException.ThrowIfNull(topic);
        ArgumentOutOfRangeException.ThrowIfNegative(lines);
        return new ConversationBrowseNode(ConversationBrowseNodeKind.Topic, topic.Name, topic.Key,
            ConversationBrowseCountRule.Lines)
        {
            Detail = detail,
            EditorId = topic.EditorId,
            SpokenDetail = spokenDetail,
            Scope = scope,
            Count = lines,
        };
    }

    /// <summary>Attaches a detached node as the last child.</summary>
    /// <param name="child">The node to attach.</param>
    /// <exception cref="ArgumentNullException">The child is null.</exception>
    /// <exception cref="ArgumentException">The child is already attached, or is this node or the root.</exception>
    internal void Add(ConversationBrowseNode child)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (child.Parent is not null || ReferenceEquals(child, this) || child.Kind == ConversationBrowseNodeKind.Root)
        {
            throw new ArgumentException("The node is already attached or cannot be a child.", nameof(child));
        }

        child.Parent = this;
        _children.Add(child);
    }

    /// <summary>Sets the counts of this node and every node below it that counts topics or members.</summary>
    /// <returns>The distinct topic keys at and below this node.</returns>
    internal HashSet<ConversationKey> FinishCounts()
    {
        var topics = new HashSet<ConversationKey>();
        if (Kind == ConversationBrowseNodeKind.Topic && Key is { } key)
        {
            topics.Add(key);
        }

        foreach (var child in _children)
        {
            topics.UnionWith(child.FinishCounts());
        }

        Count = CountRule switch
        {
            ConversationBrowseCountRule.Topics => topics.Count,
            ConversationBrowseCountRule.Members => _children.Count,
            _ => Count,
        };
        return topics;
    }
}
