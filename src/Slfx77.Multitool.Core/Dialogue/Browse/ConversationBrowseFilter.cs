// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Dialogue.Browse;

/// <summary>
///     One filter state over a fixed browse tree: which nodes are kept, and the counts recomputed over them. Built once
///     per state; the tree's nodes are never changed.
/// </summary>
/// <remarks>
///     <para>
///         The speaker rule keeps a topic node when the lines in its scope hold one the speaker says, a line node when
///         the line names the speaker, and a speaker node of a group always. Any other node is kept when it keeps a
///         child, so an anchor with no topics is hidden while a speaker is set.
///     </para>
///     <para>
///         The text rule matches the name, detail or editor id, ordinally and ignoring case. A node that matches keeps
///         every node below it that the speaker rule keeps; any other node is kept when a node below it matches. The
///         root is always kept.
///     </para>
/// </remarks>
internal sealed class ConversationBrowseFilter
{
    /// <summary>The kept nodes.</summary>
    private readonly HashSet<ConversationBrowseNode> _kept = new(ReferenceEqualityComparer.Instance);

    /// <summary>The nodes the speaker rule keeps; null while no speaker is set.</summary>
    private readonly HashSet<ConversationBrowseNode>? _spoken;

    /// <summary>The kept count of every node with a count.</summary>
    private readonly Dictionary<ConversationBrowseNode, int> _keptCounts = new(ReferenceEqualityComparer.Instance);

    /// <summary>The document's index.</summary>
    private readonly ConversationIndex _index;

    /// <summary>The speaker the script grouping's chip names, or null.</summary>
    private readonly ConversationKey? _speaker;

    /// <summary>The trimmed filter text, or null for no text filter.</summary>
    private readonly string? _text;

    /// <summary>Computes the kept nodes and counts of one state.</summary>
    /// <param name="root">The tree's root.</param>
    /// <param name="index">The document's index.</param>
    /// <param name="text">The filter text; null, empty or blank filters nothing.</param>
    /// <param name="speaker">The speaker to keep, or null for every speaker.</param>
    /// <exception cref="ArgumentNullException">The root or the index is null.</exception>
    public ConversationBrowseFilter(ConversationBrowseNode root, ConversationIndex index, string? text,
        ConversationKey? speaker)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(index);
        _index = index;
        _speaker = speaker;
        _text = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (speaker is not null)
        {
            _spoken = new HashSet<ConversationBrowseNode>(ReferenceEqualityComparer.Instance);
            MarkSpoken(root);
        }

        Visit(root, matched: false);
        _kept.Add(root);
        var shownTopics = new HashSet<ConversationKey>();
        var allTopics = new HashSet<ConversationKey>();
        CountKept(root, shownTopics, allTopics);
        FileCount = allTopics.Count;
        ShownFileCount = shownTopics.Count;
    }

    /// <summary>Gets the distinct topic keys in the tree.</summary>
    public int FileCount { get; }

    /// <summary>Gets the distinct topic keys among the kept topic nodes.</summary>
    public int ShownFileCount { get; }

    /// <summary>Gets the anchor nodes in the tree.</summary>
    public int AnchorCount { get; private set; }

    /// <summary>Gets the kept anchor nodes.</summary>
    public int ShownAnchorCount { get; private set; }

    /// <summary>Whether a node is kept in this state.</summary>
    /// <param name="node">A node of the tree.</param>
    /// <returns>True when kept.</returns>
    public bool IsKept(ConversationBrowseNode node) => _kept.Contains(node);

    /// <summary>The node's kept children in tree order.</summary>
    /// <param name="node">A node of the tree.</param>
    /// <returns>The kept children; empty when none.</returns>
    public IReadOnlyList<ConversationBrowseNode> KeptChildren(ConversationBrowseNode node)
    {
        List<ConversationBrowseNode>? kept = null;
        foreach (var child in node.Children)
        {
            if (_kept.Contains(child))
            {
                (kept ??= []).Add(child);
            }
        }

        if (kept is null)
        {
            return [];
        }

        return kept;
    }

    /// <summary>The node's count recomputed over what this state keeps; zero for a hidden node.</summary>
    /// <param name="node">A node of the tree.</param>
    /// <returns>The kept count, or null when the node has no count.</returns>
    public int? KeptCount(ConversationBrowseNode node)
    {
        if (node.Count is null)
        {
            return null;
        }

        return _keptCounts.TryGetValue(node, out var count) ? count : 0;
    }

    /// <summary>Marks the nodes the speaker rule keeps, bottom up.</summary>
    /// <param name="node">The subtree's top.</param>
    /// <returns>True when the speaker rule keeps the node.</returns>
    private bool MarkSpoken(ConversationBrowseNode node)
    {
        var anyChild = false;
        foreach (var child in node.Children)
        {
            anyChild |= MarkSpoken(child);
        }

        var spoken = node.Kind switch
        {
            ConversationBrowseNodeKind.Root => true,
            ConversationBrowseNodeKind.Topic => node.Key is { } topic &&
                ConversationSpeakerTree.SaysAny(_index.LinesOf(topic, node.Scope), _speaker!),
            ConversationBrowseNodeKind.Line => node.Key is { } line && _index.Line(line)?.Speaker?.Key == _speaker,
            ConversationBrowseNodeKind.Speaker when node.CountRule == ConversationBrowseCountRule.None => true,
            _ => anyChild,
        };
        if (spoken)
        {
            _spoken!.Add(node);
        }

        return spoken;
    }

    /// <summary>Applies the text and speaker rules to a subtree.</summary>
    /// <param name="node">The subtree's top.</param>
    /// <param name="matched">Whether a node above matched the text.</param>
    /// <returns>True when the node is kept.</returns>
    private bool Visit(ConversationBrowseNode node, bool matched)
    {
        var spoken = _spoken is null || _spoken.Contains(node);
        var selfMatched = matched || _text is null || Matches(node);
        var anyChild = false;
        foreach (var child in node.Children)
        {
            anyChild |= Visit(child, selfMatched);
        }

        var kept = selfMatched ? spoken : anyChild;
        if (kept)
        {
            _kept.Add(node);
        }

        return kept;
    }

    /// <summary>Whether the node's name, detail or editor id holds the filter text.</summary>
    /// <param name="node">The node.</param>
    /// <returns>True on a match.</returns>
    private bool Matches(ConversationBrowseNode node) =>
        node.Name.Contains(_text!, StringComparison.OrdinalIgnoreCase) ||
        node.Detail?.Contains(_text!, StringComparison.OrdinalIgnoreCase) == true ||
        node.EditorId?.Contains(_text!, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Records the kept counts of a subtree and gathers its topic keys.</summary>
    /// <param name="node">The subtree's top.</param>
    /// <param name="shown">The kept topic keys found so far in the whole tree.</param>
    /// <param name="all">Every topic key found so far in the whole tree.</param>
    /// <returns>The distinct topic keys of the kept topic nodes at and below the node.</returns>
    private HashSet<ConversationKey> CountKept(ConversationBrowseNode node, HashSet<ConversationKey> shown,
        HashSet<ConversationKey> all)
    {
        var kept = _kept.Contains(node);
        var keptTopics = new HashSet<ConversationKey>();
        if (node.Kind == ConversationBrowseNodeKind.Topic && node.Key is { } key)
        {
            all.Add(key);
            if (kept)
            {
                shown.Add(key);
                keptTopics.Add(key);
            }
        }

        if (node.Kind == ConversationBrowseNodeKind.Anchor)
        {
            AnchorCount++;
            ShownAnchorCount += kept ? 1 : 0;
        }

        var keptChildren = 0;
        foreach (var child in node.Children)
        {
            var childTopics = CountKept(child, shown, all);
            if (kept && _kept.Contains(child))
            {
                keptChildren++;
                keptTopics.UnionWith(childTopics);
            }
        }

        if (kept && node.Count is { } count)
        {
            _keptCounts[node] = node.CountRule switch
            {
                ConversationBrowseCountRule.Lines => KeptLines(node, count),
                ConversationBrowseCountRule.Members => keptChildren,
                _ => keptTopics.Count,
            };
        }

        return kept ? keptTopics : [];
    }

    /// <summary>A topic node's lines in scope that the speaker says, or all of them while no speaker is set.</summary>
    /// <param name="node">The topic node.</param>
    /// <param name="count">The node's unfiltered count.</param>
    /// <returns>The kept line count.</returns>
    private int KeptLines(ConversationBrowseNode node, int count)
    {
        if (_speaker is null || node.Key is not { } topic)
        {
            return count;
        }

        var kept = 0;
        foreach (var line in _index.LinesOf(topic, node.Scope))
        {
            kept += line.Speaker?.Key == _speaker ? 1 : 0;
        }

        return kept;
    }
}
