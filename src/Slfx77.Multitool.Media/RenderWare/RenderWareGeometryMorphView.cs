// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>A borrowed complete DFF morph target with raw header values and an uninterpreted suffix.</summary>
/// <remarks>
///     Every getter takes constant time and allocates nothing. The caller owns the underlying bytes
///     and must keep them unchanged throughout use. A default view has a default header, zero count
///     and byte length, absent channels, and an empty suffix. Vector access preserves stored float values.
/// </remarks>
public readonly ref struct RenderWareGeometryMorphView
{
    private readonly ReadOnlySpan<byte> _source;
    private readonly int _normalsOffset;

    /// <summary>Creates channel offsets after the reader has validated the complete target extent.</summary>
    /// <param name="source">The borrowed target header, vector arrays and remaining suffix.</param>
    /// <param name="header">The unchanged header decoded from the same source.</param>
    /// <param name="vertexCount">The validated nonnegative vector count for each present channel.</param>
    /// <param name="byteLength">The validated byte count through the last present channel.</param>
    internal RenderWareGeometryMorphView(ReadOnlySpan<byte> source, RenderWareGeometryMorphHeader header,
        int vertexCount, int byteLength)
    {
        _source = source;
        Header = header;
        VertexCount = vertexCount;
        ByteLength = byteLength;
        _normalsOffset = RenderWareGeometryMorphReader.HeaderSize +
                         (header.PositionsPresence != 0 ? vertexCount * 12 : 0);
    }

    /// <summary>Gets the unchanged sphere floats and signed presence words.</summary>
    public RenderWareGeometryMorphHeader Header { get; }

    /// <summary>Gets the caller-supplied vector count, including when both channels are absent.</summary>
    public int VertexCount { get; }

    /// <summary>Gets whether the raw positions-presence word is nonzero.</summary>
    public bool HasPositions => Header.PositionsPresence != 0;

    /// <summary>Gets whether the raw normals-presence word is nonzero.</summary>
    public bool HasNormals => Header.NormalsPresence != 0;

    /// <summary>Gets the byte count from the start of the header through the last present vector array.</summary>
    public int ByteLength { get; }

    /// <summary>Gets every borrowed byte after this target without interpreting later targets or other data.</summary>
    public ReadOnlySpan<byte> TrailingBytes => _source[ByteLength..];

    /// <summary>Reads one authored position without changing its coordinate basis or float values.</summary>
    /// <param name="vertexIndex">The zero-based vector position within the positions channel.</param>
    /// <returns>The three stored little-endian single-precision values.</returns>
    /// <exception cref="InvalidOperationException">The positions channel is absent.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The vector position is outside the declared channel.</exception>
    public Vector3 GetPosition(int vertexIndex)
    {
        if (!HasPositions)
        {
            throw new InvalidOperationException("The morph target has no positions channel.");
        }

        ValidateVertexIndex(vertexIndex);
        return ReadVector3(RenderWareGeometryMorphReader.HeaderSize + vertexIndex * 12);
    }

    /// <summary>Reads one authored normal without normalization or zero-vector substitution.</summary>
    /// <param name="vertexIndex">The zero-based vector position within the normals channel.</param>
    /// <returns>The three stored little-endian single-precision values.</returns>
    /// <exception cref="InvalidOperationException">The normals channel is absent.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The vector position is outside the declared channel.</exception>
    public Vector3 GetNormal(int vertexIndex)
    {
        if (!HasNormals)
        {
            throw new InvalidOperationException("The morph target has no normals channel.");
        }

        ValidateVertexIndex(vertexIndex);
        return ReadVector3(_normalsOffset + vertexIndex * 12);
    }

    /// <summary>Checks a vector position before calculating its byte offset.</summary>
    /// <param name="vertexIndex">The zero-based vector position within a present channel.</param>
    /// <exception cref="ArgumentOutOfRangeException">The vector position is outside the declared channel.</exception>
    private void ValidateVertexIndex(int vertexIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(vertexIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(vertexIndex, VertexCount);
    }

    /// <summary>Reads three floats at a previously validated source offset.</summary>
    /// <param name="offset">The byte offset of the complete twelve-byte vector.</param>
    /// <returns>The three unmodified values in source order.</returns>
    private Vector3 ReadVector3(int offset)
    {
        return new Vector3(
            BinaryPrimitives.ReadSingleLittleEndian(_source[offset..]),
            BinaryPrimitives.ReadSingleLittleEndian(_source[(offset + 4)..]),
            BinaryPrimitives.ReadSingleLittleEndian(_source[(offset + 8)..]));
    }
}
