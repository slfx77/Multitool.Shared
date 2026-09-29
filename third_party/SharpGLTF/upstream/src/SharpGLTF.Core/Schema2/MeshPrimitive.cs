using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SharpGLTF.Collections;
using SharpGLTF.Diagnostics;
using SharpGLTF.Memory;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("{_DebuggerDisplay(),nq}")]
public sealed partial class MeshPrimitive : IChildOfList<Mesh>
{
    #region lifecycle

    internal MeshPrimitive()
    {
        _attributes = new Dictionary<string, int>();
        _targets = new List<Dictionary<string, int>>();
    }

    #endregion

    #region debug

    private string _DebuggerDisplay()
    {
        var txt = $"Primitive[{LogicalIndex}]";

        return DebuggerDisplay.ToReport(this, txt);
    }

    #endregion

    #region properties

    /// <summary>
    ///     Gets the zero-based index of this <see cref="MeshPrimitive" /> at <see cref="Mesh.Primitives" />.
    /// </summary>
    public int LogicalIndex { get; private set; } = -1;

    /// <summary>
    ///     Gets the <see cref="Mesh" /> instance that owns this <see cref="MeshPrimitive" /> instance.
    /// </summary>
    public Mesh LogicalParent { get; private set; }

    void IChildOfList<Mesh>.SetLogicalParent(Mesh parent, int index)
    {
        LogicalParent = parent;
        LogicalIndex = index;
    }

    /// <summary>
    ///     Gets or sets the <see cref="Material" /> instance, or null.
    /// </summary>
    public Material Material
    {
        get => _material.HasValue ? LogicalParent.LogicalParent.LogicalMaterials[_material.Value] : null;
        set
        {
            if (value != null)
                Guard.MustShareLogicalParent(LogicalParent.LogicalParent, nameof(LogicalParent.LogicalParent), value,
                    nameof(value));

            _material = value == null ? null : value.LogicalIndex;
        }
    }

    public PrimitiveType DrawPrimitiveType
    {
        get => _mode.AsValue(_modeDefault);
        set => _mode = value.AsNullable(_modeDefault);
    }

    public int MorphTargetsCount => _targets.Count;

    public IReadOnlyDictionary<string, Accessor> VertexAccessors =>
        new ReadOnlyLinqDictionary<string, int, Accessor>(_attributes,
            alidx => LogicalParent.LogicalParent.LogicalAccessors[alidx]);

    public Accessor IndexAccessor
    {
        get => GetIndexAccessor();
        set => SetIndexAccessor(value);
    }

    #endregion

    #region API - Buffers

    public IEnumerable<BufferView> GetBufferViews(bool includeIndices, bool includeVertices, bool includeMorphs)
    {
        var accessors = new List<Accessor>();

        var attributes = _attributes.Keys.ToArray();

        if (includeIndices)
        {
            if (IndexAccessor != null) accessors.Add(IndexAccessor);
        }

        if (includeVertices)
        {
            accessors.AddRange(attributes.Select(k => VertexAccessors[k]));
        }

        if (includeMorphs)
        {
            for (var i = 0; i < MorphTargetsCount; ++i)
            {
                foreach (var key in attributes)
                {
                    var morpthAccessors = GetMorphTargetAccessors(i);
                    if (morpthAccessors.TryGetValue(key, out var accessor)) accessors.Add(accessor);
                }
            }
        }

        var indices = accessors
            .Select(item => item._SourceBufferViewIndex)
            .Where(item => item >= 0)
            .Distinct();

        return indices.Select(idx => LogicalParent.LogicalParent.LogicalBufferViews[idx]);
    }

    public IReadOnlyList<KeyValuePair<string, Accessor>> GetVertexAccessorsByBuffer(BufferView vb)
    {
        Guard.NotNull(vb, nameof(vb));
        Guard.MustShareLogicalParent(LogicalParent, vb, nameof(vb));

        return VertexAccessors
            .Where(key => key.Value.SourceBufferView == vb)
            .OrderBy(item => item.Value.ByteOffset)
            .ToArray();
    }

    #endregion

    #region API - Vertices

    public Accessor GetVertexAccessor(string attributeKey)
    {
        Guard.NotNullOrEmpty(attributeKey, nameof(attributeKey));

        if (!_attributes.TryGetValue(attributeKey, out var idx)) return null;

        return LogicalParent.LogicalParent.LogicalAccessors[idx];
    }

    public void SetVertexAccessor(string attributeKey, Accessor accessor)
    {
        Guard.NotNullOrEmpty(attributeKey, nameof(attributeKey));

        if (accessor != null)
        {
            Guard.MustShareLogicalParent(LogicalParent.LogicalParent, nameof(LogicalParent.LogicalParent), accessor,
                nameof(accessor));
            _attributes[attributeKey] = accessor.LogicalIndex;
        }
        else
        {
            _attributes.Remove(attributeKey);
        }
    }

    internal IReadOnlyList<T> GetVertices<T>(string attributeKey)
        where T : unmanaged
    {
        var accessor = GetVertexAccessor(attributeKey);

        return accessor.AsArrayOf<T>();
    }

    #endregion

    #region API - Indices

    public Accessor GetIndexAccessor()
    {
        if (!_indices.HasValue) return null;

        return LogicalParent.LogicalParent.LogicalAccessors[_indices.Value];
    }

    public void SetIndexAccessor(Accessor accessor)
    {
        if (accessor == null)
        {
            _indices = null;
            return;
        }

        Guard.MustShareLogicalParent(LogicalParent.LogicalParent, nameof(LogicalParent.LogicalParent), accessor,
            nameof(accessor));

        _indices = accessor.LogicalIndex;
    }

    /// <summary>
    ///     Gets the raw list of indices of this primitive.
    /// </summary>
    /// <returns>A list of indices, or null.</returns>
    public IList<uint> GetIndices()
    {
        return IndexAccessor?.AsIndicesArray();
    }

    /// <summary>
    ///     Decodes the raw indices and returns a list of indexed points.
    /// </summary>
    /// <returns>A sequence of indexed points.</returns>
    public IEnumerable<int> GetPointIndices()
    {
        if (DrawPrimitiveType.GetPrimitiveVertexSize() != 1) return Enumerable.Empty<int>();

        if (IndexAccessor == null) return Enumerable.Range(0, VertexAccessors.Values.First().Count);

        return IndexAccessor.AsIndicesArray().Select(item => (int)item);
    }

    /// <summary>
    ///     Decodes the raw indices and returns a list of indexed lines.
    /// </summary>
    /// <returns>A sequence of indexed lines.</returns>
    public IEnumerable<(int A, int B)> GetLineIndices()
    {
        if (DrawPrimitiveType.GetPrimitiveVertexSize() != 2) return Enumerable.Empty<(int, int)>();

        if (IndexAccessor == null) return DrawPrimitiveType.GetLinesIndices(VertexAccessors.Values.First().Count);

        return DrawPrimitiveType.GetLinesIndices(IndexAccessor.AsIndicesArray());
    }

    /// <summary>
    ///     Decodes the raw indices and returns a list of indexed triangles.
    /// </summary>
    /// <returns>A sequence of indexed triangles.</returns>
    public IEnumerable<(int A, int B, int C)> GetTriangleIndices()
    {
        if (DrawPrimitiveType.GetPrimitiveVertexSize() != 3) return Enumerable.Empty<(int, int, int)>();

        if (IndexAccessor == null) return DrawPrimitiveType.GetTrianglesIndices(VertexAccessors.Values.First().Count);

        return DrawPrimitiveType.GetTrianglesIndices(IndexAccessor.AsIndicesArray());
    }

    #endregion

    #region API - Morph Targets

    public IReadOnlyDictionary<string, Accessor> GetMorphTargetAccessors(int targetIdx)
    {
        Guard.MustBeGreaterThanOrEqualTo(targetIdx, 0, nameof(targetIdx));
        return new ReadOnlyLinqDictionary<string, int, Accessor>(_targets[targetIdx],
            alidx => LogicalParent.LogicalParent.LogicalAccessors[alidx]);
    }

    public void SetMorphTargetAccessors(int targetIdx, IReadOnlyDictionary<string, Accessor> accessors)
    {
        Guard.MustBeGreaterThanOrEqualTo(targetIdx, 0, nameof(targetIdx));
        Guard.NotNull(accessors, nameof(accessors));

        // morph targets must have at least one valid accessor.
        // See https://github.com/KhronosGroup/glTF/issues/2154
        Guard.MustBeGreaterThan(accessors.Count, 0, nameof(accessors));

        foreach (var kvp in accessors)
        {
            Guard.MustShareLogicalParent(LogicalParent, kvp.Value, nameof(accessors));
        }

        while (_targets.Count <= targetIdx) _targets.Add(new Dictionary<string, int>());

        var target = _targets[targetIdx];

        target.Clear();

        foreach (var kvp in accessors)
        {
            target[kvp.Key] = kvp.Value.LogicalIndex;
        }
    }

    #endregion

    #region validation

    internal static bool CheckAttributesQuantizationRequired(ModelRoot root)
    {
        return root
            .LogicalMeshes
            .SelectMany(item => item.Primitives)
            .Any(prim => prim.CheckAttributesQuantizationRequired());
    }

    private bool CheckAttributesQuantizationRequired()
    {
        static bool _checkAccessors(IReadOnlyDictionary<string, Accessor> accessors)
        {
            foreach (var va in accessors)
            {
                if (va.Value.Encoding == EncodingType.FLOAT) continue;

                if (va.Key == "POSITION") return true;
                if (va.Key == "NORMAL") return true;
                if (va.Key == "TANGENT") return true;

                if (va.Value.Encoding == EncodingType.UNSIGNED_BYTE) continue;
                if (va.Value.Encoding == EncodingType.UNSIGNED_SHORT) continue;

                if (va.Key.StartsWith("TEXCOORD_", StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }

        if (_checkAccessors(VertexAccessors)) return true;

        for (var midx = 0; midx < MorphTargetsCount; ++midx)
        {
            var mt = GetMorphTargetAccessors(midx);

            if (_checkAccessors(mt)) return true;
        }

        return false;
    }

    protected override void OnValidateReferences(ValidationContext validate)
    {
        base.OnValidateReferences(validate);

        var root = LogicalParent.LogicalParent;

        validate
            .IsNullOrIndex("Material", _material, root.LogicalMaterials)
            .IsNullOrIndex("Indices", _indices, root.LogicalAccessors);

        foreach (var idx in _attributes.Values)
        {
            validate.IsNullOrIndex("Attributes", idx, root.LogicalAccessors);
        }

        foreach (var idx in _targets.SelectMany(item => item.Values))
        {
            validate.IsNullOrIndex("Targets", idx, root.LogicalAccessors);
        }
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        // all vertices must have the same vertex count

        var vertexCount = -1;

        foreach (var va in VertexAccessors)
        {
            if (vertexCount < 0)
            {
                vertexCount = va.Value.Count;
                continue;
            }

            validate.AreEqual(va.Key, va.Value.Count, vertexCount);
        }

        // check indices

        if (IndexAccessor != null && IndexAccessor.Count > 0)
        {
            IndexAccessor.ValidateIndices(validate, (uint)vertexCount, DrawPrimitiveType);

            var incompatiblePrimitiveCount = false;

            switch (DrawPrimitiveType)
            {
                case PrimitiveType.POINTS:
                    if (IndexAccessor.Count < 1) incompatiblePrimitiveCount = true;
                    break;

                case PrimitiveType.LINE_LOOP:
                case PrimitiveType.LINE_STRIP:
                    if (IndexAccessor.Count < 2) incompatiblePrimitiveCount = true;
                    break;

                case PrimitiveType.TRIANGLE_FAN:
                case PrimitiveType.TRIANGLE_STRIP:
                    if (IndexAccessor.Count < 3) incompatiblePrimitiveCount = true;
                    break;

                case PrimitiveType.LINES:
                    if (!IndexAccessor.Count.IsMultipleOf(2)) incompatiblePrimitiveCount = true;
                    break;

                case PrimitiveType.TRIANGLES:
                    if (!IndexAccessor.Count.IsMultipleOf(3)) incompatiblePrimitiveCount = true;
                    break;
            }

            validate.IsTrue(nameof(_indices), !incompatiblePrimitiveCount,
                "Mismatch between indices count and PrimitiveType");
        }

        // check access to shared BufferViews            

        var accessorsWithSharedBufferViews = VertexAccessors
            .Values
            .Distinct() // it is allowed that multiple attributes use the same accessor
            .Where(item =>
                item.SourceBufferView != null) // an accessor without a BufferView is assumed to be all zeros.
            .GroupBy(item => item.SourceBufferView);

        foreach (var group in accessorsWithSharedBufferViews)
        {
            if (!group.Skip(1).Any()) continue; // buffer is not shared, skipping overlap tests

            // if more than one accessor shares a BufferView, it can happen that:
            // - ByteStride is 0, in which case access to the shared BufferView is sequential.
            // - ByteStride is not 0, in which case access to the shared BufferView is interleaved.                

            if (group.Key.ByteStride > 0)
            {
                foreach (var item in group)
                {
                    if (item.Format.ByteSizePadded > group.Key.ByteStride)
                    {
                        validate._LinkThrow("Attributes",
                            $"Attribute element size {item.Format.ByteSizePadded} exceeds ByteStride {group.Key.ByteStride}");
                    }
                }
            }
            else
            {
                var memories = group
                    .Select(item => item._TryGetMemoryAccessor(out var mem) ? mem : null)
                    .Where(item => item != null);

                var overlap = MemoryAccessor.HaveOverlappingBuffers(memories);
                if (overlap)
                {
                    validate._LinkThrow("Attributes",
                        "BufferView access is expected to be sequential, but some buffers overlap.");
                }
            }
        }

        // check vertex attributes

        if (validate.TryFix)
        {
            var vattributes = VertexAccessors
                .Select(item => item.Value._TryGetMemoryAccessor(item.Key, out var mem) ? mem : null)
                .Where(item => item != null)
                .ToArray();

            MemoryAccessor.SanitizeVertexAttributes(vattributes);
        }

        // find skins using this mesh primitive:

        var skins = LogicalParent
            .LogicalParent
            .LogicalNodes
            .Where(item => item.Mesh == LogicalParent)
            .Select(item => item.Skin)
            .Where(item => item != null)
            .Select(item => item.JointsCount)
            .ToList();

        // if no skins found, use a max joint value that essentially skips max joint validation
        var maxJoints = skins.Count != 0 ? skins.Max() : int.MaxValue;

        Accessor.ValidateVertexAttributes(validate, VertexAccessors, maxJoints);
    }

    #endregion
}
