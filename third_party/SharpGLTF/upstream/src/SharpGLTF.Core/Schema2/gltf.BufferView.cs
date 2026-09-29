using BYTES = System.ArraySegment<byte>;

namespace SharpGLTF.Schema2;

public partial class ModelRoot
{
    public BufferView CreateBufferView(int byteSize, int byteStride = 0, BufferMode? target = null)
    {
        Guard.MustBeGreaterThan(byteSize, 0, nameof(byteSize));

        var buffer = CreateBuffer(byteSize);

        var buffView = new BufferView(buffer, 0, null, byteStride, target);

        _bufferViews.Add(buffView);

        return buffView;
    }

    /// <summary>
    ///     Creates or reuses a <see cref="BufferView" /> instance
    ///     at <see cref="ModelRoot.LogicalBufferViews" />.
    /// </summary>
    /// <param name="data">The array range to wrap.</param>
    /// <param name="byteStride">For strided vertex buffers, it must be a value multiple of 4, 0 otherwise</param>
    /// <param name="target">The type hardware device buffer, or null</param>
    /// <returns>A <see cref="BufferView" /> instance.</returns>
    public BufferView UseBufferView(BYTES data, int byteStride = 0, BufferMode? target = null)
    {
        Guard.NotNull(data.Array, nameof(data));
        return UseBufferView(data.Array, data.Offset, data.Count, byteStride, target);
    }

    /// <summary>
    ///     Creates or reuses a <see cref="BufferView" /> instance
    ///     at <see cref="ModelRoot.LogicalBufferViews" />.
    /// </summary>
    /// <param name="buffer">The array to wrap.</param>
    /// <param name="byteOffset">The zero-based index of the first Byte in <paramref name="buffer" /></param>
    /// <param name="byteLength">The number of elements in <paramref name="buffer" /></param>
    /// <param name="byteStride">For strided vertex buffers, it must be a value multiple of 4, 0 otherwise</param>
    /// <param name="target">The type hardware device buffer, or null</param>
    /// <returns>A <see cref="BufferView" /> instance.</returns>
    public BufferView UseBufferView(byte[] buffer, int byteOffset = 0, int? byteLength = null, int byteStride = 0,
        BufferMode? target = null)
    {
        Guard.NotNull(buffer, nameof(buffer));
        return UseBufferView(UseBuffer(buffer), byteOffset, byteLength, byteStride, target);
    }

    /// <summary>
    ///     Creates or reuses a <see cref="BufferView" /> instance
    ///     at <see cref="ModelRoot.LogicalBufferViews" />.
    /// </summary>
    /// <param name="buffer">The buffer to wrap.</param>
    /// <param name="byteOffset">The zero-based index of the first Byte in <paramref name="buffer" /></param>
    /// <param name="byteLength">The number of elements in <paramref name="buffer" /></param>
    /// <param name="byteStride">For strided vertex buffers, it must be a value multiple of 4, 0 otherwise</param>
    /// <param name="target">The type hardware device buffer, or null</param>
    /// <returns>A <see cref="BufferView" /> instance.</returns>
    public BufferView UseBufferView(Buffer buffer, int byteOffset = 0, int? byteLength = null, int byteStride = 0,
        BufferMode? target = null)
    {
        Guard.NotNull(buffer, nameof(buffer));
        Guard.MustShareLogicalParent(this, "this", buffer, nameof(buffer));

        var content = new BYTES(buffer.Content, byteOffset, byteLength.AsValue(buffer.Content.Length - byteOffset));

        foreach (var bv in LogicalBufferViews)
        {
            if (BufferView.AreEqual(bv, content, byteStride, target)) return bv;
        }

        var newbv = new BufferView(buffer, byteOffset, byteLength, byteStride, target);

        _bufferViews.Add(newbv);

        return newbv;
    }
}
