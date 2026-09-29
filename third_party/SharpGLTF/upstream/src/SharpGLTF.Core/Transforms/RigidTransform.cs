using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharpGLTF.Transforms;

public class RigidTransform : MorphTransform, IGeometryTransform
{
    #region constructor

    public RigidTransform()
    {
        Update(Matrix4x4.Identity);
    }

    public RigidTransform(Matrix4x4 worldMatrix)
    {
        Update(default, false);
        Update(worldMatrix);
    }

    public RigidTransform(Matrix4x4 worldMatrix, SparseWeight8 morphWeights, bool useAbsoluteMorphs)
    {
        Update(morphWeights, useAbsoluteMorphs);
        Update(worldMatrix);
    }

    #endregion

    #region data

    #endregion

    #region properties

    public bool Visible { get; private set; }

    public bool FlipFaces { get; private set; }

    public Matrix4x4 WorldMatrix { get; private set; }

    #endregion

    #region API

    public void Update(Matrix4x4 worldMatrix)
    {
        WorldMatrix = worldMatrix;

        // http://m-hikari.com/ija/ija-password-2009/ija-password5-8-2009/hajrizajIJA5-8-2009.pdf

        var determinant3x3 =
            +(worldMatrix.M13 * worldMatrix.M21 * worldMatrix.M32)
            + worldMatrix.M11 * worldMatrix.M22 * worldMatrix.M33
            + worldMatrix.M12 * worldMatrix.M23 * worldMatrix.M31
            - worldMatrix.M12 * worldMatrix.M21 * worldMatrix.M33
            - worldMatrix.M13 * worldMatrix.M22 * worldMatrix.M31
            - worldMatrix.M11 * worldMatrix.M23 * worldMatrix.M32;

        Visible = Math.Abs(determinant3x3) > float.Epsilon;
        FlipFaces = determinant3x3 < 0;
    }

    public Vector3 TransformPosition(Vector3 localPosition, IReadOnlyList<Vector3> positionDeltas,
        in SparseWeight8 skinWeights)
    {
        localPosition = MorphVectors(localPosition, positionDeltas);

        return Vector3.Transform(localPosition, WorldMatrix);
    }

    public Vector3 TransformNormal(Vector3 localNormal, IReadOnlyList<Vector3> normalDeltas,
        in SparseWeight8 skinWeights)
    {
        localNormal = MorphVectors(localNormal, normalDeltas);

        return Vector3.Normalize(Vector3.TransformNormal(localNormal, WorldMatrix));
    }

    public Vector4 TransformTangent(Vector4 tangent, IReadOnlyList<Vector3> tangentDeltas, in SparseWeight8 skinWeights)
    {
        var t = MorphVectors(new Vector3(tangent.X, tangent.Y, tangent.Z), tangentDeltas);

        t = Vector3.Normalize(Vector3.TransformNormal(t, WorldMatrix));

        return new Vector4(t, tangent.W);
    }

    #endregion
}
