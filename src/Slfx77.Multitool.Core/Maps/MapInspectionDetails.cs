using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Copied descriptive properties and an optional highlight extent for a selected map occurrence.</summary>
public sealed class MapInspectionDetails
{
    /// <summary>Copies bounded property text without retaining application records or mutable collections.</summary>
    public MapInspectionDetails(string displayName, IReadOnlyList<KeyValuePair<string, string>> properties,
        MapRectangle? bounds = null)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        if (bounds is { } extent)
        {
            MapValidation.Rectangle(extent, nameof(bounds));
        }

        Properties = MapValidation.Copy(properties, MapLimits.MaximumProperties, nameof(properties));
        foreach (var property in Properties)
        {
            if (property.Key is null || property.Value is null)
            {
                throw new ArgumentException("Inspection property names and values cannot be null.", nameof(properties));
            }
        }

        DisplayName = displayName;
        Bounds = bounds;
    }

    /// <summary>Gets the resolved human-readable title.</summary>
    public string DisplayName { get; }

    /// <summary>Gets copied display properties in provider order.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Properties { get; }

    /// <summary>Gets optional map bounds for highlighting or framing.</summary>
    public MapRectangle? Bounds { get; }

    /// <summary>Adapts copied map properties to native structured presentation for the caller's exact occurrence.</summary>
    /// <param name="target">The current map selection already authorized by its provider and source owner.</param>
    /// <returns>A bounded immutable document borrowing the same target and domain, without navigation links.</returns>
    /// <exception cref="ArgumentNullException">The target is null.</exception>
    /// <remarks>
    ///     Legacy captions and values are already resolved display text and remain raw expressions.
    ///     The caller refreshes them after a language change. This method does not authorize selection,
    ///     acquire a source, infer references, or change the map's separate highlight bounds.
    /// </remarks>
    public StructuredDocument ToDocument(InspectionTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new StructuredDocument(target.Domain, DocumentText.Raw(DisplayName), target,
            properties: Properties.Select(static property => new DocumentProperty(
                DocumentText.Raw(property.Key), DocumentText.Raw(property.Value))));
    }
}
