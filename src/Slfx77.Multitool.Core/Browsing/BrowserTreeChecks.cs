// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>
///     The asset tree's three-state check rule over an <see cref="AssetCheckSelection{TNode}" />: what a row's box shows,
///     and what a click on it commits. Plain functions, so the window's boxes follow what a unit test checks.
/// </summary>
/// <remarks>
///     A native three-state box cycles unchecked, checked, mixed. A click that lands on checked checks the node and its
///     descendants; one that lands on unchecked or on the mixed step clears them, as BMT's asset tree does. Propagation to
///     ancestors and descendants is the owner's. The table checks' <c>TableChecks.SetChecked</c> applies the same rule
///     to a table's rows over a check owner they build themselves.
/// </remarks>
public static class BrowserTreeChecks
{
    /// <summary>The state a row's box shows: the owner's committed state, or unchecked without one.</summary>
    /// <typeparam name="TNode">The application's own browse node.</typeparam>
    /// <param name="checks">The source's check owner, or null while it offers none.</param>
    /// <param name="node">The row's node.</param>
    /// <returns>True, false, or null for mixed; false when the owner does not hold the node.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    public static bool? StateOf<TNode>(AssetCheckSelection<TNode>? checks, TNode node) where TNode : class
    {
        ArgumentNullException.ThrowIfNull(node);
        if (checks is null || !checks.ContainsNode(node))
        {
            return false;
        }

        return checks.GetState(node);
    }

    /// <summary>
    ///     Commits a click on a row's box: checked checks the node and its descendants, anything else clears them.
    ///     Nothing changes without an owner, for a retired opening or for a node the owner does not hold.
    /// </summary>
    /// <typeparam name="TNode">The application's own browse node.</typeparam>
    /// <param name="checks">The source's current check owner, or null while it offers none.</param>
    /// <param name="node">The clicked row's node.</param>
    /// <param name="clicked">The box's state after the click; null is the native mixed step.</param>
    /// <returns>Whether the owner took the command.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    public static bool Toggle<TNode>(AssetCheckSelection<TNode>? checks, TNode node, bool? clicked) where TNode : class
    {
        ArgumentNullException.ThrowIfNull(node);
        if (checks is null || checks.Snapshot.CancellationToken.IsCancellationRequested || !checks.ContainsNode(node))
        {
            return false;
        }

        checks.SetChecked(checks.Snapshot, node, clicked ?? false);
        return true;
    }
}
