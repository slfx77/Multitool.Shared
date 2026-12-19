// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Records;

/// <summary>A titled group of record rows, drawn under one heading band.</summary>
/// <param name="Title">The heading text, already in the display language.</param>
/// <param name="Fields">The section's rows in display order.</param>
public sealed record RecordSection(string Title, IReadOnlyList<RecordField> Fields)
{
    /// <summary>Gets the optional item count shown after the title, at the end of the heading band.</summary>
    public int? Count { get; init; }

    /// <summary>Gets whether the section starts folded until the reader opens it.</summary>
    /// <remarks>A title the reader opened stays open on the next record, as a title folded by hand stays folded.</remarks>
    public bool IsFoldedByDefault { get; init; }
}
