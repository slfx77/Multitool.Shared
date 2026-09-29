using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SharpGLTF.Schema2;

namespace SharpGLTF.Memory;

/// <summary>
///     Wraps an encoded <see cref="System.Memory{}" /> and exposes it as an <see cref="IAccessorArray{Single[]}" />.
/// </summary>
[DebuggerDisplay("Float[][{Count}]")]
public readonly struct MultiArray : IAccessorArray<float[]>
{
    #region constructors

    public MultiArray(Memory<byte> source, int byteOffset, int itemsCount, int byteStride, int dimensions,
        EncodingType encoding, bool normalized)
    {
        Dimensions = dimensions;
        _Accessor = new FloatingAccessor(source, byteOffset, itemsCount, byteStride, dimensions, encoding, normalized);
    }

    #endregion

    #region data

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly FloatingAccessor _Accessor;

    [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
    private float[][] _DebugItems => this.ToArray();

    #endregion

    #region API

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int Count => _Accessor.Count;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int Dimensions { get; }

    bool ICollection<float[]>.IsReadOnly => false;

#pragma warning disable CA1819 // Properties should not return arrays
    public float[] this[int index]
#pragma warning restore CA1819 // Properties should not return arrays
    {
        get
        {
            var val = new float[Dimensions];
            CopyItemTo(index, val);
            return val;
        }

        set
        {
            Guard.NotNull(value, nameof(value));
            Guard.IsTrue(value.Length == Dimensions, nameof(value));

            for (var i = 0; i < Dimensions; ++i)
            {
                _Accessor[index, i] = value[i];
            }
        }
    }

    public void CopyItemTo(int index, float[] dstItem)
    {
        Guard.NotNull(dstItem, nameof(dstItem));

        var count = Dimensions;

        for (var i = 0; i < count; ++i) dstItem[i] = _Accessor[index, i];
    }

    public IEnumerator<float[]> GetEnumerator()
    {
        return new EncodedArrayEnumerator<float[]>(this);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return new EncodedArrayEnumerator<float[]>(this);
    }

    public bool Contains(float[] item)
    {
        return IndexOf(item) >= 0;
    }

    public int IndexOf(float[] item)
    {
        return this._FirstIndexOf(item);
    }

    public void CopyTo(float[][] array, int arrayIndex)
    {
        Guard.NotNull(array, nameof(array));
        this._CopyTo(array, arrayIndex);
    }

    public void Fill(IEnumerable<float[]> values, int dstStart = 0)
    {
        Guard.NotNull(values, nameof(values));
        values._CopyTo(this, dstStart);
    }

    void IList<float[]>.Insert(int index, float[] item)
    {
        throw new NotSupportedException();
    }

    void IList<float[]>.RemoveAt(int index)
    {
        throw new NotSupportedException();
    }

    void ICollection<float[]>.Add(float[] item)
    {
        throw new NotSupportedException();
    }

    void ICollection<float[]>.Clear()
    {
        throw new NotSupportedException();
    }

    bool ICollection<float[]>.Remove(float[] item)
    {
        throw new NotSupportedException();
    }

    #endregion
}
