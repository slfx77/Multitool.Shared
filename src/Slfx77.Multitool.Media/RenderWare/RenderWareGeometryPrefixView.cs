// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>A borrowed DFF geometry channel prefix with an uninterpreted morph-data suffix.</summary>
/// <remarks>
///     Every getter takes constant time and allocates nothing. The caller owns the underlying bytes
///     and must keep them unchanged throughout use. A default view has zero counts and header words,
///     a default layout, and an empty suffix; optional-channel and indexed getters reject invalid access.
/// </remarks>
public readonly ref struct RenderWareGeometryPrefixView
{
    private readonly ReadOnlySpan<byte> _source;
    private readonly int _colorsOffset;
    private readonly int _uvsOffset;
    private readonly int _trianglesOffset;

    /// <summary>Creates channel offsets after the reader has validated the complete prefix extent.</summary>
    /// <param name="source">The caller-bounded geometry STRUCT body and remaining suffix.</param>
    /// <param name="layout">The validated caller-selected prefix layout.</param>
    /// <param name="vertexCount">The validated nonnegative vertex count.</param>
    /// <param name="triangleCount">The validated nonnegative triangle count.</param>
    /// <param name="prefixByteLength">The offset after the last triangle, where uninterpreted morph data starts.</param>
    internal RenderWareGeometryPrefixView(ReadOnlySpan<byte> source, RenderWareGeometryPrefixLayout layout,
        int vertexCount, int triangleCount, int prefixByteLength)
    {
        _source = source;
        Layout = layout;
        RawFlags = BinaryPrimitives.ReadUInt32LittleEndian(source);
        RawMorphTargetCount = BinaryPrimitives.ReadUInt32LittleEndian(source[12..]);
        VertexCount = vertexCount;
        TriangleCount = triangleCount;
        PrefixByteLength = prefixByteLength;
        _colorsOffset = RenderWareGeometryPrefixReader.HeaderLength + (layout.HasSurfaceProperties ? 12 : 0);
        _uvsOffset = _colorsOffset + (layout.HasColors ? vertexCount * 4 : 0);
        _trianglesOffset = _uvsOffset + (int)((long)vertexCount * 8 * layout.UvSetCount);
    }

    /// <summary>Gets the explicit layout supplied by the caller.</summary>
    public RenderWareGeometryPrefixLayout Layout { get; }

    /// <summary>Gets all thirty-two stored flag bits without version or native-layout interpretation.</summary>
    public uint RawFlags { get; }

    /// <summary>Gets the vertex count used to size the selected color and UV arrays.</summary>
    public int VertexCount { get; }

    /// <summary>Gets the number of complete stored triangle records.</summary>
    public int TriangleCount { get; }

    /// <summary>Gets the unmodified morph-target count word without validating any morph records.</summary>
    public uint RawMorphTargetCount { get; }

    /// <summary>Gets the byte count from the start of the STRUCT body through the last triangle.</summary>
    public int PrefixByteLength { get; }

    /// <summary>Gets every borrowed byte after the prefix, without requiring or interpreting a morph header.</summary>
    public ReadOnlySpan<byte> MorphData => _source[PrefixByteLength..];

    /// <summary>Gets the three stored surface-property floats in source order, without normalization.</summary>
    /// <exception cref="InvalidOperationException">The selected layout has no surface properties.</exception>
    public Vector3 SurfaceProperties
    {
        get
        {
            if (!Layout.HasSurfaceProperties)
            {
                throw new InvalidOperationException("The geometry prefix layout has no surface properties.");
            }

            var offset = RenderWareGeometryPrefixReader.HeaderLength;
            return new Vector3(BinaryPrimitives.ReadSingleLittleEndian(_source[offset..]),
                BinaryPrimitives.ReadSingleLittleEndian(_source[(offset + 4)..]),
                BinaryPrimitives.ReadSingleLittleEndian(_source[(offset + 8)..]));
        }
    }

    /// <summary>Reads one authored RGBA color as a little-endian word.</summary>
    /// <param name="vertexIndex">The zero-based vertex position.</param>
    /// <returns>The color with R in bits 0..7, G in 8..15, B in 16..23 and A in 24..31.</returns>
    /// <exception cref="InvalidOperationException">The selected layout has no color array.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The vertex position is outside the declared array.</exception>
    public uint GetColorRgba(int vertexIndex)
    {
        if (!Layout.HasColors)
        {
            throw new InvalidOperationException("The geometry prefix layout has no color array.");
        }

        ValidateVertexIndex(vertexIndex);
        return BinaryPrimitives.ReadUInt32LittleEndian(_source[(_colorsOffset + vertexIndex * 4)..]);
    }

    /// <summary>Reads an unchanged coordinate pair from any caller-declared UV set.</summary>
    /// <param name="setIndex">The zero-based UV set in source order.</param>
    /// <param name="vertexIndex">The zero-based vertex position within the selected set.</param>
    /// <returns>The two stored little-endian single-precision values.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The set or vertex position is outside the declared arrays.</exception>
    public Vector2 GetUv(int setIndex, int vertexIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(setIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(setIndex, Layout.UvSetCount);
        ValidateVertexIndex(vertexIndex);
        var offset = _uvsOffset + (setIndex * VertexCount + vertexIndex) * 8;
        return new Vector2(BinaryPrimitives.ReadSingleLittleEndian(_source[offset..]),
            BinaryPrimitives.ReadSingleLittleEndian(_source[(offset + 4)..]));
    }

    /// <summary>Reads a DFF triangle whose stored words are V1, V0, material and V2.</summary>
    /// <param name="triangleIndex">The zero-based triangle position.</param>
    /// <returns>The named vertex and material indices, without reference validation or coordinate conversion.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The triangle position is outside the declared array.</exception>
    public RenderWareTriangle GetTriangle(int triangleIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(triangleIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(triangleIndex, TriangleCount);
        var offset = _trianglesOffset + triangleIndex * 8;
        return new RenderWareTriangle(BinaryPrimitives.ReadUInt16LittleEndian(_source[(offset + 2)..]),
            BinaryPrimitives.ReadUInt16LittleEndian(_source[offset..]),
            BinaryPrimitives.ReadUInt16LittleEndian(_source[(offset + 6)..]),
            BinaryPrimitives.ReadUInt16LittleEndian(_source[(offset + 4)..]));
    }

    /// <summary>Checks a vertex position before calculating a channel offset.</summary>
    /// <param name="vertexIndex">The zero-based vertex position.</param>
    /// <exception cref="ArgumentOutOfRangeException">The vertex position is outside the declared array.</exception>
    private void ValidateVertexIndex(int vertexIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(vertexIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(vertexIndex, VertexCount);
    }
}
