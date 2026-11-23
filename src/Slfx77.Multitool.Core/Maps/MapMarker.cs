// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>One point of interest on a map: a map marker, a placed object, an actor, a start point or a lock.</summary>
/// <remarks>
///     A value type, so large marker sets and per-frame source queries need no per-marker allocation. Text fields
///     borrow the adapter's existing strings. <see cref="Id" /> is the adapter's stable numeric identity and doubles as
///     the inspection key: a marker and a world scene instance with the same identity are the same source object, which
///     is how a view keeps one selection across its 2D and 3D presentations. The default value is not a valid marker.
/// </remarks>
public readonly record struct MapMarker
{
    /// <summary>Validates and retains one marker.</summary>
    /// <param name="id">Stable numeric identity, such as a FormID, packed by the adapter when one source object appears twice.</param>
    /// <param name="position">Finite map position.</param>
    /// <param name="label">Display text; may be empty.</param>
    /// <param name="categoryIndex">Ordinal into the document legend, or minus one for an uncategorized marker.</param>
    /// <param name="heading">
    ///     Optional finite rotation in radians from map +X toward map +Y, applied to the footprint and to
    ///     directional icons.
    /// </param>
    /// <param name="footprint">Optional extent relative to the position, rotated by the heading.</param>
    /// <param name="iconKey">Optional consumer icon key overriding the category's icon.</param>
    /// <param name="flags">Source state flags.</param>
    /// <exception cref="ArgumentNullException">The label is null.</exception>
    /// <exception cref="ArgumentException">The icon key is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A value is non-finite, out of range or undefined.</exception>
    public MapMarker(ulong id, MapPoint position, string label, int categoryIndex = -1, double? heading = null,
        MapMarkerFootprint? footprint = null, string? iconKey = null, MapMarkerStates flags = MapMarkerStates.None)
    {
        MapValidation.Point(position, nameof(position));
        MapValidation.Label(label, nameof(label));
        ArgumentOutOfRangeException.ThrowIfLessThan(categoryIndex, -1);
        if (heading is { } angle && !double.IsFinite(angle))
        {
            throw new ArgumentOutOfRangeException(nameof(heading));
        }

        if (footprint is { IsValid: false })
        {
            throw new ArgumentOutOfRangeException(nameof(footprint));
        }

        MapValidation.OptionalIdentifier(iconKey, nameof(iconKey));
        if ((flags & ~(MapMarkerStates.Disabled | MapMarkerStates.ApproximateFootprint)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(flags));
        }

        Id = id;
        Position = position;
        Label = label;
        CategoryIndex = categoryIndex;
        Heading = heading;
        Footprint = footprint;
        IconKey = iconKey;
        Flags = flags;
    }

    /// <summary>Gets the stable numeric identity, also used as the inspection key.</summary>
    public ulong Id { get; }

    /// <summary>Gets the map position.</summary>
    public MapPoint Position { get; }

    /// <summary>Gets the display text; null only for the invalid default value.</summary>
    public string Label { get; }

    /// <summary>Gets the legend ordinal, or minus one for an uncategorized marker.</summary>
    public int CategoryIndex { get; }

    /// <summary>Gets the optional rotation in radians from map +X toward map +Y.</summary>
    public double? Heading { get; }

    /// <summary>Gets the optional extent relative to the position, before the heading rotates it.</summary>
    public MapMarkerFootprint? Footprint { get; }

    /// <summary>Gets the optional consumer icon key; null uses the category's icon.</summary>
    public string? IconKey { get; }

    /// <summary>Gets the source state flags.</summary>
    public MapMarkerStates Flags { get; }

    /// <summary>Gets whether this value was produced by the validating constructor rather than default initialization.</summary>
    internal bool IsInitialized => Label is not null;
}
