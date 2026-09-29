using System.Collections.Generic;
using System.Diagnostics;
using V2 = System.Numerics.Vector2;
using V3 = System.Numerics.Vector3;
using V4 = System.Numerics.Vector4;

namespace SharpGLTF.Transforms;

public abstract class MorphTransform : IMaterialTransform
{
    #region constructor

    protected MorphTransform()
    {
        Update(default);
    }

    protected MorphTransform(SparseWeight8 morphWeights, bool useAbsoluteMorphTargets)
    {
        Update(morphWeights, useAbsoluteMorphTargets);
    }

    #endregion

    #region data

    /// <summary>
    ///     Represents a sparse collection of weights where:
    ///     - Index of value <see cref="COMPLEMENT_INDEX" /> points to the Mesh master positions.
    ///     - All other indices point to Mesh MorphTarget[index] positions.
    /// </summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private SparseWeight8 _Weights;

    public const int COMPLEMENT_INDEX = 65536;

    /// <summary>
    ///     True if morph targets represent absolute values.
    ///     False if morph targets represent values relative to master value.
    /// </summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _AbsoluteMorphTargets;

    #endregion

    #region properties

    /// <summary>
    ///     Gets the current morph weights to use for morph target blending. <see cref="COMPLEMENT_INDEX" /> represents the
    ///     index for the base geometry.
    /// </summary>
    public SparseWeight8 MorphWeights => _Weights;

    /// <summary>
    ///     Gets a value indicating whether morph target values are absolute, and not relative to the master value.
    /// </summary>
    public bool AbsoluteMorphTargets => _AbsoluteMorphTargets;

    #endregion

    #region API

    public void Update(in SparseWeight8 morphWeights, bool useAbsoluteMorphTargets = false)
    {
        _AbsoluteMorphTargets = useAbsoluteMorphTargets;

        if (morphWeights.IsWeightless)
        {
            _Weights = SparseWeight8.Create((COMPLEMENT_INDEX, 1));
            return;
        }

        _Weights = morphWeights.GetNormalizedWithComplement(COMPLEMENT_INDEX);
    }

    protected V2 MorphVectors(V2 value, IReadOnlyList<V2> morphTargets)
    {
        if (morphTargets == null || morphTargets.Count == 0) return value;

        if (_Weights.Index0 == COMPLEMENT_INDEX && _Weights.Weight0 == 1) return value;

        var p = V2.Zero;

        if (_AbsoluteMorphTargets)
        {
            foreach (var (index, weight) in _Weights.GetNonZeroWeights())
            {
                var val = index == COMPLEMENT_INDEX ? value : morphTargets[index];
                p += val * weight;
            }
        }
        else
        {
            foreach (var (index, weight) in _Weights.GetNonZeroWeights())
            {
                var val = index == COMPLEMENT_INDEX ? value : value + morphTargets[index];
                p += val * weight;
            }
        }

        return p;
    }

    protected V3 MorphVectors(V3 value, IReadOnlyList<V3> morphTargets)
    {
        if (morphTargets == null || morphTargets.Count == 0) return value;

        if (_Weights.Index0 == COMPLEMENT_INDEX && _Weights.Weight0 == 1) return value;

        var p = V3.Zero;

        if (_AbsoluteMorphTargets)
        {
            foreach (var (index, weight) in _Weights.GetNonZeroWeights())
            {
                var val = index == COMPLEMENT_INDEX ? value : morphTargets[index];
                p += val * weight;
            }
        }
        else
        {
            foreach (var (index, weight) in _Weights.GetNonZeroWeights())
            {
                var val = index == COMPLEMENT_INDEX ? value : value + morphTargets[index];
                p += val * weight;
            }
        }

        return p;
    }

    protected V4 MorphVectors(V4 value, IReadOnlyList<V4> morphTargets)
    {
        if (morphTargets == null || morphTargets.Count == 0) return value;

        if (_Weights.Index0 == COMPLEMENT_INDEX && _Weights.Weight0 == 1) return value;

        var p = V4.Zero;

        if (_AbsoluteMorphTargets)
        {
            foreach (var (index, weight) in _Weights.GetNonZeroWeights())
            {
                var val = index == COMPLEMENT_INDEX ? value : morphTargets[index];
                p += val * weight;
            }
        }
        else
        {
            foreach (var (index, weight) in _Weights.GetNonZeroWeights())
            {
                var val = index == COMPLEMENT_INDEX ? value : value + morphTargets[index];
                p += val * weight;
            }
        }

        return p;
    }

    public V4 MorphColors(V4 color, IReadOnlyList<V4> morphTargets)
    {
        return MorphVectors(color, morphTargets);
    }

    public V2 MorphTexCoord(V2 texCoord, IReadOnlyList<V2> morphTargets)
    {
        return MorphVectors(texCoord, morphTargets);
    }

    #endregion
}
