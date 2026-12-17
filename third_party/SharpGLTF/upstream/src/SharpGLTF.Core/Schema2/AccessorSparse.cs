using System.Collections.Generic;
using SharpGLTF.Memory;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

public sealed partial class AccessorSparse
{
    #region properties

    public int Count => _count;

    #endregion

    #region API

    internal KeyValuePair<IntegerArray, MemoryAccessor> _CreateMemoryAccessors(Accessor baseAccessor)
    {
        var key = _indices._GetIndicesArray(baseAccessor.LogicalParent, _count);
        var val = _values._GetMemoryAccessor(baseAccessor.LogicalParent, _count, baseAccessor);

        return new KeyValuePair<IntegerArray, MemoryAccessor>(key, val);
    }

    #endregion

    #region lifecycle

    internal AccessorSparse()
    {
    }

    internal AccessorSparse(int sparseCount, BufferView indices, int indicesOffset, IndexEncodingType indicesEncoding,
        BufferView values, int valuesOffset)
    {
        Guard.NotNull(indices, nameof(indices));
        Guard.NotNull(values, nameof(values));
        Guard.MustBeGreaterThanOrEqualTo(sparseCount, _countMinimum, nameof(sparseCount));

        _count = sparseCount;
        _indices = new AccessorSparseIndices(indices, indicesOffset, indicesEncoding);
        _values = new AccessorSparseValues(values, valuesOffset);
    }

    #endregion

    #region validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        base.OnValidateReferences(validate);

        validate
            .IsInRange(nameof(Count), _count, _countMinimum, int.MaxValue)
            .IsDefined("Indices", _indices)
            .IsDefined("Values", _values);

        _indices?.ValidateReferences(validate);
        _values?.ValidateReferences(validate);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        _indices.ValidateIndices(validate, _count);
        _values.ValidateValues(validate, _count);
    }

    #endregion
}
