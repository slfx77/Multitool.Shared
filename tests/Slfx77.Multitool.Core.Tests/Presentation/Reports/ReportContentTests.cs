// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.Core.Presentation.Reports;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation.Reports;

public sealed class ReportContentTests
{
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
