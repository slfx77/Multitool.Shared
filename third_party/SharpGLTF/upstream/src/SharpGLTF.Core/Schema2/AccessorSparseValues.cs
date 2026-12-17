using SharpGLTF.Memory;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

public sealed partial class AccessorSparseValues
{
    #region API

    internal MemoryAccessor _GetMemoryAccessor(ModelRoot root, int sparseCount, Accessor baseAccessor)
    {
        var view = root.LogicalBufferViews[_bufferView];
        var info = new MemoryAccessInfo(null, _byteOffset ?? 0, sparseCount, view.ByteStride, baseAccessor.Format);
        return new MemoryAccessor(view.Content, info);
    }

    #endregion

    #region lifecycle

    internal AccessorSparseValues()
    {
    }

    internal AccessorSparseValues(BufferView bv, int byteOffset)
    {
        Guard.NotNull(bv, nameof(bv));
        Guard.MustBeGreaterThanOrEqualTo(byteOffset, _byteOffsetMinimum, nameof(byteOffset));

        _bufferView = bv.LogicalIndex;
        _byteOffset = byteOffset.AsNullable(_byteOffsetDefault);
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

    internal void ValidateValues(ValidationContext validate, int count)
    {
        var bv = validate.Root.LogicalBufferViews[_bufferView];

        // we need the accessor's settings to properly check this.
        // result.CheckAccess(bv, _byteOffset, DimensionType.SCALAR, _componentType, count);
    }

    #endregion
}
