// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>
///     The rows of an <see cref="AssetTreePane" />'s native tree, as BMT's asset tree keeps them: one
///     <see cref="TreeViewNode" /> per listed node, created when its parent first opens, re-listed when the source's
///     filter changes, and kept while the source stays bound so a row hidden and shown again keeps its expansion. A row
///     whose node the source no longer contains is released with the rows under it, as BMT releases its actor rows
///     when the Actors tab takes its actors back.
/// </summary>
/// <remarks>
///     The registry also keeps a row that left the tree alive: WinUI's tree keeps a removed node in its selection and
///     reads it again at the next selection change (ViewModel::UpdateNodeSelection in Microsoft.UI.Xaml.Controls 3.2.3),
///     so a row it may still hold must not be released before the pane clears the selection. A dropped row is therefore
///     released in BMT's order: the selection is cleared silently first, then the rows leave the tree, then the
///     registry. Use on the UI thread.
/// </remarks>
internal sealed class AssetTreeProjection
{
    /// <summary>How many times a reveal looks for its row's container, as BMT's record and asset trees do.</summary>
    private const int RevealRowAttempts = 3;

    /// <summary>The wait between two looks for the revealed row's container, for the tree's layout pass.</summary>
    private const int RevealRowRetryMs = 100;

    /// <summary>The nodes whose rows are in their parent's row list now (the root's in the tree's).</summary>
    private readonly HashSet<object> _listed = new(ReferenceEqualityComparer.Instance);

    private readonly Dictionary<object, TreeViewNode> _nodes = new(ReferenceEqualityComparer.Instance);

    /// <summary>The open rows a filter left without children, which open again when it lists some.</summary>
    private readonly HashSet<TreeViewNode> _emptied = new(ReferenceEqualityComparer.Instance);

    /// <summary>The rows whose children are being listed again now.</summary>
    private readonly HashSet<TreeViewNode> _relisting = new(ReferenceEqualityComparer.Instance);

    private readonly TreeView _tree;
    private AssetTreeBinding? _binding;

    /// <summary>Takes the pane's native tree, empty.</summary>
    /// <param name="tree">The tree.</param>
    internal AssetTreeProjection(TreeView tree)
    {
        _tree = tree;
    }

    /// <summary>Whether the selection is being changed silently, so the pane raises no event for it.</summary>
    internal bool IsMirroring { get; private set; }

    /// <summary>Clears the selection silently, then removes every row.</summary>
    internal void Clear()
    {
        SelectSilently(null);
        _tree.RootNodes.Clear();
        _nodes.Clear();
        _listed.Clear();
        _emptied.Clear();
        _binding = null;
    }

    /// <summary>
    ///     Changes the tree's selection while <see cref="IsMirroring" /> is set; null empties it. It must be emptied before
    ///     selected rows leave the tree, and the outgoing row is held across the change (see the class remarks).
    /// </summary>
    /// <param name="item">The row to select, or null.</param>
    internal void SelectSilently(TreeViewNode? item)
    {
        var outgoing = _tree.SelectedNode;
        if (ReferenceEquals(outgoing, item))
        {
            return;
        }

        var mirroring = IsMirroring;
        IsMirroring = true;
        try
        {
            _tree.SelectedNode = item;
        }
        finally
        {
            IsMirroring = mirroring;
        }

        GC.KeepAlive(outgoing);
    }

    /// <summary>Attaches a bound source's root row; its children are listed when it opens, or now.</summary>
    /// <param name="binding">The new binding, after <see cref="Clear" />.</param>
    internal void Show(AssetTreeBinding binding)
    {
        _binding = binding;
        var root = NodeFor(binding, binding.Root);
        _tree.RootNodes.Add(root);
        _listed.Add(binding.Root);
        if (binding.StartsExpanded)
        {
            Populate(root, binding.Root);
            root.IsExpanded = true;
        }
    }

    /// <summary>
    ///     Lists a row's children as the source answers now, reusing their rows; nothing changes when they are the same
    ///     objects in the same order. A row with no children listed keeps an expander while the source says more will come.
    ///     The rows of children the source no longer contains are released (see the class remarks). An open row stays open,
    ///     and one the filter leaves without children opens again when it has some.
    /// </summary>
    /// <param name="parent">The row.</param>
    /// <param name="node">Its node.</param>
    internal void Populate(TreeViewNode parent, object node)
    {
        if (_binding is not { } binding)
        {
            return;
        }

        var children = binding.Children(node);
        if (!SameChildren(parent.Children, children))
        {
            var expanded = _emptied.Remove(parent) || parent.IsExpanded;
            _relisting.Add(parent);
            try
            {
                Relist(binding, parent, children);
                if (expanded && children.Count > 0)
                {
                    parent.IsExpanded = true;
                }
            }
            finally
            {
                _relisting.Remove(parent);
            }

            if (expanded && children.Count == 0)
            {
                _emptied.Add(parent);
            }
        }

        parent.HasUnrealizedChildren = children.Count == 0 && binding.HasChildren(node);
    }

    /// <summary>
    ///     Lists an opening row's children, for the tree's Expanding event. WinUI also raises that event for an open row
    ///     while its children are cleared, and when it is opened again after they are listed. Listing them from there
    ///     would add every child twice and never end, so a row that is being listed again is left alone.
    /// </summary>
    /// <param name="row">The row the event names.</param>
    /// <param name="node">Its node.</param>
    /// <returns>False when the row is being listed again and nobody opened it.</returns>
    internal bool ListOpening(TreeViewNode row, object node)
    {
        if (_relisting.Contains(row))
        {
            return false;
        }

        Populate(row, node);
        return true;
    }

    /// <summary>Replaces a row's child rows; WinUI closes an open row when its children are cleared.</summary>
    /// <param name="binding">The current binding.</param>
    /// <param name="parent">The row.</param>
    /// <param name="children">The children the source lists now.</param>
    private void Relist(AssetTreeBinding binding, TreeViewNode parent, IReadOnlyList<object> children)
    {
        var dropped = Unlist(binding, parent);
        parent.Children.Clear();
        Forget(binding, dropped);
        foreach (var child in children)
        {
            parent.Children.Add(NodeFor(binding, child));
            _listed.Add(child);
        }
    }

    /// <summary>
    ///     Re-lists every row that is open or lists children, and gives each other row the expander the source answers
    ///     now. Updates the details of retained rows. The pane restores the selection afterwards.
    /// </summary>
    internal void Reproject()
    {
        if (_binding is not { } binding)
        {
            return;
        }

        foreach (var (node, item) in _nodes.ToArray())
        {
            // A row an earlier re-listing in this pass dropped has left the registry with the rows under it.
            if (!_nodes.TryGetValue(node, out var current) || !ReferenceEquals(current, item))
            {
                continue;
            }

            if (item.IsExpanded || item.Children.Count > 0 || _emptied.Contains(item))
            {
                Populate(item, node);
            }
            else
            {
                item.HasUnrealizedChildren = binding.HasChildren(node);
            }

            if (item.Content is AssetTreeRow row && binding.Contains(node))
            {
                row.RefreshDetails();
            }
        }
    }

    /// <summary>
    ///     Finds a node's row on screen, listing its folders' children first when a gallery selection or a link reaches
    ///     it before they were opened. The folders are listed, not opened.
    /// </summary>
    /// <param name="node">A node of the bound tree.</param>
    /// <returns>The row, or null when the node is not in the tree or the source's filter hides it.</returns>
    internal TreeViewNode? Find(object node)
    {
        if (_binding is not { } binding)
        {
            return null;
        }

        if (_nodes.TryGetValue(node, out var item) && IsListed(binding, node))
        {
            return item;
        }

        if (ReferenceEquals(node, binding.Root) || binding.Parent(node) is not { } parent ||
            Find(parent) is not { } parentItem)
        {
            return null;
        }

        Populate(parentItem, parent);
        return _listed.Contains(node) && _nodes.TryGetValue(node, out item) ? item : null;
    }

    /// <summary>Opens every folder in order until <see cref="OpenLimit" /> rows are listed, or closes every open row.</summary>
    /// <param name="expanded">Whether to open the rows.</param>
    internal void SetAllExpanded(bool expanded)
    {
        if (_binding is not { } binding)
        {
            return;
        }
        if (!expanded)
        {
            foreach (var item in _nodes.Values)
            {
                item.IsExpanded = false;
            }
            _emptied.Clear();
            return;
        }

        var waiting = new Queue<object>([binding.Root]);
        while (waiting.TryDequeue(out var node) && _listed.Count < OpenLimit)
        {
            if (!binding.HasChildren(node) || Find(node) is not { } row)
            {
                continue;
            }
            Populate(row, node);
            row.IsExpanded = true;
            foreach (var child in binding.Children(node))
            {
                waiting.Enqueue(child);
            }
        }
    }

    private const int OpenLimit = 5000;

    /// <summary>Opens one row with its children listed; a row the tree has not laid out yet raises no event that would list them.</summary>
    /// <param name="row">The row.</param>
    /// <param name="node">Its node.</param>
    internal void Expand(TreeViewNode row, object node)
    {
        if (_binding is not { } binding || !binding.HasChildren(node))
        {
            return;
        }
        Populate(row, node);
        row.IsExpanded = true;
    }

    /// <summary>Opens the rows of a node's ancestors up to the root.</summary>
    /// <param name="node">A node of the bound tree.</param>
    internal void ExpandAncestors(object node)
    {
        if (_binding is not { } binding || ReferenceEquals(node, binding.Root))
        {
            return;
        }

        for (var ancestor = binding.Parent(node); ancestor is not null; ancestor = binding.Parent(ancestor))
        {
            if (_nodes.TryGetValue(ancestor, out var row))
            {
                row.IsExpanded = true;
            }

            if (ReferenceEquals(ancestor, binding.Root))
            {
                return;
            }
        }
    }

    /// <summary>Shows a node's committed check state on its row, if it has one.</summary>
    /// <param name="node">The node whose state changed.</param>
    /// <param name="state">The committed state.</param>
    internal void UpdateCheck(object node, bool? state)
    {
        if (_nodes.TryGetValue(node, out var item) && item.Content is AssetTreeRow row)
        {
            row.SetChecked(state);
        }
    }

    /// <summary>Reads every row's check state again, after the source handed over another check owner.</summary>
    internal void RefreshChecks()
    {
        if (_binding is not { } binding)
        {
            return;
        }

        foreach (var item in _nodes.Values)
        {
            if (item.Content is AssetTreeRow row)
            {
                row.SetChecked(binding.CheckState(row.Node));
            }
        }
    }

    /// <summary>
    ///     Brings a revealed row into view. Each of at most <see cref="RevealRowAttempts" /> looks takes the row's
    ///     container and starts its bring-into-view; a look that finds none waits <see cref="RevealRowRetryMs" /> ms for
    ///     the tree's layout. The first look runs after the caller's handler, so the expansions it made are laid out first.
    /// </summary>
    /// <param name="item">The revealed row, selected in the tree.</param>
    /// <param name="stillWanted">False once the row is no longer the reveal's: another selection or another source.</param>
    /// <returns>Whether the row was brought into view; the task never faults.</returns>
    internal async Task<bool> BringIntoViewAsync(TreeViewNode item, Func<bool> stillWanted)
    {
        try
        {
            await Task.Yield();
            for (var attempt = 0; attempt < RevealRowAttempts; attempt++)
            {
                if (!stillWanted())
                {
                    return false;
                }

                if (RealizedRow(item) is { } row)
                {
                    row.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = true });
                    return true;
                }

                await Task.Delay(RevealRowRetryMs);
            }

            return false;
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            // As in BMT, a failed reveal leaves the row where it is; the selection has already changed.
            return false;
        }
    }

    /// <summary>Whether a row's present children are exactly the listed ones, by reference and in order.</summary>
    /// <param name="children">The row's current children.</param>
    /// <param name="listed">The children the source lists now.</param>
    /// <returns>True when nothing needs to change.</returns>
    private static bool SameChildren(IList<TreeViewNode> children, IReadOnlyList<object> listed)
    {
        if (children.Count != listed.Count)
        {
            return false;
        }

        for (var index = 0; index < listed.Count; index++)
        {
            if (children[index].Content is not AssetTreeRow row || !ReferenceEquals(row.Node, listed[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether a node is one of the given nodes or lies under one, by the source's parents.</summary>
    /// <param name="binding">The current binding.</param>
    /// <param name="node">A node the binding has listed.</param>
    /// <param name="tops">The nodes whose subtrees count.</param>
    /// <returns>True when the walk to the root meets one of them.</returns>
    private static bool IsUnder(AssetTreeBinding binding, object node, HashSet<object> tops)
    {
        for (object? current = node; current is not null; current = binding.Parent(current))
        {
            if (tops.Contains(current))
            {
                return true;
            }

            if (ReferenceEquals(current, binding.Root))
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>
    ///     Takes a row's children out of the listing before they leave its row list, and finds those the source no longer
    ///     contains. When the selection is on one of those or on a row under one, it is cleared silently now, before the
    ///     rows leave the tree, as BMT does before it removes its actor rows.
    /// </summary>
    /// <param name="binding">The current binding.</param>
    /// <param name="parent">The row whose children are listed again.</param>
    /// <returns>The nodes of the dropped children, or null when the source still contains every one.</returns>
    private HashSet<object>? Unlist(AssetTreeBinding binding, TreeViewNode parent)
    {
        HashSet<object>? dropped = null;
        foreach (var leaving in parent.Children)
        {
            if (leaving.Content is not AssetTreeRow row)
            {
                continue;
            }

            _listed.Remove(row.Node);
            if (!binding.Contains(row.Node))
            {
                dropped ??= new HashSet<object>(ReferenceEqualityComparer.Instance);
                dropped.Add(row.Node);
            }
        }

        if (dropped is not null && _tree.SelectedNode?.Content is AssetTreeRow selected &&
            IsUnder(binding, selected.Node, dropped))
        {
            SelectSilently(null);
        }

        return dropped;
    }

    /// <summary>
    ///     Releases the rows of dropped nodes and of every node under them, listed or hidden by the filter, once they have
    ///     left the selection and the tree.
    /// </summary>
    /// <param name="binding">The current binding.</param>
    /// <param name="dropped">The dropped nodes, or null when there are none.</param>
    private void Forget(AssetTreeBinding binding, HashSet<object>? dropped)
    {
        if (dropped is null)
        {
            return;
        }

        foreach (var node in _nodes.Keys.ToArray())
        {
            if (IsUnder(binding, node, dropped))
            {
                _emptied.Remove(_nodes[node]);
                _nodes.Remove(node);
                _listed.Remove(node);
            }
        }
    }

    /// <summary>The node's row, created with its expander and check state the first time the node is listed.</summary>
    /// <param name="binding">The current binding.</param>
    /// <param name="node">A node of the bound tree.</param>
    /// <returns>The row.</returns>
    private TreeViewNode NodeFor(AssetTreeBinding binding, object node)
    {
        if (_nodes.TryGetValue(node, out var existing))
        {
            return existing;
        }

        var row = new AssetTreeRow(binding, node, binding.Name(node), binding.CanCheck(node), binding.CheckState(node),
            binding.Glyph(node));
        var item = new TreeViewNode { Content = row, HasUnrealizedChildren = binding.HasChildren(node) };
        _nodes.Add(node, item);
        return item;
    }

    /// <summary>Whether a node and each of its ancestors up to the root are listed now.</summary>
    /// <param name="binding">The current binding.</param>
    /// <param name="node">A node of the bound tree.</param>
    /// <returns>False for a node the filter took out of the tree, or one under such a node.</returns>
    private bool IsListed(AssetTreeBinding binding, object node)
    {
        for (object? current = node; current is not null; current = binding.Parent(current))
        {
            if (!_listed.Contains(current))
            {
                return false;
            }

            if (ReferenceEquals(current, binding.Root))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     The row's container, realized first when the tree has none for it: the tree's own row list scrolls to the
    ///     row's place and a forced layout pass realizes it.
    /// </summary>
    /// <param name="item">A row of the tree.</param>
    /// <returns>The container, or null while the tree has not laid the row out.</returns>
    private UIElement? RealizedRow(TreeViewNode item)
    {
        if (_tree.ContainerFromNode(item) is UIElement realized)
        {
            return realized;
        }

        if (RowList() is not { } list)
        {
            return null;
        }

        list.ScrollIntoView(item);
        _tree.UpdateLayout();
        return _tree.ContainerFromNode(item) as UIElement;
    }

    /// <summary>The tree's row list (the TreeViewList in its template), or null before the template is applied.</summary>
    /// <returns>The list.</returns>
    private ListView? RowList()
    {
        var pending = new Stack<DependencyObject>();
        pending.Push(_tree);
        while (pending.TryPop(out var current))
        {
            if (current is ListView list)
            {
                return list;
            }

            var count = VisualTreeHelper.GetChildrenCount(current);
            for (var child = count - 1; child >= 0; child--)
            {
                pending.Push(VisualTreeHelper.GetChild(current, child));
            }
        }

        return null;
    }
}
