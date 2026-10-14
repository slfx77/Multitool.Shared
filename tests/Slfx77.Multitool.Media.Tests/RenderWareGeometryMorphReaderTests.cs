// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Media.RenderWare;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks morph headers and borrowed arrays without version, presence-value or finite-value admission.</summary>
public sealed class RenderWareGeometryMorphReaderTests
{
    private static readonly float[] Positions = [1, 2, 3, 4, 5, 6];
    private static readonly float[] Normals = [0, 3, 4, -2, 0, 0];
    private static readonly byte[] ExpectedSuffix = [0xDE, 0xAD, 0x7F, 0x12, 0x34];

    /// <summary>The header alone returns owned raw values without requiring its declared arrays to be available.</summary>
    [Fact]
    public void HeaderReaderPreservesOwnedRawValuesWithoutArrayAdmission()
    {
        var body = CreateMorph(int.MinValue, int.MaxValue, vertexCount: 0);
        Assert.Equal(24, RenderWareGeometryMorphReader.HeaderSize);
        Assert.True(RenderWareGeometryMorphReader.TryReadHeader(body, out var header));
        Assert.False(RenderWareGeometryMorphReader.TryRead(body, 2, out _, TestContext.Current.CancellationToken));
        Array.Clear(body);

        Assert.Equal(new Vector4(11, 13, 17, -19), header.BoundingSphere);
        Assert.Equal(int.MinValue, header.PositionsPresence);
        Assert.Equal(int.MaxValue, header.NormalsPresence);
    }

    /// <summary>Every incomplete header refuses and replaces an earlier successful value with default.</summary>
    [Fact]
    public void HeaderReaderRejectsEveryTruncatedHeader()
    {
        var body = CreateMorph();
        for (var length = 0; length < 24; length++)
        {
            Assert.True(RenderWareGeometryMorphReader.TryReadHeader(body, out var header));
            Assert.False(RenderWareGeometryMorphReader.TryReadHeader(body.AsSpan(0, length), out header));
            Assert.Equal(default, header);
        }
    }

    /// <summary>Any signed nonzero presence word selects its complete array, with positions always preceding normals.</summary>
    /// <param name="positionsPresence">The raw signed position-presence word.</param>
    /// <param name="normalsPresence">The raw signed normal-presence word.</param>
    /// <param name="expectedLength">The independently counted header and selected array extent.</param>
    [Theory]
    [InlineData(-7, 2, 72)]
    [InlineData(int.MinValue, 0, 48)]
    [InlineData(0, int.MaxValue, 48)]
    [InlineData(0, 0, 24)]
    public void PreservesPresenceWordsArrayOrderAndSuffix(int positionsPresence, int normalsPresence, int expectedLength)
    {
        var body = CreateMorph(positionsPresence, normalsPresence);
        Assert.True(RenderWareGeometryMorphReader.TryRead(body, 2, out var view, TestContext.Current.CancellationToken));

        Assert.Equal(new Vector4(11, 13, 17, -19), view.Header.BoundingSphere);
        Assert.Equal(positionsPresence, view.Header.PositionsPresence);
        Assert.Equal(normalsPresence, view.Header.NormalsPresence);
        Assert.Equal(2, view.VertexCount);
        Assert.Equal(positionsPresence != 0, view.HasPositions);
        Assert.Equal(normalsPresence != 0, view.HasNormals);
        Assert.Equal(expectedLength, view.ByteLength);
        if (positionsPresence != 0)
        {
            Assert.Equal(new Vector3(1, 2, 3), view.GetPosition(0));
            Assert.Equal(new Vector3(4, 5, 6), view.GetPosition(1));
        }
        if (normalsPresence != 0)
        {
            Assert.Equal(new Vector3(0, 3, 4), view.GetNormal(0));
            Assert.Equal(new Vector3(-2, 0, 0), view.GetNormal(1));
        }
        Assert.Equal(ExpectedSuffix, view.TrailingBytes.ToArray());
        Assert.True(((ReadOnlySpan<byte>)body).Overlaps(view.TrailingBytes, out var offset));
        Assert.Equal(expectedLength, offset);
    }

    /// <summary>Zero vertices consume no array bytes even when both raw presence words select channels.</summary>
    /// <param name="present">Whether both arrays are marked present.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroVerticesPreservePresenceAndEmptyArrayStorage(bool present)
    {
        var body = CreateMorph(present ? -7 : 0, present ? 2 : 0, vertexCount: 0, includeSuffix: false);
        Assert.True(RenderWareGeometryMorphReader.TryRead(body, 0, out var view, TestContext.Current.CancellationToken));

        Assert.Equal(0, view.VertexCount);
        Assert.Equal(present, view.HasPositions);
        Assert.Equal(present, view.HasNormals);
        Assert.Equal(24, view.ByteLength);
        Assert.True(view.TrailingBytes.IsEmpty);
    }

    /// <summary>A large nonnegative count needs no vertex storage when neither array is selected.</summary>
    [Fact]
    public void MaximumVertexCountWithAbsentArraysNeedsOnlyHeader()
    {
        var body = CreateMorph(0, 0, includeSuffix: false);
        Assert.True(RenderWareGeometryMorphReader.TryRead(body, int.MaxValue, out var view,
            TestContext.Current.CancellationToken));

        Assert.Equal(int.MaxValue, view.VertexCount);
        Assert.Equal(24, view.ByteLength);
        Assert.False(view.HasPositions);
        Assert.False(view.HasNormals);
        Assert.True(view.TrailingBytes.IsEmpty);
    }

    /// <summary>Every missing byte in the complete header, position array or normal array prevents publication.</summary>
    [Fact]
    public void RejectsEveryTruncatedBodyAndClearsOutput()
    {
        var body = CreateMorph(includeSuffix: false);
        for (var length = 0; length < 72; length++)
        {
            Assert.True(RenderWareGeometryMorphReader.TryRead(body, 2, out var view,
                TestContext.Current.CancellationToken));
            Assert.False(RenderWareGeometryMorphReader.TryRead(body.AsSpan(0, length), 2, out view,
                TestContext.Current.CancellationToken));
            AssertDefaultView(view);
        }
    }

    /// <summary>Negative counts and an overflowing declared array extent refuse before any indexed access.</summary>
    /// <param name="vertexCount">The invalid count or physically impossible array declaration.</param>
    /// <param name="arraysPresent">Whether both presence words select array storage.</param>
    [Theory]
    [InlineData(-1, false)]
    [InlineData(int.MinValue, false)]
    [InlineData(-1, true)]
    [InlineData(int.MaxValue, true)]
    public void RejectsInvalidCountsWithoutOverflow(int vertexCount, bool arraysPresent)
    {
        var body = CreateMorph(arraysPresent ? -7 : 0, arraysPresent ? 2 : 0);
        Assert.False(RenderWareGeometryMorphReader.TryRead(body, vertexCount, out var view,
            TestContext.Current.CancellationToken));
        AssertDefaultView(view);
    }

    /// <summary>Sphere, position and normal fields preserve signed zero, infinities and NaN payloads without normalization.</summary>
    [Fact]
    public void PreservesRawFloatBitsAcrossHeaderAndArrays()
    {
        var body = CreateMorph();
        BinaryPrimitives.WriteUInt32LittleEndian(body, 0x80000000u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(4), 0x7F800000u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 0x7FC01234u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(12), 0xFF800000u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(24), 0x80000000u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(28), 0x7F800000u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(32), 0x7FC04321u);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(56), 0xFF800000u);
        Assert.True(RenderWareGeometryMorphReader.TryReadHeader(body, out var header));
        Assert.True(RenderWareGeometryMorphReader.TryRead(body, 2, out var view, TestContext.Current.CancellationToken));

        Assert.Equal(unchecked((int)0x80000000u), BitConverter.SingleToInt32Bits(header.BoundingSphere.X));
        Assert.Equal(0x7F800000, BitConverter.SingleToInt32Bits(header.BoundingSphere.Y));
        Assert.Equal(0x7FC01234, BitConverter.SingleToInt32Bits(view.Header.BoundingSphere.Z));
        Assert.Equal(unchecked((int)0xFF800000u), BitConverter.SingleToInt32Bits(view.Header.BoundingSphere.W));
        var position = view.GetPosition(0);
        Assert.Equal(unchecked((int)0x80000000u), BitConverter.SingleToInt32Bits(position.X));
        Assert.Equal(0x7F800000, BitConverter.SingleToInt32Bits(position.Y));
        Assert.Equal(0x7FC04321, BitConverter.SingleToInt32Bits(position.Z));
        Assert.Equal(unchecked((int)0xFF800000u), BitConverter.SingleToInt32Bits(view.GetNormal(0).Z));
    }

    /// <summary>Positions, normals and the arbitrary suffix borrow source storage rather than allocating owned copies.</summary>
    [Fact]
    public void ViewBorrowsArrayAndSuffixStorage()
    {
        var body = CreateMorph();
        Assert.True(RenderWareGeometryMorphReader.TryRead(body, 2, out var view, TestContext.Current.CancellationToken));
        Assert.True(((ReadOnlySpan<byte>)body).Overlaps(view.TrailingBytes, out var offset));
        Assert.Equal(72, offset);

        // Deliberate same-layout mutation demonstrates aliasing; normal callers retain unchanged storage.
        BinaryPrimitives.WriteSingleLittleEndian(body.AsSpan(24), 101);
        BinaryPrimitives.WriteSingleLittleEndian(body.AsSpan(64), 103);
        body[72] = 0x42;
        Assert.Equal(new Vector3(101, 2, 3), view.GetPosition(0));
        Assert.Equal(new Vector3(-2, 103, 0), view.GetNormal(1));
        Assert.Equal((byte)0x42, view.TrailingBytes[0]);
    }

    /// <summary>Both indexed getters reject negative, first-outside and enormous indices before accessing adjacent arrays.</summary>
    [Fact]
    public void AccessorsRemainWithinDeclaredVertexCount()
    {
        var body = CreateMorph();
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadVector(body, 2, normal: false, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadVector(body, 2, normal: false, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadVector(body, 2, normal: false, int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadVector(body, 2, normal: true, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadVector(body, 2, normal: true, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadVector(body, 2, normal: true, int.MaxValue));
    }

    /// <summary>Absent arrays refuse before index validation, while present zero-length arrays have no valid index.</summary>
    [Fact]
    public void AbsentAndEmptyArraysPreserveDistinctAccessFailures()
    {
        var absent = CreateMorph(0, 0);
        Assert.Throws<InvalidOperationException>(() => ReadVector(absent, 2, normal: false, 0));
        Assert.Throws<InvalidOperationException>(() => ReadVector(absent, 2, normal: true, -1));
        var empty = CreateMorph(vertexCount: 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadVector(empty, 0, normal: false, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadVector(empty, 0, normal: true, 0));
    }

    /// <summary>Pre-cancellation clears an earlier borrowed view and throws with the caller's token.</summary>
    [Fact]
    public void CancellationClearsOutputBeforeThrowing()
    {
        var body = CreateMorph();
        Assert.True(RenderWareGeometryMorphReader.TryRead(body, 2, out var view, TestContext.Current.CancellationToken));
        var token = new CancellationToken(canceled: true);
        OperationCanceledException? canceled = null;
        try
        {
            _ = RenderWareGeometryMorphReader.TryRead(body, 2, out view, token);
        }
        catch (OperationCanceledException exception)
        {
            canceled = exception;
        }
        Assert.NotNull(canceled);
        Assert.Equal(token, canceled.CancellationToken);
        AssertDefaultView(view);
    }

    /// <summary>Header reads, complete body validation, scalar access and impossible-count refusal allocate nothing.</summary>
    [Fact]
    public void ReadingAndRefusalAllocateNothing()
    {
        var body = CreateMorph();
        var token = TestContext.Current.CancellationToken;
        var expected = ReadChecksum(body, 2, token) + ReadChecksum(body, int.MaxValue, token);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var checksum = 0L;
        for (var iteration = 0; iteration < 32; iteration++)
        {
            checksum += ReadChecksum(body, 2, token) + ReadChecksum(body, int.MaxValue, token);
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(expected * 32, checksum);
        Assert.Equal(0L, allocated);
    }

    /// <summary>Authors a small morph using explicit signed presence words and distinct position and normal arrays.</summary>
    /// <param name="positionsPresence">The raw position-presence word.</param>
    /// <param name="normalsPresence">The raw normal-presence word.</param>
    /// <param name="vertexCount">The small physical array count, zero or two.</param>
    /// <param name="includeSuffix">Whether to append arbitrary uninterpreted bytes.</param>
    /// <returns>A complete authored header and selected arrays, with its optional suffix.</returns>
    private static byte[] CreateMorph(int positionsPresence = -7, int normalsPresence = 2, int vertexCount = 2,
        bool includeSuffix = true)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(11f);
        writer.Write(13f);
        writer.Write(17f);
        writer.Write(-19f);
        writer.Write(positionsPresence);
        writer.Write(normalsPresence);
        if (positionsPresence != 0)
        {
            foreach (var value in Positions.AsSpan(0, vertexCount * 3))
            {
                writer.Write(value);
            }
        }
        if (normalsPresence != 0)
        {
            foreach (var value in Normals.AsSpan(0, vertexCount * 3))
            {
                writer.Write(value);
            }
        }
        if (includeSuffix)
        {
            writer.Write(ExpectedSuffix);
        }
        writer.Flush();
        return stream.ToArray();
    }

    /// <summary>Checks that failure or cancellation publishes neither header state nor borrowed bytes.</summary>
    /// <param name="view">The reader output to inspect.</param>
    private static void AssertDefaultView(RenderWareGeometryMorphView view)
    {
        Assert.Equal(default, view.Header);
        Assert.Equal(0, view.VertexCount);
        Assert.Equal(0, view.ByteLength);
        Assert.False(view.HasPositions);
        Assert.False(view.HasNormals);
        Assert.True(view.TrailingBytes.IsEmpty);
    }

    /// <summary>Calls one array getter without capturing a borrowed view in an assertion delegate.</summary>
    /// <param name="body">The authored physical bytes.</param>
    /// <param name="vertexCount">The count passed to the body reader.</param>
    /// <param name="normal">Whether to read a normal instead of a position.</param>
    /// <param name="index">The tested array index.</param>
    /// <returns>The selected vector when the array and index are valid.</returns>
    private static Vector3 ReadVector(byte[] body, int vertexCount, bool normal, int index)
    {
        if (!RenderWareGeometryMorphReader.TryRead(body, vertexCount, out var view, TestContext.Current.CancellationToken))
        {
            throw new InvalidDataException("The authored test body is incomplete.");
        }
        return normal ? view.GetNormal(index) : view.GetPosition(index);
    }

    /// <summary>Exercises raw and borrowed reads outside the assertion infrastructure for allocation measurement.</summary>
    /// <param name="body">The authored bytes with both arrays present.</param>
    /// <param name="vertexCount">The requested count, either two or deliberately impossible.</param>
    /// <param name="token">The active test cancellation token.</param>
    /// <returns>A checksum of source values, or minus one when the body is incomplete.</returns>
    private static long ReadChecksum(ReadOnlySpan<byte> body, int vertexCount, CancellationToken token)
    {
        if (!RenderWareGeometryMorphReader.TryReadHeader(body, out var header) ||
            !RenderWareGeometryMorphReader.TryRead(body, vertexCount, out var view, token))
        {
            return -1;
        }
        return (long)header.BoundingSphere.X + header.PositionsPresence + header.NormalsPresence +
            (long)view.GetPosition(1).Z + (long)view.GetNormal(0).Y + view.ByteLength + view.TrailingBytes.Length;
    }
}
