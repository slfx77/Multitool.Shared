using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SharpGLTF.Collections;
using SharpGLTF.Transforms;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("{Count}")]
public partial class MeshGpuInstancing
{
    #region data (not serializable)

    #endregion

    #region lifecycle

    internal MeshGpuInstancing(Node node)
    {
        LogicalParent = node;
        _attributes = new Dictionary<string, int>();
    }

    #endregion

    #region properties

    public Node LogicalParent { get; }

    public Node VisualParent => LogicalParent;

    /// <summary>
    ///     Gets a value indicating the number of instances to draw.
    /// </summary>
    public int Count => _GetCount();

    public IReadOnlyDictionary<string, Accessor> Accessors => _GetAccessors();

    public IEnumerable<AffineTransform> LocalTransforms => _GetLocalTransforms();

    #endregion

    #region API

    private int _GetCount()
    {
        return _attributes.Count == 0
            ? 0
            : _attributes.Values
                .Select(item => LogicalParent.LogicalParent.LogicalAccessors[item].Count)
                .Min();
    }

    private IReadOnlyDictionary<string, Accessor> _GetAccessors()
    {
        return new ReadOnlyLinqDictionary<string, int, Accessor>(_attributes,
            alidx => LogicalParent.LogicalParent.LogicalAccessors[alidx]);
    }

    private IEnumerable<AffineTransform> _GetLocalTransforms()
    {
        var c = _GetCount();
        for (var i = 0; i < c; ++i) yield return GetLocalTransform(i);
    }

    public void ClearAccessors()
    {
        _attributes.Clear();
    }

    public Accessor GetAccessor(string attributeKey)
    {
        Guard.NotNullOrEmpty(attributeKey, nameof(attributeKey));

        if (!_attributes.TryGetValue(attributeKey, out var idx)) return null;

        return LogicalParent.LogicalParent.LogicalAccessors[idx];
    }

    public void SetAccessor(string attributeKey, Accessor accessor)
    {
        Guard.NotNullOrEmpty(attributeKey, nameof(attributeKey));

        if (accessor != null)
        {
            Guard.MustShareLogicalParent(LogicalParent.LogicalParent, nameof(LogicalParent.LogicalParent), accessor,
                nameof(accessor));
            if (_attributes.Count > 0) Guard.MustBeEqualTo(Count, accessor.Count, nameof(accessor));

            _attributes[attributeKey] = accessor.LogicalIndex;
        }
        else
        {
            _attributes.Remove(attributeKey);
        }
    }

    public AffineTransform GetLocalTransform(int index)
    {
        // var m = GetAccessor("TRANSFORM")?.AsMatrix4x4Array()?[index];
        var s = GetAccessor("SCALE")?.AsVector3Array()?[index];
        var r = GetAccessor("ROTATION")?.AsQuaternionArray()?[index];
        var t = GetAccessor("TRANSLATION")?.AsVector3Array()?[index];

        return AffineTransform.CreateFromAny(null, s, r, t);
    }

    public Matrix4x4 GetLocalMatrix(int index)
    {
        return GetLocalTransform(index).Matrix;
    }

    public Matrix4x4 GetWorldMatrix(int index)
    {
        return GetLocalMatrix(index) * LogicalParent.WorldMatrix;
    }

    #endregion
}
