// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Presentation.DataTabs;

/// <summary>One Overview count card: a titled group of counts, such as BMT's record categories.</summary>
/// <param name="Title">The card's title: a resource of the window's catalog, or raw text.</param>
/// <param name="Counts">The card's rows in the order shown; rows whose count is zero are left out.</param>
/// <param name="SpansColumns">
///     True for a card shown full width below the three-column grid, as BMT shows the record types it did not parse;
///     false for a card dealt into the grid.
/// </param>
public sealed record OverviewGroup(DocumentText Title, IReadOnlyList<OverviewCount> Counts, bool SpansColumns = false);
