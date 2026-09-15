using System.Security.Cryptography;
using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks digest admission and verification at the existing bounded export publication boundary.</summary>
public sealed class StagedStreamExportVerifiedTests
{
    /// <summary>Verified short reads preserve bytes and bounded progress while accepting either hexadecimal letter case.</summary>
    /// <param name="uppercase">Whether the expected digest uses uppercase hexadecimal letters.</param>
    /// <returns>Completion after published bytes and borrowed stream ownership are verified.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifiedCopyUsesBoundedReadsAndReturnsCanonicalDigest(bool uppercase)
    {
        using var folder = new OriginalExportTestDirectory();
        var bytes = new byte[3 * 65536 + 17];
        new Random(42).NextBytes(bytes);
        var digest = SHA256.HashData(bytes);
        var expected = uppercase ? Convert.ToHexString(digest) : Convert.ToHexStringLower(digest);
        using var source = new OriginalExportTestStream(bytes, maximumRead: 8191);
        var destination = Path.Combine(folder.Output, "verified.bin");
        long previous = 0;
        var validated = false;

        var result = await StagedStreamExport.WriteVerifiedAsync(source, destination, bytes.Length, expected,
            progress: written =>
            {
                Assert.InRange(written - previous, 1, 8191);
                previous = written;
            }, validateBeforePublish: () =>
            {
                validated = true;
                Assert.False(File.Exists(destination));
                var temporary = Assert.Single(Directory.GetFiles(folder.Output, "*.tmp"));
                Assert.Equal(bytes, File.ReadAllBytes(temporary));
            }, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(validated);
        Assert.Equal(bytes.LongLength, result.BytesWritten);
        Assert.Equal(bytes.LongLength, previous);
        Assert.Equal(Convert.ToHexStringLower(digest), result.Sha256);
        Assert.Equal(bytes, File.ReadAllBytes(destination));
        Assert.Equal(65536, source.MaximumRequested);
        Assert.Equal(0, source.Disposals);
        Assert.Single(Directory.GetFiles(folder.Output));
    }

    /// <summary>A different same-length payload cannot invoke publication policy or replace existing bytes.</summary>
    /// <returns>Completion after digest rejection and owned temporary cleanup.</returns>
    [Fact]
    public async Task DigestMismatchPreservesExistingFileAndSkipsFinalValidator()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var source = new OriginalExportTestStream([1, 2, 3], maximumRead: 1);
        var expected = Convert.ToHexString(SHA256.HashData(new byte[] { 1, 9, 3 }));
        var validated = false;

        await Assert.ThrowsAsync<InvalidDataException>(() => StagedStreamExport.WriteVerifiedAsync(source,
            destination, 3, expected, overwrite: true, validateBeforePublish: () => validated = true,
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.False(validated);
        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Malformed expected digests fail before output directories, reads or progress are produced.</summary>
    /// <param name="digest">An absent, incomplete or nonhexadecimal expected value.</param>
    /// <returns>Completion after argument rejection without side effects.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abcd")]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdeg")]
    [InlineData(" 123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    public async Task InvalidDigestHasNoFilesystemOrSourceSideEffects(string? digest)
    {
        using var folder = new OriginalExportTestDirectory();
        using var source = new OriginalExportTestStream([1, 2, 3]);
        var observed = false;

        await Assert.ThrowsAnyAsync<ArgumentException>(() => StagedStreamExport.WriteVerifiedAsync(source,
            Path.Combine(folder.Output, "invalid.bin"), 3, digest!, progress: _ => observed = true,
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.False(Directory.Exists(folder.Output));
        Assert.False(observed);
        Assert.Equal(0, source.ReadCalls);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Hash verification does not weaken the exact-length contract.</summary>
    /// <param name="shortSource">Whether the declared length is longer rather than shorter than the source.</param>
    /// <returns>Completion after length rejection and preservation of the destination.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifiedCopyStillRequiresExactLength(bool shortSource)
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var source = new OriginalExportTestStream([1, 2, 3]);
        var expected = Convert.ToHexString(SHA256.HashData(new byte[] { 1, 2, 3 }));
        var pending = StagedStreamExport.WriteVerifiedAsync(source, destination, shortSource ? 4 : 2, expected,
            overwrite: true, cancellationToken: TestContext.Current.CancellationToken);

        if (shortSource) await Assert.ThrowsAsync<EndOfStreamException>(() => pending);
        else await Assert.ThrowsAsync<InvalidDataException>(() => pending);

        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Cancellation after a staged write prevents verified publication without disposing the input.</summary>
    /// <returns>Completion after cancellation and temporary cleanup.</returns>
    [Fact]
    public async Task CancellationPreservesExistingOutputAndBorrowedSource()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var source = new OriginalExportTestStream([1, 2, 3], maximumRead: 1);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var expected = Convert.ToHexString(SHA256.HashData(new byte[] { 1, 2, 3 }));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => StagedStreamExport.WriteVerifiedAsync(source,
            destination, 3, expected, overwrite: true, progress: _ => cancellation.Cancel(), cancellationToken: cancellation.Token));

        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(1, source.ReadCalls);
        Assert.Equal(0, source.Disposals);
    }
}
