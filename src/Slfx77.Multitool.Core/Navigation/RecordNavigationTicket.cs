// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Navigation;

/// <summary>
///     One navigation request of a record document, fixed when it starts: the source generation it was issued under
///     and its place in the document's request order. A value, never mutated.
/// </summary>
/// <param name="SourceGeneration">The document's source generation when the request started.</param>
/// <param name="Sequence">The request's number in the document's order (the first request is 1).</param>
public readonly record struct RecordNavigationTicket(long SourceGeneration, long Sequence);
