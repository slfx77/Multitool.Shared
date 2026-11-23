// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Media.RenderWare;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks borrowed BinMesh storage independently of game-specific topology admission.</summary>
public sealed class RenderWareBinMeshReaderTests
{
    /// <summary>Little-endian unsigned values and an unsupported topology flag remain unmodified.</summary>
    [Fact]
    public void PreservesRawValuesAndBatchOrder()
    {
        ReadOnlySpan<byte> payload =
        [
            0x78, 0x56, 0x34, 0xF2, 2, 0, 0, 0, 3, 0, 0, 0,
            2, 0, 0, 0, 0xFE, 0xFF, 0xFF, 0xFF,
            0x67, 0x45, 0x23, 0x81, 0xFF, 0xFF, 0xFF, 0xFF,
            1, 0, 0, 0, 9, 0, 0, 0, 5, 0, 0, 0
        ];

        Assert.True(RenderWareBinMeshReader.TryRead(payload, out var view, TestContext.Current.CancellationToken));
        Assert.Equal(0xF2345678u, view.Flags);
        Assert.Equal(2, view.BatchCount);
        Assert.Equal(3u, view.DeclaredTotalIndices);
        Assert.Equal(3L, view.ActualTotalIndices);
        Assert.True(view.TotalAgrees);
        var enumerator = view.GetEnumerator();
        Assert.True(enumerator.MoveNext());
        Assert.Equal(0xFFFFFFFEu, enumerator.Current.MaterialIndex);
        Assert.Equal(2, enumerator.Current.IndexCount);
        Assert.Equal(0x81234567u, enumerator.Current.GetIndex(0));
        Assert.Equal(uint.MaxValue, enumerator.Current.GetIndex(1));
        Assert.True(enumerator.MoveNext());
        Assert.Equal(9u, enumerator.Current.MaterialIndex);
        Assert.Equal(1, enumerator.Current.IndexCount);
        Assert.Equal(5u, enumerator.Current.GetIndex(0));
        Assert.False(enumerator.MoveNext());
        Assert.Equal(0, enumerator.Current.IndexCount);
        Assert.False(enumerator.MoveNext());
    }

    /// <summary>An empty payload declaration remains valid even when its redundant total disagrees.</summary>
    /// <param name="declaredTotal">The unchanged total stored in the header.</param>
    [Theory]
    [InlineData(0u)]
    [InlineData(uint.MaxValue)]
    public void EmptyBatchListRetainsDeclaredTotal(uint declaredTotal)
    {
        var payload = MakePayload(0, declaredTotal);
        Assert.True(RenderWareBinMeshReader.TryRead(payload, out var view, TestContext.Current.CancellationToken));
        Assert.Equal(0, view.BatchCount);
        Assert.Equal(declaredTotal, view.DeclaredTotalIndices);
        Assert.Equal(0L, view.ActualTotalIndices);
        Assert.Equal(declaredTotal == 0, view.TotalAgrees);
        var enumerator = view.GetEnumerator();
        Assert.False(enumerator.MoveNext());
    }

    /// <summary>Empty batches and list lengths not divisible by three are structurally valid.</summary>
    [Fact]
    public void RetainsEmptyBatchesAndDisagreeingTotal()
    {
        var payload = MakePayload(0, 99, (7, []), (8, [2, 3]), (9, []));
        Assert.True(RenderWareBinMeshReader.TryRead(payload, out var view, TestContext.Current.CancellationToken));
        Assert.Equal(99u, view.DeclaredTotalIndices);
        Assert.Equal(2L, view.ActualTotalIndices);
        Assert.False(view.TotalAgrees);
        var material = 7u;
        foreach (var batch in view)
        {
            Assert.Equal(material, batch.MaterialIndex);
            Assert.Equal(material == 8 ? 2 : 0, batch.IndexCount);
            material++;
        }

        Assert.Equal(10u, material);
    }

    /// <summary>Incomplete headers, batch records and index words never publish a partial view.</summary>
    /// <param name="length">The available prefix of one complete single-index payload.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(19)]
    [InlineData(20)]
    [InlineData(23)]
    public void RejectsTruncatedStorage(int length)
    {
        var payload = MakePayload(1, 1, (6, [42]));
        Assert.False(RenderWareBinMeshReader.TryRead(payload.AsSpan(0, length), out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, view.BatchCount);
        Assert.Equal(0u, view.Flags);
    }

    /// <summary>Trailing storage is refused even when every declared batch is otherwise complete.</summary>
    [Fact]
    public void RejectsTrailingBytes()
    {
        var complete = MakePayload(1, 1, (6, [42]));
        var payload = new byte[complete.Length + 1];
        complete.CopyTo(payload, 0);
        Assert.False(RenderWareBinMeshReader.TryRead(payload, out var view, TestContext.Current.CancellationToken));
        Assert.Equal(0, view.BatchCount);
    }

    /// <summary>Unsigned batch and index counts are bounded before conversion or multiplication.</summary>
    /// <param name="countOffset">The word containing an impossible count.</param>
    [Theory]
    [InlineData(4)]
    [InlineData(12)]
    public void RejectsOverflowingCounts(int countOffset)
    {
        var payload = MakePayload(1, 1, (6, [42]));
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(countOffset), uint.MaxValue);
        Assert.False(RenderWareBinMeshReader.TryRead(payload, out var view, TestContext.Current.CancellationToken));
        Assert.Equal(0, view.BatchCount);
    }

    /// <summary>A complete first batch does not hide a truncated later batch.</summary>
    [Fact]
    public void ValidatesEveryBatchBeforePublication()
    {
        var payload = MakePayload(1, 2, (6, [42]), (7, [43]));
        Assert.False(RenderWareBinMeshReader.TryRead(payload.AsSpan(0, payload.Length - 4), out var view,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, view.BatchCount);
    }

    /// <summary>Cancellation clears a previously populated out variable before throwing.</summary>
    [Fact]
    public void CancellationPublishesOnlyDefaultView()
    {
        var payload = MakePayload(1, 1, (6, [42]));
        Assert.True(RenderWareBinMeshReader.TryRead(payload, out var view, TestContext.Current.CancellationToken));
        var token = new CancellationToken(true);
        OperationCanceledException? canceled = null;
        try
        {
            _ = RenderWareBinMeshReader.TryRead(payload, out view, token);
        }
        catch (OperationCanceledException exception)
        {
            canceled = exception;
        }

        Assert.NotNull(canceled);
        Assert.Equal(token, canceled.CancellationToken);
        Assert.Equal(0, view.BatchCount);
        Assert.Equal(0u, view.Flags);
        Assert.Equal(0u, view.DeclaredTotalIndices);
        Assert.Equal(0L, view.ActualTotalIndices);
        var enumerator = view.GetEnumerator();
        Assert.False(enumerator.MoveNext());
    }

    /// <summary>Index access cannot read another batch or bytes beyond the validated view.</summary>
    /// <param name="index">An invalid position within a one-index batch.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void IndexAccessIsBounded(int index)
    {
        var payload = MakePayload(1, 1, (6, [42]));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadFirstBatchIndex(payload, index));
    }

    /// <summary>The borrowed reader and foreach pattern allocate no copied payload or index arrays.</summary>
    [Fact]
    public void ReadingAndEnumerationAllocateNothing()
    {
        var payload = MakePayload(1, 4, (6, [1, 2]), (7, [3, 4]));
        _ = SumIndices(payload);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var total = 0L;
        for (var iteration = 0; iteration < 32; iteration++)
        {
            total += SumIndices(payload);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(320L, total);
        Assert.Equal(0L, allocated);
    }

    /// <summary>Builds storage with independent header declarations and source-ordered batches.</summary>
    /// <param name="flags">The header flags.</param>
    /// <param name="declaredTotal">The header total, which may intentionally disagree.</param>
    /// <param name="batches">Material values and their unsigned index arrays.</param>
    /// <returns>The encoded plugin body.</returns>
    private static byte[] MakePayload(uint flags, uint declaredTotal, params (uint Material, uint[] Indices)[] batches)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(flags);
        writer.Write((uint)batches.Length);
        writer.Write(declaredTotal);
        foreach (var (material, indices) in batches)
        {
            writer.Write((uint)indices.Length);
            writer.Write(material);
            foreach (var index in indices)
            {
                writer.Write(index);
            }
        }

        writer.Flush();
        return stream.ToArray();
    }

    /// <summary>Reads within a helper so exception assertions do not capture a borrowed ref struct.</summary>
    /// <param name="payload">A complete test payload containing at least one batch.</param>
    /// <param name="index">The index position to access.</param>
    /// <returns>The index value if the position is valid.</returns>
    private static uint ReadFirstBatchIndex(byte[] payload, int index)
    {
        if (!RenderWareBinMeshReader.TryRead(payload, out var view, TestContext.Current.CancellationToken))
        {
            throw new InvalidDataException("The test payload is incomplete.");
        }

        var enumerator = view.GetEnumerator();
        _ = enumerator.MoveNext();
        return enumerator.Current.GetIndex(index);
    }

    /// <summary>Exercises the complete read and foreach path without introducing test assertions.</summary>
    /// <param name="payload">A complete test payload.</param>
    /// <returns>The sum of its source indices, or minus one if validation fails.</returns>
    private static long SumIndices(ReadOnlySpan<byte> payload)
    {
        if (!RenderWareBinMeshReader.TryRead(payload, out var view, TestContext.Current.CancellationToken))
        {
            return -1;
        }

        long sum = 0;
        foreach (var batch in view)
        {
            for (var index = 0; index < batch.IndexCount; index++)
            {
                sum += batch.GetIndex(index);
            }
        }

        return sum;
    }
}
