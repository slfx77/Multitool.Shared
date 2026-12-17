// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Presentation.DataTabs;

/// <summary>One row of an Overview count card: what is counted and how many the source holds.</summary>
/// <param name="Label">
///     What is counted, such as a record type: a resource of the window's catalog, or raw text for a name the source
///     gives.
/// </param>
/// <param name="Count">How many; a row whose count is zero is not shown.</param>
public sealed record OverviewCount(DocumentText Label, long Count)
{
    /// <summary>What the count opens when it is clicked, such as a record type, or null for a count that is no link.</summary>
    public object? Target { get; init; }
}
