using System;
using System.Linq;
using SharpGLTF.Schema2;

namespace SharpGLTF.Diagnostics;

internal sealed class _AccessorDebugProxy
{
    private readonly Accessor _Value;

    public _AccessorDebugProxy(Accessor value)
    {
        _Value = value;
    }

    public string Identity => $"Accessor[{_Value.LogicalIndex}] {_Value.Name}";

    public BufferView Source => _Value.TryGetBufferView(out var bv) ? bv : null;

    public (DimensionType Dimensions, EncodingType Encoding, bool Normalized) Format =>
        (_Value.Dimensions, _Value.Encoding, _Value.Normalized);

    public object[] Items
    {
        get
        {
            if (_Value == null) return null;

            if (!_Value.TryGetBufferView(out var bv)) return null;

            if (bv.IsIndexBuffer)
            {
                return _Value.AsIndicesArray().Cast<object>().ToArray();
            }

            if (bv.IsVertexBuffer)
            {
                if (_Value.Dimensions == DimensionType.SCALAR) return _Value.AsScalarArray().Cast<object>().ToArray();
                if (_Value.Dimensions == DimensionType.VEC2) return _Value.AsVector2Array().Cast<object>().ToArray();
                if (_Value.Dimensions == DimensionType.VEC3) return _Value.AsVector3Array().Cast<object>().ToArray();
                if (_Value.Dimensions == DimensionType.VEC4) return _Value.AsVector4Array().Cast<object>().ToArray();
            }

            if (_Value.Dimensions == DimensionType.MAT4) return _Value.AsMatrix4x4Array().Cast<object>().ToArray();

            // fallback to plain bytes

            var items = new ArraySegment<byte>[_Value.Count];

            if (_Value.TryGetBufferView(out var bufferView))
            {
                var itemByteSz = _Value.Format.ByteSize;
                var byteStride = Math.Max(bufferView.ByteStride, itemByteSz);

                var buffer = bufferView.Content.Slice(_Value.ByteOffset, _Value.Count * byteStride);

                for (var i = 0; i < items.Length; ++i)
                {
                    items[i] = buffer.Slice(i * byteStride, itemByteSz);
                }
            }

            return items.Cast<object>().ToArray();
        }
    }
}
