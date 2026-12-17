// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>
///     The levels of a browser over the application's own tree: the level a node is shown in, and where Up one level
///     goes from a level. Plain functions over the application's delegates, so a window's Up button follows what a unit
///     test checks.
/// </summary>
/// <remarks>
///     A level is a node whose children a browser lists: a folder, and in applications that enter them in place, an
///     archive or a multi-asset file. The root is the top of what the person opened; nothing above it is ever offered.
/// </remarks>
public static class BrowserLevels
{
    /// <summary>
    ///     The level that shows a node: nothing selected is the root, a level node is its own level, and any other
    ///     node is shown by its parent (the root when it has none).
    /// </summary>
    /// <typeparam name="TNode">The application's own browse node.</typeparam>
    /// <param name="root">The top of what was opened.</param>
    /// <param name="node">The node, or null when nothing is selected.</param>
    /// <param name="isLevel">Whether a node's children are listed as a level.</param>
    /// <param name="parent">A node's parent, or null for a tree's top.</param>
    /// <returns>The level.</returns>
    /// <exception cref="ArgumentNullException">The root or a delegate is null.</exception>
    public static TNode LevelOf<TNode>(TNode root, TNode? node, Func<TNode, bool> isLevel, Func<TNode, TNode?> parent)
        where TNode : class
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(isLevel);
        ArgumentNullException.ThrowIfNull(parent);
        if (node is null)
        {
            return root;
        }

        return isLevel(node) ? node : parent(node) ?? root;
    }

    /// <summary>
    ///     What Up one level offers from a level: nothing at the root, even when the root has a parent of its own;
    ///     otherwise the level's parent and its name; nothing when the level has no parent.
    /// </summary>
    /// <typeparam name="TNode">The application's own browse node.</typeparam>
    /// <param name="root">The top of what was opened.</param>
    /// <param name="level">The level the browser shows.</param>
    /// <param name="parent">A node's parent, or null for a tree's top.</param>
    /// <param name="name">A node's display name.</param>
    /// <returns>The offer; <see cref="BrowserUpOffer{TNode}.CanGoUp" /> is false at the top.</returns>
    /// <exception cref="ArgumentNullException">A node or a delegate is null.</exception>
    public static BrowserUpOffer<TNode> Offer<TNode>(TNode root, TNode level, Func<TNode, TNode?> parent,
        Func<TNode, string> name) where TNode : class
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(name);
        if (ReferenceEquals(level, root) || parent(level) is not { } destination)
        {
            return new BrowserUpOffer<TNode>(null, null);
        }

        return new BrowserUpOffer<TNode>(destination, name(destination));
    }
}
