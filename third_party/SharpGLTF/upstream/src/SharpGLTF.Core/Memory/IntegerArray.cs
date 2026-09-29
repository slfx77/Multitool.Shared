using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using BYTES = System.Memory<byte>;
using ENCODING = SharpGLTF.Schema2.IndexEncodingType;

namespace SharpGLTF.Memory;

/// <summary>
///     Wraps an encoded <see cref="BYTES" /> and exposes it as an <see cref="IAccessorArray{UInt32}" />.
/// </summary>
[DebuggerDisplay("Integer[{Count}]")]
public readonly struct IntegerArray : IAccessorArray<uint>
{
    #region constructors

    /// <summary>
    ///     Initializes a new instance of the <see cref="IntegerArray" /> struct.
    /// </summary>
    /// <param name="source">The array range to wrap.</param>
    /// <param name="encoding">Byte encoding.</param>
    public IntegerArray(BYTES source, ENCODING encoding = ENCODING.UNSIGNED_INT)
        : this(source, 0, int.MaxValue, encoding)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="IntegerArray" /> struct.
    /// </summary>
    /// <param name="source">The array range to wrap.</param>
    /// <param name="byteOffset">The zero-based index of the first <see cref="byte" /> in <paramref name="source" />.</param>
    /// <param name="itemsCount">The number of <see cref="uint" /> items in <paramref name="source" />.</param>
    /// <param name="encoding">Byte encoding.</param>
    public IntegerArray(BYTES source, int byteOffset, int itemsCount, ENCODING encoding)
    {
        _Data = source.Slice(byteOffset);
        _ByteStride = encoding.ByteLength();
        _Setter = null;
        _Getter = null;

        if (itemsCount < Count) _Data = _Data.Slice(0, itemsCount * _ByteStride);

        switch (encoding)
        {
            case ENCODING.UNSIGNED_BYTE:
            {
                _Setter = _SetValueU8;
                _Getter = _GetValueU8;
                break;
            }

            case ENCODING.UNSIGNED_SHORT:
            {
                _Setter = _SetValueU16;
                _Getter = _GetValueU16;
                break;
            }

            case ENCODING.UNSIGNED_INT:
            {
                _Setter = _SetValue;
                _Getter = _GetValue<uint>;
                break;
            }

            default: throw new ArgumentException("Unsupported encoding.", nameof(encoding));
        }
    }

    private uint _GetValueU8(int index)
    {
        return _GetValue<byte>(index);
    }

    private void _SetValueU8(int index, uint value)
    {
        _SetValue(index, (byte)value);
    }

    private uint _GetValueU16(int index)
    {
        return _GetValue<ushort>(index);
    }

    private void _SetValueU16(int index, uint value)
    {
        _SetValue(index, (ushort)value);
    }

    private T _GetValue<T>(int index)
        where T : unmanaged
    {
        return MemoryMarshal.Cast<byte, T>(_Data.Span)[index];
    }

    private void _SetValue<T>(int index, T value)
        where T : unmanaged
    {
        MemoryMarshal.Cast<byte, T>(_Data.Span)[index] = value;
    }

    #endregion

    #region data

    private delegate uint _GetterCallback(int index);

    private delegate void _SetterCallback(int index, uint value);

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly BYTES _Data;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly int _ByteStride;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly _GetterCallback _Getter;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly _SetterCallback _Setter;

    [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
    private uint[] _DebugItems => this.ToArray();

    #endregion

    #region API

    /// <summary>
    ///     Gets the number of elements in the range delimited by the <see cref="IntegerArray" />
    /// </summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int Count => _Data.Length / _ByteStride;

    bool ICollection<uint>.IsReadOnly => false;

    public uint this[int index]
    {
        get => _Getter(index);
        set => _Setter(index, value);
    }

    public IEnumerator<uint> GetEnumerator()
    {
        return new EncodedArrayEnumerator<uint>(this);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return new EncodedArrayEnumerator<uint>(this);
    }

    public bool Contains(uint item)
    {
        return IndexOf(item) >= 0;
    }

    public int IndexOf(uint item)
    {
        return this._FirstIndexOf(item);
    }

    public void CopyTo(uint[] array, int arrayIndex)
    {
        Guard.NotNull(array, nameof(array));
        this._CopyTo(array, arrayIndex);
    }

    public void Fill(IEnumerable<int> values, int dstStart = 0)
    {
        Guard.NotNull(values, nameof(values));
        values._CopyTo(this, dstStart);
    }

    public void Fill(IEnumerable<uint> values, int dstStart = 0)
    {
        Guard.NotNull(values, nameof(values));
        values._CopyTo(this, dstStart);
    }

    void IList<uint>.Insert(int index, uint item)
    {
        throw new NotSupportedException();
    }

    void IList<uint>.RemoveAt(int index)
    {
        throw new NotSupportedException();
    }

    void ICollection<uint>.Add(uint item)
    {
        throw new NotSupportedException();
    }

    void ICollection<uint>.Clear()
    {
        throw new NotSupportedException();
    }

    bool ICollection<uint>.Remove(uint item)
    {
        throw new NotSupportedException();
    }

    #endregion
}
