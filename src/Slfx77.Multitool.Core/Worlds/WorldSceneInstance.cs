// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>One placed model in a world scene: a content key, an exact transform and the source identity.</summary>
/// <remarks>
///     A value type so a streamed chunk of thousands of placements is one array. The model key is opaque to Shared:
///     the consumer's content provider or renderer resolves it, and it may name a variant (a re-skinned or
///     material-swapped model) as in <c>path#variant</c>, matching renderer caches keyed by model plus variant. Static
///     geometry, such as terrain or a voxel mesh, is an instance with the identity transform. The default value is not
///     a valid instance.
/// </remarks>
public readonly record struct WorldSceneInstance
{
    /// <summary>Validates and retains one placement.</summary>
    /// <param name="id">The adapter's stable numeric identity, shared with any 2D marker of the same object.</param>
    /// <param name="modelKey">Nonblank opaque content key.</param>
    /// <param name="transform">Finite affine row-vector transform from model space into document coordinates.</param>
    /// <param name="localBounds">Optional model-space bounds before the transform, as authored by the source.</param>
    /// <param name="categoryIndex">Ordinal into the document legend, or minus one for an uncategorized instance.</param>
    /// <param name="flags">Source state flags.</param>
    /// <exception cref="ArgumentException">The key is blank or the transform is not finite affine.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The key is too long, or the category or flags are out of range.</exception>
    public WorldSceneInstance(ulong id, string modelKey, Matrix4x4 transform, Bounds3? localBounds = null,
        int categoryIndex = -1, WorldElementStates flags = WorldElementStates.None)
    {
        MapValidation.Identifier(modelKey, nameof(modelKey));
        if (!SceneAffineTransform.IsFiniteAffine(transform))
        {
            throw new ArgumentException("A world scene instance requires a finite affine transform.",
                nameof(transform));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(categoryIndex, -1);
        WorldValidation.Flags(flags, nameof(flags));
        Id = id;
        ModelKey = modelKey;
        Transform = transform;
        LocalBounds = localBounds;
        CategoryIndex = categoryIndex;
        Flags = flags;
    }

    /// <summary>Gets the stable numeric identity, also the inspection key.</summary>
    public ulong Id { get; }

    /// <summary>Gets the opaque content key; null only for the invalid default value.</summary>
    public string ModelKey { get; }

    /// <summary>Gets the exact model-to-document transform.</summary>
    public Matrix4x4 Transform { get; }

    /// <summary>Gets the optional model-space bounds used for culling, picking and highlighting before the mesh loads.</summary>
    public Bounds3? LocalBounds { get; }

    /// <summary>Gets the legend ordinal, or minus one for an uncategorized instance.</summary>
    public int CategoryIndex { get; }

    /// <summary>Gets the source state flags.</summary>
    public WorldElementStates Flags { get; }

    /// <summary>Gets whether this value was produced by the validating constructor.</summary>
    internal bool IsInitialized => ModelKey is not null;
}
