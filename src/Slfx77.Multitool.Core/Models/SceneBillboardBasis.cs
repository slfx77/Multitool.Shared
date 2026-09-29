// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Stores the document images of the three local unit axes, including reflected orientations.</summary>
/// <param name="X">The local X axis in document coordinates.</param>
/// <param name="Y">The local Y axis in document coordinates.</param>
/// <param name="Z">The local Z axis in document coordinates.</param>
internal readonly record struct SceneBillboardBasis(
    SceneBillboardVector X,
    SceneBillboardVector Y,
    SceneBillboardVector Z)
{
    /// <summary>Maps a local direction using row-vector composition.</summary>
    internal SceneBillboardVector Transform(SceneBillboardVector value)
    {
        return X.Scale(value.X).Add(Y.Scale(value.Y)).Add(Z.Scale(value.Z));
    }

    /// <summary>Turns every document axis by the same proper rotation, preserving handedness.</summary>
    internal SceneBillboardBasis Rotate(SceneBillboardVector axis, double sine, double cosine)
    {
        return new SceneBillboardBasis(X.Rotate(axis, sine, cosine), Y.Rotate(axis, sine, cosine),
            Z.Rotate(axis, sine, cosine));
    }

    /// <summary>Applies a declared node-local reflection before mapping into the faced document frame.</summary>
    /// <param name="normal">The normalized local plane normal.</param>
    internal SceneBillboardBasis Reflect(SceneBillboardVector normal)
    {
        var mapped = Transform(normal);
        return new SceneBillboardBasis(X.Subtract(mapped.Scale(2 * normal.X)), Y.Subtract(mapped.Scale(2 * normal.Y)),
            Z.Subtract(mapped.Scale(2 * normal.Z)));
    }
}
