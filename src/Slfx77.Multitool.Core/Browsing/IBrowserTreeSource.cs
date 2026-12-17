// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>
///     The application's tree as an asset tree pane shows it, in its original structure: one root, each node's listed
///     children in display order, and what each node offers (an export check, opening as a container).
/// </summary>
/// <typeparam name="TNode">The application's own browse node, compared by reference.</typeparam>
/// <remarks>
///     <para>
///         The pane reads the source on the UI thread and never changes it. It lists a node's children when the node's
///         row first opens, and again for every row it has listed when the application asks it to refresh: a type filter
///         answers <see cref="Children" /> with the children it shows, and a row it hides keeps its expansion for when it
///         returns.
///     </para>
///     <para>
///         Checks go through <see cref="Checks" />, which owns their three-state propagation. The pane reads the owner
///         when it binds and again on each refresh, so a source whose owner is prepared later hands it over by asking the
///         pane to refresh.
///     </para>
/// </remarks>
public interface IBrowserTreeSource<TNode> where TNode : class
{
    /// <summary>The top of what was opened, the tree's only root row.</summary>
    TNode Root { get; }

    /// <summary>Whether the root row starts open, as BMT opens the root of an archive opened as the source.</summary>
    bool StartsExpanded { get; }

    /// <summary>The first status line under the tree: the opened source's label, shown as it is.</summary>
    string SourceLabel { get; }

    /// <summary>The number of files in the whole source, for the second status line.</summary>
    int FileCount { get; }

    /// <summary>
    ///     The number of those files the source's filter shows; equal to <see cref="FileCount" /> while nothing is hidden.
    ///     A different number makes the second status line read "shown of total".
    /// </summary>
    int ShownFileCount { get; }

    /// <summary>A localized second status line, or null to use the standard file counts.</summary>
    /// <param name="strings">The pane's display catalog.</param>
    string? CountLine(IStringCatalog strings) => null;

    /// <summary>
    ///     The check owner of this opening, or null while the source offers no checks (not prepared yet, or retired).
    ///     Its nodes are this tree's nodes.
    /// </summary>
    AssetCheckSelection<TNode>? Checks { get; }

    /// <summary>
    ///     The level the application's gallery lists now, or null before it lists one. Up one level goes from it; before
    ///     the gallery lists a level, it goes from the selected row's level (<see cref="BrowserLevels.LevelOf{TNode}" />).
    /// </summary>
    TNode? ListedLevel { get; }

    /// <summary>
    ///     Whether a node belongs to this source's current opening. A retired or replaced opening answers false, so a
    ///     late row event is ignored. A node the source has dropped from its tree (as BMT drops a plugin's listed actors
    ///     when the Actors tab takes them back) answers false too: when a refresh no longer lists it, the pane releases
    ///     its row and the rows under it. A node a filter only hides still answers true and keeps its row.
    /// </summary>
    /// <param name="node">A node carried by a row.</param>
    /// <returns>True when the pane may act on it.</returns>
    bool Contains(TNode node);

    /// <summary>The children the row lists now, in display order; a filter leaves out the ones it hides.</summary>
    /// <param name="node">
    ///     Any node this source has listed since the pane bound it, including one the filter now hides or the source
    ///     has dropped.
    /// </param>
    /// <returns>The children; empty for a file, and for a node whose children arrive later.</returns>
    IReadOnlyList<TNode> Children(TNode node);

    /// <summary>
    ///     Whether the row shows an expander: the node has children to list now, or will list some once the application
    ///     has gathered them (as BMT lists a plugin's actors after the row first opens).
    /// </summary>
    /// <param name="node">
    ///     Any node this source has listed since the pane bound it, including one the filter now hides or the source
    ///     has dropped.
    /// </param>
    /// <returns>True for an expander.</returns>
    bool HasChildren(TNode node);

    /// <summary>A node's parent, or null for a tree's top.</summary>
    /// <param name="node">
    ///     A node of the tree: any node this source has listed since the pane bound it, including one it has dropped,
    ///     or a node the application passes to the pane.
    /// </param>
    /// <returns>The parent.</returns>
    TNode? Parent(TNode node);

    /// <summary>The node's display name: the row's label and the place Up one level names.</summary>
    /// <param name="node">A node of the tree.</param>
    /// <returns>The name.</returns>
    string Name(TNode node);

    /// <summary>Optional secondary text shown after the name and included in the row's accessible name.</summary>
    /// <param name="node">A listed node still in the source. The pane reads this again when it refreshes.</param>
    string? Detail(TNode node) => null;

    /// <summary>Optional additional text included only in the row's accessible name.</summary>
    /// <param name="node">A listed node still in the source. The pane reads this again when it refreshes.</param>
    string? SpokenDetail(TNode node) => null;

    /// <summary>Optional icon before the name, one character of the platform's symbol font, such as a folder's.</summary>
    /// <param name="node">A node the pane lists; it is asked once, when the node's row is made.</param>
    string? Glyph(TNode node) => null;

    /// <summary>Whether a node is a level the gallery lists, such as a folder; a file shows in its parent's.</summary>
    /// <param name="node">A node of the tree.</param>
    /// <returns>True for a level.</returns>
    bool IsLevel(TNode node);

    /// <summary>Whether the row's check is enabled (BMT: every node but a plugin's listed actors).</summary>
    /// <param name="node">A node the pane lists; it is asked once, when the node's row is made.</param>
    /// <returns>True when the person may check the node.</returns>
    bool CanCheck(TNode node);

    /// <summary>
    ///     Whether Open archive, and a double-click on the row, open the node as a container: an archive, a disc image,
    ///     an installer set.
    /// </summary>
    /// <param name="node">The selected or double-clicked node.</param>
    /// <returns>True when the application can open it now.</returns>
    bool CanOpen(TNode node);
}
