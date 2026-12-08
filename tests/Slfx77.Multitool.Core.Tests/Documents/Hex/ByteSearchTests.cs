// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Tests.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     Find-all over a byte source: matches across 64 KiB chunk edges, overlapping matches, case folding in UTF-16 LE,
///     the 10,000 cap with resumption, progress, cancellation and a forward-only source read once. Each test plants
///     its matches at chosen offsets, so the expected offsets are known before the search runs.
/// </summary>
public sealed class ByteSearchTests
{
    /// <summary>
    ///     "ABCDEF" planted across the first chunk edge (65,533 to 65,538) is found exactly and case-folded; the folded
    ///     search also finds "abcdef" at 100.
    /// </summary>
    [Fact]
    public async Task AMatchAcrossAChunkEdgeIsFound()
    {
        var bytes = new byte[70_000];
        Encoding.ASCII.GetBytes("abcdef").CopyTo(bytes, 100);
        Encoding.ASCII.GetBytes("ABCDEF").CopyTo(bytes, 65_533);
        await using var source = new MemoryByteSource(bytes);

        var exact = await ByteSearch.FindAllAsync(source, Ascii("ABCDEF", true), null,
            TestContext.Current.CancellationToken);
        var folded = await ByteSearch.FindAllAsync(source, Ascii("abcDEF", false), null,
            TestContext.Current.CancellationToken);

        Assert.Equal(65_536, ByteSearch.ChunkBytes);
        Assert.Equal(new long[] { 65_533 }, exact.Matches);
        Assert.Equal(new long[] { 100, 65_533 }, folded.Matches);
        Assert.False(exact.IsCapped);
        Assert.Equal(0, exact.ScanStart);
    }

    /// <summary>Overlapping matches are all reported, exact and folded.</summary>
    [Fact]
    public async Task OverlappingMatchesAreAllFound()
    {
        await using var fours = new MemoryByteSource(Encoding.ASCII.GetBytes("AAAA"));
        await using var alternating = new MemoryByteSource(Encoding.ASCII.GetBytes("ABABABA"));
        await using var mixed = new MemoryByteSource(Encoding.ASCII.GetBytes("ABAbA"));

        var pairs = await ByteSearch.FindAllAsync(fours, Ascii("AA", true), null,
            TestContext.Current.CancellationToken);
        var borders = await ByteSearch.FindAllAsync(alternating, Ascii("ABA", true), null,
            TestContext.Current.CancellationToken);
        var folded = await ByteSearch.FindAllAsync(mixed, Ascii("aba", false), null,
            TestContext.Current.CancellationToken);

        Assert.Equal(new long[] { 0, 1, 2 }, pairs.Matches);
        Assert.Equal(new long[] { 0, 2, 4 }, borders.Matches);
        Assert.Equal(new long[] { 0, 2 }, folded.Matches);
    }

    /// <summary>
    ///     "hello" ignoring case in UTF-16 LE finds "HeLLo" at 100 and "HELLO" at 1,001, but not a copy at 1,500 whose
    ///     first unit is U+0148 (high byte 0x01) rather than 'H'.
    /// </summary>
    [Fact]
    public async Task ACaseInsensitiveMatchInUtf16LittleEndianIsFound()
    {
        var bytes = new byte[2_000];
        Encoding.Unicode.GetBytes("HeLLo").CopyTo(bytes, 100);
        Encoding.Unicode.GetBytes("HELLO").CopyTo(bytes, 1_001);
        var decoy = Encoding.Unicode.GetBytes("HELLO");
        decoy[1] = 0x01;
        decoy.CopyTo(bytes, 1_500);
        await using var source = new MemoryByteSource(bytes);
        var pattern = BytePattern.FromText("hello", AssetContentEncoding.Utf16LittleEndian, false);

        var results = await ByteSearch.FindAllAsync(source, pattern, null, TestContext.Current.CancellationToken);

        Assert.Equal(new long[] { 100, 1_001 }, results.Matches);
    }

    /// <summary>
    ///     A one-byte zero pattern over 30,000 zero bytes stops at 10,000 matches with the capped flag; each resume
    ///     continues one byte after the last match and numbers on; the third batch reaches the end and is not capped.
    /// </summary>
    [Fact]
    public async Task TheScanStopsAtTenThousandAndResumesPastTheCap()
    {
        await using var source = new MemoryByteSource(new byte[30_000]);
        var pattern = BytePattern.FromBytes([0x00]);

        var first = await ByteSearch.FindAllAsync(source, pattern, null, TestContext.Current.CancellationToken);
        var second = await ByteSearch.ResumeAsync(source, first, null, TestContext.Current.CancellationToken);
        var third = await ByteSearch.ResumeAsync(source, second, null, TestContext.Current.CancellationToken);

        Assert.Equal(10_000, ByteSearch.MaximumMatches);
        Assert.Equal(10_000, first.Count);
        Assert.True(first.IsCapped);
        Assert.Equal(9_999, first.Matches[^1]);
        Assert.Equal((long?)10_000, first.ResumeOffset);
        Assert.Equal(10_000, second.ScanStart);
        Assert.Equal(10_000, second.MatchNumberBase);
        Assert.Equal(10_000, second.Matches[0]);
        Assert.Equal(19_999, second.Matches[^1]);
        Assert.Equal(10_001, second.MatchNumber(0));
        Assert.True(second.IsCapped);
        Assert.Equal(10_000, third.Count);
        Assert.Equal(29_999, third.Matches[^1]);
        Assert.False(third.IsCapped);
        Assert.Null(third.ResumeOffset);
        Assert.Equal(30_000, third.KnownTotal);
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await ByteSearch.ResumeAsync(source, third, null, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Progress arrives after each mebibyte read and once at the end, never twice for the same offset: 1, 2 and
    ///     3 MiB for a 3 MiB source, and 1 MiB then 1,500,000 for a 1,500,000-byte source.
    /// </summary>
    [Fact]
    public async Task ProgressIsReportedEachMebibyteAndAtTheEnd()
    {
        await using var whole = new MemoryByteSource(new byte[3 * 1_048_576]);
        await using var partial = new MemoryByteSource(new byte[1_500_000]);
        var wholeReports = new List<long>();
        var partialReports = new List<long>();
        var pattern = BytePattern.FromBytes([0xFF]);

        var results = await ByteSearch.FindAllAsync(whole, pattern, new ByteSearchTestProgress(wholeReports.Add),
            TestContext.Current.CancellationToken);
        await ByteSearch.FindAllAsync(partial, pattern, new ByteSearchTestProgress(partialReports.Add),
            TestContext.Current.CancellationToken);

        Assert.True(results.IsEmpty);
        Assert.Equal(new long[] { 1_048_576, 2_097_152, 3_145_728 }, wholeReports);
        Assert.Equal(new long[] { 1_048_576, 1_500_000 }, partialReports);
    }

    /// <summary>
    ///     Canceling at the first progress report stops the scan before its seventeenth read; a token canceled before
    ///     the start reads nothing.
    /// </summary>
    [Fact]
    public async Task CancellationStopsTheScan()
    {
        await using var probe = new ByteSourceProbe(3 * 1_048_576);
        await using var untouched = new ByteSourceProbe(1_000);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var early = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await early.CancelAsync();
        var pattern = BytePattern.FromBytes([0xFF]);
        var progress = new ByteSearchTestProgress(_ => cancellation.Cancel());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ByteSearch.FindAllAsync(probe, pattern, progress, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ByteSearch.FindAllAsync(untouched, pattern, null, early.Token));

        Assert.Equal(16, probe.Reads.Count);
        Assert.Empty(untouched.Reads);
    }

    /// <summary>
    ///     A case-folded search over a forward-only stream opens it once and reads each byte once, finding matches on
    ///     both sides of chunk edges.
    /// </summary>
    [Fact]
    public async Task AForwardOnlySourceIsScannedInOnePass()
    {
        const long length = 200_000;
        var bytes = new byte[length];
        Encoding.ASCII.GetBytes("Needle").CopyTo(bytes, 1_000);
        Encoding.ASCII.GetBytes("needle").CopyTo(bytes, 65_534);
        Encoding.ASCII.GetBytes("NEEDLE").CopyTo(bytes, 150_000);
        Encoding.ASCII.GetBytes("nEeDlE").CopyTo(bytes, 199_994);
        var reference = new AssetReference("search", "payload");
        var assets = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(length, position => bytes[position], false, token)
                { MaximumReturned = 4_000 });
        await using var session = new BrowserSession();
        await session.ReplaceAsync(assets, TestContext.Current.CancellationToken);
        await using var source =
            new AssetContentByteSource(new AssetContentReader(session.AcquireCurrent()!, reference, length));

        var results = await ByteSearch.FindAllAsync(source, Ascii("needle", false), null,
            TestContext.Current.CancellationToken);

        Assert.Equal(new long[] { 1_000, 65_534, 150_000, 199_994 }, results.Matches);
        var stream = Assert.Single(assets.Streams);
        Assert.Equal(length, stream.BytesRead);
        Assert.Equal(0, stream.Disposals);
    }

    /// <summary>
    ///     An exact search reads in order, chunk after chunk, with no read going back; [7, 8, 9] in bytes i mod 251
    ///     starts at every offset 251k + 7 that leaves room for three bytes.
    /// </summary>
    [Fact]
    public async Task AnExactSearchReadsEachChunkInOrder()
    {
        await using var probe = new ByteSourceProbe(200_000, ByteSourceAccess.ForwardReplay);

        var results = await ByteSearch.FindAllAsync(probe, BytePattern.FromBytes([7, 8, 9]), null,
            TestContext.Current.CancellationToken);

        Assert.Equal(Enumerable.Range(0, 797).Select(static k => (251L * k) + 7), results.Matches);
        Assert.Equal(new[] { (0L, 65_536), (65_536L, 65_536), (131_072L, 65_536), (196_608L, 3_392) },
            probe.Reads);
    }

    /// <summary>A pattern absent from the source gives empty results; one longer than the source reads nothing.</summary>
    [Fact]
    public async Task MissingAndOversizedPatternsGiveNoMatches()
    {
        await using var probe = new ByteSourceProbe(3);
        await using var bytes = new MemoryByteSource(new byte[100]);

        var oversized = await ByteSearch.FindAllAsync(probe, BytePattern.FromBytes([0, 1, 2, 3]), null,
            TestContext.Current.CancellationToken);
        var missing = await ByteSearch.FindAllAsync(bytes, BytePattern.FromBytes([1]), null,
            TestContext.Current.CancellationToken);

        Assert.True(oversized.IsEmpty);
        Assert.False(oversized.IsCapped);
        Assert.Empty(probe.Reads);
        Assert.True(missing.IsEmpty);
        Assert.False(missing.IsCapped);
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await ByteSearch.FindAllAsync(null!, BytePattern.FromBytes([1]), null,
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await ByteSearch.FindAllAsync(bytes, null!, null, TestContext.Current.CancellationToken));
    }

    /// <summary>An ASCII text pattern in UTF-8.</summary>
    /// <param name="text">The text.</param>
    /// <param name="matchCase">Whether letters match only in the case typed.</param>
    /// <returns>The pattern.</returns>
    private static BytePattern Ascii(string text, bool matchCase)
    {
        return BytePattern.FromText(text, AssetContentEncoding.Utf8, matchCase);
    }
}
