// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact attribute storage, independent ownership and bounded structural admission.</summary>
public sealed class SceneAttributeStreamTests
{
    /// <summary>Raw little-endian bytes and declarations survive mutations of caller and returned buffers.</summary>
    [Fact]
    public void OwnsExactBytesAndPreservesDeclarations()
    {
        byte[] input = [0x34, 0x12, 0x78, 0x56];
        var expected = (byte[])input.Clone();
        var stream = new SceneAttributeStream(" Source.UV ", " xngine.uv16 ", SceneAttributeDomain.FaceCorner,
            SceneAttributeComponentType.Int16, 2, 1, input, colorSpace: SceneColorSpace.Linear,
            colorSpaceProvenance: SceneValueProvenance.Authored, colorSpaceEvidence: " Header flag 0x20 ");

        input[0] = 0;
        var returned = stream.CopyContent();
        returned[1] = 0;

        Assert.Equal(expected, stream.CopyContent());
        Assert.NotSame(returned, stream.CopyContent());
        Assert.Equal(" Source.UV ", stream.Name);
        Assert.Equal(" xngine.uv16 ", stream.Semantic);
        Assert.Equal(SceneAttributeDomain.FaceCorner, stream.Domain);
        Assert.Equal(SceneAttributeComponentType.Int16, stream.ComponentType);
        Assert.Equal(2, stream.Components);
        Assert.Equal(2, stream.ComponentByteSize);
        Assert.Equal(1, stream.Count);
        Assert.Equal(4, stream.ByteStride);
        Assert.Equal(4, stream.ByteLength);
        Assert.False(stream.Normalized);
        Assert.Equal(SceneColorSpace.Linear, stream.ColorSpace);
        Assert.Equal(SceneValueProvenance.Authored, stream.ColorSpaceProvenance);
        Assert.Equal(" Header flag 0x20 ", stream.ColorSpaceEvidence);
        Assert.Equal((short)0x1234, BinaryPrimitives.ReadInt16LittleEndian(stream.CopyContent()));
    }

    /// <summary>Color-named integer streams retain unknown color space and their exact semantic.</summary>
    [Fact]
    public void DoesNotInferColorSpaceOrRewriteSemantics()
    {
        var stream = new SceneAttributeStream("COLOR_0", " Native Vertex RGBA ", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 1, new byte[] { 128, 128, 128, 255 }, true);

        Assert.Equal(" Native Vertex RGBA ", stream.Semantic);
        Assert.Equal(SceneColorSpace.Unknown, stream.ColorSpace);
        Assert.Equal(SceneValueProvenance.Unknown, stream.ColorSpaceProvenance);
        Assert.Null(stream.ColorSpaceEvidence);
        Assert.True(stream.Normalized);
    }

    /// <summary>Packed tuple sizes follow the declared representation for every supported scalar encoding.</summary>
    /// <param name="type">The declared source scalar type.</param>
    /// <param name="byteSize">Its exact encoded byte size.</param>
    [Theory]
    [InlineData(SceneAttributeComponentType.Int8, 1)]
    [InlineData(SceneAttributeComponentType.UInt8, 1)]
    [InlineData(SceneAttributeComponentType.Int16, 2)]
    [InlineData(SceneAttributeComponentType.UInt16, 2)]
    [InlineData(SceneAttributeComponentType.Int32, 4)]
    [InlineData(SceneAttributeComponentType.UInt32, 4)]
    [InlineData(SceneAttributeComponentType.Int64, 8)]
    [InlineData(SceneAttributeComponentType.UInt64, 8)]
    [InlineData(SceneAttributeComponentType.Float32, 4)]
    [InlineData(SceneAttributeComponentType.Float64, 8)]
    public void UsesExactPackedComponentSizes(SceneAttributeComponentType type, int byteSize)
    {
        var stream = new SceneAttributeStream("source", "native.values", SceneAttributeDomain.Vertex,
            type, 3, 2, new byte[byteSize * 6]);

        Assert.Equal(byteSize, stream.ComponentByteSize);
        Assert.Equal(byteSize * 3, stream.ByteStride);
        Assert.Equal(byteSize * 6, stream.ByteLength);
        Assert.Equal(2, stream.Count);
    }

    /// <summary>Every integer encoding can retain normalized interpretation without rewriting its bits.</summary>
    /// <param name="type">A supported integer encoding.</param>
    [Theory]
    [InlineData(SceneAttributeComponentType.Int8)]
    [InlineData(SceneAttributeComponentType.UInt8)]
    [InlineData(SceneAttributeComponentType.Int16)]
    [InlineData(SceneAttributeComponentType.UInt16)]
    [InlineData(SceneAttributeComponentType.Int32)]
    [InlineData(SceneAttributeComponentType.UInt32)]
    [InlineData(SceneAttributeComponentType.Int64)]
    [InlineData(SceneAttributeComponentType.UInt64)]
    public void RetainsNormalizedIntegerDeclarations(SceneAttributeComponentType type)
    {
        var unnormalized = new SceneAttributeStream("integer", "native.scalar", SceneAttributeDomain.Vertex,
            type, 1, 0, ReadOnlySpan<byte>.Empty);
        var content = new byte[unnormalized.ComponentByteSize];
        Array.Fill(content, byte.MaxValue);
        var stream = new SceneAttributeStream("integer", "native.scalar", SceneAttributeDomain.Vertex,
            type, 1, 1, content, true);

        Assert.True(stream.Normalized);
        Assert.Equal(content, stream.CopyContent());
    }

    /// <summary>Floating-point normalization is rejected even when a stream contains no tuples.</summary>
    /// <param name="type">A floating-point scalar encoding.</param>
    [Theory]
    [InlineData(SceneAttributeComponentType.Float32)]
    [InlineData(SceneAttributeComponentType.Float64)]
    public void RejectsNormalizedFloatingPointStorage(SceneAttributeComponentType type)
    {
        Assert.Equal("normalized", Assert.Throws<ArgumentException>(() =>
            new SceneAttributeStream("float", "native.scalar", SceneAttributeDomain.Vertex,
                type, 1, 0, ReadOnlySpan<byte>.Empty, true)).ParamName);
    }

    /// <summary>Opaque float attributes preserve NaN payloads, signed zero and infinity rather than sanitizing values.</summary>
    [Fact]
    public void RetainsFloatingPointBitPatternsExactly()
    {
        byte[] singleBits = [0x45, 0x23, 0xa1, 0x7f, 0, 0, 0, 0x80, 0, 0, 0x80, 0x7f];
        byte[] doubleBits = [1, 0, 0, 0, 0, 0, 0xf0, 0x7f, 0, 0, 0, 0, 0, 0, 0, 0x80];
        var singles = new SceneAttributeStream("f32", "native.scalar", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float32, 1, 3, singleBits);
        var doubles = new SceneAttributeStream("f64", "native.scalar", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float64, 1, 2, doubleBits);

        Assert.Equal(singleBits, singles.CopyContent());
        Assert.Equal(doubleBits, doubles.CopyContent());
        Assert.Equal(0x7fa12345U, BinaryPrimitives.ReadUInt32LittleEndian(singles.CopyContent()));
        Assert.Equal(0x80000000U, BinaryPrimitives.ReadUInt32LittleEndian(singles.CopyContent().AsSpan(4)));
        Assert.Equal(0x7ff0000000000001UL, BinaryPrimitives.ReadUInt64LittleEndian(doubles.CopyContent()));
        Assert.Equal(0x8000000000000000UL, BinaryPrimitives.ReadUInt64LittleEndian(doubles.CopyContent().AsSpan(8)));
    }

    /// <summary>Sixty-four-bit integer values retain bits that would be lost in floating-point intermediate values.</summary>
    [Fact]
    public void RetainsWideIntegerValuesWithoutFloatingPointConversion()
    {
        byte[] unsignedBits = [0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff];
        byte[] signedBits = [1, 0, 0, 0, 0, 0, 0, 0x80];
        var unsigned = new SceneAttributeStream("u64", "native.id", SceneAttributeDomain.Point,
            SceneAttributeComponentType.UInt64, 1, 1, unsignedBits);
        var signed = new SceneAttributeStream("i64", "native.scalar", SceneAttributeDomain.Point,
            SceneAttributeComponentType.Int64, 1, 1, signedBits);

        Assert.Equal(ulong.MaxValue, BinaryPrimitives.ReadUInt64LittleEndian(unsigned.CopyContent()));
        Assert.Equal(long.MinValue + 1, BinaryPrimitives.ReadInt64LittleEndian(signed.CopyContent()));
    }

    /// <summary>Explicit tuple padding, including the last tuple's bytes, remains part of exact source storage.</summary>
    [Fact]
    public void RetainsPaddingAndRequiresCompleteDeclaredStrides()
    {
        byte[] content = [1, 0, 0xa5, 0x5a, 2, 0, 0x33, 0xcc];
        var stream = new SceneAttributeStream("padded", "native.scalar", SceneAttributeDomain.Face,
            SceneAttributeComponentType.UInt16, 1, 2, content, byteStride: 4);

        Assert.Equal(4, stream.ByteStride);
        Assert.Equal(content, stream.CopyContent());
        Assert.Equal("data", Assert.Throws<ArgumentException>(() =>
            new SceneAttributeStream("padded", "native.scalar", SceneAttributeDomain.Face,
                SceneAttributeComponentType.UInt16, 1, 2, content.AsSpan(0, 6), byteStride: 4)).ParamName);
        Assert.Equal("byteStride", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("padded", "native.scalar", SceneAttributeDomain.Face,
                SceneAttributeComponentType.UInt16, 2, 2, content, byteStride: 3)).ParamName);
    }

    /// <summary>Count and byte budgets are inclusive and checked against declarations as well as supplied bytes.</summary>
    [Fact]
    public void EnforcesIndependentCountAndStorageBudgets()
    {
        byte[] content = [1, 2, 3];
        var stream = new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 3, content, maximumBytes: 3, maximumCount: 3);

        Assert.Equal(3, stream.ByteLength);
        Assert.Equal("count", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 3, content, maximumCount: 2)).ParamName);
        Assert.Equal("data", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 3, content, maximumBytes: 2)).ParamName);
        Assert.Equal("count", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, SceneAttributeStream.DefaultMaximumCount + 1,
                ReadOnlySpan<byte>.Empty)).ParamName);
        Assert.Equal("data", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, int.MaxValue, ReadOnlySpan<byte>.Empty,
                byteStride: int.MaxValue, maximumBytes: int.MaxValue, maximumCount: int.MaxValue)).ParamName);
    }

    /// <summary>Malformed tuple counts and truncated or excessive data do not produce partially admitted streams.</summary>
    [Fact]
    public void RejectsMalformedCountAndLength()
    {
        Assert.Equal("count", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, -1, ReadOnlySpan<byte>.Empty)).ParamName);
        Assert.Equal("data", Assert.Throws<ArgumentException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt32, 1, 1, new byte[3])).ParamName);
        Assert.Equal("data", Assert.Throws<ArgumentException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt32, 1, 1, new byte[5])).ParamName);
        Assert.Equal("data", Assert.Throws<ArgumentException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 0, new byte[1])).ParamName);
    }

    /// <summary>Explicit empty matrix attributes retain their declared layout without allocating a tuple.</summary>
    [Fact]
    public void RetainsAnExplicitlyEmptyStream()
    {
        var stream = new SceneAttributeStream("matrix", "native.matrix", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float64, 16, 0, ReadOnlySpan<byte>.Empty,
            byteStride: 132, maximumBytes: 1, maximumCount: 1);

        Assert.Equal(0, stream.Count);
        Assert.Equal(0, stream.ByteLength);
        Assert.Equal(132, stream.ByteStride);
        Assert.Empty(stream.CopyContent());
    }

    /// <summary>Undefined enum values cannot hide unsupported storage or interpretation in a structurally valid stream.</summary>
    [Fact]
    public void RejectsUndefinedDeclarations()
    {
        Assert.Equal("domain", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", (SceneAttributeDomain)42,
                SceneAttributeComponentType.UInt8, 1, 0, ReadOnlySpan<byte>.Empty)).ParamName);
        Assert.Equal("componentType", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                (SceneAttributeComponentType)42, 1, 0, ReadOnlySpan<byte>.Empty)).ParamName);
        Assert.Equal("colorSpace", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 0, ReadOnlySpan<byte>.Empty,
                colorSpace: (SceneColorSpace)42)).ParamName);
        Assert.Equal("colorSpaceProvenance", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 0, ReadOnlySpan<byte>.Empty,
                colorSpaceProvenance: (SceneValueProvenance)42)).ParamName);
    }

    /// <summary>Invalid component counts, strides and budgets are rejected even for empty streams.</summary>
    [Fact]
    public void RejectsInvalidLayoutAndBudgetValues()
    {
        Assert.Equal("components", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 0, 0, ReadOnlySpan<byte>.Empty)).ParamName);
        Assert.Equal("components", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 17, 0, ReadOnlySpan<byte>.Empty)).ParamName);
        Assert.Equal("byteStride", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 0, ReadOnlySpan<byte>.Empty, byteStride: 0)).ParamName);
        Assert.Equal("maximumBytes", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 0, ReadOnlySpan<byte>.Empty, maximumBytes: 0)).ParamName);
        Assert.Equal("maximumCount", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 0, ReadOnlySpan<byte>.Empty, maximumCount: -1)).ParamName);
    }

    /// <summary>Absent or blank attribute identities are rejected instead of being replaced with inferred names.</summary>
    /// <param name="identity">An invalid source name or semantic.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void RejectsBlankIdentities(string? identity)
    {
        Assert.Equal("name", Assert.ThrowsAny<ArgumentException>(() =>
            new SceneAttributeStream(identity!, "native.scalar", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 0, ReadOnlySpan<byte>.Empty)).ParamName);
        Assert.Equal("semantic", Assert.ThrowsAny<ArgumentException>(() =>
            new SceneAttributeStream("values", identity!, SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 1, 0, ReadOnlySpan<byte>.Empty)).ParamName);
    }

    /// <summary>Asynchronous output retains exact padding, does not flush and leaves output lifetime to the caller.</summary>
    [Fact]
    public async Task WritesExactStorageWithoutClosingOrFlushingOutput()
    {
        byte[] content = [0x34, 0x12, 0xa5, 0x5a];
        var stream = new SceneAttributeStream("padded", "native.scalar", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt16, 1, 1, content, byteStride: 4);
        using var destination = new CapabilityReportOutputStream();
        await stream.WriteToAsync(destination, TestContext.Current.CancellationToken);

        Assert.Equal(content, destination.ToArray());
        Assert.Equal(1, destination.AsyncWrites);
        Assert.Equal(0, destination.SynchronousWrites);
        Assert.Equal(0, destination.AsyncFlushes);
        Assert.Equal(0, destination.SynchronousFlushes);
        Assert.False(destination.IsDisposed);
        destination.WriteByte(9);
        Assert.Equal(5, destination.Length);
    }

    /// <summary>Cancellation prevents output access and preserves the caller's cancellation token and stream ownership.</summary>
    [Fact]
    public async Task CanceledWritesDoNotTouchTheDestination()
    {
        var stream = new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 1, new byte[] { 1 });
        using var destination = new CapabilityReportOutputStream();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            stream.WriteToAsync(destination, cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, destination.AsyncWrites);
        Assert.Equal(0, destination.Length);
        Assert.False(destination.IsDisposed);
    }

    /// <summary>Output failures preserve the exact exception, original attribute bytes and destination ownership.</summary>
    [Fact]
    public async Task WriteFailuresPropagateWithoutReleasingOutput()
    {
        byte[] content = [1, 2, 3, 4, 5, 6, 7, 8, 9];
        var stream = new SceneAttributeStream("values", "native.scalar", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 9, content);
        var failure = new IOException("Synthetic attribute output failure.");
        using var destination = new CapabilityReportOutputStream { WriteFailure = failure };

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() =>
            stream.WriteToAsync(destination, TestContext.Current.CancellationToken).AsTask()));

        Assert.Equal(content[..8], destination.ToArray());
        Assert.Equal(content, stream.CopyContent());
        Assert.False(destination.IsDisposed);
    }
    /// <summary>Copies exact stride padding across tuple boundaries into only the requested destination slice.</summary>
    [Fact]
    public void BoundedCopyRetainsPaddingWithoutExposingOwnedStorage()
    {
        byte[] content = [1, 2, 3, 4, 0xA5, 0x5A, 5, 6, 7, 8, 0xCC, 0xDD];
        var stream = new SceneAttributeStream("packed", "native.packet", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 2, content, byteStride: 6);
        byte[] output = [99, 99, 99, 99, 99, 99, 99, 99, 99];

        stream.CopyContentTo(3, output.AsSpan(1, 7));

        Assert.Equal(new byte[] { 99, 4, 0xA5, 0x5A, 5, 6, 7, 8, 99 }, output);
        output[1] = 0;
        Assert.Equal(content, stream.CopyContent());
        stream.CopyContentTo(10, output.AsSpan(1, 2));
        Assert.Equal(0xCC, output[1]);
        Assert.Equal(0xDD, output[2]);
    }

    /// <summary>Accepts empty endpoint ranges and rejects overflow or short ranges before touching borrowed output.</summary>
    [Fact]
    public void BoundedCopyValidatesEntireRangeBeforeWriting()
    {
        var stream = new SceneAttributeStream("packed", "native.packet", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 1, new byte[] { 1, 2, 3, 4 });
        byte[] output = [99, 99];
        stream.CopyContentTo(0, Span<byte>.Empty);
        stream.CopyContentTo(4, Span<byte>.Empty);

        Assert.Throws<ArgumentOutOfRangeException>("sourceOffset", () => stream.CopyContentTo(-1, output));
        Assert.Throws<ArgumentOutOfRangeException>("sourceOffset", () => stream.CopyContentTo(int.MaxValue, output));
        Assert.Throws<ArgumentOutOfRangeException>("destination", () => stream.CopyContentTo(3, output));
        Assert.Throws<ArgumentOutOfRangeException>("destination", () => stream.CopyContentTo(4, output));

        Assert.Equal(new byte[] { 99, 99 }, output);
        var empty = new SceneAttributeStream("empty", "native.packet", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 0, ReadOnlySpan<byte>.Empty);
        empty.CopyContentTo(0, Span<byte>.Empty);
        Assert.Throws<ArgumentOutOfRangeException>("destination", () => empty.CopyContentTo(0, output));
        Assert.Equal(new byte[] { 99, 99 }, output);
    }

}
