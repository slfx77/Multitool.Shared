using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Describes one exact layer occurrence and its incoming selection default independently of source objects.</summary>
public sealed class LayerSelectionOption
{
    /// <summary>Retains immutable display expressions and a stable ordinal identity without evaluating or localizing them.</summary>
    /// <param name="id">Nonblank machine identity; case and surrounding whitespace are preserved.</param>
    /// <param name="label">Immutable source caption or resource expression.</param>
    /// <param name="isSelected">The incoming default; a bound controller owns the current selection decision.</param>
    /// <param name="description">Optional immutable metadata or accessible description.</param>
    /// <exception cref="ArgumentNullException">The identity or label is null.</exception>
    /// <exception cref="ArgumentException">The identity is empty or whitespace.</exception>
    public LayerSelectionOption(string id, DocumentText label, bool isSelected = true, DocumentText? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(label);
        Id = id;
        Label = label;
        IsSelected = isSelected;
        Description = description;
    }

    /// <summary>Gets the adapter's case-sensitive occurrence identity, independent of display names.</summary>
    public string Id { get; }

    /// <summary>Gets the immutable caption expression resolved by the presentation's current catalog.</summary>
    public DocumentText Label { get; }

    /// <summary>Gets the replacement default rather than the bound controller's current decision.</summary>
    public bool IsSelected { get; }

    /// <summary>Gets optional immutable metadata shared by visible and accessible presentation.</summary>
    public DocumentText? Description { get; }
}
