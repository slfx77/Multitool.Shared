// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>One flat water surface over a map-aligned rectangle, such as one exterior cell's water.</summary>
/// <remarks>
///     The footprint is in the scene's map coordinates and the height is a signed distance along
///     <see cref="WorldSceneDocument.MapPlaneNormal" /> in document units: the surface point over map point <c>p</c> is
///     the world point that <c>Coordinates.TryToWorld</c> gives for <c>p</c>, plus <c>MapPlaneNormal * Height</c>. For a
///     north-up map of a Z-up world the height is simply world Z. A scene holding water needs a coordinate space with a
///     world mapping. The material key is opaque to Shared and names the consumer's water appearance.
/// </remarks>
public sealed class WorldSceneWaterPlane
{
    /// <summary>Validates and retains one water surface.</summary>
    /// <param name="id">The adapter's stable numeric identity, such as the owning cell's identity.</param>
    /// <param name="footprint">The covered map rectangle.</param>
    /// <param name="height">The finite signed height along the map plane normal, in document units.</param>
    /// <param name="materialKey">Optional opaque appearance key; null uses the renderer's default water.</param>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The footprint is uninitialized or the height is not finite.</exception>
    public WorldSceneWaterPlane(ulong id, MapRectangle footprint, double height, string? materialKey = null)
    {
        MapValidation.Rectangle(footprint, nameof(footprint));
        if (!double.IsFinite(height))
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        MapValidation.OptionalIdentifier(materialKey, nameof(materialKey));
        Id = id;
        Footprint = footprint;
        Height = height;
        MaterialKey = materialKey;
    }

    /// <summary>Gets the stable numeric identity.</summary>
    public ulong Id { get; }

    /// <summary>Gets the covered map rectangle.</summary>
    public MapRectangle Footprint { get; }

    /// <summary>Gets the signed height along the map plane normal, in document units.</summary>
    public double Height { get; }

    /// <summary>Gets the optional opaque appearance key.</summary>
    public string? MaterialKey { get; }
}
