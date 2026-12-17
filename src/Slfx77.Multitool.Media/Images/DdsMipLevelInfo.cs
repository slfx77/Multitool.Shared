// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Describes one validated authored DDS level without retaining encoded or decoded pixels.</summary>
public sealed class DdsMipLevelInfo
{
    /// <summary>Retains the admitted level identity, dimensions and source-relative encoded extent.</summary>
    /// <param name="level">The zero-based authored level.</param>
    /// <param name="width">The positive texel width.</param>
    /// <param name="height">The positive texel height.</param>
    /// <param name="rowPitch">Bytes per packed row or complete row of compressed blocks.</param>
    /// <param name="encodedOffset">Byte offset relative to the DDS magic at the borrowed stream's incoming position.</param>
    /// <param name="encodedLength">Complete stored bytes, including admitted row padding and partial-edge blocks.</param>
    internal DdsMipLevelInfo(int level, int width, int height, long rowPitch, long encodedOffset, long encodedLength)
    {
        Level = level;
        Width = width;
        Height = height;
        RowPitch = rowPitch;
        EncodedOffset = encodedOffset;
        EncodedLength = encodedLength;
    }

    /// <summary>The original zero-based level; zero is the largest authored image.</summary>
    public int Level { get; }

    /// <summary>The positive texel width, floor-halved from its predecessor with a minimum of one.</summary>
    public int Width { get; }

    /// <summary>The positive texel height, floor-halved from its predecessor with a minimum of one.</summary>
    public int Height { get; }

    /// <summary>Bytes per packed row or row of compressed blocks, including admitted padding.</summary>
    public long RowPitch { get; }

    /// <summary>Byte offset relative to the incoming DDS start, independent of its containing file's position.</summary>
    public long EncodedOffset { get; }

    /// <summary>The complete validated storage extent; no missing levels or texels are synthesized.</summary>
    public long EncodedLength { get; }
}
