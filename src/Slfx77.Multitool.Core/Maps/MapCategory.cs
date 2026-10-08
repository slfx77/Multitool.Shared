// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>One legend category: an invariant identity, a label, an initial visibility and how its markers look.</summary>
/// <remarks>
///     The icon key names consumer artwork resolved by the view; Shared never interprets it. The color is the
///     straight-alpha swatch drawn in the legend and used for markers whose icon key is absent or unresolved.
/// </remarks>
public sealed class MapCategory
{
    /// <summary>Validates and retains one legend category.</summary>
    /// <param name="id">Nonblank invariant identity, unique within its legend and compared ordinally.</param>
    /// <param name="label">Source display name or fallback caption; may be empty.</param>
    /// <param name="color">Straight-alpha RGBA swatch with components between zero and one.</param>
    /// <param name="visibleByDefault">Initial visibility; the view retains later checkbox changes.</param>
    /// <param name="iconKey">Optional consumer icon key, or null to draw the color swatch.</param>
    /// <param name="labelResourceKey">Optional shared resource key resolved live by native controls.</param>
    /// <exception cref="ArgumentNullException">The label is null.</exception>
    /// <exception cref="ArgumentException">An identifier or key is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A color component is invalid or text exceeds its limit.</exception>
    public MapCategory(string id, string label, Vector4 color, bool visibleByDefault = true, string? iconKey = null,
        string? labelResourceKey = null)
    {
        MapValidation.Identifier(id, nameof(id));
        MapValidation.Label(label, nameof(label));
        MapValidation.Color(color, nameof(color));
        MapValidation.OptionalIdentifier(iconKey, nameof(iconKey));
        MapValidation.OptionalIdentifier(labelResourceKey, nameof(labelResourceKey));
        Id = id;
        Label = label;
        Color = color;
        VisibleByDefault = visibleByDefault;
        IconKey = iconKey;
        LabelResourceKey = labelResourceKey;
    }

    /// <summary>Gets the invariant category identity.</summary>
    public string Id { get; }

    /// <summary>Gets the display label.</summary>
    public string Label { get; }

    /// <summary>Gets the straight-alpha swatch color.</summary>
    public Vector4 Color { get; }

    /// <summary>Gets the initial visibility; the active view owns subsequent visibility state.</summary>
    public bool VisibleByDefault { get; }

    /// <summary>Gets the optional consumer icon key used by markers that do not name their own icon.</summary>
    public string? IconKey { get; }

    /// <summary>Gets an optional shared catalog key for live localization; null preserves the source label.</summary>
    public string? LabelResourceKey { get; }
}
