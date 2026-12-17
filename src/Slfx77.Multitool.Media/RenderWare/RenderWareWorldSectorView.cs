// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>A borrowed view of a validated non-native WORLD sector and its opaque suffix.</summary>
/// <remarks>
///     Every getter takes constant time and allocates nothing. Values retain source coordinates and
///     lanes; no normal, float, vertex-reference or material-reference admission is performed.
///     The caller owns the bytes and must keep them unchanged throughout use. A default view represents
///     no admitted body; its counts and trailing span are empty and its header fields must not be read.
/// </remarks>
public readonly ref struct RenderWareWorldSectorView
{
    private readonly ReadOnlySpan<byte> _source;
    private readonly int _normalsOffset;
    private readonly int _colorsOffset;
    private readonly int _uvsOffset;
    private readonly int _trianglesOffset;
    private readonly int _dataEnd;

    /// <summary>Creates array offsets only after the reader has validated the full storage extent.</summary>
    /// <param name="source">The complete borrowed STRUCT body.</param>
    /// <param name="layout">The validated caller-selected array layout.</param>
    /// <param name="vertexCount">The validated vertex count.</param>
    /// <param name="triangleCount">The validated triangle count.</param>
    /// <param name="dataEnd">The offset immediately after the last triangle, before any opaque suffix.</param>
    internal RenderWareWorldSectorView(ReadOnlySpan<byte> source, RenderWareWorldSectorLayout layout,
        int vertexCount, int triangleCount, int dataEnd)
    {
        _source = source;
        Layout = layout;
        VertexCount = vertexCount;
        TriangleCount = triangleCount;
        _normalsOffset = RenderWareWorldSectorReader.HeaderLength + vertexCount * 12;
        _colorsOffset = _normalsOffset + (layout.HasPackedNormals ? vertexCount * 4 : 0);
        _uvsOffset = _colorsOffset + (layout.HasColors ? vertexCount * 4 : 0);
        _trianglesOffset = _uvsOffset + vertexCount * 8 * layout.UvSetCount;
        _dataEnd = dataEnd;
    }

    /// <summary>Gets the caller-selected array layout.</summary>
    public RenderWareWorldSectorLayout Layout { get; }

    /// <summary>Gets the unchanged signed material-window base from the header.</summary>
    public int MaterialBase => BinaryPrimitives.ReadInt32LittleEndian(_source);

    /// <summary>Gets the number of stored vertices, including zero for an empty sector.</summary>
    public int VertexCount { get; }

    /// <summary>Gets the number of stored triangle records.</summary>
    public int TriangleCount { get; }

    /// <summary>Gets the first three stored bounds floats without assigning minimum or maximum meaning.</summary>
    public Vector3 BoundsFirst => ReadVector3(12);

    /// <summary>Gets the second three stored bounds floats without assigning minimum or maximum meaning.</summary>
    public Vector3 BoundsSecond => ReadVector3(24);

    /// <summary>Gets the first unmodified reserved header word.</summary>
    public uint Reserved0 => BinaryPrimitives.ReadUInt32LittleEndian(_source[36..]);

    /// <summary>Gets the second unmodified reserved header word.</summary>
    public uint Reserved1 => BinaryPrimitives.ReadUInt32LittleEndian(_source[40..]);

    /// <summary>Gets the borrowed opaque suffix after all declared arrays, including an empty suffix.</summary>
    public ReadOnlySpan<byte> TrailingBytes => _source[_dataEnd..];

    /// <summary>Reads one authored position without changing its coordinate basis or float values.</summary>
    /// <param name="vertexIndex">The zero-based vertex position.</param>
    /// <returns>The three stored little-endian single-precision values.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The vertex position is outside the sector.</exception>
    public Vector3 GetPosition(int vertexIndex)
    {
        ValidateVertexIndex(vertexIndex);
        return ReadVector3(RenderWareWorldSectorReader.HeaderLength + vertexIndex * 12);
    }

    /// <summary>Reads all four raw normal bytes without normalization or zero-vector substitution.</summary>
    /// <param name="vertexIndex">The zero-based vertex position.</param>
    /// <returns>The three signed components and unchanged fourth byte.</returns>
    /// <exception cref="InvalidOperationException">The selected layout has no packed normal array.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The vertex position is outside the sector.</exception>
    public RenderWarePackedNormal GetPackedNormal(int vertexIndex)
    {
        if (!Layout.HasPackedNormals)
        {
            throw new InvalidOperationException("The sector layout has no packed normal array.");
        }

        ValidateVertexIndex(vertexIndex);
        var offset = _normalsOffset + vertexIndex * 4;
        return new RenderWarePackedNormal(unchecked((sbyte)_source[offset]), unchecked((sbyte)_source[offset + 1]),
            unchecked((sbyte)_source[offset + 2]), _source[offset + 3]);
    }

    /// <summary>Reads one authored RGBA color as a little-endian word.</summary>
    /// <param name="vertexIndex">The zero-based vertex position.</param>
    /// <returns>The color with R in bits 0..7, G in 8..15, B in 16..23 and A in 24..31.</returns>
    /// <exception cref="InvalidOperationException">The selected layout has no color array.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The vertex position is outside the sector.</exception>
    public uint GetColor(int vertexIndex)
    {
        if (!Layout.HasColors)
        {
            throw new InvalidOperationException("The sector layout has no color array.");
        }

        ValidateVertexIndex(vertexIndex);
        return BinaryPrimitives.ReadUInt32LittleEndian(_source[(_colorsOffset + vertexIndex * 4)..]);
    }

    /// <summary>Reads a coordinate from any caller-declared UV set in source order.</summary>
    /// <param name="setIndex">The zero-based UV set.</param>
    /// <param name="vertexIndex">The zero-based vertex position within that set.</param>
    /// <returns>The unchanged authored UV pair.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The set or vertex position is outside the sector.</exception>
    public Vector2 GetUv(int setIndex, int vertexIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(setIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(setIndex, Layout.UvSetCount);
        ValidateVertexIndex(vertexIndex);
        var offset = _uvsOffset + (setIndex * VertexCount + vertexIndex) * 8;
        return new Vector2(BinaryPrimitives.ReadSingleLittleEndian(_source[offset..]),
            BinaryPrimitives.ReadSingleLittleEndian(_source[(offset + 4)..]));
    }

    /// <summary>Reads a triangle in the explicitly selected storage order into named vertex and material fields.</summary>
    /// <param name="triangleIndex">The zero-based triangle position.</param>
    /// <returns>The authored indices without winding changes or reference validation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The triangle position is outside the sector.</exception>
    public RenderWareTriangle GetTriangle(int triangleIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(triangleIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(triangleIndex, TriangleCount);
        var offset = _trianglesOffset + triangleIndex * 8;
        if (Layout.TriangleOrder == RenderWareWorldTriangleOrder.MaterialLast)
        {
            return new RenderWareTriangle(BinaryPrimitives.ReadUInt16LittleEndian(_source[offset..]),
                BinaryPrimitives.ReadUInt16LittleEndian(_source[(offset + 2)..]),
                BinaryPrimitives.ReadUInt16LittleEndian(_source[(offset + 4)..]),
                BinaryPrimitives.ReadUInt16LittleEndian(_source[(offset + 6)..]));
        }

        return new RenderWareTriangle(BinaryPrimitives.ReadUInt16LittleEndian(_source[(offset + 2)..]),
            BinaryPrimitives.ReadUInt16LittleEndian(_source[(offset + 4)..]),
            BinaryPrimitives.ReadUInt16LittleEndian(_source[(offset + 6)..]),
            BinaryPrimitives.ReadUInt16LittleEndian(_source[offset..]));
    }

    /// <summary>Checks a vertex position before calculating an array offset.</summary>
    /// <param name="vertexIndex">The zero-based vertex position.</param>
    /// <exception cref="ArgumentOutOfRangeException">The vertex position is outside the sector.</exception>
    private void ValidateVertexIndex(int vertexIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(vertexIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(vertexIndex, VertexCount);
    }

    /// <summary>Reads three floats at a previously validated source offset.</summary>
    /// <param name="offset">The byte offset of the complete twelve-byte vector.</param>
    /// <returns>The three unmodified values in file order.</returns>
    private Vector3 ReadVector3(int offset)
    {
        return new Vector3(
            BinaryPrimitives.ReadSingleLittleEndian(_source[offset..]),
            BinaryPrimitives.ReadSingleLittleEndian(_source[(offset + 4)..]),
            BinaryPrimitives.ReadSingleLittleEndian(_source[(offset + 8)..]));
    }
}
