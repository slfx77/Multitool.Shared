using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

namespace SharpGLTF.Transforms;

public class SkinnedTransform : MorphTransform, IGeometryTransform
{
    #region data

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Matrix4x4[] _SkinTransforms;

    #endregion

    #region constructor

    public SkinnedTransform()
    {
    }

    public SkinnedTransform(Matrix4x4[] invBindMatrix, Matrix4x4[] currWorldMatrix, SparseWeight8 morphWeights,
        bool useAbsoluteMorphTargets)
    {
        Update(morphWeights, useAbsoluteMorphTargets);
        Update(invBindMatrix, currWorldMatrix);
    }

    public SkinnedTransform(int count, Func<int, Matrix4x4> invBindMatrix, Func<int, Matrix4x4> currWorldMatrix,
        SparseWeight8 morphWeights, bool useAbsoluteMorphTargets)
    {
        Update(morphWeights, useAbsoluteMorphTargets);
        Update(count, invBindMatrix, currWorldMatrix);
    }

    #endregion

    #region properties

    public bool Visible => true;

    public bool FlipFaces => false;

    /// <summary>
    ///     Gets the collection of the current, final matrices to use for skinning
    /// </summary>
    public IReadOnlyList<Matrix4x4> SkinMatrices => _SkinTransforms;

    #endregion

    #region API

    public void Update(Matrix4x4[] invBindMatrix, Matrix4x4[] currWorldMatrix)
    {
        Guard.NotNull(invBindMatrix, nameof(invBindMatrix));
        Guard.NotNull(currWorldMatrix, nameof(currWorldMatrix));
        Guard.IsTrue(invBindMatrix.Length == currWorldMatrix.Length, nameof(currWorldMatrix),
            $"{invBindMatrix} and {currWorldMatrix} length mismatch.");

        if (_SkinTransforms == null || _SkinTransforms.Length != invBindMatrix.Length)
            _SkinTransforms = new Matrix4x4[invBindMatrix.Length];

        for (var i = 0; i < _SkinTransforms.Length; ++i)
        {
            _SkinTransforms[i] = invBindMatrix[i] * currWorldMatrix[i];
        }
    }

    public void Update(int count, Func<int, Matrix4x4> invBindMatrix, Func<int, Matrix4x4> currWorldMatrix)
    {
        Guard.NotNull(invBindMatrix, nameof(invBindMatrix));
        Guard.NotNull(currWorldMatrix, nameof(currWorldMatrix));

        if (_SkinTransforms == null || _SkinTransforms.Length != count) _SkinTransforms = new Matrix4x4[count];

        for (var i = 0; i < _SkinTransforms.Length; ++i)
        {
            _SkinTransforms[i] = invBindMatrix(i) * currWorldMatrix(i);
        }
    }

    public Vector3 TransformPosition(Vector3 localPosition, IReadOnlyList<Vector3> positionDeltas,
        in SparseWeight8 skinWeights)
    {
        localPosition = MorphVectors(localPosition, positionDeltas);

        var worldPosition = Vector3.Zero;

        var wnrm = 1.0f / skinWeights.WeightSum;

        foreach (var (jidx, jweight) in skinWeights.GetNonZeroWeights())
        {
            worldPosition += Vector3.Transform(localPosition, _SkinTransforms[jidx]) * jweight * wnrm;
        }

        return worldPosition;
    }

    public Vector3 TransformNormal(Vector3 localNormal, IReadOnlyList<Vector3> normalDeltas,
        in SparseWeight8 skinWeights)
    {
        localNormal = MorphVectors(localNormal, normalDeltas);

        var worldNormal = Vector3.Zero;

        foreach (var (jidx, jweight) in skinWeights.GetNonZeroWeights())
        {
            worldNormal += Vector3.TransformNormal(localNormal, _SkinTransforms[jidx]) * jweight;
        }

        return Vector3.Normalize(localNormal);
    }

    public Vector4 TransformTangent(Vector4 tangent, IReadOnlyList<Vector3> tangentDeltas, in SparseWeight8 skinWeights)
    {
        var localTangentV = MorphVectors(new Vector3(tangent.X, tangent.Y, tangent.Z), tangentDeltas);

        var worldTangent = Vector3.Zero;

        foreach (var (jidx, jweight) in skinWeights.GetNonZeroWeights())
        {
            worldTangent += Vector3.TransformNormal(localTangentV, _SkinTransforms[jidx]) * jweight;
        }

        worldTangent = Vector3.Normalize(worldTangent);

        return new Vector4(worldTangent, tangent.W);
    }

    #endregion

    #region helper utilities

    /// <summary>
    ///     Calculates the inverse bind matrix to use for runtime skinning.
    /// </summary>
    /// <param name="meshWorldTransform">The world space <see cref="Matrix4x4" /> of the mesh at the time of binding (POSE).</param>
    /// <param name="jointWorldTransform">
    ///     The world space <see cref="Matrix4x4" /> of the given bone joint at the time of
    ///     binding (POSE).
    /// </param>
    /// <returns>A <see cref="Matrix4x4" /> representing the inverse bind transform.</returns>
    public static Matrix4x4 CalculateInverseBinding(Matrix4x4 meshWorldTransform, Matrix4x4 jointWorldTransform)
    {
        var invJoint = jointWorldTransform.Inverse();

        if (meshWorldTransform == Matrix4x4.Identity) return invJoint;

        return meshWorldTransform * invJoint;
    }

    public static Matrix4x4Double CalculateInverseBinding(Matrix4x4Double meshWorldTransform,
        Matrix4x4Double jointWorldTransform)
    {
        if (!Matrix4x4Double.Invert(jointWorldTransform, out var invJoint))
            Guard.IsTrue(false, nameof(jointWorldTransform), "Matrix cannot be inverted.");

        if (jointWorldTransform.M44 == 1) invJoint.M44 = 1; // fix precission loss;

        if (meshWorldTransform == Matrix4x4Double.Identity) return invJoint;

        return meshWorldTransform * invJoint;
    }

    #endregion
}
