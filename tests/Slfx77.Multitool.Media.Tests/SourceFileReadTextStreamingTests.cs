// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.Media.IO;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks complete text reads against the former in-memory decoder and ordinary byte transcript.</summary>
public sealed class SourceFileReadTextStreamingTests
{
    /// <summary>One-to-three-byte fragments preserve complete BOM detection, malformed bytes and transcript ordering.</summary>
    /// <param name="hex">Exact raw bytes, including incomplete encodings and BOM-only inputs.</param>
    [Theory]
    [InlineData("")]
    [InlineData("41C3A9F09F")]
    [InlineData("EFBBBF41C3A9")]
    [InlineData("FFFE4100E900")]
    [InlineData("FEFF004100E9")]
    [InlineData("FFFE000041000000E9000000")]
    [InlineData("0000FEFF00000041000000E9")]
    [InlineData("EFBBBF")]
    [InlineData("FFFE")]
    [InlineData("FFFE0000")]
    [InlineData("FF")]
    public void FragmentedEncodingsMatchLegacyTextAndFingerprint(string hex)
    {
        var payload = Convert.FromHexString(hex);
        var expectedText = DecodeLegacy(payload);
        for (var fragment = 1; fragment <= 3; fragment++)
        {
            using var input = new SourceReadForwardTestStream(payload, fragment);
            using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);
            using var actual = new SourceReadFingerprint(TestContext.Current.CancellationToken);
            expected.Record("prior", [7]);
            actual.Record("prior", [7]);
            expected.Record("archive:3/text", payload);

            Assert.Equal(expectedText, SourceFileRead.ReadText(input, "archive:3/text", actual));
            expected.Record("after", [9]);
            actual.Record("after", [9]);
            Assert.Equal(expected.Complete(), actual.Complete());
            Assert.Equal(3, actual.Count);
            Assert.Equal(payload.Length, input.BytesRead);
            Assert.InRange(input.MaximumRequest, 1, 64 * 1024);
            Assert.False(input.IsDisposed);
        }
    }

    /// <summary>Large text crosses decode boundaries without retaining encoded buffers or changing source identity.</summary>
    [Fact]
    public void MultichunkTextPreservesCurrentCursorAndRawDigest()
    {
        var expectedText = new string('a', 65535) + "é\r\n" + new string('z', 65539);
        var raw = Encoding.UTF8.GetBytes(expectedText);
        byte[] payload = [9, 8, 0xef, 0xbb, 0xbf, .. raw];
        using var input = new SourceReadBoundedTestStream(payload, 997);
        input.Position = 2;
        using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var actual = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        expected.Record("exact:occurrence", payload.AsSpan(2));

        Assert.Equal(expectedText, SourceFileRead.ReadText(input, "exact:occurrence", actual));
        Assert.Equal(expected.Complete(), actual.Complete());
        Assert.Equal(payload.Length, input.Position);
        Assert.All(input.ReadRequests, count => Assert.InRange(count, 1, 64 * 1024));
        Assert.False(input.IsDisposed);
    }

    /// <summary>Cancellation during a fragment or EOF prevents partial publication and retains borrowed ownership.</summary>
    /// <param name="cancelOnRead">The partial payload or EOF read that cancels the source lifetime.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void CancellationDuringReadOrEofDoesNotPublish(int cancelOnRead)
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint(cancellation.Token);
        fingerprint.Record("prior", [7]);
        var reads = 0;
        using var input = new SourceReadForwardTestStream([0x41, 0xc3, 0xa9, 0x42], 2, () =>
        {
            if (++reads == cancelOnRead)
            {
                cancellation.Cancel();
            }
        });

        Assert.Throws<OperationCanceledException>(() => SourceFileRead.ReadText(input, "text", fingerprint));
        Assert.Equal(cancelOnRead, reads);
        Assert.Equal(1, fingerprint.Count);
        Assert.False(input.IsDisposed);
    }

    /// <summary>Read failures preserve their exception and the earlier usable transcript without publishing consumed prefixes.</summary>
    [Fact]
    public void FailedReadKeepsEarlierTranscriptAndBorrowedInput()
    {
        var failure = new IOException("text fixture read failed");
        var reads = 0;
        using var input = new SourceReadForwardTestStream([0x41, 0x42, 0x43], 1, () =>
        {
            if (++reads == 2)
            {
                throw failure;
            }
        });
        using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var actual = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        expected.Record("prior", [7]);
        actual.Record("prior", [7]);

        Assert.Same(failure, Assert.Throws<IOException>(() => SourceFileRead.ReadText(input, "text", actual)));
        Assert.Equal(expected.Complete(), actual.Complete());
        Assert.Equal(1, actual.Count);
        Assert.False(input.IsDisposed);
    }

    /// <summary>A captured file extent retains the former byte-reader behavior for growth and truncation.</summary>
    [Fact]
    public void CapturedExtentIgnoresLaterGrowthAndRejectsTruncation()
    {
        using var grown = new SourceReadForwardTestStream([0x41, 0x42, 0x43], 1);
        using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var actual = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        expected.Record("text", [0x41, 0x42]);
        Assert.Equal("AB", SourceFileRead.ReadText(grown, "text", actual, 2));
        Assert.Equal(expected.Complete(), actual.Complete());
        Assert.Equal(2, grown.BytesRead);
        Assert.False(grown.IsDisposed);

        using var truncated = new SourceReadForwardTestStream([0x41], 1);
        using var incomplete = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        Assert.Throws<EndOfStreamException>(() => SourceFileRead.ReadText(truncated, "text", incomplete, 2));
        Assert.Equal(0, incomplete.Count);
        Assert.False(truncated.IsDisposed);
    }

    /// <summary>The file helper closes its owned handle even when the completed transcript rejects publication.</summary>
    [Fact]
    public void CompletedFingerprintFailureReleasesOwnedTextFile()
    {
        using var file = new SourceReadTestFile([0x41]);
        using var fingerprint = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        fingerprint.Complete();
        Assert.Throws<InvalidOperationException>(() => SourceFileRead.ReadAllText(file.Path, fingerprint));
        using var exclusive = new FileStream(file.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(1, exclusive.Length);
    }

    /// <summary>Uses the former standard-reader-over-memory sequence as an independent decoding oracle.</summary>
    /// <param name="payload">Complete raw source bytes.</param>
    /// <returns>The previous decoder's exact string, including replacement characters.</returns>
    private static string DecodeLegacy(byte[] payload)
    {
        using var input = new MemoryStream(payload, false);
        using var reader = new StreamReader(input, Encoding.UTF8, true);
        return reader.ReadToEnd();
    }
}
