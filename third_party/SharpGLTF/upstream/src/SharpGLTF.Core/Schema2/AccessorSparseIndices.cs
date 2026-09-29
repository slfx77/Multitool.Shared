using SharpGLTF.Memory;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

public sealed partial class AccessorSparseIndices
{
    #region API

    internal IntegerArray _GetIndicesArray(ModelRoot root, int sparseCount)
    {
        var srcBuffer = root.LogicalBufferViews[_bufferView];
        return new IntegerArray(srcBuffer.Content, _byteOffset ?? 0, sparseCount, _componentType);
    }

    #endregion

    #region lifecycle

    internal AccessorSparseIndices()
    {
    }

    internal AccessorSparseIndices(BufferView bv, int byteOffset, IndexEncodingType encoding)
    {
        Guard.NotNull(bv, nameof(bv));
        Guard.MustBeGreaterThanOrEqualTo(byteOffset, _byteOffsetMinimum, nameof(byteOffset));

        _bufferView = bv.LogicalIndex;
        _byteOffset = byteOffset.AsNullable(_byteOffsetDefault);
        _componentType = encoding;
    }

    #endregion

    #region validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        base.OnValidateReferences(validate);

        validate
            .NonNegative("ByteOffset", _byteOffset)
            .IsNullOrIndex("BufferView", _bufferView, validate.Root.LogicalBufferViews);
    }

    internal void ValidateIndices(ValidationContext validate, int count)
    {
        validate = validate.GetContext(this);

        var bv = validate.Root.LogicalBufferViews[_bufferView];

        BufferView.VerifyAccess(validate, bv, _byteOffset ?? _byteOffsetDefault,
            (DimensionType.SCALAR, _componentType.ToComponent()), count);
    }

    #endregion
}
