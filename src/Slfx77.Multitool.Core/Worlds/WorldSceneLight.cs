// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>One light of a world scene, in the scene's document coordinates and units.</summary>
/// <remarks>
///     Color is linear RGB and may exceed one; <see cref="Intensity" /> is the source's separate multiplier (a fade),
///     kept apart so neither value is baked into the other. A consumer renderer that needs more source detail (falloff
///     exponents, flicker, shadow flags) resolves it through <see cref="Id" />; a light with a placed model is also an
///     instance carrying the same identity.
/// </remarks>
public sealed class WorldSceneLight
{
    /// <summary>Validates and retains the values of one of the factory methods.</summary>
    /// <param name="id">The stable numeric identity.</param>
    /// <param name="kind">The geometric form.</param>
    /// <param name="color">Nonnegative finite linear RGB.</param>
    /// <param name="intensity">Nonnegative finite multiplier.</param>
    /// <param name="position">The finite position of a point or spot light.</param>
    /// <param name="direction">The finite nonzero direction of a directional or spot light.</param>
    /// <param name="range">The optional positive reach.</param>
    /// <param name="coneAngle">The full cone angle of a spot light.</param>
    /// <param name="flags">Source state flags.</param>
    private WorldSceneLight(ulong id, WorldLightKind kind, Vector3 color, float intensity, Vector3? position,
        Vector3? direction, float? range, float? coneAngle, WorldElementStates flags)
    {
        WorldValidation.Flags(flags, nameof(flags));
        CameraMath.RequireFinite(color, nameof(color));
        if (color.X < 0 || color.Y < 0 || color.Z < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(color));
        }

        if (!float.IsFinite(intensity) || intensity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(intensity));
        }

        if (position is { } point)
        {
            CameraMath.RequireFinite(point, nameof(position));
        }

        if (range is { } reach && (!float.IsFinite(reach) || reach <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(range));
        }

        if (coneAngle is { } cone && (!float.IsFinite(cone) || cone <= 0 || cone >= MathF.PI))
        {
            throw new ArgumentOutOfRangeException(nameof(coneAngle));
        }

        Id = id;
        Kind = kind;
        Color = color;
        Intensity = intensity;
        Position = position;
        Direction = direction is { } travel
            ? CameraMath.Unit(travel.X, travel.Y, travel.Z, nameof(direction))
            : null;
        Range = range;
        ConeAngle = coneAngle;
        Flags = flags;
    }

    /// <summary>Gets the adapter's stable numeric identity, shared with the model instance of the same light, if any.</summary>
    public ulong Id { get; }

    /// <summary>Gets the light's geometric form.</summary>
    public WorldLightKind Kind { get; }

    /// <summary>Gets the nonnegative linear RGB color.</summary>
    public Vector3 Color { get; }

    /// <summary>Gets the nonnegative intensity multiplier applied to <see cref="Color" />.</summary>
    public float Intensity { get; }

    /// <summary>Gets the position of a point or spot light; null for ambient and directional lights.</summary>
    public Vector3? Position { get; }

    /// <summary>Gets the normalized travel direction of a directional or spot light; null otherwise.</summary>
    public Vector3? Direction { get; }

    /// <summary>Gets the positive reach of a point or spot light in document units, or null for no cutoff.</summary>
    public float? Range { get; }

    /// <summary>Gets the full cone angle of a spot light in radians, between zero and pi; null otherwise.</summary>
    public float? ConeAngle { get; }

    /// <summary>Gets the source state flags, such as an initially disabled light.</summary>
    public WorldElementStates Flags { get; }

    /// <summary>Creates uniform ambient light.</summary>
    /// <param name="id">The stable numeric identity.</param>
    /// <param name="color">Nonnegative finite linear RGB.</param>
    /// <param name="intensity">Nonnegative finite multiplier.</param>
    /// <param name="flags">Source state flags.</param>
    /// <returns>An immutable ambient light.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative or non-finite.</exception>
    public static WorldSceneLight Ambient(ulong id, Vector3 color, float intensity = 1,
        WorldElementStates flags = WorldElementStates.None)
    {
        return new WorldSceneLight(id, WorldLightKind.Ambient, color, intensity, null, null, null, null, flags);
    }

    /// <summary>Creates parallel light travelling along a direction.</summary>
    /// <param name="id">The stable numeric identity.</param>
    /// <param name="color">Nonnegative finite linear RGB.</param>
    /// <param name="direction">Finite nonzero travel direction, from the light toward the scene; normalized here.</param>
    /// <param name="intensity">Nonnegative finite multiplier.</param>
    /// <param name="flags">Source state flags.</param>
    /// <returns>An immutable directional light.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative, zero-length or non-finite.</exception>
    public static WorldSceneLight Directional(ulong id, Vector3 color, Vector3 direction, float intensity = 1,
        WorldElementStates flags = WorldElementStates.None)
    {
        return new WorldSceneLight(id, WorldLightKind.Directional, color, intensity, null, direction, null, null,
            flags);
    }

    /// <summary>Creates light radiating from a position.</summary>
    /// <param name="id">The stable numeric identity.</param>
    /// <param name="color">Nonnegative finite linear RGB.</param>
    /// <param name="position">Finite position in document coordinates.</param>
    /// <param name="range">Positive reach in document units, or null for no cutoff.</param>
    /// <param name="intensity">Nonnegative finite multiplier.</param>
    /// <param name="flags">Source state flags.</param>
    /// <returns>An immutable point light.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative, zero or non-finite.</exception>
    public static WorldSceneLight Point(ulong id, Vector3 color, Vector3 position, float? range = null,
        float intensity = 1, WorldElementStates flags = WorldElementStates.None)
    {
        return new WorldSceneLight(id, WorldLightKind.Point, color, intensity, position, null, range, null, flags);
    }

    /// <summary>Creates light radiating from a position within a cone.</summary>
    /// <param name="id">The stable numeric identity.</param>
    /// <param name="color">Nonnegative finite linear RGB.</param>
    /// <param name="position">Finite position in document coordinates.</param>
    /// <param name="direction">Finite nonzero cone axis, from the light outward; normalized here.</param>
    /// <param name="coneAngle">Full cone angle in radians, greater than zero and less than pi.</param>
    /// <param name="range">Positive reach in document units, or null for no cutoff.</param>
    /// <param name="intensity">Nonnegative finite multiplier.</param>
    /// <param name="flags">Source state flags.</param>
    /// <returns>An immutable spot light.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is out of range, zero-length or non-finite.</exception>
    public static WorldSceneLight Spot(ulong id, Vector3 color, Vector3 position, Vector3 direction, float coneAngle,
        float? range = null, float intensity = 1, WorldElementStates flags = WorldElementStates.None)
    {
        return new WorldSceneLight(id, WorldLightKind.Spot, color, intensity, position, direction, range, coneAngle,
            flags);
    }
}
