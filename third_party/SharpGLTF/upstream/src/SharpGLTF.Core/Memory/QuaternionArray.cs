using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SharpGLTF.Schema2;

namespace SharpGLTF.Memory;

/// <summary>
///     Wraps an encoded <see cref="System.Memory{}" /> and exposes it as an <see cref="IAccessorArray{Quaternion}" />.
/// </summary>
[DebuggerDisplay("Quaternion[{Count}]")]
public readonly struct QuaternionArray : IAccessorArray<Quaternion>
{
    #region constructors

    public QuaternionArray(Memory<byte> source, int byteStride = 0, EncodingType encoding = EncodingType.FLOAT,
        bool normalized = false)
        : this(source, 0, int.MaxValue, byteStride, encoding, normalized)
    {
    }

    public QuaternionArray(Memory<byte> source, int byteOffset, int itemsCount, int byteStride, EncodingType encoding,
        bool normalized)
    {
        _Accessor = new FloatingAccessor(source, byteOffset, itemsCount, byteStride, 4, encoding, normalized);
    }

    #endregion

    #region data

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly FloatingAccessor _Accessor;

    [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
    private Quaternion[] _DebugItems => this.ToArray();

    #endregion

    #region API

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int Count => _Accessor.Count;

    bool ICollection<Quaternion>.IsReadOnly => false;

    public Quaternion this[int index]
    {
        get => new(_Accessor[index, 0], _Accessor[index, 1], _Accessor[index, 2], _Accessor[index, 3]);

        set
        {
            _Accessor[index, 0] = value.X;
            _Accessor[index, 1] = value.Y;
            _Accessor[index, 2] = value.Z;
            _Accessor[index, 3] = value.W;
        }
    }

    public IEnumerator<Quaternion> GetEnumerator()
    {
        return new EncodedArrayEnumerator<Quaternion>(this);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return new EncodedArrayEnumerator<Quaternion>(this);
    }

    public bool Contains(Quaternion item)
    {
        return IndexOf(item) >= 0;
    }

    public int IndexOf(Quaternion item)
    {
        return this._FirstIndexOf(item);
    }

    public void CopyTo(Quaternion[] array, int arrayIndex)
    {
        Guard.NotNull(array, nameof(array));
        this._CopyTo(array, arrayIndex);
    }

    public void Fill(IEnumerable<Quaternion> values, int dstStart = 0)
    {
        Guard.NotNull(values, nameof(values));
        values._CopyTo(this, dstStart);
    }

    void IList<Quaternion>.Insert(int index, Quaternion item)
    {
        throw new NotSupportedException();
    }

    void IList<Quaternion>.RemoveAt(int index)
    {
        throw new NotSupportedException();
    }

    void ICollection<Quaternion>.Add(Quaternion item)
    {
        throw new NotSupportedException();
    }

    void ICollection<Quaternion>.Clear()
    {
        throw new NotSupportedException();
    }

    bool ICollection<Quaternion>.Remove(Quaternion item)
    {
        throw new NotSupportedException();
    }

    #endregion
}
