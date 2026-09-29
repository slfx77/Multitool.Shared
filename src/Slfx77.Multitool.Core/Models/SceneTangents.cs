using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owned per-vertex tangent bases carrying authored handedness, parallel to a primitive's vertices.</summary>
/// <remarks>
///     A side channel rather than a <see cref="SceneVertex" /> field, for the same reason
///     <see cref="SceneSkinInfluences" /> is: most sources author no tangent basis, and a primitive that has one
///     must keep it exactly rather than have a consumer rebuild a different basis from its UVs. Sources that
///     author none supply null here and leave derivation to whoever needs it. The authored basis applies to
///     the coordinate domain selected by the primitive material's single normal-map binding. Changing that
///     binding's UV index does not regenerate or reorthogonalize this basis. A primitive with
///     <see cref="SceneNormalMode.Flat" /> retains these values for provenance and interchange but ignores
///     them and their morph deltas when rendering its surface-derived basis.
/// </remarks>
public sealed class SceneTangents
{
    /// <summary>Copies one tangent per vertex without reorthogonalizing or reordering them.</summary>
    /// <param name="values">
    ///     Vertex-major tangents: a finite source direction in xyz and source handedness in w.
    ///     Legacy consumers require a unit direction and handedness exactly +1 or -1 after explicit lowering.
    /// </param>
    /// <exception cref="ArgumentNullException">The value sequence is null.</exception>
    public SceneTangents(IEnumerable<Vector4> values)
    {
        Values = SceneCollections.Copy(values);
    }

    /// <summary>Vertex-major tangents, parallel to the primitive's vertices and never pruned or welded.</summary>
    /// <remarks>
    ///     Structural validation preserves finite source values. <see cref="SceneValidation.Validate" />
    ///     requires the xyz direction to be unit length and w to be exactly +1 or -1 as glTF defines it.
    /// </remarks>
    public IReadOnlyList<Vector4> Values { get; }
}
