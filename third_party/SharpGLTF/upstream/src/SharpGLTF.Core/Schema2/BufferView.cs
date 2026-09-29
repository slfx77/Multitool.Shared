using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SharpGLTF.Diagnostics;
using SharpGLTF.Memory;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerTypeProxy(typeof(_BufferViewDebugProxy))]
[DebuggerDisplay("{_GetDebuggerDisplay(),nq}")]
public sealed partial class BufferView
{
    #region debug

    internal string _GetDebuggerDisplay()
    {
        return DebuggerDisplay.ToReport(this);
    }

    #endregion

    #region lifecycle

    internal BufferView()
    {
    }

    internal BufferView(Buffer buffer, int byteOffset, int? byteLength, int byteStride, BufferMode? target)
    {
        Guard.NotNull(buffer, nameof(buffer));
        Guard.NotNull(buffer.Content, nameof(buffer));
        Guard.NotNull(buffer.LogicalParent, nameof(buffer));

        byteLength = byteLength.AsValue(buffer.Content.Length - byteOffset);

        Guard.MustBeGreaterThanOrEqualTo(byteLength.AsValue(0), _byteLengthMinimum, nameof(byteLength));
        Guard.MustBeGreaterThanOrEqualTo(byteOffset, _byteOffsetMinimum, nameof(byteOffset));

        if (target == BufferMode.ELEMENT_ARRAY_BUFFER || byteStride == 0)
        {
            Guard.IsTrue(byteStride == 0, nameof(byteStride));
            _byteStride = null;
        }
        else if (byteStride > 0)
        {
            // TODO: clarify under which conditions bytestride needs to be defined or forbidden.

            Guard.IsTrue(byteStride.IsMultipleOf(4), nameof(byteStride));
            Guard.MustBeBetweenOrEqualTo(byteStride, _byteStrideMinimum, _byteStrideMaximum, nameof(byteStride));
            _byteStride = byteStride.AsNullable(0, _byteStrideMinimum, _byteStrideMaximum);
        }

        _buffer = buffer.LogicalIndex;

        _byteLength = byteLength.AsValue(buffer.Content.Length);

        _byteOffset = byteOffset.AsNullable(_byteOffsetDefault, _byteOffsetMinimum, int.MaxValue);

        _target = target;
    }

    #endregion

    #region properties

    /// <summary>
    ///     Gets a value indicating whether this <see cref="BufferView" /> defines a GPU Ready Vertex Buffer.
    /// </summary>
    public bool IsVertexBuffer => _target == BufferMode.ARRAY_BUFFER;

    /// <summary>
    ///     Gets a value indicating whether this <see cref="BufferView" /> defines a GPU Ready Index Buffer.
    /// </summary>
    public bool IsIndexBuffer => _target == BufferMode.ELEMENT_ARRAY_BUFFER;

    /// <summary>
    ///     Gets a value indicating whether this <see cref="BufferView" /> defines a general purpose data buffer.
    /// </summary>
    public bool IsDataBuffer => _target == null;

    /// <summary>
    ///     Gets the number of bytes between the beginnings of successive elements, or Zero.
    /// </summary>
    public int ByteStride => _byteStride.AsValue(0);

    /// <summary>
    ///     Gets the actual bytes defined by this <see cref="BufferView" />
    /// </summary>
    public ArraySegment<byte> Content
    {
        get
        {
            var buffer = LogicalParent.LogicalBuffers[_buffer];
            var offset = _byteOffset.AsValue(_byteOffsetDefault);
            var length = _byteLength;

            return new ArraySegment<byte>(buffer.Content, offset, length);
        }
    }

    internal int LogicalBufferIndex => _buffer;

    #endregion

    #region API

    public IEnumerable<Image> FindImages()
    {
        var idx = LogicalIndex;

        return LogicalParent
            .LogicalImages
            .Where(image => image._SourceBufferViewIndex == idx);
    }

    /// <summary>
    ///     Finds all the accessors using this BufferView
    /// </summary>
    /// <returns>A collection of accessors</returns>
    public IEnumerable<Accessor> FindAccessors()
    {
        var idx = LogicalIndex;

        return LogicalParent
            .LogicalAccessors
            .Where(accessor => accessor._SourceBufferViewIndex == idx);
    }

    internal void _IsolateBufferMemory(_StaticBufferBuilder targetBuffer)
    {
        // retrieve old buffer
        var srcBuf = LogicalParent.LogicalBuffers[_buffer].Content;
        var data = new byte[_byteLength];
        Array.Copy(srcBuf, _byteOffset ?? 0, data, 0, _byteLength);

        // append data to new buffer
        _buffer = targetBuffer.BufferIndex;
        _byteLength = data.Length;
        _byteOffset = targetBuffer.Append(data);
    }

    /// <summary>
    ///     Checks if <paramref name="accessors" /> use this buffer in interleaved arrangement
    /// </summary>
    /// <param name="accessors">A collection of accessors that use this buffer</param>
    /// <returns>true if the buffer is interleaved</returns>
    public bool IsInterleaved(IEnumerable<Accessor> accessors)
    {
        Guard.NotNullOrEmpty(accessors, nameof(accessors));

        foreach (var accessor in accessors)
        {
            Guard.NotNull(accessor, nameof(accessor));
            Guard.IsTrue(accessor.SourceBufferView == this, nameof(accessors));
            if (accessor.ByteOffset >= ByteStride) return false;
        }

        return true;
    }

    internal static bool AreEqual(BufferView bv, ArraySegment<byte> content, int byteStride, BufferMode? target)
    {
        var bvContent = bv.Content;
        if (bvContent.Array != content.Array) return false;
        if (bvContent.Offset != content.Offset) return false;
        if (bvContent.Count != content.Count) return false;
        if (bv.ByteStride != byteStride) return false;
        if (bv._target != target) return false;
        return true;
    }

    /// <summary>
    ///     Calculates the number of bytes to which this accessors reads
    ///     taking into account if the source <see cref="BufferView" /> is strided.
    /// </summary>
    /// <returns>The number of bytes to access.</returns>
    internal static int GetAccessorByteLength(in AttributeFormat fmt, int count, BufferView bv)
    {
        var elementByteSize = fmt.ByteSize;

        if (bv == null || bv.ByteStride == 0) return elementByteSize * count;

        Debug.Assert(bv.ByteStride >= elementByteSize, "unexpected byte stride size.");

        return bv.ByteStride * (count - 1) + elementByteSize;
    }

    #endregion

    #region Validation

    internal static void VerifyAccess(ValidationContext validate, BufferView bv, int accessorByteOffset,
        AttributeFormat format, int count)
    {
        if (format.Normalized)
        {
            validate.IsAnyOf("Encoding", format.Encoding, EncodingType.UNSIGNED_BYTE, EncodingType.UNSIGNED_SHORT,
                EncodingType.BYTE, EncodingType.SHORT);
        }

        if (bv.IsVertexBuffer)
        {
            if (bv.ByteStride == 0) validate.IsMultipleOf("ElementByteSize", format.ByteSize, 4);
        }

        if (bv.IsIndexBuffer)
        {
            validate.GetContext(bv).IsUndefined("ByteStride", bv._byteStride);
            validate.IsAnyOf("Format", format, (DimensionType.SCALAR, EncodingType.UNSIGNED_BYTE),
                (DimensionType.SCALAR, EncodingType.UNSIGNED_SHORT), (DimensionType.SCALAR, EncodingType.UNSIGNED_INT));
        }

        if (bv.ByteStride > 0) validate.IsGreaterOrEqual("ElementByteSize", bv.ByteStride, format.ByteSize);

        var accessorByteLength = GetAccessorByteLength(format, count, bv);

        // "Accessor(offset: {0}, length: {1}) does not fit referenced bufferView[% 3] length %4.";
        validate.IsNullOrInRange(("BufferView", bv.LogicalIndex), accessorByteOffset, accessorByteLength, bv.Content);
    }

    protected override void OnValidateReferences(ValidationContext validate)
    {
        base.OnValidateReferences(validate);

        validate
            .IsNullOrIndex(nameof(Buffer), _buffer, LogicalParent.LogicalBuffers)
            .NonNegative("ByteOffset", _byteOffset)
            .IsGreaterOrEqual("ByteLength", _byteLength, _byteLengthMinimum);

        if (!_byteStride.HasValue) return;

        validate
            .IsAnyOf("Target", _target, null, BufferMode.ARRAY_BUFFER)
            .IsInRange(nameof(ByteStride), _byteStride.Value, _byteStrideMinimum, _byteStrideMaximum)
            .IsMultipleOf(nameof(ByteStride), _byteStride.Value, 4);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        var buffer = LogicalParent.LogicalBuffers[_buffer];
        var bcontent = buffer.Content;

        validate
            .IsNullOrInRange("ByteOffset", _byteOffset, _byteLength, buffer.Content)
            .IsLessOrEqual(nameof(ByteStride), ByteStride, _byteLength);
    }

    internal void ValidateBufferUsageGPU(ValidationContext validate, BufferMode usingMode)
    {
        validate = validate.GetContext(this);

        if (_target.HasValue) validate.EnumsAreEqual(nameof(_target), _target.Value, usingMode);
    }

    internal void ValidateBufferUsagePlainData(ValidationContext validate, bool supportsStride = true)
    {
        if (_byteStride.HasValue && !supportsStride)
        {
            if (validate.TryFix)
            {
                _byteStride = null;
            }

            validate.IsUndefined(nameof(_byteStride), _byteStride);
        }

        validate = validate.GetContext(this);

        if (!_target.HasValue) return;

        if (validate.TryFix) _target = null;

        validate.IsUndefined(nameof(_target), _target);
    }

    #endregion
}
