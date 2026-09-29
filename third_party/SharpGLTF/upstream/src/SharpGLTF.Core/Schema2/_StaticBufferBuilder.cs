using System.Collections.Generic;

namespace SharpGLTF.Schema2;

/// <summary>
///     Utility class to merge BufferViews into a single big buffer
/// </summary>
internal sealed class _StaticBufferBuilder
{
    #region lifecycle

    public _StaticBufferBuilder(int bufferIndex, int initialCapacity = 0)
    {
        BufferIndex = bufferIndex;
        _Data = new List<byte>(initialCapacity);
    }

    #endregion

    #region data

    // target buffer LogicalIndex

    // accumulated data
    private readonly List<byte> _Data;

    #endregion

    #region properties

    public int BufferIndex { get; }

    public int BufferSize => _Data.Count;

    #endregion

    #region API

    public int Append(byte[] data)
    {
        Guard.NotNullOrEmpty(data, nameof(data));

        // todo: search data on existing buffers for reusability and compression.

        // padding
        while ((_Data.Count & 3) != 0) _Data.Add(0);

        var offset = _Data.Count;

        _Data.AddRange(data);

        return offset;
    }

    public byte[] ToArray()
    {
        var len = _Data.Count;
        while ((len & 3) != 0) ++len;

        var data = new byte[len];

        _Data.CopyTo(data);

        return data;
    }

    #endregion
}
