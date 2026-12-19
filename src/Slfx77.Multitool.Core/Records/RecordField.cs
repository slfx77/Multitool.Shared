// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Code;

namespace Slfx77.Multitool.Core.Records;

/// <summary>One named value of a record, with optional child rows, a navigation target and a code presentation.</summary>
/// <remarks>
///     A plain immutable model. It holds display text and a host-defined target only, never a source, a reader or a
///     control, so the same value can be built on any thread and shown by a record view later.
/// </remarks>
/// <param name="Name">The row's label. An empty name lets the value start where the names start.</param>
/// <param name="Value">The row's display value, or its summary when the row has children.</param>
public sealed record RecordField(string Name, string Value)
{
    /// <summary>Gets the rows shown under this one while it is expanded, in display order.</summary>
    /// <remarks>A row with children is drawn with a chevron and builds them on its first expansion.</remarks>
    public IReadOnlyList<RecordField> Children { get; init; } = [];

    /// <summary>Gets the host-defined navigation target. A non-null target draws the value as a link.</summary>
    /// <remarks>The view never inspects the object; it hands it back when the link is invoked.</remarks>
    public object? LinkTarget { get; init; }

    /// <summary>Gets the optional tooltip and accessible help text of the link.</summary>
    public string? LinkToolTip { get; init; }

    /// <summary>Gets whether a row with children starts expanded.</summary>
    public bool IsExpandedByDefault { get; init; }

    /// <summary>Gets whether the value is code, drawn in a monospace block under the row's label.</summary>
    public bool IsCode { get; init; }

    /// <summary>The language a code value is colored in.</summary>
    public CodeLanguage CodeLanguage { get; init; }

    /// <summary>Whether the view's owner has more to show under the row, such as a texture's picture. The row then opens.</summary>
    public bool HasDetail { get; init; }

    /// <summary>The columns of a table row, the first holding the link, or null for an ordinary row of a name and a value.</summary>
    public IReadOnlyList<string>? Cells { get; init; }

    /// <summary>The links of a table row's columns, by column; a null or missing entry draws that column as text.</summary>
    /// <remarks>The first column takes <see cref="LinkTarget" /> when its own entry is missing or null.</remarks>
    public IReadOnlyList<object?>? CellLinks { get; init; }

    /// <summary>Whether the name is the link and the value a fact about it, such as a count or a rank in a list of records.</summary>
    public bool IsNameLink { get; init; }

    /// <summary>A short muted note behind the value, such as where it comes from, or null.</summary>
    public string? Note { get; init; }

    /// <summary>The value's share of its maximum, drawn as a bar beside the text, or null for text alone.</summary>
    public (double Value, double Maximum)? Meter { get; init; }

    /// <summary>The color shown beside the text as 0xRRGGBB, or null for text alone.</summary>
    public int? Color { get; init; }

    /// <summary>The number of items the row holds, drawn at the row's right edge, or null for none.</summary>
    public int? Count { get; init; }

    /// <summary>Whether the row is a heading line inside a list: its name in strong text, with its <see cref="Count" /> if any.</summary>
    public bool IsHeading { get; init; }

    /// <summary>Finds the link of one column of a table row.</summary>
    /// <param name="column">The column's index in <see cref="Cells" />.</param>
    /// <returns>The column's own link, the row's link for the first column, or null.</returns>
    public object? CellLink(int column)
    {
        if (CellLinks is { } links && column >= 0 && column < links.Count && links[column] is { } own)
        {
            return own;
        }

        return column == 0 ? LinkTarget : null;
    }
}
