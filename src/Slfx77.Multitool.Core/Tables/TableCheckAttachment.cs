// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     The check boxes attached to a table: creates its <see cref="TableChecks{TRow}" /> over the known rows for a
///     source opening, replaces or removes them, and publishes their changes on the shown rows.
/// </summary>
/// <typeparam name="TRow">The application's row object, compared by reference.</typeparam>
internal sealed class TableCheckAttachment<TRow> where TRow : class
{
    private readonly TableCheckMode _mode;
    private readonly TablePublisher<TRow> _publisher;
    private readonly ITableRows<TRow> _rows;
    private readonly TableRowTree<TRow> _tree;

    /// <summary>Creates the attachment with no checks attached.</summary>
    /// <param name="mode">Whether parents cover their children.</param>
    /// <param name="tree">The known rows.</param>
    /// <param name="rows">The application's rows, which say whether a row may have children.</param>
    /// <param name="publisher">The publisher of the shown rows.</param>
    internal TableCheckAttachment(TableCheckMode mode, TableRowTree<TRow> tree, ITableRows<TRow> rows,
        TablePublisher<TRow> publisher)
    {
        _mode = mode;
        _tree = tree;
        _rows = rows;
        _publisher = publisher;
    }

    /// <summary>The attached checks, or null.</summary>
    internal TableChecks<TRow>? Checks { get; private set; }

    /// <summary>The attached checks while their source opening is current, or null.</summary>
    internal TableChecks<TRow>? Usable => Checks is { IsRetired: false } checks ? checks : null;

    /// <summary>Attaches checks for a source opening, replacing any attached before; every known row starts unchecked.</summary>
    /// <param name="snapshot">The source opening the rows belong to.</param>
    /// <param name="exportIdentity">A row's export identity, or null for a row nothing is exported for.</param>
    /// <returns>The checks.</returns>
    /// <exception cref="ArgumentException">Two rows have the same export identity, or an identity is foreign.</exception>
    /// <exception cref="InvalidOperationException">The opening was retired.</exception>
    internal TableChecks<TRow> Attach(BrowserSnapshot snapshot, Func<TRow, AssetReference?> exportIdentity)
    {
        var checks = new TableChecks<TRow>(_mode, snapshot, exportIdentity, () => _tree.Roots, _tree.ChildrenOf,
            () => _tree.Version, IsUnloaded);
        _ = checks.Current();
        Release();
        checks.Changed += Checks_Changed;
        Checks = checks;
        _publisher.RefreshCheckStates();
        return checks;
    }

    /// <summary>Removes the checks; shown rows cannot be checked until checks are attached again.</summary>
    internal void Detach()
    {
        if (Release())
        {
            _publisher.RefreshCheckStates();
        }
    }

    /// <summary>Stops following the checks without publishing, when the table is disposed.</summary>
    internal void Stop() => Release();

    /// <summary>Stops following the attached checks.</summary>
    /// <returns>Whether checks were attached.</returns>
    private bool Release()
    {
        if (Checks is not { } checks)
        {
            return false;
        }

        checks.Changed -= Checks_Changed;
        Checks = null;
        return true;
    }

    /// <summary>Whether a row may have children that the table has not loaded.</summary>
    /// <param name="row">A known row.</param>
    private bool IsUnloaded(TRow row) => _rows.CanExpand(row) && !_tree.IsLoaded(row);

    /// <summary>Publishes changed checks on the shown rows; a publication in progress reads them itself.</summary>
    /// <param name="sender">The checks.</param>
    /// <param name="args">Unused.</param>
    private void Checks_Changed(object? sender, EventArgs args)
    {
        if (!_publisher.IsPublishing && ReferenceEquals(sender, Checks))
        {
            _publisher.RefreshCheckStates();
        }
    }
}
