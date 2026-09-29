using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharpGLTF.Transforms;

public class InstancingTransform : RigidTransform, IGeometryInstancing
{
    #region lifecycle

    public InstancingTransform(AffineTransform[] instances)
    {
        Guard.NotNull(instances, nameof(instances));

        _LocalMatrices = new Matrix4x4[instances.Length];

        for (var i = 0; i < _LocalMatrices.Length; ++i)
        {
            _LocalMatrices[i] = instances[i].Matrix;
        }

        _WorldTransforms = new Lazy<RigidTransform[]>(_CreateTransforms);
    }

    #endregion

    #region data

    private readonly Matrix4x4[] _LocalMatrices;

    private readonly Lazy<RigidTransform[]> _WorldTransforms;

    #endregion

    #region properties

    /// <inheritdoc />
    public int InstancesCount => _LocalMatrices.Length;

    /// <summary>
    ///     Gets the local matrices for every instanced mesh
    /// </summary>
    public IReadOnlyList<Matrix4x4> LocalMatrices => _LocalMatrices;

    /// <inheritdoc />
    public IReadOnlyList<RigidTransform> WorldTransforms => UpdateInstances();

    #endregion

    #region API

    private RigidTransform[] _CreateTransforms()
    {
        var xforms = new RigidTransform[_LocalMatrices.Length];

        for (var i = 0; i < xforms.Length; ++i)
        {
            xforms[i] = new RigidTransform();
        }

        return xforms;
    }

    public RigidTransform[] UpdateInstances()
    {
        var xforms = _WorldTransforms.Value;

        for (var i = 0; i < xforms.Length; ++i)
        {
            var xform = AffineTransform
                .Multiply(_LocalMatrices[i], WorldMatrix)
                .Matrix;

            xforms[i].Update(xform);
        }

        return xforms;
    }

    public static IEnumerable<IGeometryTransform> Evaluate(IGeometryTransform xform)
    {
        if (xform is IGeometryInstancing instanced)
        {
            foreach (var xinst in instanced.WorldTransforms) yield return xinst;
            yield break;
        }

        yield return xform;
    }

    #endregion
}
