using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SharpGLTF.Schema2;

namespace SharpGLTF.Memory;

/// <summary>
///     Wraps an encoded <see cref="System.Memory{}" /> and exposes it as an <see cref="IAccessorArray{Vector3}" />.
/// </summary>
[DebuggerDisplay("Vector3[{Count}]")]
public readonly struct Vector3Array : IAccessorArray<Vector3>
{
    #region constructors

    /// <summary>
    ///     Initializes a new instance of the <see cref="Vector3Array" /> struct.
    /// </summary>
    /// <param name="source">The array range to wrap.</param>
    /// <param name="byteStride">
    ///     The byte stride between elements.
    ///     If the value is zero, the size of the item is used instead.
    /// </param>
    /// <param name="encoding">A value of <see cref="EncodingType" />.</param>
    /// <param name="normalized">True if values are normalized.</param>
    public Vector3Array(Memory<byte> source, int byteStride = 0, EncodingType encoding = EncodingType.FLOAT,
        bool normalized = false)
        : this(source, 0, int.MaxValue, byteStride, encoding, normalized)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="Vector3Array" /> struct.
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
    public Vector3Array(Memory<byte> source, int byteOffset, int itemsCount, int byteStride,
        EncodingType encoding = EncodingType.FLOAT, bool normalized = false)
    {
        _Accessor = new FloatingAccessor(source, byteOffset, itemsCount, byteStride, 3, encoding, normalized);
    }

    #endregion

    #region data

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly FloatingAccessor _Accessor;

    [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
    private Vector3[] _DebugItems => this.ToArray();

    #endregion

    #region API

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int Count => _Accessor.Count;

    bool ICollection<Vector3>.IsReadOnly => false;

    public Vector3 this[int index]
    {
        get => new(_Accessor[index, 0], _Accessor[index, 1], _Accessor[index, 2]);

        set
        {
            _Accessor[index, 0] = value.X;
            _Accessor[index, 1] = value.Y;
            _Accessor[index, 2] = value.Z;
        }
    }

    public IEnumerator<Vector3> GetEnumerator()
    {
        return new EncodedArrayEnumerator<Vector3>(this);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return new EncodedArrayEnumerator<Vector3>(this);
    }

    public bool Contains(Vector3 item)
    {
        return IndexOf(item) >= 0;
    }

    public int IndexOf(Vector3 item)
    {
        return this._FirstIndexOf(item);
    }

    public void CopyTo(Vector3[] array, int arrayIndex)
    {
        Guard.NotNull(array, nameof(array));
        this._CopyTo(array, arrayIndex);
    }

    public void Fill(IEnumerable<Vector3> values, int dstStart = 0)
    {
        Guard.NotNull(values, nameof(values));
        values._CopyTo(this, dstStart);
    }

    void IList<Vector3>.Insert(int index, Vector3 item)
    {
        throw new NotSupportedException();
    }

    void IList<Vector3>.RemoveAt(int index)
    {
        throw new NotSupportedException();
    }

    void ICollection<Vector3>.Add(Vector3 item)
    {
        throw new NotSupportedException();
    }

    void ICollection<Vector3>.Clear()
    {
        throw new NotSupportedException();
    }

    bool ICollection<Vector3>.Remove(Vector3 item)
    {
        throw new NotSupportedException();
    }

    #endregion
}
