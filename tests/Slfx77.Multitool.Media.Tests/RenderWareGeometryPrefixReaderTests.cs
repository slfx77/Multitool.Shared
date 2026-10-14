// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Media.RenderWare;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks geometry prefix storage independently of version, morph and triangle admission policies.</summary>
public sealed class RenderWareGeometryPrefixReaderTests
{
    private static readonly RenderWareGeometryPrefixLayout FullLayout = new(true, true, 2);
    private static readonly byte[] ExpectedMorphData = [0xDE, 0xAD, 0x7F, 0x12, 0x34];

    /// <summary>Both header layouts preserve explicit channels and decode DFF triangle words without changing winding.</summary>
    /// <param name="surfaceProperties">Whether the optional three surface values precede the arrays.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesRawHeaderColorsAllUvSetsAndTriangleOrder(bool surfaceProperties)
    {
        var layout = new RenderWareGeometryPrefixLayout(surfaceProperties, true, 2);
        var body = CreateBody(layout);
        Assert.True(RenderWareGeometryPrefixReader.TryRead(body, layout, out var view,
            TestContext.Current.CancellationToken));

        Assert.Equal(layout, view.Layout);
        Assert.Equal(0xF3070000u, view.RawFlags);
        Assert.Equal(uint.MaxValue, view.RawMorphTargetCount);
        Assert.Equal(2, view.VertexCount);
        Assert.Equal(1, view.TriangleCount);
        Assert.Equal(surfaceProperties ? 76 : 64, view.PrefixByteLength);
        if (surfaceProperties)
        {
            Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), view.SurfaceProperties);
        }
        Assert.Equal(0x44332211u, view.GetColorRgba(0));
        Assert.Equal(0x88776655u, view.GetColorRgba(1));
        Assert.Equal(new Vector2(0.25f, -0.5f), view.GetUv(0, 0));
        Assert.Equal(new Vector2(1.25f, -1.5f), view.GetUv(0, 1));
        Assert.Equal(new Vector2(2.25f, -2.5f), view.GetUv(1, 0));
        Assert.Equal(new Vector2(3.25f, -3.5f), view.GetUv(1, 1));
        Assert.Equal(new RenderWareTriangle(11, 22, 33, 0xBEEF), view.GetTriangle(0));
        Assert.Equal(ExpectedMorphData, view.MorphData.ToArray());
    }

    /// <summary>Optional channels do not displace the triangle array when other channels are absent.</summary>
    /// <param name="surfaceProperties">Whether the body contains surface properties.</param>
    /// <param name="colors">Whether the body contains vertex colors.</param>
    /// <param name="uvSets">The explicit number of UV arrays.</param>
    /// <param name="expectedPrefixLength">The independently counted byte extent before morph storage.</param>
    [Theory]
    [InlineData(false, false, 0, 24)]
    [InlineData(true, false, 1, 52)]
    [InlineData(false, true, 0, 32)]
    public void OptionalChannelOffsetsRemainIndependent(bool surfaceProperties, bool colors, int uvSets,
        int expectedPrefixLength)
    {
        var layout = new RenderWareGeometryPrefixLayout(surfaceProperties, colors, uvSets);
        var body = CreateBody(layout, includeMorphData: false);
        Assert.True(RenderWareGeometryPrefixReader.TryRead(body, layout, out var view,
            TestContext.Current.CancellationToken));

        Assert.Equal(expectedPrefixLength, view.PrefixByteLength);
        Assert.Equal(new RenderWareTriangle(11, 22, 33, 0xBEEF), view.GetTriangle(0));
        Assert.True(view.MorphData.IsEmpty);
    }

    /// <summary>Empty geometry leaves arbitrary morph bytes untouched and does not invent a limit on empty UV sets.</summary>
    /// <param name="includeMorphData">Whether opaque bytes follow the empty geometry prefix.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyCountsPreserveSuffixWithArbitraryUvCount(bool includeMorphData)
    {
        var body = new byte[16 + (includeMorphData ? ExpectedMorphData.Length : 0)];
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(12), uint.MaxValue);
        if (includeMorphData)
        {
            ExpectedMorphData.CopyTo(body, 16);
        }
        var layout = new RenderWareGeometryPrefixLayout(false, true, int.MaxValue);
        Assert.True(RenderWareGeometryPrefixReader.TryRead(body, layout, out var view,
            TestContext.Current.CancellationToken));

        Assert.Equal(0, view.VertexCount);
        Assert.Equal(0, view.TriangleCount);
        Assert.Equal(int.MaxValue, view.Layout.UvSetCount);
        Assert.Equal(uint.MaxValue, view.RawMorphTargetCount);
        Assert.Equal(16, view.PrefixByteLength);
        Assert.Equal(includeMorphData ? ExpectedMorphData.Length : 0, view.MorphData.Length);
    }

    /// <summary>A large vertex count needs no bytes without channels, but its UV product must still fit physical storage.</summary>
    [Fact]
    public void LargeVertexCountRequiresOnlyTheSelectedChannelStorage()
    {
        var body = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), int.MaxValue);
        var layout = new RenderWareGeometryPrefixLayout(false, false, 0);
        Assert.True(RenderWareGeometryPrefixReader.TryRead(body, layout, out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(int.MaxValue, view.VertexCount);
        Assert.Equal(16, view.PrefixByteLength);
        Assert.True(view.MorphData.IsEmpty);

        layout = new RenderWareGeometryPrefixLayout(false, false, int.MaxValue);
        Assert.False(RenderWareGeometryPrefixReader.TryRead(body, layout, out view,
            TestContext.Current.CancellationToken));
        AssertDefaultView(view);
    }

    /// <summary>Every missing byte of the header, surface values or declared arrays refuses and clears a previous view.</summary>
    [Fact]
    public void RejectsEveryTruncatedPrefixAndClearsOutput()
    {
        var body = CreateBody(FullLayout, includeMorphData: false);
        for (var length = 0; length < 76; length++)
        {
            Assert.True(RenderWareGeometryPrefixReader.TryRead(body, FullLayout, out var view,
                TestContext.Current.CancellationToken));
            Assert.False(RenderWareGeometryPrefixReader.TryRead(body.AsSpan(0, length), FullLayout, out view,
                TestContext.Current.CancellationToken));
            AssertDefaultView(view);
        }
    }

    /// <summary>Unsigned counts and multiplication-sized declarations fail before indexing the small physical payload.</summary>
    /// <param name="offset">The triangle or vertex count word to replace.</param>
    /// <param name="count">An impossible declaration for the authored body.</param>
    [Theory]
    [InlineData(4, 0x7FFFFFFFu)]
    [InlineData(8, 0x7FFFFFFFu)]
    [InlineData(4, uint.MaxValue)]
    [InlineData(8, uint.MaxValue)]
    public void RejectsMaliciousCountsWithoutOverflow(int offset, uint count)
    {
        var body = CreateBody(FullLayout);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(offset), count);

        Assert.False(RenderWareGeometryPrefixReader.TryRead(body, FullLayout, out var view,
            TestContext.Current.CancellationToken));
        AssertDefaultView(view);
    }

    /// <summary>Negative layouts and oversized UV products refuse without signed arithmetic overflow.</summary>
    /// <param name="uvSets">An invalid or physically impossible explicit UV count.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void RejectsInvalidUvLayoutOrExtent(int uvSets)
    {
        var body = CreateBody(FullLayout);
        var layout = new RenderWareGeometryPrefixLayout(true, true, uvSets);
        Assert.False(RenderWareGeometryPrefixReader.TryRead(body, layout, out var view,
            TestContext.Current.CancellationToken));
        AssertDefaultView(view);
    }

    /// <summary>Validated channel storage and the morph suffix borrow the caller's bytes rather than copied arrays.</summary>
    [Fact]
    public void ViewBorrowsChannelAndMorphStorage()
    {
        var body = CreateBody(FullLayout);
        Assert.True(RenderWareGeometryPrefixReader.TryRead(body, FullLayout, out var view,
            TestContext.Current.CancellationToken));
        Assert.True(((ReadOnlySpan<byte>)body).Overlaps(view.MorphData, out var offset));
        Assert.Equal(76, offset);

        // Deliberate same-layout mutation demonstrates aliasing; callers must otherwise retain unchanged storage.
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(28), 0xA1B2C3D4u);
        BinaryPrimitives.WriteSingleLittleEndian(body.AsSpan(60), 17.25f);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(68), 99);
        body[76] = 0x42;
        Assert.Equal(0xA1B2C3D4u, view.GetColorRgba(0));
        Assert.Equal(new Vector2(17.25f, -3.5f), view.GetUv(1, 1));
        Assert.Equal(new RenderWareTriangle(11, 99, 33, 0xBEEF), view.GetTriangle(0));
        Assert.Equal((byte)0x42, view.MorphData[0]);
    }

    /// <summary>Surface and UV values retain signed zero, infinities and NaN payloads for caller-side validation.</summary>
    [Fact]
    public void PreservesRawNonfiniteFloatBits()
    {
        var body = CreateBody(FullLayout);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(16), 0x80000000u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(20), 0x7F800000u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(24), 0x7FC01234u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(36), 0xFF800000u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(40), 0x7FC04321u);
        Assert.True(RenderWareGeometryPrefixReader.TryRead(body, FullLayout, out var view,
            TestContext.Current.CancellationToken));

        var surface = view.SurfaceProperties;
        Assert.Equal(unchecked((int)0x80000000u), BitConverter.SingleToInt32Bits(surface.X));
        Assert.Equal(0x7F800000, BitConverter.SingleToInt32Bits(surface.Y));
        Assert.Equal(0x7FC01234, BitConverter.SingleToInt32Bits(surface.Z));
        var uv = view.GetUv(0, 0);
        Assert.Equal(unchecked((int)0xFF800000u), BitConverter.SingleToInt32Bits(uv.X));
        Assert.Equal(0x7FC04321, BitConverter.SingleToInt32Bits(uv.Y));
    }

    /// <summary>Array indices are bounded by declared counts even though physical morph bytes follow the arrays.</summary>
    [Fact]
    public void AccessorsRejectIndicesOutsideTheirOwnArrays()
    {
        var body = CreateBody(FullLayout);
        Assert.Throws<ArgumentOutOfRangeException>(() => Access(body, FullLayout, "color", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Access(body, FullLayout, "color", 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Access(body, FullLayout, "uv", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Access(body, FullLayout, "uv", 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Access(body, FullLayout, "uv", 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Access(body, FullLayout, "uv", 0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Access(body, FullLayout, "triangle", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Access(body, FullLayout, "triangle", int.MaxValue));
    }

    /// <summary>Absent optional values cannot reinterpret the first triangle or opaque morph bytes.</summary>
    [Fact]
    public void AbsentOptionalChannelsRemainUnavailable()
    {
        var layout = new RenderWareGeometryPrefixLayout(false, false, 0);
        var body = CreateBody(layout);
        Assert.Throws<InvalidOperationException>(() => Access(body, layout, "surface", 0));
        Assert.Throws<InvalidOperationException>(() => Access(body, layout, "color", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Access(body, layout, "uv", 0));
    }

    /// <summary>Pre-cancellation throws with the original token and clears an already admitted borrowed view.</summary>
    [Fact]
    public void CancellationClearsOutputBeforeThrowing()
    {
        var body = CreateBody(FullLayout);
        Assert.True(RenderWareGeometryPrefixReader.TryRead(body, FullLayout, out var view,
            TestContext.Current.CancellationToken));
        var token = new CancellationToken(canceled: true);
        OperationCanceledException? canceled = null;
        try
        {
            _ = RenderWareGeometryPrefixReader.TryRead(body, FullLayout, out view, token);
        }
        catch (OperationCanceledException exception)
        {
            canceled = exception;
        }
        Assert.NotNull(canceled);
        Assert.Equal(token, canceled.CancellationToken);
        AssertDefaultView(view);
    }

    /// <summary>Successful reads, scalar access and malicious-count refusal allocate no channel copies or result arrays.</summary>
    [Fact]
    public void ReadingAndRefusalAllocateNothing()
    {
        var body = CreateBody(FullLayout);
        var malformed = CreateBody(FullLayout);
        BinaryPrimitives.WriteUInt32LittleEndian(malformed.AsSpan(4), uint.MaxValue);
        var token = TestContext.Current.CancellationToken;
        var expected = ReadChecksum(body, token) + ReadChecksum(malformed, token);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var checksum = 0L;
        for (var iteration = 0; iteration < 32; iteration++)
        {
            checksum += ReadChecksum(body, token) + ReadChecksum(malformed, token);
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(expected * 32, checksum);
        Assert.Equal(0L, allocated);
    }

    /// <summary>Writes two vertices' channels and one deliberately out-of-range triangle in documented source order.</summary>
    /// <param name="layout">The explicitly authored optional channel layout.</param>
    /// <param name="includeMorphData">Whether to append the opaque morph suffix.</param>
    /// <returns>A complete geometry prefix with its optional uninterpreted suffix.</returns>
    private static byte[] CreateBody(RenderWareGeometryPrefixLayout layout, bool includeMorphData = true)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(0xF3070000u); // Raw flags intentionally do not advertise the explicit color/UV layout.
        writer.Write(1);
        writer.Write(2);
        writer.Write(uint.MaxValue);
        if (layout.HasSurfaceProperties)
        {
            writer.Write(0.25f);
            writer.Write(0.5f);
            writer.Write(0.75f);
        }
        if (layout.HasColors)
        {
            writer.Write(0x44332211u);
            writer.Write(0x88776655u);
        }
        for (var set = 0; set < layout.UvSetCount; set++)
        {
            writer.Write(set * 2 + 0.25f);
            writer.Write(-set * 2 - 0.5f);
            writer.Write(set * 2 + 1.25f);
            writer.Write(-set * 2 - 1.5f);
        }
        writer.Write((ushort)22);
        writer.Write((ushort)11);
        writer.Write((ushort)0xBEEF);
        writer.Write((ushort)33);
        if (includeMorphData)
        {
            writer.Write(ExpectedMorphData);
        }
        writer.Flush();
        return stream.ToArray();
    }

    /// <summary>Checks that failure or cancellation does not publish any earlier header or borrowed suffix.</summary>
    /// <param name="view">The output returned by the reader.</param>
    private static void AssertDefaultView(RenderWareGeometryPrefixView view)
    {
        Assert.Equal(default, view.Layout);
        Assert.Equal(0u, view.RawFlags);
        Assert.Equal(0u, view.RawMorphTargetCount);
        Assert.Equal(0, view.VertexCount);
        Assert.Equal(0, view.TriangleCount);
        Assert.Equal(0, view.PrefixByteLength);
        Assert.True(view.MorphData.IsEmpty);
    }

    /// <summary>Invokes one getter without capturing the borrowed view inside an assertion delegate.</summary>
    /// <param name="body">The complete authored source bytes.</param>
    /// <param name="layout">The exact source layout.</param>
    /// <param name="field">The accessor to invoke.</param>
    /// <param name="index">The vertex or triangle index.</param>
    /// <param name="set">The UV set index when applicable.</param>
    private static void Access(byte[] body, RenderWareGeometryPrefixLayout layout, string field, int index, int set = 0)
    {
        if (!RenderWareGeometryPrefixReader.TryRead(body, layout, out var view, TestContext.Current.CancellationToken))
        {
            throw new InvalidDataException("The authored test body is incomplete.");
        }
        switch (field)
        {
            case "surface":
                _ = view.SurfaceProperties;
                break;
            case "color":
                _ = view.GetColorRgba(index);
                break;
            case "uv":
                _ = view.GetUv(set, index);
                break;
            case "triangle":
                _ = view.GetTriangle(index);
                break;
            default:
                throw new InvalidDataException("Unknown test accessor.");
        }
    }

    /// <summary>Exercises prefix validation and borrowed scalar reads outside the assertion infrastructure.</summary>
    /// <param name="body">The body to validate against the full layout.</param>
    /// <param name="token">The active test cancellation token.</param>
    /// <returns>A checksum of raw stored values, or minus one for an incomplete body.</returns>
    private static long ReadChecksum(ReadOnlySpan<byte> body, CancellationToken token)
    {
        if (!RenderWareGeometryPrefixReader.TryRead(body, FullLayout, out var view, token))
        {
            return -1;
        }
        var triangle = view.GetTriangle(0);
        return view.RawFlags + (long)view.RawMorphTargetCount + view.GetColorRgba(1) +
            (long)view.GetUv(1, 1).X + (long)view.SurfaceProperties.Z + triangle.V0 +
            triangle.V1 + triangle.V2 + triangle.MaterialIndex + view.MorphData.Length;
    }
}
