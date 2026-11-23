// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Media.RenderWare;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the observed WORLD sector storage without game-specific geometry admission.</summary>
public sealed class RenderWareWorldSectorReaderTests
{
    private static readonly RenderWareWorldSectorLayout FullLayout = new(true, true, 2);
    private static readonly byte[] ExpectedSuffix = [0xDE, 0xAD, 0x7F];

    /// <summary>Modern triangles are decoded only when their material-last order is explicitly selected.</summary>
    [Fact]
    public void MaterialLastOrderIsExplicitAndDoesNotChangeLegacyDefault()
    {
        var payload = new byte[52];
        BinaryPrimitives.WriteInt32LittleEndian(payload, int.MaxValue);
        BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(4), 1);
        // A structurally valid empty vertex array intentionally leaves index admission to the adapter.
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(44), 11);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(46), 22);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(48), 33);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(50), ushort.MaxValue);
        var modern = new RenderWareWorldSectorLayout(false, false, 0, RenderWareWorldTriangleOrder.MaterialLast);
        Assert.True(RenderWareWorldSectorReader.TryRead(payload, modern, out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(int.MaxValue, view.MaterialBase);
        Assert.Equal(new RenderWareTriangle(11, 22, 33, ushort.MaxValue), view.GetTriangle(0));
        Assert.True(view.TrailingBytes.IsEmpty);
        Assert.True(RenderWareWorldSectorReader.TryRead(payload, new RenderWareWorldSectorLayout(false, false, 0),
            out view, TestContext.Current.CancellationToken));
        Assert.Equal(new RenderWareTriangle(22, 33, ushort.MaxValue, 11), view.GetTriangle(0));
    }

    /// <summary>Unknown order selectors refuse the body instead of silently choosing a triangle layout.</summary>
    [Fact]
    public void UndefinedTriangleOrderIsRejected()
    {
        var layout = new RenderWareWorldSectorLayout(false, false, 0, (RenderWareWorldTriangleOrder)42);
        Assert.False(RenderWareWorldSectorReader.TryRead(new byte[44], layout, out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, view.VertexCount);
        Assert.True(view.TrailingBytes.IsEmpty);
    }

    /// <summary>All header words, array lanes, UV sets and material-first indices retain source values.</summary>
    [Fact]
    public void PreservesAllDeclaredStorage()
    {
        var payload = CreateSector(FullLayout);
        Assert.True(RenderWareWorldSectorReader.TryRead(payload, FullLayout, out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(FullLayout, view.Layout);
        Assert.Equal(-17, view.MaterialBase);
        Assert.Equal(2, view.VertexCount);
        Assert.Equal(1, view.TriangleCount);
        Assert.Equal(new Vector3(6, 5, 4), view.BoundsFirst);
        Assert.Equal(new Vector3(3, 2, 1), view.BoundsSecond);
        Assert.Equal(0xDEADBEEFu, view.Reserved0);
        Assert.Equal(0xCAFEBABEu, view.Reserved1);
        Assert.Equal(new Vector3(10, 20, 30), view.GetPosition(0));
        Assert.Equal(new Vector3(11, 21, 31), view.GetPosition(1));
        Assert.Equal(new RenderWarePackedNormal(-128, -1, 127, 0xA5), view.GetPackedNormal(0));
        Assert.Equal(new RenderWarePackedNormal(0, 0, 0, 0xFF), view.GetPackedNormal(1));
        Assert.Equal(0x44332211u, view.GetColor(0));
        Assert.Equal(0x44332212u, view.GetColor(1));
        Assert.Equal(new Vector2(0.25f, 0.5f), view.GetUv(0, 0));
        Assert.Equal(new Vector2(1.25f, 1.5f), view.GetUv(0, 1));
        Assert.Equal(new Vector2(10.25f, 10.5f), view.GetUv(1, 0));
        Assert.Equal(new Vector2(11.25f, 11.5f), view.GetUv(1, 1));
        Assert.Equal(new RenderWareTriangle(ushort.MaxValue, 0x8000, 42, 0xFFFE), view.GetTriangle(0));
        Assert.Equal(ExpectedSuffix, view.TrailingBytes.ToArray());
        Assert.True(((ReadOnlySpan<byte>)payload).Overlaps(view.TrailingBytes, out var suffixOffset));
        Assert.Equal(124, suffixOffset);
    }

    /// <summary>Optional arrays use independent offsets for every observed combination.</summary>
    /// <param name="normals">Whether packed normals are present.</param>
    /// <param name="colors">Whether vertex colors are present.</param>
    /// <param name="uvSets">The number of UV sets.</param>
    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(false, false, 1)]
    [InlineData(false, false, 2)]
    [InlineData(false, true, 0)]
    [InlineData(false, true, 1)]
    [InlineData(false, true, 2)]
    [InlineData(true, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(true, false, 2)]
    [InlineData(true, true, 0)]
    [InlineData(true, true, 1)]
    [InlineData(true, true, 2)]
    public void OptionalArrayOffsetsRemainIndependent(bool normals, bool colors, int uvSets)
    {
        var layout = new RenderWareWorldSectorLayout(normals, colors, uvSets);
        var payload = CreateSector(layout, false);
        Assert.True(RenderWareWorldSectorReader.TryRead(payload, layout, out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(new Vector3(11, 21, 31), view.GetPosition(1));
        if (normals)
        {
            Assert.Equal(new RenderWarePackedNormal(0, 0, 0, 0xFF), view.GetPackedNormal(1));
        }

        if (colors)
        {
            Assert.Equal(0x44332212u, view.GetColor(1));
        }

        for (var set = 0; set < uvSets; set++)
        {
            Assert.Equal(new Vector2(set * 10 + 1.25f, set * 10 + 1.5f), view.GetUv(set, 1));
        }

        Assert.Equal(new RenderWareTriangle(ushort.MaxValue, 0x8000, 42, 0xFFFE), view.GetTriangle(0));
        Assert.True(view.TrailingBytes.IsEmpty);
    }

    /// <summary>Float bit patterns are decoded without finite-value checks or normalization.</summary>
    [Fact]
    public void PreservesNonfiniteAndSignedZeroFloatBits()
    {
        var layout = new RenderWareWorldSectorLayout(false, false, 0);
        var payload = CreateSector(layout);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(44), 0x80000000u);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(48), 0x7F800000u);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(52), 0x7FC01234u);
        Assert.True(RenderWareWorldSectorReader.TryRead(payload, layout, out var view,
            TestContext.Current.CancellationToken));
        var position = view.GetPosition(0);
        Assert.Equal(unchecked((int)0x80000000u), BitConverter.SingleToInt32Bits(position.X));
        Assert.Equal(0x7F800000, BitConverter.SingleToInt32Bits(position.Y));
        Assert.Equal(0x7FC01234, BitConverter.SingleToInt32Bits(position.Z));
    }

    /// <summary>Zero vertices require no UV bytes even when the caller declares many sets.</summary>
    [Fact]
    public void EmptySectorDoesNotInventUvCountLimit()
    {
        var payload = new byte[44];
        var layout = new RenderWareWorldSectorLayout(true, true, int.MaxValue);
        Assert.True(RenderWareWorldSectorReader.TryRead(payload, layout, out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, view.VertexCount);
        Assert.Equal(0, view.TriangleCount);
        Assert.Equal(int.MaxValue, view.Layout.UvSetCount);
        Assert.True(view.TrailingBytes.IsEmpty);
    }

    /// <summary>A caller-selected UV count beyond the observed two sets still uses bounded storage.</summary>
    [Fact]
    public void PreservesAdditionalCallerDeclaredUvSets()
    {
        var layout = new RenderWareWorldSectorLayout(false, false, 3);
        var payload = CreateSector(layout, false);
        Assert.True(RenderWareWorldSectorReader.TryRead(payload, layout, out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(new Vector2(21.25f, 21.5f), view.GetUv(2, 1));
    }

    /// <summary>A truncated header or array cannot borrow bytes outside the exact STRUCT body.</summary>
    /// <param name="length">The available prefix of a complete 124-byte body.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(43)]
    [InlineData(44)]
    [InlineData(67)]
    [InlineData(75)]
    [InlineData(83)]
    [InlineData(115)]
    [InlineData(123)]
    public void RejectsTruncatedHeaderAndArrays(int length)
    {
        var payload = CreateSector(FullLayout);
        Assert.False(RenderWareWorldSectorReader.TryRead(payload.AsSpan(0, length), FullLayout, out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, view.VertexCount);
        Assert.Equal(0, view.TriangleCount);
    }

    /// <summary>Negative or enormous source counts fail before unsafe offset arithmetic.</summary>
    /// <param name="offset">The header word to replace.</param>
    /// <param name="count">The invalid count.</param>
    [Theory]
    [InlineData(4, -1)]
    [InlineData(8, -1)]
    [InlineData(4, int.MaxValue)]
    [InlineData(8, int.MaxValue)]
    public void RejectsInvalidSourceCounts(int offset, int count)
    {
        var payload = CreateSector(FullLayout);
        BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(offset), count);
        Assert.False(RenderWareWorldSectorReader.TryRead(payload, FullLayout, out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, view.VertexCount);
    }

    /// <summary>UV count products are bounded by the remaining bytes before multiplication.</summary>
    /// <param name="vertexCount">The vertex count used to exercise both early and UV-specific bounds.</param>
    /// <param name="uvSets">The invalid or physically impossible UV count.</param>
    [Theory]
    [InlineData(2, -1)]
    [InlineData(2, int.MaxValue)]
    [InlineData(int.MaxValue, int.MaxValue)]
    public void RejectsInvalidUvExtentsWithoutOverflow(int vertexCount, int uvSets)
    {
        var payload = CreateSector(FullLayout);
        BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(8), vertexCount);
        var layout = new RenderWareWorldSectorLayout(true, true, uvSets);
        Assert.False(RenderWareWorldSectorReader.TryRead(payload, layout, out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, view.VertexCount);
    }

    /// <summary>Cancellation clears a previously admitted view before it throws.</summary>
    [Fact]
    public void CancellationClearsOutputBeforeThrowing()
    {
        var payload = CreateSector(FullLayout);
        Assert.True(RenderWareWorldSectorReader.TryRead(payload, FullLayout, out var view,
            TestContext.Current.CancellationToken));
        var token = new CancellationToken(true);
        OperationCanceledException? canceled = null;
        try
        {
            _ = RenderWareWorldSectorReader.TryRead(payload, FullLayout, out view, token);
        }
        catch (OperationCanceledException exception)
        {
            canceled = exception;
        }

        Assert.NotNull(canceled);
        Assert.Equal(token, canceled.CancellationToken);
        Assert.Equal(0, view.VertexCount);
        Assert.Equal(0, view.TriangleCount);
        Assert.True(view.TrailingBytes.IsEmpty);
    }

    /// <summary>Every array getter rejects positions outside its own validated storage.</summary>
    /// <param name="field">The accessor to exercise.</param>
    /// <param name="index">The vertex or triangle position.</param>
    /// <param name="set">The UV set when applicable.</param>
    [Theory]
    [InlineData("position", -1, 0)]
    [InlineData("position", 2, 0)]
    [InlineData("normal", -1, 0)]
    [InlineData("normal", int.MaxValue, 0)]
    [InlineData("color", -1, 0)]
    [InlineData("color", 2, 0)]
    [InlineData("uv", -1, 0)]
    [InlineData("uv", 2, 0)]
    [InlineData("uv", 0, -1)]
    [InlineData("uv", 0, 2)]
    [InlineData("triangle", -1, 0)]
    [InlineData("triangle", 1, 0)]
    public void ArrayAccessIsBounded(string field, int index, int set)
    {
        var payload = CreateSector(FullLayout);
        Assert.Throws<ArgumentOutOfRangeException>(() => AccessField(payload, FullLayout, field, index, set));
    }

    /// <summary>Absent optional arrays cannot read a following array as their own data.</summary>
    /// <param name="field">The optional accessor to exercise.</param>
    [Theory]
    [InlineData("normal")]
    [InlineData("color")]
    public void AbsentOptionalArrayThrows(string field)
    {
        var layout = new RenderWareWorldSectorLayout(false, false, 0);
        var payload = CreateSector(layout);
        Assert.Throws<InvalidOperationException>(() => AccessField(payload, layout, field, 0, 0));
    }

    /// <summary>Neither validation nor scalar reads allocate or copy vertex arrays.</summary>
    [Fact]
    public void ReadingAndAccessAllocateNothing()
    {
        var payload = CreateSector(FullLayout);
        var expected = ReadChecksum(payload);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var checksum = 0L;
        for (var iteration = 0; iteration < 32; iteration++)
        {
            checksum += ReadChecksum(payload);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(expected * 32, checksum);
        Assert.Equal(0L, allocated);
    }

    /// <summary>Writes a two-vertex sector with raw header evidence and deliberately out-of-range triangle references.</summary>
    /// <param name="layout">The arrays to write in their explicit source order.</param>
    /// <param name="includeSuffix">Whether to append the opaque test suffix.</param>
    /// <returns>A complete STRUCT body, without a chunk header.</returns>
    private static byte[] CreateSector(RenderWareWorldSectorLayout layout, bool includeSuffix = true)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(-17);
        writer.Write(1);
        writer.Write(2);
        for (var bound = 6; bound > 0; bound--)
        {
            writer.Write((float)bound);
        }

        writer.Write(0xDEADBEEFu);
        writer.Write(0xCAFEBABEu);
        for (var vertex = 0; vertex < 2; vertex++)
        {
            writer.Write(10f + vertex);
            writer.Write(20f + vertex);
            writer.Write(30f + vertex);
        }

        if (layout.HasPackedNormals)
        {
            writer.Write(0xA57FFF80u);
            writer.Write(0xFF000000u);
        }

        if (layout.HasColors)
        {
            writer.Write(0x44332211u);
            writer.Write(0x44332212u);
        }

        for (var set = 0; set < layout.UvSetCount; set++)
        {
            for (var vertex = 0; vertex < 2; vertex++)
            {
                writer.Write(set * 10 + vertex + 0.25f);
                writer.Write(set * 10 + vertex + 0.5f);
            }
        }

        writer.Write((ushort)0xFFFE);
        writer.Write(ushort.MaxValue);
        writer.Write((ushort)0x8000);
        writer.Write((ushort)42);
        if (includeSuffix)
        {
            writer.Write(ExpectedSuffix);
        }

        writer.Flush();
        return stream.ToArray();
    }

    /// <summary>Invokes an accessor without capturing a borrowed ref struct in the assertion delegate.</summary>
    /// <param name="payload">The complete test body.</param>
    /// <param name="layout">The layout matching that body.</param>
    /// <param name="field">The accessor name.</param>
    /// <param name="index">The vertex or triangle position.</param>
    /// <param name="set">The UV set when applicable.</param>
    private static void AccessField(byte[] payload, RenderWareWorldSectorLayout layout, string field, int index,
        int set)
    {
        if (!RenderWareWorldSectorReader.TryRead(payload, layout, out var view, TestContext.Current.CancellationToken))
        {
            throw new InvalidDataException("The test body is incomplete.");
        }

        switch (field)
        {
            case "position":
                _ = view.GetPosition(index);
                break;
            case "normal":
                _ = view.GetPackedNormal(index);
                break;
            case "color":
                _ = view.GetColor(index);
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

    /// <summary>Exercises every borrowed accessor without assertions inside the allocation measurement.</summary>
    /// <param name="payload">The complete body using the full test layout.</param>
    /// <returns>A checksum of the retained fields, or minus one if validation fails.</returns>
    private static long ReadChecksum(ReadOnlySpan<byte> payload)
    {
        if (!RenderWareWorldSectorReader.TryRead(payload, FullLayout, out var view,
                TestContext.Current.CancellationToken))
        {
            return -1;
        }

        var checksum = view.MaterialBase + view.Reserved0 + view.Reserved1;
        checksum += (long)view.BoundsFirst.X + (long)view.BoundsSecond.Z;
        for (var vertex = 0; vertex < view.VertexCount; vertex++)
        {
            checksum += (long)view.GetPosition(vertex).X + view.GetColor(vertex) +
                        view.GetPackedNormal(vertex).FourthLane;
            for (var set = 0; set < view.Layout.UvSetCount; set++)
            {
                checksum += (long)view.GetUv(set, vertex).Y;
            }
        }

        for (var triangle = 0; triangle < view.TriangleCount; triangle++)
        {
            checksum += view.GetTriangle(triangle).MaterialIndex;
        }

        foreach (var value in view.TrailingBytes)
        {
            checksum += value;
        }

        return checksum;
    }
}
