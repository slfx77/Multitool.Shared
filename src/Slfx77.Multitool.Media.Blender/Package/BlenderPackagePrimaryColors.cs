// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>A vertex-order view of a primary color attribute stream, read on demand for the package color stream.</summary>
/// <param name="primitive">The primitive, whose point indices map a point-domain stream to vertices.</param>
/// <param name="stream">The primary color stream.</param>
internal sealed class BlenderPackagePrimaryColors(ScenePrimitive primitive, SceneAttributeStream stream)
    : IReadOnlyList<Vector4>
{
    /// <summary>The primitive's vertex count.</summary>
    public int Count => primitive.Vertices.Count;

    /// <summary>The normalized source-space sample of one vertex.</summary>
    /// <param name="index">The vertex index.</param>
    public Vector4 this[int index] => BlendPrimaryColor.Read(primitive, stream, index);

    /// <summary>Enumerates the samples in vertex order.</summary>
    /// <returns>The enumerator.</returns>
    public IEnumerator<Vector4> GetEnumerator()
    {
        for (var vertex = 0; vertex < Count; vertex++)
        {
            yield return this[vertex];
        }
    }

    /// <inheritdoc />
    /// <summary>Creates the nongeneric view of the same lazy, vertex-order primary-color enumerator.</summary>
    /// <returns>An enumerator that reads normalized source colors on demand without copying the complete color stream.</returns>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
