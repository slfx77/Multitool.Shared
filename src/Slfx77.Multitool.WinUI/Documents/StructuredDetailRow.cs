using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.WinUI.Documents;

/// <summary>Retains copied display values and the exact document authorizing an optional reference.</summary>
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
        Owner = owner; Document = document; Kind = kind; Text = text; Index = index;
        Value = value; Target = target; SharedText = sharedText;
    }

    internal StructuredDetailsView Owner { get; }
    internal StructuredDocument? Document { get; }
    internal StructuredDetailRowKind Kind { get; }
    internal DocumentText Text { get; }
    internal DocumentText? Value { get; }
    internal InspectionTarget? Target { get; }
    internal bool SharedText { get; }
    internal int Index { get; }
}
