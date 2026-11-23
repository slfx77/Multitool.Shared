using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Documents;

/// <summary>A bounded immutable structured or script detail view over an existing inspection domain.</summary>
/// <remarks>
///     Source identities are borrowed markers. This value owns copied rows, not source leases,
///     navigation state, record objects, readers, or a controller.
/// </remarks>
public sealed class StructuredDocument
{
    /// <summary>
    ///     Maximum aggregate rows across facts, references, properties, section headers, all descendant properties and section
    ///     lines.
    /// </summary>
    public const int MaximumRows = 65_536;

    /// <summary>Copies bounded rows and validates every navigable occurrence against the exact document domain.</summary>
    /// <param name="domain">The existing source/catalog/occurrence identity.</param>
    /// <param name="title">The required display title.</param>
    /// <param name="target">Optional occurrence represented by the detail view.</param>
    /// <param name="caption">Optional secondary display text.</param>
    /// <param name="facts">Optional summary name/value rows.</param>
    /// <param name="links">Optional outgoing labeled references.</param>
    /// <param name="incoming">Optional incoming labeled references.</param>
    /// <param name="properties">Optional detailed name/value rows.</param>
    /// <param name="text">Optional source text or another explicit display expression.</param>
    /// <param name="note">Optional diagnostics or contextual note.</param>
    /// <param name="sections">Optional named groups; every header, property and line consumes the shared row budget.</param>
    /// <exception cref="ArgumentNullException">The domain or title is null.</exception>
    /// <exception cref="ArgumentException">Rows contain nulls or a target belongs to another domain.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The aggregate row limit is exceeded.</exception>
    /// <remarks>
    ///     Enumeration is bounded, including lazy sources; exceeding the limit fails rather than truncating.
    ///     Iterator failures propagate after disposing the active enumerator, without publishing a partial document.
    /// </remarks>
    public StructuredDocument(InspectionDomain domain, DocumentText title, InspectionTarget? target = null,
        DocumentText? caption = null, IEnumerable<DocumentProperty>? facts = null,
        IEnumerable<DocumentReference>? links = null, IEnumerable<DocumentReference>? incoming = null,
        IEnumerable<DocumentProperty>? properties = null, DocumentText? text = null, DocumentText? note = null,
        IEnumerable<DocumentSection>? sections = null)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(title);
        RequireDomain(target, domain, nameof(target));
        var rows = 0;
        Facts = CopyRows(facts, ref rows, nameof(facts));
        Links = CopyRows(links, ref rows, nameof(links));
        Incoming = CopyRows(incoming, ref rows, nameof(incoming));
        Properties = CopyRows(properties, ref rows, nameof(properties));
        Sections = CopySections(sections, ref rows);
        foreach (var reference in Links)
        {
            RequireDomain(reference.Target, domain, nameof(links));
        }

        foreach (var reference in Incoming)
        {
            RequireDomain(reference.Target, domain, nameof(incoming));
        }

        Domain = domain;
        Title = title;
        Target = target;
        Caption = caption;
        Text = text;
        Note = note;
    }

    /// <summary>Gets the exact source/catalog identity for interpreting every navigation target.</summary>
    public InspectionDomain Domain { get; }

    /// <summary>Gets the immutable primary title.</summary>
    public DocumentText Title { get; }

    /// <summary>Gets the optional source occurrence represented by the document.</summary>
    public InspectionTarget? Target { get; }

    /// <summary>Gets optional secondary display text.</summary>
    public DocumentText? Caption { get; }

    /// <summary>Gets copied summary properties in adapter order.</summary>
    public IReadOnlyList<DocumentProperty> Facts { get; }

    /// <summary>Gets copied outgoing references in adapter order.</summary>
    public IReadOnlyList<DocumentReference> Links { get; }

    /// <summary>Gets copied incoming references in adapter order.</summary>
    public IReadOnlyList<DocumentReference> Incoming { get; }

    /// <summary>Gets copied detailed properties in adapter order.</summary>
    public IReadOnlyList<DocumentProperty> Properties { get; }

    /// <summary>Gets copied named property and text groups in adapter order; omitted sections produce an empty collection.</summary>
    public IReadOnlyList<DocumentSection> Sections { get; }

    /// <summary>Gets optional source text; raw expressions remain invariant across language changes.</summary>
    public DocumentText? Text { get; }

    /// <summary>Gets an optional diagnostic or contextual note.</summary>
    public DocumentText? Note { get; }

    /// <summary>Consumes at most the remaining row budget plus one item and snapshots successful enumeration.</summary>
    /// <typeparam name="T">An immutable document row type.</typeparam>
    /// <param name="source">Optional ordered row producer.</param>
    /// <param name="rows">Aggregate number of rows admitted so far.</param>
    /// <param name="parameter">The public collection parameter for validation errors.</param>
    /// <returns>An immutable row collection; null input produces an empty collection.</returns>
    /// <exception cref="ArgumentException">The producer yields a null row.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Enumeration exceeds the document's aggregate limit.</exception>
    private static IReadOnlyList<T> CopyRows<T>(IEnumerable<T>? source, ref int rows, string parameter) where T : class
    {
        if (source is null)
        {
            return Array.Empty<T>();
        }

        var copy = new List<T>();
        foreach (var row in source)
        {
            if (rows == MaximumRows)
            {
                throw new ArgumentOutOfRangeException(parameter, "The document exceeds the row limit.");
            }

            if (row is null)
            {
                throw new ArgumentException("Document collections cannot contain null rows.", parameter);
            }

            var required = row is DocumentProperty property ? property.RowCount : 1;
            if (required > MaximumRows - rows)
            {
                throw new ArgumentOutOfRangeException(parameter, "The document exceeds the row limit.");
            }

            copy.Add(row);
            rows += required;
        }

        return copy.AsReadOnly();
    }

    /// <summary>Copies named groups while charging empty headers, properties and lines against the remaining aggregate budget.</summary>
    /// <param name="sections">Optional ordered immutable groups, including lazy sources.</param>
    /// <param name="rows">Aggregate rows already admitted across the other document groups.</param>
    /// <returns>An immutable section list; absent sections preserve the existing empty behavior.</returns>
    /// <exception cref="ArgumentException">A section is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A section would exceed the remaining document row limit.</exception>
    private static IReadOnlyList<DocumentSection> CopySections(IEnumerable<DocumentSection>? sections, ref int rows)
    {
        if (sections is null)
        {
            return Array.Empty<DocumentSection>();
        }

        var copy = new List<DocumentSection>();
        foreach (var section in sections)
        {
            if (rows == MaximumRows)
            {
                throw new ArgumentOutOfRangeException(nameof(sections), "The document exceeds the row limit.");
            }

            if (section is null)
            {
                throw new ArgumentException("Document collections cannot contain null sections.", nameof(sections));
            }

            var required = section.RowCount;
            if (required > MaximumRows - rows)
            {
                throw new ArgumentOutOfRangeException(nameof(sections), "The document exceeds the row limit.");
            }

            copy.Add(section);
            rows += required;
        }

        return copy.AsReadOnly();
    }

    /// <summary>Rejects equal-looking source markers from another binding or generation.</summary>
    /// <param name="target">Optional navigable occurrence.</param>
    /// <param name="domain">The exact containing domain.</param>
    /// <param name="parameter">The public parameter containing the occurrence.</param>
    /// <exception cref="ArgumentException">The occurrence is foreign to the document.</exception>
    private static void RequireDomain(InspectionTarget? target, InspectionDomain domain, string parameter)
    {
        if (target is not null && !ReferenceEquals(target.Domain, domain))
        {
            throw new ArgumentException("Every document target must belong to the exact containing inspection domain.",
                parameter);
        }
    }
}
