// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Media.RenderWare;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks bounded prefix traversal, source-order callbacks and nonrecursive deep trees.</summary>
public sealed class RenderWareWorldTreeReaderTests
{
    /// <summary>Opaque STRUCT bytes are not interpreted and unknown children still consume one of two slots.</summary>
    /// <param name="structLength">The bounded opaque STRUCT length, including zero.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(24)]
    public void FirstTwoPhysicalChildrenDetermineTraversal(int structLength)
    {
        byte[] data = [.. Chunk(1, new byte[structLength]), .. Chunk(77, [99]), .. Chunk(9, [12]), .. Chunk(9, [13])];
        var visited = new List<byte>();
        var result = RenderWareWorldTreeReader.VisitAtomicSections(data, 0, data.Length,
            (start, end) =>
            {
                Assert.Equal(1, end - start);
                visited.Add(data[start]);
            }, TestContext.Current.CancellationToken);
        Assert.Collection(visited, value => Assert.Equal(12, value));
        Assert.Equal(new RenderWareWorldTreeReadResult(1, 1, 0), result);
    }

    /// <summary>Nested leaves are delivered left-first before the parent's following child.</summary>
    [Fact]
    public void PreservesDepthFirstSourceOrder()
    {
        byte[] nested = [.. Chunk(1, []), .. Chunk(9, [3]), .. Chunk(9, [5])];
        byte[] data = [.. Chunk(1, []), .. Chunk(10, nested), .. Chunk(9, [7])];
        var visited = new List<byte>();
        var result = RenderWareWorldTreeReader.VisitAtomicSections(data, 0, data.Length,
            (start, _) => visited.Add(data[start]), TestContext.Current.CancellationToken);
        Assert.Collection(visited, value => Assert.Equal(3, value), value => Assert.Equal(5, value),
            value => Assert.Equal(7, value));
        Assert.Equal(new RenderWareWorldTreeReadResult(3, 0, 0), result);
    }

    /// <summary>An overdeclared nested child cannot borrow the parent's next leaf; that next leaf remains reachable.</summary>
    [Fact]
    public void MalformedSubtreeRetainsParentSibling()
    {
        var badChild = Chunk(9, [4]);
        BinaryPrimitives.WriteUInt32LittleEndian(badChild.AsSpan(4), 100);
        byte[] nested = [.. Chunk(1, []), .. badChild];
        byte[] data = [.. Chunk(1, []), .. Chunk(10, nested), .. Chunk(9, [9])];
        var visited = new List<byte>();
        var result = RenderWareWorldTreeReader.VisitAtomicSections(data, 0, data.Length,
            (start, _) => visited.Add(data[start]), TestContext.Current.CancellationToken);
        Assert.Collection(visited, value => Assert.Equal(9, value));
        Assert.Equal(new RenderWareWorldTreeReadResult(1, 0, 1), result);
    }

    /// <summary>A missing mandatory STRUCT or invalid range reports an incomplete branch without callbacks.</summary>
    /// <param name="offset">The proposed payload start.</param>
    /// <param name="end">The proposed exclusive boundary.</param>
    [Theory]
    [InlineData(-1, 12)]
    [InlineData(0, 13)]
    [InlineData(1, 12)]
    [InlineData(0, 12)]
    [InlineData(int.MaxValue, int.MaxValue)]
    public void InvalidPlaneDoesNotVisit(int offset, int end)
    {
        var data = Chunk(9, []);
        var result = RenderWareWorldTreeReader.VisitAtomicSections(data, offset, end,
            (_, _) => Assert.Fail("Invalid plane must not visit a leaf."), TestContext.Current.CancellationToken);
        Assert.Equal(new RenderWareWorldTreeReadResult(0, 0, 1), result);
    }

    /// <summary>A present first leaf survives an absent second child with explicit incomplete-prefix reporting.</summary>
    [Fact]
    public void IncompletePlaneRetainsCompletedPrefix()
    {
        byte[] data = [.. Chunk(1, []), .. Chunk(9, [2])];
        var count = 0;
        var result = RenderWareWorldTreeReader.VisitAtomicSections(data, 0, data.Length, (_, _) => count++,
            TestContext.Current.CancellationToken);
        Assert.Equal(1, count);
        Assert.Equal(new RenderWareWorldTreeReadResult(1, 0, 1), result);
    }

    /// <summary>Thousands of nested planes use bounded heap continuations instead of recursive calls.</summary>
    [Fact]
    public void TraversesDeepNestingWithoutRecursion()
    {
        const int depth = 4096;
        // Each level is an empty STRUCT followed by two chunks: the first nested plane and an empty unknown sibling.
        var data = new byte[36 * depth];
        for (var level = 0; level < depth; level++)
        {
            var start = 24 * level;
            WriteHeader(data.AsSpan(start), 1, 0);
            WriteHeader(data.AsSpan(start + 12), level == depth - 1 ? 9u : 10u, 36 * (depth - level - 1));
            WriteHeader(data.AsSpan(data.Length - 12 * (level + 1)), 77, 0);
        }

        var count = 0;
        var result = RenderWareWorldTreeReader.VisitAtomicSections(data, 0, data.Length,
            (start, end) =>
            {
                Assert.Equal(start, end);
                count++;
            }, TestContext.Current.CancellationToken);
        Assert.Equal(1, count);
        Assert.Equal(new RenderWareWorldTreeReadResult(1, depth, 0), result);
    }

    /// <summary>Cancellation raised by a visitor prevents delivery of later leaves.</summary>
    [Fact]
    public void CancellationStopsBeforeNextCallback()
    {
        byte[] data = [.. Chunk(1, []), .. Chunk(9, [1]), .. Chunk(9, [2])];
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var count = 0;
        Assert.Throws<OperationCanceledException>(() => RenderWareWorldTreeReader.VisitAtomicSections(data, 0,
            data.Length,
            (_, _) =>
            {
                count++;
                cancellation.Cancel();
            }, cancellation.Token));
        Assert.Equal(1, count);
    }

    /// <summary>Pre-cancellation and visitor failures propagate without being reported as malformed input.</summary>
    [Fact]
    public void PropagatesCancellationAndCallbackFailure()
    {
        byte[] data = [.. Chunk(1, []), .. Chunk(9, [1]), .. Chunk(9, [2])];
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => RenderWareWorldTreeReader.VisitAtomicSections(data, 0,
            data.Length,
            (_, _) => Assert.Fail("Canceled traversal must not visit."), cancellation.Token));
        var failure = new InvalidOperationException("Visitor failure");
        var actual = Assert.Throws<InvalidOperationException>(() => RenderWareWorldTreeReader.VisitAtomicSections(data,
            0, data.Length,
            (_, _) => throw failure, TestContext.Current.CancellationToken));
        Assert.Same(failure, actual);
    }

    /// <summary>Creates one synthetic chunk with an exact declared extent.</summary>
    /// <param name="type">The chunk identifier.</param>
    /// <param name="payload">The literal payload bytes.</param>
    /// <returns>An owned complete chunk.</returns>
    private static byte[] Chunk(uint type, ReadOnlySpan<byte> payload)
    {
        var bytes = new byte[12 + payload.Length];
        WriteHeader(bytes, type, payload.Length);
        payload.CopyTo(bytes.AsSpan(12));
        return bytes;
    }

    /// <summary>Writes a synthetic header at a validated destination.</summary>
    /// <param name="bytes">At least twelve destination bytes.</param>
    /// <param name="type">The chunk identifier.</param>
    /// <param name="length">The nonnegative payload length.</param>
    private static void WriteHeader(Span<byte> bytes, uint type, int length)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, type);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[4..], (uint)length);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[8..], 0x310);
    }
}
