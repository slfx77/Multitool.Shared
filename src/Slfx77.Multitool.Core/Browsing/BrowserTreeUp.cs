// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>
///     What an asset tree's Up one level does, as BMT's Explore &gt; Assets decides it: inside the tree, the
///     <see cref="BrowserLevels.Offer{TNode}" /> of the level shown; at the tree's root, or with no tree shown, the way
///     back out of an opened container when there is one. A plain function, so the window's button and Alt+Up follow
///     what a unit test checks.
/// </summary>
public static class BrowserTreeUp
{
    /// <summary>
    ///     Up one level's choice. With no tree shown it leaves the container when there is a folder to go back to, and is
    ///     hidden otherwise (null). With a tree: the level's parent; at the tree's root, the folder the container was
    ///     opened from; else nothing (shown, disabled).
    /// </summary>
    /// <typeparam name="TNode">The application's own browse node.</typeparam>
    /// <param name="treeOffer">The tree's offer from the level shown, or null when no tree is shown.</param>
    /// <param name="containerExitName">
    ///     The name of the folder the opened container was opened from (the way back out of it), or null outside one.
    /// </param>
    /// <returns>The choice, or null to hide Up one level.</returns>
    public static BrowserTreeUpChoice<TNode>? Choose<TNode>(BrowserUpOffer<TNode>? treeOffer,
        string? containerExitName) where TNode : class
    {
        if (treeOffer is null)
        {
            return containerExitName is null ? null : Leave<TNode>(containerExitName);
        }

        if (treeOffer.CanGoUp)
        {
            return new BrowserTreeUpChoice<TNode>(true, treeOffer.Destination, treeOffer.DestinationName);
        }

        if (containerExitName is null)
        {
            return new BrowserTreeUpChoice<TNode>(false, null, null);
        }

        return Leave<TNode>(containerExitName);
    }

    /// <summary>The choice to leave the opened container for the folder that holds it.</summary>
    /// <typeparam name="TNode">The application's own browse node.</typeparam>
    /// <param name="containerExitName">That folder's name.</param>
    /// <returns>The choice.</returns>
    private static BrowserTreeUpChoice<TNode> Leave<TNode>(string containerExitName) where TNode : class
    {
        return new BrowserTreeUpChoice<TNode>(true, null, containerExitName);
    }
}
