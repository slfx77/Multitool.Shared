// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>
///     The level a browser shows inside the application's own tree: entering a folder, archive or multi-asset file
///     shows its children, Up one level shows the parent, and the root of what was opened is the top.
/// </summary>
/// <typeparam name="TNode">The application's own browse node.</typeparam>
/// <remarks>
///     Create one location per opened source and replace it with the source. Use it on one context, normally the UI
///     thread. It reads the tree only through the application's delegates and owns no node. Entering never loads
///     children: an application that opens an archive or lists a file's members first does that before
///     <see cref="Enter" />, for example through <see cref="BrowserActivator{TNode}" />.
/// </remarks>
public sealed class BrowserLocation<TNode> where TNode : class
{
    /// <summary>The separator between level names in <see cref="DisplayPath" />.</summary>
    private const char PathSeparator = '/';

    private readonly Func<TNode, bool> _isEnterable;
    private readonly Func<TNode, string> _name;
    private readonly Func<TNode, TNode?> _parent;
    private string _displayPath = string.Empty;
    private TNode[] _trail = [];

    /// <summary>Starts at the root without reading any child.</summary>
    /// <param name="root">The top of what was opened: a folder, or an archive opened as the source.</param>
    /// <param name="parent">A node's parent, or null for a tree's top.</param>
    /// <param name="name">A node's display name, one path segment.</param>
    /// <param name="isEnterable">Whether a node is a level the person can enter (folder, archive, multi-asset file).</param>
    /// <exception cref="ArgumentNullException">The root or a delegate is null.</exception>
    public BrowserLocation(TNode root, Func<TNode, TNode?> parent, Func<TNode, string> name,
        Func<TNode, bool> isEnterable)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(isEnterable);
        _parent = parent;
        _name = name;
        _isEnterable = isEnterable;
        Root = root;
        Current = root;
        Track(root);
    }

    /// <summary>The top of what was opened; Up one level is disabled here.</summary>
    public TNode Root { get; }

    /// <summary>The level shown now.</summary>
    public TNode Current { get; private set; }

    /// <summary>Whether the root is shown.</summary>
    public bool IsAtRoot => ReferenceEquals(Current, Root);

    /// <summary>The levels from the root to the current level, root first; a later breadcrumb's segments.</summary>
    public IReadOnlyList<TNode> Trail => _trail;

    /// <summary>The current level as a path from the root, root name first, "/" between levels.</summary>
    public string DisplayPath => _displayPath;

    /// <summary>Where Up one level goes now, with the destination's name for the Up tooltip and help text.</summary>
    public BrowserUpOffer<TNode> UpOffer => BrowserLevels.Offer(Root, Current, _parent, _name);

    /// <summary>Raised on the calling context after the current level changed.</summary>
    public event EventHandler? Changed;

    /// <summary>
    ///     Whether <see cref="Enter" /> would show a node: the root, or an enterable node of this location's tree.
    ///     A node of another tree (a replaced source) is refused.
    /// </summary>
    /// <param name="node">A listed node or a level on the trail.</param>
    /// <returns>True when the node can be shown as a level.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    public bool CanEnter(TNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return ReferenceEquals(node, Root) || (_isEnterable(node) && Contains(node));
    }

    /// <summary>
    ///     Shows a node's children: a folder, archive or file the person double-clicked, or a level on the trail (a
    ///     later breadcrumb segment). A node deeper than one level, listed through Include subfolders, is entered
    ///     directly; Up then shows its own parent.
    /// </summary>
    /// <param name="node">The level to show.</param>
    /// <returns>True when the node is the current level afterwards; false when it cannot be entered.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    public bool Enter(TNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (ReferenceEquals(node, Current))
        {
            return true;
        }

        if (!CanEnter(node))
        {
            return false;
        }

        MoveTo(node);
        return true;
    }

    /// <summary>Shows the current level's parent. At the root it does nothing.</summary>
    /// <returns>The level left, for the browser to select and scroll into view; null at the root.</returns>
    public TNode? GoUp()
    {
        if (IsAtRoot || _parent(Current) is not { } destination)
        {
            return null;
        }

        var left = Current;
        MoveTo(destination);
        return left;
    }

    /// <summary>Whether a node belongs to this location's tree: the root or one of its descendants.</summary>
    /// <param name="node">Any node.</param>
    /// <returns>True when the node's parent chain reaches the root.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    public bool Contains(TNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        for (TNode? ancestor = node; ancestor is not null; ancestor = _parent(ancestor))
        {
            if (ReferenceEquals(ancestor, Root))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Changes the current level, refreshes the trail and path, then notifies.</summary>
    /// <param name="level">A level of this tree.</param>
    private void MoveTo(TNode level)
    {
        Current = level;
        Track(level);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Captures the levels from the root to a level and their joined names.</summary>
    /// <param name="level">The root or one of its descendants.</param>
    private void Track(TNode level)
    {
        var trail = new List<TNode>();
        for (TNode? node = level; node is not null; node = _parent(node))
        {
            trail.Add(node);
            if (ReferenceEquals(node, Root))
            {
                break;
            }
        }

        trail.Reverse();
        _trail = [.. trail];
        _displayPath = string.Join(PathSeparator, trail.Select(_name));
    }
}
