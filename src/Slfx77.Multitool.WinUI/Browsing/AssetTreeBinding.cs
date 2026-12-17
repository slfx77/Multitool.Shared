// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>
///     One binding of an <see cref="AssetTreePane" /> to an application's tree: the typed source behind an untyped face,
///     because the pane is one non-generic control whose rows carry the application's nodes as objects.
/// </summary>
/// <remarks>
///     The pane makes one binding per <see cref="AssetTreePane.Bind{TNode}" /> and detaches it when another source is
///     bound or the pane is unbound; rows of a detached binding are stale. Use on the UI thread.
/// </remarks>
internal abstract class AssetTreeBinding
{
    /// <summary>The tree's root.</summary>
    internal abstract object Root { get; }

    /// <summary>Whether the root row starts open.</summary>
    internal abstract bool StartsExpanded { get; }

    /// <summary>The first status line.</summary>
    internal abstract string SourceLabel { get; }

    /// <summary>The files in the whole source.</summary>
    internal abstract int FileCount { get; }

    /// <summary>The files the source's filter shows.</summary>
    internal abstract int ShownFileCount { get; }

    /// <summary>The source's localized count line, if supplied.</summary>
    /// <param name="strings">The pane's display catalog.</param>
    internal abstract string? CountLine(IStringCatalog strings);

    /// <summary>Whether a node belongs to the source's current opening and tree.</summary>
    /// <param name="node">A row's node.</param>
    /// <returns>False for a node of another type or opening, or one the source has dropped.</returns>
    internal abstract bool Contains(object node);

    /// <summary>The children a row lists now.</summary>
    /// <param name="node">Any node this binding has listed, hidden and dropped ones included.</param>
    /// <returns>The children in display order.</returns>
    internal abstract IReadOnlyList<object> Children(object node);

    /// <summary>Whether a row shows an expander.</summary>
    /// <param name="node">Any node this binding has listed, hidden and dropped ones included.</param>
    /// <returns>True for an expander.</returns>
    internal abstract bool HasChildren(object node);

    /// <summary>A node's parent, or null for a tree's top.</summary>
    /// <param name="node">A node of this tree.</param>
    /// <returns>The parent.</returns>
    internal abstract object? Parent(object node);

    /// <summary>A node's display name.</summary>
    /// <param name="node">A node of this tree.</param>
    /// <returns>The name.</returns>
    internal abstract string Name(object node);

    /// <summary>A node's icon before its name, or null.</summary>
    /// <param name="node">A node whose row is being made.</param>
    internal abstract string? Glyph(object node);

    /// <summary>The secondary text and the additional spoken text of a current node.</summary>
    /// <param name="node">A node of this tree.</param>
    internal abstract (string? Detail, string? SpokenDetail) Details(object node);

    /// <summary>Whether a row's check is enabled.</summary>
    /// <param name="node">A node whose row is being made.</param>
    /// <returns>True when the node may be checked.</returns>
    internal abstract bool CanCheck(object node);

    /// <summary>Whether the source has checks at all; without them its rows have no check boxes.</summary>
    internal abstract bool HasChecks { get; }

    /// <summary>Whether a node opens as a container.</summary>
    /// <param name="node">A node of this tree.</param>
    /// <returns>True when the application can open it now.</returns>
    internal abstract bool CanOpen(object node);

    /// <summary>The check state a row shows, read from the check owner this binding follows.</summary>
    /// <param name="node">Any node this binding has listed.</param>
    /// <returns>True, false, or null for mixed.</returns>
    internal abstract bool? CheckState(object node);

    /// <summary>Commits a click on a row's box through the source's current check owner.</summary>
    /// <param name="node">The clicked row's node.</param>
    /// <param name="clicked">The box's state after the click.</param>
    /// <returns>Whether the owner took the command.</returns>
    internal abstract bool Toggle(object node, bool? clicked);

    /// <summary>Where Up one level goes inside the tree, from the gallery's level or else the selected row's.</summary>
    /// <param name="selected">The selected row's node, or null.</param>
    /// <returns>The offer; no destination at the root of what was opened.</returns>
    internal abstract BrowserUpOffer<object> UpOffer(object? selected);

    /// <summary>Follows the source's current check owner, if it has changed since the last call.</summary>
    /// <returns>True when the owner changed, so every row's state must be read again.</returns>
    internal abstract bool SyncChecks();

    /// <summary>Stops following the check owner; the binding's rows are stale afterwards.</summary>
    internal abstract void Detach();
}

/// <summary>The typed binding over one application's <see cref="IBrowserTreeSource{TNode}" />.</summary>
/// <typeparam name="TNode">The application's own browse node.</typeparam>
internal sealed class AssetTreeBinding<TNode> : AssetTreeBinding where TNode : class
{
    private readonly Action<object, bool?> _checkChanged;
    private readonly IBrowserTreeSource<TNode> _source;
    private AssetCheckSelection<TNode>? _checks;
    private bool _detached;

    /// <summary>Binds the source and follows its current check owner.</summary>
    /// <param name="source">The application's tree.</param>
    /// <param name="checkChanged">Receives each node whose committed check state changed, with that state.</param>
    internal AssetTreeBinding(IBrowserTreeSource<TNode> source, Action<object, bool?> checkChanged)
    {
        _source = source;
        _checkChanged = checkChanged;
        SyncChecks();
    }

    /// <inheritdoc />
    internal override object Root => _source.Root;

    /// <inheritdoc />
    internal override bool StartsExpanded => _source.StartsExpanded;

    /// <inheritdoc />
    internal override string SourceLabel => _source.SourceLabel;

    /// <inheritdoc />
    internal override int FileCount => _source.FileCount;

    /// <inheritdoc />
    internal override int ShownFileCount => _source.ShownFileCount;

    /// <inheritdoc />
    internal override string? CountLine(IStringCatalog strings) => _source.CountLine(strings);

    /// <inheritdoc />
    internal override bool Contains(object node)
    {
        return !_detached && node is TNode typed && _source.Contains(typed);
    }

    /// <inheritdoc />
    internal override IReadOnlyList<object> Children(object node)
    {
        return _source.Children(Typed(node));
    }

    /// <inheritdoc />
    internal override bool HasChildren(object node)
    {
        return _source.HasChildren(Typed(node));
    }

    /// <inheritdoc />
    internal override object? Parent(object node)
    {
        return _source.Parent(Typed(node));
    }

    /// <inheritdoc />
    internal override string Name(object node)
    {
        return _source.Name(Typed(node));
    }

    /// <inheritdoc />
    internal override string? Glyph(object node)
    {
        return _source.Glyph(Typed(node));
    }

    /// <inheritdoc />
    internal override (string? Detail, string? SpokenDetail) Details(object node)
    {
        var typed = Typed(node);
        return (_source.Detail(typed), _source.SpokenDetail(typed));
    }

    /// <inheritdoc />
    internal override bool HasChecks => _source.Checks is not null;

    internal override bool CanCheck(object node)
    {
        return _source.CanCheck(Typed(node));
    }

    /// <inheritdoc />
    internal override bool CanOpen(object node)
    {
        return node is TNode typed && _source.CanOpen(typed);
    }

    /// <inheritdoc />
    internal override bool? CheckState(object node)
    {
        return BrowserTreeChecks.StateOf(_checks, Typed(node));
    }

    /// <inheritdoc />
    /// <remarks>
    ///     A click is refused while the source's owner is not the one this binding follows: the rows would not hear
    ///     its notifications. The application hands a new owner over through <see cref="AssetTreePane.Refresh" />.
    /// </remarks>
    internal override bool Toggle(object node, bool? clicked)
    {
        var checks = _source.Checks;
        return !_detached && ReferenceEquals(checks, _checks) && node is TNode typed &&
               BrowserTreeChecks.Toggle(checks, typed, clicked);
    }

    /// <inheritdoc />
    internal override BrowserUpOffer<object> UpOffer(object? selected)
    {
        var root = _source.Root;
        var level = _source.ListedLevel ??
                    BrowserLevels.LevelOf(root, selected as TNode, _source.IsLevel, _source.Parent);
        var offer = BrowserLevels.Offer(root, level, _source.Parent, _source.Name);
        return new BrowserUpOffer<object>(offer.Destination, offer.DestinationName);
    }

    /// <inheritdoc />
    internal override bool SyncChecks()
    {
        var current = _detached ? null : _source.Checks;
        if (ReferenceEquals(current, _checks))
        {
            return false;
        }

        if (_checks is { } previous)
        {
            previous.Changed -= OnChecksChanged;
        }

        _checks = current;
        if (current is not null)
        {
            current.Changed += OnChecksChanged;
        }

        return true;
    }

    /// <inheritdoc />
    internal override void Detach()
    {
        _detached = true;
        SyncChecks();
    }

    /// <summary>The node as the source's type; a node of another tree is refused.</summary>
    /// <param name="node">A row's node.</param>
    /// <returns>The typed node.</returns>
    /// <exception cref="ArgumentException">The node is not of the source's type.</exception>
    private static TNode Typed(object node)
    {
        return node as TNode ?? throw new ArgumentException("The node does not belong to this tree.", nameof(node));
    }

    /// <summary>Forwards the owner's final changes to the rows.</summary>
    /// <param name="sender">The check owner.</param>
    /// <param name="args">The committed changes, ancestors included.</param>
    private void OnChecksChanged(object? sender, AssetChecksChangedEventArgs<TNode> args)
    {
        foreach (var change in args.Changes)
        {
            _checkChanged(change.Node, change.IsChecked);
        }
    }
}
