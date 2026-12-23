// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Presentation.Reports;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation.Reports;

public sealed class ReportContentTests
{
    [Fact]
    public async Task CachedPreviewPreservesBytesAndReopensIndependentlyOfSelectionAndExport()
    {
        var bytes = Encoding.UTF8.GetBytes("\uFEFFRésumé\r\n🌎\r\n");
        var writes = 0;
        var entry = new ReportEntry("cached", "cached.txt", "TXT", (writer, _) =>
        {
            writes++;
            writer.Write("Export");
        }) { OpenPreview = token => new MemoryByteSource(bytes, token) };
        using var lifetime = new CancellationTokenSource();
        using var selection = new CancellationTokenSource();
        var token = TestContext.Current.CancellationToken;
        await using var current = ReportContent.Prepare(entry, lifetime.Token, selection.Token);
        await using (var other = ReportContent.Prepare(entry, lifetime.Token, token))
        {
            Assert.NotSame(current, other);
        }

        selection.Cancel();
        var buffer = new byte[bytes.Length];
        Assert.Equal(bytes.Length, await current.ReadAsync(0, buffer, token));
        Assert.Equal(bytes, buffer);
        Assert.Equal(0, writes);
        lifetime.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => current.ReadAsync(0, buffer, token).AsTask());

        using var output = new MemoryStream();
        ReportContent.WriteUtf8(entry, output, token);
        Assert.Equal(1, writes);
        Assert.Equal("Export", Encoding.UTF8.GetString(output.ToArray()));
    }

    [Fact]
    public void CanceledPreviewNeverOpensACachedReaderOrRegenerates()
    {
        var entry = new ReportEntry("cached", "cached.txt", "TXT", (_, _) => throw new InvalidOperationException())
        {
            OpenPreview = _ => throw new InvalidOperationException()
        };
        var canceled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() => ReportContent.Prepare(entry, canceled));
        Assert.Throws<OperationCanceledException>(() => ReportContent.Prepare(entry, cancellationToken: canceled));
    }

    [Fact]
    public async Task CompressedReportReadsAcrossBlocksWithoutWritingTwice()
    {
        var text = string.Concat(Enumerable.Repeat("A report line with é and 🌎\n", 4_500));
        var bytes = Encoding.UTF8.GetBytes(text);
        var writes = 0;
        var entry = new ReportEntry("sample", "sample.txt", "TXT", (output, _) =>
        {
            writes++;
            output.Write(text);
        });

        await using var source = ReportContent.Prepare(entry, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(bytes.Length, source.Length);
        var straddlesBlock = new byte[37];
        var fromLaterBlock = new byte[23];
        var reads = await Task.WhenAll(
            source.ReadAsync(65_520, straddlesBlock, TestContext.Current.CancellationToken).AsTask(),
            source.ReadAsync(100_000, fromLaterBlock, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal([37, 23], reads);
        Assert.Equal(bytes.AsSpan(65_520, 37).ToArray(), straddlesBlock);
        Assert.Equal(bytes.AsSpan(100_000, 23).ToArray(), fromLaterBlock);
        Assert.Equal(1, writes);
    }

    [Fact]
    public async Task ReportBeyondCompressedBudgetReplaysIntoSeekableTemporaryStorage()
    {
        var original = new byte[1_300_000];
        new Random(17).NextBytes(original);
        var text = Convert.ToBase64String(original);
        var writes = 0;
        var entry = new ReportEntry("large", "large.txt", "TXT", (output, _) =>
        {
            writes++;
            output.Write(text);
        });

        await using var source = ReportContent.Prepare(entry, cancellationToken: TestContext.Current.CancellationToken);
        var end = new byte[128];
        var count = await source.ReadAsync(text.Length - 27, end, TestContext.Current.CancellationToken);
        Assert.Equal(text.Length, source.Length);
        Assert.Equal(27, count);
        Assert.Equal(text[^count..], Encoding.UTF8.GetString(end, 0, count));
        Assert.Equal(2, writes);
    }
}
