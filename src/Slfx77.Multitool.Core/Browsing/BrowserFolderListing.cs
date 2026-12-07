// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>
///     What a browser lists at a level of the application's own tree, with and without Include subfolders: the
///     level's own children in their order, then, with subfolders included, each subfolder's non-folder children,
///     depth first, subfolders in order. Only folders are traversed; an archive or multi-asset file stays one row
///     even when its children are loaded. The listing without subfolders is always the first rows of the listing with
///     them.
/// </summary>
/// <remarks>
///     The functions only read the tree through the application's delegates and keep no state, so they may run on a
///     worker for a large tree, provided the child lists do not change meanwhile. <see cref="Build{TNode}" /> returns a
///     new array that the caller owns: a lazily realizing tile collection can adopt it as its display order without
///     copying.
/// </remarks>
public static class BrowserFolderListing
{
    /// <summary>How many rows are visited between two cancellation checks.</summary>
    private const int CancellationStride = 4096;

    /// <summary>Lists a level in display order.</summary>
    /// <typeparam name="TNode">The application's own browse node.</typeparam>
    /// <param name="level">The level shown: a folder, or a container the application entered in place.</param>
    /// <param name="children">A node's children in display order; empty when none are loaded.</param>
    /// <param name="isFolder">Whether a node is a folder, the only kind Include subfolders traverses.</param>
    /// <param name="includeSubfolders">Whether files of subfolders are listed after the level's own children.</param>
    /// <param name="cancellationToken">Stops a long listing between two rows.</param>
    /// <returns>A new array of the listed nodes; the level itself is never listed.</returns>
    /// <exception cref="ArgumentNullException">The level or a delegate is null.</exception>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    public static TNode[] Build<TNode>(TNode level, Func<TNode, IReadOnlyList<TNode>> children,
        Func<TNode, bool> isFolder, bool includeSubfolders, CancellationToken cancellationToken = default)
        where TNode : class
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(children);
        ArgumentNullException.ThrowIfNull(isFolder);
        cancellationToken.ThrowIfCancellationRequested();
        var listing = new List<TNode>();
        var pending = new Stack<TNode>();
        pending.Push(level);
        var visited = 0;
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            var items = children(current);
            for (var index = 0; index < items.Count; index++)
            {
                if (++visited % CancellationStride == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var child = items[index];
                if (ReferenceEquals(current, level) || !isFolder(child))
                {
                    listing.Add(child);
                }
            }

            if (!includeSubfolders)
            {
                break;
            }

            // Pushed in reverse so the first subfolder is listed first.
            for (var index = items.Count - 1; index >= 0; index--)
            {
                if (isFolder(items[index]))
                {
                    pending.Push(items[index]);
                }
            }
        }

        return [.. listing];
    }

    /// <summary>
    ///     Whether <see cref="Build{TNode}" /> lists a node at a level, without building the listing: a direct child
    ///     always; with subfolders included, also a non-folder whose ancestors up to the level are all folders.
    /// </summary>
    /// <typeparam name="TNode">The application's own browse node.</typeparam>
    /// <param name="level">The level shown.</param>
    /// <param name="node">Any node of the same tree.</param>
    /// <param name="parent">A node's parent, or null for a tree's top.</param>
    /// <param name="isFolder">Whether a node is a folder.</param>
    /// <param name="includeSubfolders">Whether subfolder files are listed.</param>
    /// <returns>Whether the level's listing contains the node.</returns>
    /// <exception cref="ArgumentNullException">A node or a delegate is null.</exception>
    public static bool IsListed<TNode>(TNode level, TNode node, Func<TNode, TNode?> parent,
        Func<TNode, bool> isFolder, bool includeSubfolders) where TNode : class
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(isFolder);
        var direct = parent(node);
        if (ReferenceEquals(direct, level))
        {
            return true;
        }

        if (!includeSubfolders || direct is null || isFolder(node))
        {
            return false;
        }

        for (var ancestor = direct; ancestor is not null; ancestor = parent(ancestor))
        {
            if (ReferenceEquals(ancestor, level))
            {
                return true;
            }

            if (!isFolder(ancestor))
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether Include subfolders changes what a level lists, so its check box is shown: the level has a folder
    ///     child. The choice is kept while it is hidden and applies again at the next level with a subfolder.
    /// </summary>
    /// <typeparam name="TNode">The application's own browse node.</typeparam>
    /// <param name="level">The level shown.</param>
    /// <param name="children">A node's children; empty when none are loaded.</param>
    /// <param name="isFolder">Whether a node is a folder.</param>
    /// <returns>True when at least one child is a folder.</returns>
    /// <exception cref="ArgumentNullException">The level or a delegate is null.</exception>
    public static bool HasSubfolder<TNode>(TNode level, Func<TNode, IReadOnlyList<TNode>> children,
        Func<TNode, bool> isFolder) where TNode : class
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(children);
        ArgumentNullException.ThrowIfNull(isFolder);
        var items = children(level);
        for (var index = 0; index < items.Count; index++)
        {
            if (isFolder(items[index]))
            {
                return true;
            }
        }

        return false;
    }
}
