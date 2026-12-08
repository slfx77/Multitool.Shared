// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>
///     A window over another source: offsets translated by its start, reads cut at its end, bounds checked, nested
///     windows adding their starts, and the inner source disposed only when owned. The inner probe's byte at offset i
///     is i mod 251, so expected bytes are worked from the offsets alone.
/// </summary>
public sealed class ByteSourceSliceTests
{
    /// <summary>Offset 10 of a window starting at 100 reads inner offsets 110 to 117.</summary>
    [Fact]
    public async Task OffsetsAreTranslatedByTheStart()
    {
        await using var inner = new ByteSourceProbe(1000);
        await using var slice = new ByteSourceSlice(inner, 100, 50);
        var destination = new byte[8];

        var read = await slice.ReadAsync(10, destination, TestContext.Current.CancellationToken);

        Assert.Equal(8, read);
        Assert.Equal(new byte[] { 110, 111, 112, 113, 114, 115, 116, 117 }, destination);
        Assert.Equal((110L, 8), Assert.Single(inner.Reads));
        Assert.Equal(100, slice.Start);
        Assert.Equal(50, slice.Length);
    }

    /// <summary>A read is cut at the window's end even though the inner source goes on; offsets outside are rejected.</summary>
    [Fact]
    public async Task ReadsStopAtTheWindowEnd()
    {
        await using var inner = new ByteSourceProbe(1000);
        await using var slice = new ByteSourceSlice(inner, 100, 50);
        var destination = new byte[16];

        Assert.Equal(5, await slice.ReadAsync(45, destination, TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 145, 146, 147, 148, 149 }, destination[..5]);
        Assert.Equal((145L, 5), inner.Reads[^1]);
        Assert.Equal(0, await slice.ReadAsync(50, destination, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await slice.ReadAsync(51, destination, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await slice.ReadAsync(-1, destination, TestContext.Current.CancellationToken));
    }

    /// <summary>A window must lie inside the inner source; one that ends exactly at its end is accepted.</summary>
    [Fact]
    public async Task AWindowMustLieInsideTheInnerSource()
    {
        await using var inner = new ByteSourceProbe(1000);

        Assert.Throws<ArgumentNullException>(() => new ByteSourceSlice(null!, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ByteSourceSlice(inner, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ByteSourceSlice(inner, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ByteSourceSlice(inner, 1001, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ByteSourceSlice(inner, 990, 11));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ByteSourceSlice(inner, 1, long.MaxValue));
        await using var last = new ByteSourceSlice(inner, 990, 10);
        await using var empty = new ByteSourceSlice(inner, 1000, 0);

        Assert.Equal(10, last.Length);
        Assert.Equal(0, empty.Length);
        Assert.Equal(0, await empty.ReadAsync(0, new byte[4], TestContext.Current.CancellationToken));
    }

    /// <summary>A window of a window adds both starts: 16 + 8 = 24 in the bytes 0 to 255.</summary>
    [Fact]
    public async Task NestedWindowsAddTheirStarts()
    {
        var bytes = Enumerable.Range(0, 256).Select(static value => (byte)value).ToArray();
        await using var source = new MemoryByteSource(bytes);
        await using var outer = new ByteSourceSlice(source, 16, 64);
        await using var nested = new ByteSourceSlice(outer, 8, 16);
        var destination = new byte[4];

        Assert.Equal(4, await nested.ReadAsync(0, destination, TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 24, 25, 26, 27 }, destination);
        Assert.Equal(2, await nested.ReadAsync(14, destination, TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 38, 39 }, destination[..2]);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ByteSourceSlice(outer, 60, 5));
    }

    /// <summary>
    ///     A slice that does not own its inner source leaves it readable; one that owns it disposes it once, however
    ///     often the slice is disposed. Either slice rejects reads afterward.
    /// </summary>
    [Fact]
    public async Task TheInnerSourceIsDisposedOnlyWhenOwned()
    {
        await using var borrowed = new ByteSourceProbe(100);
        await using var owned = new ByteSourceProbe(100);
        await using var borrowing = new ByteSourceSlice(borrowed, 10, 20);
        await using var owning = new ByteSourceSlice(owned, 10, 20, true);

        await borrowing.DisposeAsync();
        await owning.DisposeAsync();
        await owning.DisposeAsync();

        Assert.False(borrowing.OwnsInner);
        Assert.True(owning.OwnsInner);
        Assert.Equal(0, borrowed.Disposals);
        Assert.Equal(1, owned.Disposals);
        Assert.Equal(1, await borrowed.ReadAsync(0, new byte[1], TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await borrowing.ReadAsync(0, new byte[1], TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await owning.ReadAsync(0, new byte[1], TestContext.Current.CancellationToken));
    }

    /// <summary>The window reports its inner source's access and retirement token.</summary>
    [Fact]
    public async Task AccessAndRetirementComeFromTheInnerSource()
    {
        using var retirement = new CancellationTokenSource();
        await using var inner = new ByteSourceProbe(100, ByteSourceAccess.ForwardReplay, retirement.Token);
        await using var slice = new ByteSourceSlice(inner, 0, 100);

        Assert.Equal(ByteSourceAccess.ForwardReplay, slice.Access);
        Assert.Equal(retirement.Token, slice.SourceCancellation);
    }
}
