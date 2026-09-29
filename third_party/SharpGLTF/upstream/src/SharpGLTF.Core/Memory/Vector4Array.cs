using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SharpGLTF.Schema2;

namespace SharpGLTF.Memory;

/// <summary>
///     Wraps an encoded <see cref="System.Memory{}" /> and exposes it as an <see cref="IAccessorArray{Vector4}" />.
/// </summary>
[DebuggerDisplay("Vector4[{Count}]")]
public readonly struct Vector4Array : IAccessorArray<Vector4>
{
    #region constructors

    /// <summary>
    ///     Initializes a new instance of the <see cref="Vector4Array" /> struct.
    /// </summary>
    /// <param name="source">The array range to wrap.</param>
    /// <param name="byteStride">
    ///     The byte stride between elements.
    ///     If the value is zero, the size of the item is used instead.
    /// </param>
    /// <param name="encoding">A value of <see cref="EncodingType" />.</param>
    /// <param name="normalized">True if values are normalized.</param>
    public Vector4Array(Memory<byte> source, int byteStride = 0, EncodingType encoding = EncodingType.FLOAT,
        bool normalized = false)
        : this(source, 0, int.MaxValue, byteStride, encoding, normalized)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="Vector4Array" /> struct.
    /// </summary>
    /// <param name="source">The array range to wrap.</param>
    /// <param name="byteOffset">The zero-based index of the first <see cref="Byte" /> in <paramref name="source" />.</param>
    /// <param name="itemsCount">The number of <see cref="Vector3" /> items in <paramref name="source" />.</param>
    /// <param name="byteStride">
    ///     The byte stride between elements.
    ///     If the value is zero, the size of the item is used instead.
    /// </param>
    /// <param name="encoding">A value of <see cref="EncodingType" />.</param>
    /// <param name="normalized">True if values are normalized.</param>
    public Vector4Array(Memory<byte> source, int byteOffset, int itemsCount, int byteStride,
        EncodingType encoding = EncodingType.FLOAT, bool normalized = false)
    {
        _Accessor = new FloatingAccessor(source, byteOffset, itemsCount, byteStride, 4, encoding, normalized);
    }

    #endregion

    #region data

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly FloatingAccessor _Accessor;

    [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
    private Vector4[] _DebugItems => this.ToArray();

    #endregion

    #region API

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int Count => _Accessor.Count;

    bool ICollection<Vector4>.IsReadOnly => false;

    public Vector4 this[int index]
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

    public IEnumerator<Vector4> GetEnumerator()
    {
        return new EncodedArrayEnumerator<Vector4>(this);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return new EncodedArrayEnumerator<Vector4>(this);
    }

    public bool Contains(Vector4 item)
    {
        return IndexOf(item) >= 0;
    }

    public int IndexOf(Vector4 item)
    {
        return this._FirstIndexOf(item);
    }

    public void CopyTo(Vector4[] array, int arrayIndex)
    {
        Guard.NotNull(array, nameof(array));
        this._CopyTo(array, arrayIndex);
    }

    public void Fill(IEnumerable<Vector4> values, int dstStart = 0)
    {
        Guard.NotNull(values, nameof(values));
        values._CopyTo(this, dstStart);
    }

    void IList<Vector4>.Insert(int index, Vector4 item)
    {
        throw new NotSupportedException();
    }

    void IList<Vector4>.RemoveAt(int index)
    {
        throw new NotSupportedException();
    }

    void ICollection<Vector4>.Add(Vector4 item)
    {
        throw new NotSupportedException();
    }

    void ICollection<Vector4>.Clear()
    {
        throw new NotSupportedException();
    }

    bool ICollection<Vector4>.Remove(Vector4 item)
    {
        throw new NotSupportedException();
    }

    #endregion
}
