namespace Slfx77.Multitool.Core.Maps;

/// <summary>Copied descriptive properties and an optional highlight extent for a selected map occurrence.</summary>
public sealed class MapInspectionDetails
{
    /// <summary>Copies bounded property text without retaining application records or mutable collections.</summary>
    public MapInspectionDetails(string displayName, IReadOnlyList<KeyValuePair<string, string>> properties, MapRectangle? bounds = null)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        if (bounds is { } extent) MapValidation.Rectangle(extent, nameof(bounds));
        Properties = MapValidation.Copy(properties, MapLimits.MaximumProperties, nameof(properties));
        foreach (var property in Properties)
        {
            if (property.Key is null || property.Value is null)
                throw new ArgumentException("Inspection property names and values cannot be null.", nameof(properties));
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
}
