namespace Slfx77.Multitool.Core.Documents;

/// <summary>An immutable named group of structured properties with explicit localized or raw text expressions.</summary>
/// <remarks>The header consumes one row of the containing document's aggregate budget, even when the section is empty.</remarks>
public sealed class DocumentSection
{
    /// <summary>Retains the immutable title and copies a bounded ordered property collection.</summary>
    /// <param name="title">The required display title; raw source text is not implicitly localized.</param>
    /// <param name="properties">Required ordered properties; an empty collection is valid.</param>
    /// <exception cref="ArgumentNullException">The title or property collection is null.</exception>
    /// <exception cref="ArgumentException">A property is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Properties plus the header exceed the document row limit.</exception>
    /// <remarks>Lazy enumeration stops at the first excessive property and disposes its enumerator before propagating failure.</remarks>
    public DocumentSection(DocumentText title, IEnumerable<DocumentProperty> properties)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(properties);
        var copy = new List<DocumentProperty>();
        foreach (var property in properties)
        {
            if (copy.Count == StructuredDocument.MaximumRows - 1)
                throw new ArgumentOutOfRangeException(nameof(properties), "The section exceeds the document row limit.");
            if (property is null)
                throw new ArgumentException("Document sections cannot contain null properties.", nameof(properties));
            copy.Add(property);
        }
        Title = title;
        Properties = copy.AsReadOnly();
    }

    /// <summary>Gets the immutable title expression, resolved against the current display catalog.</summary>
    public DocumentText Title { get; }

    /// <summary>Gets copied properties in adapter order, retaining their immutable source and label expressions.</summary>
    public IReadOnlyList<DocumentProperty> Properties { get; }
}
