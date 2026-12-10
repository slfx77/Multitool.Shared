// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>The application's rows for one table: the roots, each row's children, checkability and status.</summary>
/// <typeparam name="TRow">The application's row object, compared by reference.</typeparam>
/// <remarks>
///     Use on the presentation thread. Each row object appears once in the whole tree. Children are asked for only when a
///     row is expanded (or when a refresh restores an expanded row), and only once until <see cref="RowsChanged" />.
///     A value change needs no event: the table reads values when it sorts, and the sort is applied again on request.
/// </remarks>
public interface ITableRows<TRow> where TRow : class
{
    /// <summary>The top-level rows in source order; a flat list supplies every row here.</summary>
    IReadOnlyList<TRow> Roots { get; }

    /// <summary>Whether a row may have children; a row that says so shows an expander until its children load empty.</summary>
    /// <param name="row">A row of the table.</param>
    /// <returns>Whether the row can be expanded.</returns>
    bool CanExpand(TRow row);

    /// <summary>Loads a row's children in source order; slow work belongs on a worker, and the result returns to the caller's context.</summary>
    /// <param name="row">An expandable row.</param>
    /// <param name="cancellationToken">Cancelled when the table refreshes or is disposed.</param>
    /// <returns>The children; an empty list when the row has none.</returns>
    ValueTask<IReadOnlyList<TRow>> ChildrenAsync(TRow row, CancellationToken cancellationToken);

    /// <summary>Whether the row's check box can be changed.</summary>
    /// <param name="row">A row of the table.</param>
    /// <returns>Whether the check is enabled.</returns>
    bool CanCheck(TRow row);

    /// <summary>Why a row's check is disabled, shown as the check's tooltip, or null when there is nothing to say.</summary>
    /// <param name="row">A row of the table.</param>
    /// <returns>The localized reason, or null.</returns>
    string? CheckBlockedReason(TRow row);

    /// <summary>The row's status for the status column, or null for none.</summary>
    /// <param name="row">A row of the table.</param>
    /// <returns>The status, or null.</returns>
    TableStatus? Status(TRow row);

    /// <summary>Optional second line under a section header in a table using <see cref="TableExpansion.Groups" />.</summary>
    /// <param name="row">The section's header row.</param>
    string? GroupDetail(TRow row) => null;

    /// <summary>Raised on the presentation thread after the roots or any row's children changed.</summary>
    event EventHandler? RowsChanged;
}
