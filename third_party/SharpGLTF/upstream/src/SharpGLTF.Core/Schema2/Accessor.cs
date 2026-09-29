using System;
using System.Collections.Generic;
using System.Numerics;
using SharpGLTF.Memory;

namespace SharpGLTF.Schema2;

public sealed partial class Accessor
{
    #region Index Buffer Arrays

    public IAccessorArray<uint> AsIndicesArray()
    {
        Guard.IsFalse(IsSparse, nameof(IsSparse));
        Guard.IsTrue(Dimensions == DimensionType.SCALAR, nameof(Dimensions));

        return _TryGetMemoryAccessor(out var mem)
            ? new IntegerArray(SourceBufferView.Content, ByteOffset, _count, Encoding.ToIndex())
            : new ZeroAccessorArray<uint>(_count);
    }

    #endregion

    #region Data Arrays

    public IAccessorArray<Matrix3x2> AsMatrix2x2Array()
    {
        return _TryGetMemoryAccessor(out var mem)
            ? mem.AsMatrix2x2Array()
            : new ZeroAccessorArray<Matrix3x2>(_count);
    }

    public IAccessorArray<Matrix4x4> AsMatrix3x3Array()
    {
        return _TryGetMemoryAccessor(out var mem)
            ? mem.AsMatrix3x3Array()
            : new ZeroAccessorArray<Matrix4x4>(_count);
    }

    public IAccessorArray<Matrix4x4> AsMatrix4x3Array()
    {
        /*
        const int dimsize = 4 * 3;

        var view = SourceBufferView;
        var stride = Math.Max(dimsize * this.Encoding.ByteLength(), view.ByteStride);
        var content = view.Content.Slice(this.ByteOffset, Count * stride);

        return new Matrix4x3Array(content, stride, this.Encoding, this.Normalized);
        */

        return _TryGetMemoryAccessor(out var mem)
            ? mem.AsMatrix4x3Array()
            : new ZeroAccessorArray<Matrix4x4>(_count);
    }

    public IAccessorArray<Matrix4x4> AsMatrix4x4Array()
    {
        return _TryGetMemoryAccessor(out var mem)
            ? mem.AsArrayOf<Matrix4x4>()
            : new ZeroAccessorArray<Matrix4x4>(_count);
    }

    [Obsolete("Use AsMatrix4x4Array instead", true)]
    internal IReadOnlyList<Matrix4x4> AsMatrix4x4ReadOnlyList()
    {
        return _TryGetMemoryAccessor(out var mem)
            ? mem.AsArrayOf<Matrix4x4>()
            : new ZeroAccessorArray<Matrix4x4>(_count);
    }

    public IAccessorArray<Quaternion> AsQuaternionArray()
    {
        if (_TryGetMemoryAccessor(out var memory))
        {
            if (_sparse == null) return memory.AsQuaternionArray();

            throw new NotImplementedException();
        }

        if (_sparse == null) return new ZeroAccessorArray<Quaternion>(_count);

        throw new NotImplementedException();
    }

    public IAccessorArray<float[]> AsMultiArray(int dimensions)
    {
        if (_TryGetMemoryAccessor(out var memory))
        {
            if (_sparse == null) return memory.AsMultiArray(dimensions);

            throw new NotImplementedException();
        }
        // if (this._sparse == null) return new ZeroAccessorArray<Single[]>(this._count);

        throw new NotImplementedException();
    }

    #endregion

    #region Vertex Buffer Arrays

    public IAccessorArray<uint> AsIndexArray()
    {
        return AsArrayOf<uint>();
    }

    public IAccessorArray<float> AsScalarArray()
    {
        return AsArrayOf<float>();
    }

    public IAccessorArray<Vector2> AsVector2Array()
    {
        return AsArrayOf<Vector2>();
    }

    public IAccessorArray<Vector3> AsVector3Array()
    {
        return AsArrayOf<Vector3>();
    }

    public IAccessorArray<Vector4> AsVector4Array()
    {
        return AsArrayOf<Vector4>();
    }

    public IAccessorArray<T> AsArrayOf<T>()
        where T : unmanaged
    {
        if (_TryGetMemoryAccessor(out var memory))
        {
            if (_sparse == null) return memory.AsArrayOf<T>();

            var sparseKV = _sparse._CreateMemoryAccessors(this);
            return MemoryAccessor.CreateSparseArray<T>(memory, sparseKV.Key, sparseKV.Value);
        }
        else
        {
            if (_sparse == null) return new ZeroAccessorArray<T>(_count);

            var sparseKV = _sparse._CreateMemoryAccessors(this);
            return MemoryAccessor.CreateSparseArray<T>(_count, sparseKV.Key, sparseKV.Value);
        }
    }

    public IAccessorArray<Vector4> AsColorArray(float defaultW = 1)
    {
        if (_TryGetMemoryAccessor(out var memory))
        {
            if (_sparse == null) return memory.AsColorArray(defaultW);

            var sparseKV = _sparse._CreateMemoryAccessors(this);
            return MemoryAccessor.CreateColorSparseArray(memory, sparseKV.Key, sparseKV.Value, defaultW);
        }
        else
        {
            if (_sparse == null) return new ZeroAccessorArray<Vector4>(_count);

            var sparseKV = _sparse._CreateMemoryAccessors(this);
            return MemoryAccessor.CreateColorSparseArray(_count, sparseKV.Key, sparseKV.Value);
        }
    }

    public ArraySegment<byte> TryGetVertexBytes(int vertexIdx)
    {
        if (_sparse != null) throw new InvalidOperationException("Can't be used on Acessors with Sparse Data");

        if (!TryGetBufferView(out var bufferView)) return default;

        var itemByteSz = Encoding.ByteLength() * Dimensions.DimCount();
        var byteStride = Math.Max(itemByteSz, bufferView.ByteStride);
        var byteOffset = vertexIdx * byteStride;

        return bufferView.Content.Slice(ByteOffset + vertexIdx * byteStride, itemByteSz);
    }

    #endregion
}
