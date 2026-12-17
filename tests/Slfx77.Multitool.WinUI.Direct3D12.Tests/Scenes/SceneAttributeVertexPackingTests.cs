// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Checks exact native auxiliary tuple packing without a GPU, shader or normalized-value conversion.</summary>
public sealed class SceneAttributeVertexPackingTests
{
    /// <summary>Preserves little-endian integer bits and padding across bounded writes into the original vertex domain.</summary>
    [Fact]
    public void VertexChunksPreserveCompletePaddedSourceStrides()
    {
        byte[] bytes = [0, 0x80, 0xA1, 0xB1, 0xFF, 0x7F, 0xA2, 0xB2, 0x34, 0x12, 0xA3, 0xB3];
        var primitive = Primitive(3, new SceneAttributeStream("raw", "source.integer", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Int16, 1, 3, bytes, true, byteStride: 4));
        byte[] output = [99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99];
        var token = TestContext.Current.CancellationToken;

        SceneAttributeVertexPacking.CopyVertices(primitive, 0, 0, output.AsSpan(1, 4), token);
        SceneAttributeVertexPacking.CopyVertices(primitive, 0, 1, output.AsSpan(5, 8), token);

        Assert.Equal(12, SceneAttributeVertexPacking.GetByteLength(primitive, 0));
        Assert.Equal(bytes, output.AsSpan(1, 12).ToArray());
        Assert.Equal(99, output[0]);
        Assert.Equal(99, output[^1]);
        Assert.Equal(bytes, primitive.Attributes[0].CopyContent());
    }

    /// <summary>Gathers only explicit sparse point identities while retaining seams, unused points and tuple padding.</summary>
    [Fact]
    public void PointMappingPreservesGapsRepetitionsAndOriginalBytes()
    {
        byte[] bytes = [10, 0xA0, 0xB0, 11, 0xA1, 0xB1, 12, 0xA2, 0xB2, 13, 0xA3, 0xB3, 14, 0xA4, 0xB4];
        var primitive = Primitive(4, new SceneAttributeStream("same", "source.point", SceneAttributeDomain.Point,
            SceneAttributeComponentType.UInt8, 1, 5, bytes, byteStride: 3), new ScenePointIndices(5, [4, 1, 4, 0]));
        var output = new byte[12];
        byte[] expected = [14, 0xA4, 0xB4, 11, 0xA1, 0xB1, 14, 0xA4, 0xB4, 10, 0xA0, 0xB0];
        int[] originalPoints = [4, 1, 4, 0];

        SceneAttributeVertexPacking.CopyVertices(primitive, 0, 0, output,
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, output);
        Assert.Equal(12, SceneAttributeVertexPacking.GetByteLength(primitive, 0));
        Assert.Equal(bytes, primitive.Attributes[0].CopyContent());
        Assert.Equal(originalPoints, primitive.PointIndices!.Values);
    }

    /// <summary>Equal source labels remain separate attribute-list identities and preserve distinct integer encodings.</summary>
    [Fact]
    public void OriginalAttributeOrdinalControlsTheBoundBytes()
    {
        byte[] originalFirstBytes = [231];
        var first = new SceneAttributeStream("same", "same", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 1, originalFirstBytes);
        var second = new SceneAttributeStream("same", "same", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 1, new byte[] { 17 });
        var primitive = new ScenePrimitive("same", [Vertex()], [0, 0, 0]) { Attributes = [first, second] };
        var output = new byte[1];

        SceneAttributeVertexPacking.CopyVertices(primitive, 1, 0, output,
            TestContext.Current.CancellationToken);

        Assert.Equal(17, output[0]);
        Assert.Equal(originalFirstBytes, first.CopyContent());
    }

    /// <summary>Authored face/corner tuples cannot be inferred from rendering triangle indices, even at equal counts.</summary>
    /// <param name="domain">The source domain lacking an explicit rendering-corner mapping.</param>
    [Theory]
    [InlineData(SceneAttributeDomain.Face)]
    [InlineData(SceneAttributeDomain.FaceCorner)]
    public void UnmappedFaceDomainsAreRejectedWithoutWriting(SceneAttributeDomain domain)
    {
        var primitive = Primitive(3, new SceneAttributeStream("raw", "source.face", domain,
            SceneAttributeComponentType.UInt8, 1, 3, new byte[] { 1, 2, 3 }));
        byte[] output = [99, 99, 99];
        byte[] expected = [99, 99, 99];

        Assert.Throws<NotSupportedException>(() => SceneAttributeVertexPacking.GetByteLength(primitive, 0));
        Assert.Throws<NotSupportedException>(() => SceneAttributeVertexPacking.CopyVertices(primitive, 0, 0, output,
            TestContext.Current.CancellationToken));
        Assert.Equal(expected, output);
    }

    /// <summary>Bad cardinality, missing point mappings and incomplete tuple ranges are rejected before output changes.</summary>
    [Fact]
    public void InvalidDomainsAndRangesLeaveDestinationUntouched()
    {
        var valid = Primitive(2, new SceneAttributeStream("raw", "source.vertex", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 2, new byte[] { 1, 11, 2, 12 }, byteStride: 2));
        var wrongCount = Primitive(2, new SceneAttributeStream("raw", "source.vertex", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 1, new byte[] { 1 }));
        var missingMap = Primitive(2, new SceneAttributeStream("raw", "source.point", SceneAttributeDomain.Point,
            SceneAttributeComponentType.UInt8, 1, 2, new byte[] { 1, 2 }));
        byte[] output = [99, 99, 99];
        byte[] expected = [99, 99, 99];

        Assert.Throws<ArgumentOutOfRangeException>("attributeIndex", () =>
            SceneAttributeVertexPacking.GetByteLength(valid, 1));
        Assert.Throws<InvalidDataException>(() => SceneAttributeVertexPacking.GetByteLength(wrongCount, 0));
        Assert.Throws<InvalidDataException>(() => SceneAttributeVertexPacking.GetByteLength(missingMap, 0));
        Assert.Throws<ArgumentOutOfRangeException>("firstVertex", () =>
            SceneAttributeVertexPacking.CopyVertices(valid, 0, -1, output));
        Assert.Throws<ArgumentException>("destination", () =>
            SceneAttributeVertexPacking.CopyVertices(valid, 0, 0, output));
        Assert.Throws<ArgumentOutOfRangeException>("destination", () =>
            SceneAttributeVertexPacking.CopyVertices(valid, 0, 2, output.AsSpan(0, 2)));
        SceneAttributeVertexPacking.CopyVertices(valid, 0, 2, Span<byte>.Empty,
            TestContext.Current.CancellationToken);
        Assert.Equal(expected, output);
    }

    /// <summary>Pre-cancellation prevents copying both contiguous vertex bytes and explicitly gathered point bytes.</summary>
    /// <param name="pointDomain">Whether the selected source is point-major instead of vertex-major.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreCancellationNeverModifiesTheBorrowedChunk(bool pointDomain)
    {
        var primitive = Primitive(1, new SceneAttributeStream("raw", "source.byte",
                pointDomain ? SceneAttributeDomain.Point : SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 1, new byte[] { 17 }),
            pointDomain ? new ScenePointIndices(1, [0]) : null);
        byte[] output = [99];
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            SceneAttributeVertexPacking.CopyVertices(primitive, 0, 0, output, canceled.Token));

        Assert.Equal(99, output[0]);
    }

    /// <summary>Rejects native input strides above the hardware limit rather than shortening original tuple padding.</summary>
    [Fact]
    public void UnsupportedNativeStrideIsExplicitlyRejected()
    {
        var bytes = new byte[SceneAttributeVertexPacking.MaximumStrideBytes + 1];
        var primitive = Primitive(1, new SceneAttributeStream("raw", "source.byte", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 1, bytes, byteStride: bytes.Length));

        Assert.Throws<NotSupportedException>(() => SceneAttributeVertexPacking.GetByteLength(primitive, 0));
    }

    /// <summary>Creates a minimal immutable vertex table without invoking a sampler, exporter or packing oracle.</summary>
    /// <param name="vertices">The exact vertex-domain cardinality.</param>
    /// <param name="attribute">The original immutable stream retained by ordinal zero.</param>
    /// <param name="points">Optional original point identity mapping.</param>
    /// <returns>A primitive whose repeated positions deliberately cannot identify source tuples.</returns>
    private static ScenePrimitive Primitive(int vertices, SceneAttributeStream attribute,
        ScenePointIndices? points = null)
    {
        return new ScenePrimitive("same", Enumerable.Repeat(Vertex(), vertices), [0, 0, 0])
            { Attributes = [attribute], PointIndices = points };
    }

    /// <summary>Supplies a finite ordinary vertex independent of all raw auxiliary values.</summary>
    /// <returns>A vertex whose position never participates in attribute identity.</returns>
    private static SceneVertex Vertex()
    {
        return new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero);
    }
}
