using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Documents;

/// <summary>A labeled reference with an optional exact navigable source occurrence.</summary>
public sealed class DocumentReference
{
    /// <summary>Retains display text and optional navigation identity; the containing document validates the domain.</summary>
    /// <param name="label">The display label, including unresolved-reference descriptions.</param>
    /// <param name="target">The exact occurrence, or null when no navigation is available.</param>
    /// <exception cref="ArgumentNullException">The label is null.</exception>
    public DocumentReference(DocumentText label, InspectionTarget? target = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        Label = label;
        Target = target;
    }

    /// <summary>Gets the immutable reference label.</summary>
    public DocumentText Label { get; }

    /// <summary>Gets the exact navigable target, or null for a display-only reference.</summary>
    public InspectionTarget? Target { get; }
}
