using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.WinUI.Documents;

/// <summary>Retains a native row identity with copied presentation values and exact reference authorization.</summary>
/// <remarks>
///     The owning UI thread may replace immutable presentation values for the same admitted row topology.
///     The native row, ordinal and visual role remain stable; this does not make source documents mutable.
/// </remarks>
internal sealed class StructuredDetailRow
{
    /// <summary>Creates a row without resolving game objects or acquiring a source owner.</summary>
    /// <param name="owner">The retained shared control.</param>
    /// <param name="document">The exact binding, or null for the empty placeholder.</param>
    /// <param name="kind">The native visual role.</param>
    /// <param name="text">The raw or localized row text.</param>
    /// <param name="index">The stable row ordinal within this document.</param>
    /// <param name="value">Optional property value, separate from its label.</param>
    /// <param name="target">Optional source-bound reference.</param>
    /// <param name="sharedText">Whether the text key belongs to the shared catalog.</param>
    internal StructuredDetailRow(StructuredDetailsView owner, StructuredDocument? document,
        StructuredDetailRowKind kind, DocumentText text, int index, DocumentText? value = null,
        InspectionTarget? target = null, bool sharedText = false)
    {
        Owner = owner;
        Document = document;
        Kind = kind;
        Text = text;
        Index = index;
        Value = value;
        Target = target;
        SharedText = sharedText;
    }

    internal StructuredDetailsView Owner { get; }
    internal StructuredDocument? Document { get; private set; }
    internal StructuredDetailRowKind Kind { get; }
    internal DocumentText Text { get; private set; }
    internal DocumentText? Value { get; private set; }
    internal InspectionTarget? Target { get; private set; }
    internal bool SharedText { get; private set; }
    internal int Index { get; }

    /// <summary>Refreshes copied values and binding authority without replacing the row's native container identity.</summary>
    /// <param name="replacement">A row with the same owner, ordinal, role and exact optional reference target.</param>
    /// <exception cref="ArgumentException">The replacement changes the retained row's topology.</exception>
    internal void UpdatePresentation(StructuredDetailRow replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        if (!ReferenceEquals(Owner, replacement.Owner) || Index != replacement.Index || Kind != replacement.Kind ||
            !Equals(Target, replacement.Target))
            throw new ArgumentException("Retained detail rows require unchanged presentation topology.",
                nameof(replacement));
        Document = replacement.Document;
        Text = replacement.Text;
        Value = replacement.Value;
        Target = replacement.Target;
        SharedText = replacement.SharedText;
    }
}
