namespace Slfx77.Multitool.Core.Documents;

/// <summary>An immutable named group of properties and plain text lines with explicit localized or raw expressions.</summary>
/// <remarks>The header consumes one row of the containing document's aggregate budget, even when the section is empty.</remarks>
public sealed class DocumentSection
{
    /// <summary>Retains the immutable title and copies bounded ordered properties followed by optional plain text lines.</summary>
    /// <param name="title">The required display title; raw source text is not implicitly localized.</param>
    /// <param name="properties">Required ordered properties; an empty collection is valid.</param>
    /// <param name="lines">Optional ordered body text, displayed after the properties without artificial field labels.</param>
    /// <exception cref="ArgumentNullException">The title or property collection is null.</exception>
    /// <exception cref="ArgumentException">A property or line is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Properties, lines and the header exceed the document row limit.</exception>
    /// <remarks>Lazy enumeration stops at the first excessive row and disposes its enumerator before propagating failure.</remarks>
    public DocumentSection(DocumentText title, IEnumerable<DocumentProperty> properties,
        IEnumerable<DocumentText>? lines = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(properties);
        var copy = new List<DocumentProperty>();
        var propertyRows = 0;
        foreach (var property in properties)
        {
            if (propertyRows == StructuredDocument.MaximumRows - 1)
            {
                throw new ArgumentOutOfRangeException(nameof(properties),
                    "The section exceeds the document row limit.");
            }

            if (property is null)
            {
                throw new ArgumentException("Document sections cannot contain null properties.", nameof(properties));
            }

            if (property.RowCount > StructuredDocument.MaximumRows - 1 - propertyRows)
            {
                throw new ArgumentOutOfRangeException(nameof(properties),
                    "The section exceeds the document row limit.");
            }

            copy.Add(property);
            propertyRows += property.RowCount;
        }

        var lineCopy = new List<DocumentText>();
        if (lines is not null)
        {
            foreach (var line in lines)
            {
                if (propertyRows + lineCopy.Count == StructuredDocument.MaximumRows - 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(lines), "The section exceeds the document row limit.");
                }

                if (line is null)
                {
                    throw new ArgumentException("Document sections cannot contain null lines.", nameof(lines));
                }

                lineCopy.Add(line);
            }
        }

        Title = title;
        Properties = copy.AsReadOnly();
        Lines = lineCopy.AsReadOnly();
        RowCount = 1 + propertyRows + lineCopy.Count;
    }

    /// <summary>Gets the cached header, descendant-property and text-line count.</summary>
    internal int RowCount { get; }

    /// <summary>Gets the immutable title expression, resolved against the current display catalog.</summary>
    public DocumentText Title { get; }

    /// <summary>Gets copied properties in adapter order, retaining their immutable source and label expressions.</summary>
    public IReadOnlyList<DocumentProperty> Properties { get; }

    /// <summary>Gets copied plain text lines in adapter order, resolved against the current display catalog.</summary>
    public IReadOnlyList<DocumentText> Lines { get; }
}
