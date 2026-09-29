using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BYTES = System.Memory<byte>;
using ENCODING = SharpGLTF.Schema2.EncodingType;

namespace SharpGLTF.Memory;

/// <summary>
///     Wraps an encoded <see cref="BYTES" /> and exposes it as an array of strided <see cref="float" /> values.
/// </summary>
internal readonly struct FloatingAccessor
{
    private const string ERR_UNSUPPORTEDENCODING = "Unsupported encoding.";

    #region constructors

    public FloatingAccessor(BYTES source, int byteOffset, int itemsCount, int byteStride, int dimensions,
        ENCODING encoding, bool normalized)
    {
        var enclen = encoding.ByteLength();

        _Data = source.Slice(byteOffset);
        _Getter = null;
        _Setter = null;
        _ByteStride = Math.Max(byteStride, enclen * dimensions);
        _EncodedLen = enclen;
        Count = _Data.Length / _ByteStride;

        // strided buffers require 4 byte word padding.
        if (_Data.Length % _ByteStride >= enclen * dimensions) ++Count;

        Count = Math.Min(itemsCount, Count);

        if (encoding == ENCODING.FLOAT)
        {
            _Setter = _SetValue;
            _Getter = _GetValue<float>;
            return;
        }

        if (normalized)
        {
            switch (encoding)
            {
                case ENCODING.BYTE:
                {
                    _Setter = _SetNormalizedS8;
                    _Getter = _GetNormalizedS8;
                    break;
                }

                case ENCODING.UNSIGNED_BYTE:
                {
                    _Setter = _SetNormalizedU8;
                    _Getter = _GetNormalizedU8;
                    break;
                }

                case ENCODING.SHORT:
                {
                    _Setter = _SetNormalizedS16;
                    _Getter = _GetNormalizedS16;
                    break;
                }

                case ENCODING.UNSIGNED_SHORT:
                {
                    _Setter = _SetNormalizedU16;
                    _Getter = _GetNormalizedU16;
                    break;
                }

                default: throw new ArgumentException(ERR_UNSUPPORTEDENCODING, nameof(encoding));
            }
        }
        else
        {
            switch (encoding)
            {
                case ENCODING.BYTE:
                {
                    _Setter = _SetValueS8;
                    _Getter = _GetValueS8;
                    break;
                }

                case ENCODING.UNSIGNED_BYTE:
                {
                    _Setter = _SetValueU8;
                    _Getter = _GetValueU8;
                    break;
                }

                case ENCODING.SHORT:
                {
                    _Setter = _SetValueS16;
                    _Getter = _GetValueS16;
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
                    _Setter = _SetValueU32;
                    _Getter = _GetValueU32;
                    break;
                }

                case ENCODING.FLOAT:
                    break;

                default: throw new ArgumentException("Unsupported encoding.", nameof(encoding));
            }
        }
    }

    #endregion

    #region encoding / decoding

    private float _GetValueU8(int byteOffset)
    {
        return _GetValue<byte>(byteOffset);
    }

    private void _SetValueU8(int byteOffset, float value)
    {
        _SetValue(byteOffset, (byte)value);
    }

    private float _GetValueS8(int byteOffset)
    {
        return _GetValue<sbyte>(byteOffset);
    }

    private void _SetValueS8(int byteOffset, float value)
    {
        _SetValue(byteOffset, (sbyte)value);
    }

    private float _GetValueU16(int byteOffset)
    {
        return _GetValue<ushort>(byteOffset);
    }

    private void _SetValueU16(int byteOffset, float value)
    {
        _SetValue(byteOffset, (ushort)value);
    }

    private float _GetValueS16(int byteOffset)
    {
        return _GetValue<short>(byteOffset);
    }

    private void _SetValueS16(int byteOffset, float value)
    {
        _SetValue(byteOffset, (short)value);
    }

    private float _GetValueU32(int byteOffset)
    {
        return _GetValue<uint>(byteOffset);
    }

    private void _SetValueU32(int byteOffset, float value)
    {
        _SetValue(byteOffset, (uint)value);
    }

    private float _GetNormalizedU8(int byteOffset)
    {
        return _GetValueU8(byteOffset) / 255.0f;
    }

    private void _SetNormalizedU8(int byteOffset, float value)
    {
        _SetValueU8(byteOffset, value * 255.0f);
    }

    private float _GetNormalizedS8(int byteOffset)
    {
        return Math.Max(_GetValueS8(byteOffset) / 127.0f, -1);
    }

    private void _SetNormalizedS8(int byteOffset, float value)
    {
        _SetValueS8(byteOffset, (float)Math.Round(value * 127.0f));
    }

    private float _GetNormalizedU16(int byteOffset)
    {
        return _GetValueU16(byteOffset) / 65535.0f;
    }

    private void _SetNormalizedU16(int byteOffset, float value)
    {
        _SetValueU16(byteOffset, value * 65535.0f);
    }

    private float _GetNormalizedS16(int byteOffset)
    {
        return Math.Max(_GetValueS16(byteOffset) / 32767.0f, -1);
    }

    private void _SetNormalizedS16(int byteOffset, float value)
    {
        _SetValueS16(byteOffset, (float)Math.Round(value * 32767.0f));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private T _GetValue<T>(int byteOffset)
        where T : unmanaged
    {
        return MemoryMarshal.Read<T>(_Data.Span.Slice(byteOffset));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void _SetValue<T>(int byteOffset, T value)
        where T : unmanaged
    {
        var dst = _Data.Span.Slice(byteOffset);

#if NET8_0_OR_GREATER
        MemoryMarshal.Write(dst, value);
#else
            System.Runtime.InteropServices.MemoryMarshal.Write<T>(dst, ref value);
#endif
    }

    #endregion

    #region data

    private delegate float _GetterCallback(int byteOffset);

    private delegate void _SetterCallback(int byteOffset, float value);

    private readonly BYTES _Data;

    private readonly int _ByteStride;
    private readonly int _EncodedLen;

    private readonly _GetterCallback _Getter;
    private readonly _SetterCallback _Setter;

    #endregion

    #region API

    public int ByteLength => _Data.Length;

    public int Count { get; }

    public float this[int index]
    {
        get => _Getter(index * _ByteStride);
        set
        {
            if (!value._IsFinite()) throw new NotFiniteNumberException(nameof(value), value);
            _Setter(index * _ByteStride, value);
        }
    }

    public float this[int rowIndex, int subIndex]
    {
        get => _Getter(rowIndex * _ByteStride + subIndex * _EncodedLen);
        set
        {
            if (!value._IsFinite()) throw new NotFiniteNumberException(nameof(value), value);
            _Setter(rowIndex * _ByteStride + subIndex * _EncodedLen, value);
        }
    }

    #endregion
}
