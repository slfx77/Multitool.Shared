namespace Slfx77.Multitool.Core.Documents;

/// <summary>An immutable name/value row whose source data and display labels have explicit localization behavior.</summary>
public sealed class DocumentProperty
{
    /// <summary>Retains non-null immutable label and value expressions.</summary>
    /// <param name="name">The display field name.</param>
    /// <param name="value">The display value or invariant source text.</param>
    /// <exception cref="ArgumentNullException">Either text expression is null.</exception>
    public DocumentProperty(DocumentText name, DocumentText value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        Name = name;
        Value = value;
    }

    /// <summary>Gets the field's immutable display name.</summary>
    public DocumentText Name { get; }

    /// <summary>Gets the field's immutable value.</summary>
    public DocumentText Value { get; }
}
