// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Records;

/// <summary>Narrows a long list of record rows to those holding a text, for the filter above a record view's long lists.</summary>
public static class RecordFieldFilter
{
    /// <summary>Keeps the rows whose name, value, note or table cells hold the text, ignoring case, in their order.</summary>
    /// <param name="fields">The rows to narrow.</param>
    /// <param name="text">The text to find; blank keeps every row.</param>
    /// <returns>The rows holding the text, or <paramref name="fields" /> itself when the text is blank.</returns>
    /// <exception cref="ArgumentNullException">The rows are null.</exception>
    public static IReadOnlyList<RecordField> Matching(IReadOnlyList<RecordField> fields, string? text)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (string.IsNullOrWhiteSpace(text))
        {
            return fields;
        }

        var wanted = text.Trim();
        return [.. fields.Where(field => Holds(field.Name) || Holds(field.Value) || Holds(field.Note) || (field.Cells?.Any(Holds) ?? false))];

        bool Holds(string? value) => value is not null && value.Contains(wanted, StringComparison.OrdinalIgnoreCase);
    }
}
