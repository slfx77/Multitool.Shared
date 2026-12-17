using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SharpGLTF.Schema2;

namespace SharpGLTF.Memory;

/// <summary>
///     Wraps an encoded <see cref="System.Memory{}" /> and exposes it as an <see cref="IAccessorArray{single}" />.
/// </summary>
[DebuggerDisplay("Float[{Count}]")]
public readonly struct ScalarArray : IAccessorArray<float>
{
    #region constructors

    /// <summary>
    ///     Initializes a new instance of the <see cref="ScalarArray" /> struct.
    /// </summary>
    /// <param name="source">The array range to wrap.</param>
    /// <param name="byteStride">
    ///     The byte stride between elements.
    ///     If the value is zero, the size of the item is used instead.
    /// </param>
    /// <param name="encoding">A value of <see cref="EncodingType" />.</param>
    /// <param name="normalized">True if values are normalized.</param>
    public ScalarArray(Memory<byte> source, int byteStride = 0, EncodingType encoding = EncodingType.FLOAT,
        bool normalized = false)
        : this(source, 0, int.MaxValue, byteStride, encoding, normalized)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ScalarArray" /> struct.
    /// </summary>
    /// <param name="source">The array range to wrap.</param>
    /// <param name="byteOffset">The zero-based index of the first <see cref="Byte" /> in <paramref name="source" />.</param>
    /// <param name="itemsCount">The number of <see cref="Single" /> items in <paramref name="source" />.</param>
    /// <param name="byteStride">
    ///     The byte stride between elements.
    ///     If the value is zero, the size of the item is used instead.
    /// </param>
    /// <param name="encoding">A value of <see cref="EncodingType" />.</param>
    /// <param name="normalized">True if values are normalized.</param>
    public ScalarArray(Memory<byte> source, int byteOffset, int itemsCount, int byteStride,
        EncodingType encoding = EncodingType.FLOAT, bool normalized = false)
    {
        _Accessor = new FloatingAccessor(source, byteOffset, itemsCount, byteStride, 1, encoding, normalized);
    }

    #endregion

    #region data

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly FloatingAccessor _Accessor;

    [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
    private float[] _DebugItems => this.ToArray();

    #endregion

    #region API

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int Count => _Accessor.Count;

    bool ICollection<float>.IsReadOnly => false;

    public float this[int index]
    {
        get => _Accessor[index, 0];
        set => _Accessor[index, 0] = value;
    }

    public IEnumerator<float> GetEnumerator()
    {
        return new EncodedArrayEnumerator<float>(this);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return new EncodedArrayEnumerator<float>(this);
    }

    public bool Contains(float item)
    {
        return IndexOf(item) >= 0;
    }

    public int IndexOf(float item)
    {
        return this._FirstIndexOf(item);
    }

    public void CopyTo(float[] array, int arrayIndex)
    {
        Guard.NotNull(array, nameof(array));
        this._CopyTo(array, arrayIndex);
    }

    public void Fill(IEnumerable<float> values, int dstStart = 0)
    {
        Guard.NotNull(values, nameof(values));
        values._CopyTo(this, dstStart);
    }

    void IList<float>.Insert(int index, float item)
    {
        throw new NotSupportedException();
    }

    void IList<float>.RemoveAt(int index)
    {
        throw new NotSupportedException();
    }

    void ICollection<float>.Add(float item)
    {
        throw new NotSupportedException();
    }

    void ICollection<float>.Clear()
    {
        throw new NotSupportedException();
    }

    bool ICollection<float>.Remove(float item)
    {
        throw new NotSupportedException();
    }

    #endregion
}
