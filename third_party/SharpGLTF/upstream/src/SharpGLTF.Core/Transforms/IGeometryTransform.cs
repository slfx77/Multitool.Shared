using System.Collections.Generic;
using System.Numerics;

namespace SharpGLTF.Transforms;

/// <summary>
///     Interface for a vertex transform object
/// </summary>
public interface IGeometryTransform
{
    /// <summary>
    ///     Gets a value indicating whether the current <see cref="IGeometryTransform" /> will render visible geometry.
    /// </summary>
    /// <remarks>
    ///     When this value is false, a runtime should skip rendering any geometry using
    ///     this <see cref="IGeometryTransform" /> instance, since it will not be visible anyway.
    /// </remarks>
    bool Visible { get; }

    /// <summary>
    ///     Gets a value indicating whether the triangles need to be flipped to render correctly.
    /// </summary>
    /// <remarks>
    ///     When this value is true, a runtime rendering triangles should inverse the face culling.
    /// </remarks>
    bool FlipFaces { get; }

    /// <summary>
    ///     Transforms a vertex position from local mesh space to world space.
    /// </summary>
    /// <param name="localPosition">The local position of the vertex.</param>
    /// <param name="positionDeltas">The local position deltas of the vertex, one for each morph target, or null.</param>
    /// <param name="skinWeights">The skin weights of the vertex, or default.</param>
    /// <returns>A position in world space.</returns>
    Vector3 TransformPosition(Vector3 localPosition, IReadOnlyList<Vector3> positionDeltas,
        in SparseWeight8 skinWeights);

    /// <summary>
    ///     Transforms a vertex normal from local mesh space to world space.
    /// </summary>
    /// <param name="localNormal">The local normal of the vertex.</param>
    /// <param name="normalDeltas">The local normal deltas of the vertex, one for each morph target, or null.</param>
    /// <param name="skinWeights">The skin weights of the vertex, or default.</param>
    /// <returns>A normal in world space.</returns>
    Vector3 TransformNormal(Vector3 localNormal, IReadOnlyList<Vector3> normalDeltas, in SparseWeight8 skinWeights);

    /// <summary>
    ///     Transforms a vertex tangent from local mesh space to world space.
    /// </summary>
    /// <param name="tangent">The tangent normal of the vertex.</param>
    /// <param name="tangentDeltas">The local tangent deltas of the vertex, one for each morph target, or null.</param>
    /// <param name="skinWeights">The skin weights of the vertex, or default.</param>
    /// <returns>A tangent in world space.</returns>
    Vector4 TransformTangent(Vector4 tangent, IReadOnlyList<Vector3> tangentDeltas, in SparseWeight8 skinWeights);
}
