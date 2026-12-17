// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Dialogue.Browse;

/// <summary>
///     A browse tree over a conversation document as an asset tree pane shows it. The tree is fixed; a filter text
///     and a speaker decide which children are listed, and the counts are topic counts.
/// </summary>
/// <remarks>
///     <para>
///         Nothing opens or checks: <see cref="CanOpen" /> and <see cref="CanCheck" /> are false, and the application
///         opens a selection itself. After <see cref="SetFilter" /> or <see cref="SetSpeaker" /> the application asks
///         the pane to refresh. A hidden node still belongs to the source until <see cref="Retire" />.
///     </para>
///     <para>
///         <see cref="Name" /> depends only on the node and <see cref="ShowIds" />, because the pane reads a row's name
///         once. The optional details carry the count and update when the pane refreshes. To switch ids on
///         or off, the application makes a new source over the same root, applies its filter and speaker to it, and
///         binds it.
///     </para>
/// </remarks>
public sealed class ConversationBrowseSource : IBrowserTreeSource<ConversationBrowseNode>
{
    /// <summary>The format joining a node's detail and count.</summary>
    internal const string DetailKey = "Dialogue.Browse.Detail";

    /// <summary>The format of a node's count.</summary>
    internal const string CountKey = "Dialogue.Browse.Count";

    /// <summary>The format for a node's count when some items are hidden.</summary>
    internal const string CountOfKey = "Dialogue.Browse.CountOf";

    /// <summary>The status line for a single topic.</summary>
    internal const string OneTopicKey = "Dialogue.Browse.OneTopic";

    /// <summary>The status line when all topics are shown.</summary>
    internal const string TopicCountKey = "Dialogue.Browse.TopicCount";

    /// <summary>The status line when some topics are hidden.</summary>
    internal const string FilteredTopicsKey = "Dialogue.Browse.FilteredTopics";

    /// <summary>The document's index.</summary>
    private readonly ConversationIndex _index;

    /// <summary>The display catalog.</summary>
    private readonly IStringCatalog _strings;

    /// <summary>The current filter state.</summary>
    private ConversationBrowseFilter _filter;

    /// <summary>The current filter text, or null.</summary>
    private string? _text;

    /// <summary>The current speaker, or null.</summary>
    private ConversationKey? _speaker;

    /// <summary>Whether the source has been retired.</summary>
    private bool _retired;

    /// <summary>Creates a source over a built tree, with nothing filtered.</summary>
    /// <param name="root">The root of a tree built from <paramref name="index" />.</param>
    /// <param name="index">The document's index.</param>
    /// <param name="sourceLabel">The first status line: the opened source's label.</param>
    /// <param name="startsExpanded">Whether the root row starts open.</param>
    /// <param name="showIds">
    ///     Whether <see cref="Name" /> shows the editor id where one exists. Fixed per source: the pane reads a row's
    ///     name once, so a toggle is a new source over the same root and a new bind.
    /// </param>
    /// <param name="strings">The display catalog for the node details.</param>
    /// <exception cref="ArgumentNullException">The root, the index or the catalog is null.</exception>
    /// <exception cref="ArgumentException">
    ///     The label is null, empty or blank, or the node is not a tree's root.
    /// </exception>
    public ConversationBrowseSource(ConversationBrowseNode root, ConversationIndex index, string sourceLabel,
        bool startsExpanded, bool showIds, IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(index);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceLabel);
        ArgumentNullException.ThrowIfNull(strings);
        if (root.Kind != ConversationBrowseNodeKind.Root || root.Parent is not null)
        {
            throw new ArgumentException("The node is not a tree's root.", nameof(root));
        }

        Root = root;
        _index = index;
        SourceLabel = sourceLabel;
        StartsExpanded = startsExpanded;
        ShowIds = showIds;
        _strings = strings;
        _filter = new ConversationBrowseFilter(root, index, text: null, speaker: null);
        FileCount = _filter.FileCount;
        AnchorCount = _filter.AnchorCount;
    }

    /// <summary>Gets whether <see cref="Name" /> shows the editor id where one exists.</summary>
    public bool ShowIds { get; }

    /// <summary>Gets the anchor nodes in the tree.</summary>
    public int AnchorCount { get; }

    /// <summary>Gets the anchor nodes the filter and speaker keep.</summary>
    public int ShownAnchorCount => _filter.ShownAnchorCount;

    /// <inheritdoc />
    public ConversationBrowseNode Root { get; }

    /// <inheritdoc />
    public bool StartsExpanded { get; }

    /// <inheritdoc />
    public string SourceLabel { get; }

    /// <summary>Gets the distinct topics in the tree.</summary>
    public int FileCount { get; }

    /// <summary>Gets the distinct topics the filter and speaker keep.</summary>
    public int ShownFileCount => _filter.ShownFileCount;

    /// <summary>Formats the number of distinct topics shown in the tree.</summary>
    /// <param name="strings">The pane's display catalog.</param>
    public string CountLine(IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        var shown = ShownFileCount;
        if (shown != FileCount)
        {
            return strings.Format(FilteredTopicsKey, shown, FileCount);
        }

        return FileCount == 1 ? strings.GetString(OneTopicKey) : strings.Format(TopicCountKey, FileCount);
    }

    /// <summary>Gets null: nothing in the tree is checked.</summary>
    public AssetCheckSelection<ConversationBrowseNode>? Checks => null;

    /// <summary>Gets null: the tree has no listed level.</summary>
    public ConversationBrowseNode? ListedLevel => null;

    /// <summary>
    ///     Sets the filter text, matched ordinally and ignoring case against each node's name, detail and editor id. A
    ///     node that matches keeps every node below it; any other node is kept when a node below it matches. Names do
    ///     not change; the application then asks the pane to refresh.
    /// </summary>
    /// <param name="text">The text; null, empty or blank shows everything.</param>
    public void SetFilter(string? text)
    {
        _text = text;
        _filter = new ConversationBrowseFilter(Root, _index, _text, _speaker);
    }

    /// <summary>
    ///     Sets the speaker whose lines the tree keeps: a topic is kept when its lines in scope hold one the speaker
    ///     says, and an anchor when it keeps a topic. Names do not change; the application then asks the pane to
    ///     refresh.
    /// </summary>
    /// <param name="speaker">The speaker's key, or null for every speaker.</param>
    public void SetSpeaker(ConversationKey? speaker)
    {
        _speaker = speaker;
        _filter = new ConversationBrowseFilter(Root, _index, _text, _speaker);
    }

    /// <summary>The node's count recomputed over what the filter and speaker keep; zero for a hidden node.</summary>
    /// <param name="node">A node of the tree.</param>
    /// <returns>The kept count, or null when the node has no count.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    public int? KeptCount(ConversationBrowseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return _filter.KeptCount(node);
    }

    /// <summary>
    ///     Finds the first kept node in tree order with the key and kind, else the first hidden one. The application
    ///     passes it to the pane's reveal, which does nothing for a hidden node; the filter and speaker stay as set.
    /// </summary>
    /// <param name="key">The anchor, speaker, topic or line key.</param>
    /// <param name="kind">The node kind.</param>
    /// <returns>The node, or null when the tree has none.</returns>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not defined.</exception>
    public ConversationBrowseNode? Find(ConversationKey key, ConversationBrowseNodeKind kind)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        ConversationBrowseNode? hidden = null;
        var pending = new Stack<ConversationBrowseNode>();
        pending.Push(Root);
        while (pending.TryPop(out var node))
        {
            if (node.Kind == kind && node.Key == key)
            {
                if (_filter.IsKept(node))
                {
                    return node;
                }

                hidden ??= node;
            }

            for (var i = node.Children.Count - 1; i >= 0; i--)
            {
                pending.Push(node.Children[i]);
            }
        }

        return hidden;
    }

    /// <summary>Retires the source: from now on no node belongs to it.</summary>
    public void Retire() => _retired = true;

    /// <inheritdoc />
    public bool Contains(ConversationBrowseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (_retired)
        {
            return false;
        }

        var top = node;
        while (top.Parent is { } parent)
        {
            top = parent;
        }

        return ReferenceEquals(top, Root);
    }

    /// <inheritdoc />
    public IReadOnlyList<ConversationBrowseNode> Children(ConversationBrowseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return _filter.KeptChildren(node);
    }

    /// <inheritdoc />
    public bool HasChildren(ConversationBrowseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        foreach (var child in node.Children)
        {
            if (_filter.IsKept(child))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public ConversationBrowseNode? Parent(ConversationBrowseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.Parent;
    }

    /// <summary>The editor id when ids are shown and the node has one, otherwise the node's name.</summary>
    /// <param name="node">A node of the tree.</param>
    /// <returns>The label, the same for the node for the source's lifetime.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    public string Name(ConversationBrowseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return ShowIds && node.EditorId is { } id ? id : node.Name;
    }

    /// <summary>The node's own detail and its current count, with topic totals shown on the status line.</summary>
    /// <param name="node">A node of the tree.</param>
    public string? Detail(ConversationBrowseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Kind == ConversationBrowseNodeKind.Root || node.Count is not { } total)
        {
            return node.Detail;
        }

        var kept = KeptCount(node);
        var count = kept == total ? _strings.Format(CountKey, total) : _strings.Format(CountOfKey, kept, total);
        return node.Detail is { } detail ? _strings.Format(DetailKey, detail, count) : count;
    }

    /// <summary>The kind word read by assistive technology when the tree does not display it.</summary>
    /// <param name="node">A node of the tree.</param>
    public string? SpokenDetail(ConversationBrowseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.SpokenDetail;
    }

    /// <summary>Whether the node is a level the gallery lists; false for every node.</summary>
    /// <param name="node">A node of the tree.</param>
    /// <returns>False.</returns>
    public bool IsLevel(ConversationBrowseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return false;
    }

    /// <summary>Whether the node's check is enabled; false for every node.</summary>
    /// <param name="node">A node of the tree.</param>
    /// <returns>False.</returns>
    public bool CanCheck(ConversationBrowseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return false;
    }

    /// <summary>Whether the node opens as a container; false for every node.</summary>
    /// <param name="node">A node of the tree.</param>
    /// <returns>False.</returns>
    public bool CanOpen(ConversationBrowseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return false;
    }
}
