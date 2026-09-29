using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SharpGLTF.Collections;
using SharpGLTF.Diagnostics;
using SharpGLTF.Transforms;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("{_DebuggerDisplay(),nq}")]
[DebuggerTypeProxy(typeof(_MeshDebugProxy))]
public sealed partial class Mesh
{
    #region lifecycle

    internal Mesh()
    {
        _primitives = new ChildrenList<MeshPrimitive, Mesh>(this);
        _weights = new List<double>();
    }

    #endregion

    #region debug

    private string _DebuggerDisplay()
    {
        var txt = $"Mesh[{LogicalIndex}]";

        if (!string.IsNullOrWhiteSpace(Name)) txt += $" {Name}";

        txt += $" Primitives[{Primitives.Count}]";

        return txt;
    }

    #endregion

    #region properties

    public IEnumerable<Node> VisualParents => Node.FindNodesUsingMesh(this);

    public IReadOnlyList<MeshPrimitive> Primitives => _primitives;

    public IReadOnlyList<float> MorphWeights => GetMorphWeights();

    public bool AllPrimitivesHaveJoints => Primitives.All(p => p.GetVertexAccessor("JOINTS_0") != null);

    #endregion

    #region API

    public IReadOnlyList<float> GetMorphWeights()
    {
        if (_weights == null || _weights.Count == 0) return Array.Empty<float>();

        return _weights.Select(item => (float)item).ToList();
    }

    public void SetMorphWeights(IReadOnlyList<float> weights)
    {
        _weights.SetMorphWeights(weights);
    }

    public void SetMorphWeights(SparseWeight8 weights)
    {
        var count = _primitives.Max(item => item.MorphTargetsCount);

        _weights.SetMorphWeights(count, weights);
    }

    /// <summary>
    ///     Creates a new <see cref="MeshPrimitive" /> instance
    ///     and adds it to the current <see cref="Mesh" />.
    /// </summary>
    /// <returns>A <see cref="MeshPrimitive" /> instance.</returns>
    public MeshPrimitive CreatePrimitive()
    {
        var mp = new MeshPrimitive();

        _primitives.Add(mp);

        return mp;
    }

    #endregion

    #region Validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        validate
            .IsGreater(nameof(Primitives), Primitives.Count, 0)
            .IsSetCollection(nameof(Primitives), _primitives);

        base.OnValidateReferences(validate);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        // https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#morph-targets

        var morphsCount = -1;

        foreach (var p in Primitives)
        {
            if (morphsCount < 0) morphsCount = p.MorphTargetsCount;

            validate.GetContext(p).AreEqual("MorphTargets.Count", p.MorphTargetsCount, morphsCount);
        }

        if (_weights.Count > 0)
        {
            validate.AreEqual("Weights", morphsCount, _weights.Count);
        }

        base.OnValidateContent(validate);
    }

    #endregion
}
