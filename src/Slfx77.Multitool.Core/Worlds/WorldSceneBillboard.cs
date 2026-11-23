// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>One camera-facing sprite in a world scene, such as a classic flat, sized in document units.</summary>
/// <remarks>
///     The anchor is the point of the sprite image placed at <see cref="Position" />, in image fractions: (0, 0) is the
///     top-left corner and (1, 1) the bottom-right; the default (0.5, 1) stands the sprite on its position. The sprite
///     key is opaque to Shared and resolved by the consumer. The default value is not a valid billboard.
/// </remarks>
public readonly record struct WorldSceneBillboard
{
    /// <summary>Validates and retains one billboard.</summary>
    /// <param name="id">The adapter's stable numeric identity, shared with any 2D marker of the same object.</param>
    /// <param name="spriteKey">Nonblank opaque sprite key.</param>
    /// <param name="position">Finite document position of the anchor.</param>
    /// <param name="size">Positive finite width and height in document units.</param>
    /// <param name="facing">How the sprite turns toward the camera.</param>
    /// <param name="anchor">Finite image-fraction anchor, or null for bottom center (0.5, 1).</param>
    /// <param name="categoryIndex">Ordinal into the document legend, or minus one for an uncategorized billboard.</param>
    /// <param name="flags">Source state flags.</param>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A value is non-finite, nonpositive or out of range.</exception>
    public WorldSceneBillboard(ulong id, string spriteKey, Vector3 position, Vector2 size,
        WorldBillboardFacing facing = WorldBillboardFacing.Axial, Vector2? anchor = null, int categoryIndex = -1,
        WorldElementStates flags = WorldElementStates.None)
    {
        MapValidation.Identifier(spriteKey, nameof(spriteKey));
        CameraMath.RequireFinite(position, nameof(position));
        if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 0 || size.Y <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(size));
        }

        if (!Enum.IsDefined(facing))
        {
            throw new ArgumentOutOfRangeException(nameof(facing));
        }

        var point = anchor ?? new Vector2(.5f, 1);
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(anchor));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(categoryIndex, -1);
        WorldValidation.Flags(flags, nameof(flags));
        Id = id;
        SpriteKey = spriteKey;
        Position = position;
        Size = size;
        Facing = facing;
        Anchor = point;
        CategoryIndex = categoryIndex;
        Flags = flags;
    }

    /// <summary>Gets the stable numeric identity, also the inspection key.</summary>
    public ulong Id { get; }

    /// <summary>Gets the opaque sprite key; null only for the invalid default value.</summary>
    public string SpriteKey { get; }

    /// <summary>Gets the document position of the anchor.</summary>
    public Vector3 Position { get; }

    /// <summary>Gets the width and height in document units.</summary>
    public Vector2 Size { get; }

    /// <summary>Gets how the sprite turns toward the camera.</summary>
    public WorldBillboardFacing Facing { get; }

    /// <summary>Gets the image-fraction anchor placed at the position.</summary>
    public Vector2 Anchor { get; }

    /// <summary>Gets the legend ordinal, or minus one for an uncategorized billboard.</summary>
    public int CategoryIndex { get; }

    /// <summary>Gets the source state flags.</summary>
    public WorldElementStates Flags { get; }

    /// <summary>Gets whether this value was produced by the validating constructor.</summary>
    internal bool IsInitialized => SpriteKey is not null;
}
