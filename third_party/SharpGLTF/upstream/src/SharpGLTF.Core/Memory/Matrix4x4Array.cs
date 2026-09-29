using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SharpGLTF.Schema2;

namespace SharpGLTF.Memory;

/// <summary>
///     Wraps an encoded <see cref="System.Memory{}" /> and exposes it as an <see cref="IAccessorArray{Matrix4x4}" />.
/// </summary>
[DebuggerDisplay("Matrix4x4[{Count}]")]
public readonly struct Matrix4x4Array : IAccessorArray<Matrix4x4>
{
    #region constructors

    public Matrix4x4Array(Memory<byte> source, int byteStride = 0, EncodingType encoding = EncodingType.FLOAT,
        bool normalized = false)
        : this(source, 0, int.MaxValue, byteStride, encoding, normalized)
    {
    }

    public Matrix4x4Array(Memory<byte> source, int byteOffset, int itemsCount, int byteStride, EncodingType encoding,
        bool normalized)
    {
        _Accessor = new FloatingAccessor(source, byteOffset, itemsCount, byteStride, 16, encoding, normalized);
    }

    #endregion

    #region data

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly FloatingAccessor _Accessor;

    [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
    private Matrix4x4[] _DebugItems => this.ToArray();

    #endregion

    #region API

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int Count => _Accessor.Count;

    bool ICollection<Matrix4x4>.IsReadOnly => false;

    public Matrix4x4 this[int index]
    {
        get =>
            new(
                _Accessor[index, 0], _Accessor[index, 1], _Accessor[index, 2], _Accessor[index, 3],
                _Accessor[index, 4], _Accessor[index, 5], _Accessor[index, 6], _Accessor[index, 7],
                _Accessor[index, 8], _Accessor[index, 9], _Accessor[index, 10], _Accessor[index, 11],
                _Accessor[index, 12], _Accessor[index, 13], _Accessor[index, 14], _Accessor[index, 15]
            );

        set
        {
            _Accessor[index, 0] = value.M11;
            _Accessor[index, 1] = value.M12;
            _Accessor[index, 2] = value.M13;
            _Accessor[index, 3] = value.M14;
            _Accessor[index, 4] = value.M21;
            _Accessor[index, 5] = value.M22;
            _Accessor[index, 6] = value.M23;
            _Accessor[index, 7] = value.M24;
            _Accessor[index, 8] = value.M31;
            _Accessor[index, 9] = value.M32;
            _Accessor[index, 10] = value.M33;
            _Accessor[index, 11] = value.M34;
            _Accessor[index, 12] = value.M41;
            _Accessor[index, 13] = value.M42;
            _Accessor[index, 14] = value.M43;
            _Accessor[index, 15] = value.M44;
        }
    }

    public IEnumerator<Matrix4x4> GetEnumerator()
    {
        return new EncodedArrayEnumerator<Matrix4x4>(this);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return new EncodedArrayEnumerator<Matrix4x4>(this);
    }

    public bool Contains(Matrix4x4 item)
    {
        return IndexOf(item) >= 0;
    }

    public int IndexOf(Matrix4x4 item)
    {
        return this._FirstIndexOf(item);
    }

    public void CopyTo(Matrix4x4[] array, int arrayIndex)
    {
        Guard.NotNull(array, nameof(array));
        this._CopyTo(array, arrayIndex);
    }

    public void Fill(IEnumerable<Matrix4x4> values, int dstStart = 0)
    {
        Guard.NotNull(values, nameof(values));
        values._CopyTo(this, dstStart);
    }

    void IList<Matrix4x4>.Insert(int index, Matrix4x4 item)
    {
        throw new NotSupportedException();
    }

    void IList<Matrix4x4>.RemoveAt(int index)
    {
        throw new NotSupportedException();
    }

    void ICollection<Matrix4x4>.Add(Matrix4x4 item)
    {
        throw new NotSupportedException();
    }

    void ICollection<Matrix4x4>.Clear()
    {
        throw new NotSupportedException();
    }

    bool ICollection<Matrix4x4>.Remove(Matrix4x4 item)
    {
        throw new NotSupportedException();
    }

    #endregion
}
