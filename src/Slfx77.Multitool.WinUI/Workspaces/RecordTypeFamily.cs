// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A heading of the record types list and the types under it.</summary>
/// <param name="Name">The heading's display name.</param>
/// <param name="Types">The types in display order.</param>
public sealed record RecordTypeFamily(string Name, IReadOnlyList<RecordTypeItem> Types);

/// <summary>One record type of a source.</summary>
/// <param name="Id">The type's stable identity.</param>
/// <param name="Name">The type's display name.</param>
/// <param name="Count">How many records the source has, or null when unknown.</param>
/// <param name="Hint">Optional hover text, for example the type's four-letter code.</param>
public sealed record RecordTypeItem(string Id, string Name, int? Count = null, string? Hint = null);
