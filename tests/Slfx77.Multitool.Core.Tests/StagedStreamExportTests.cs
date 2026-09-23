using System.Security.Cryptography;
using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bounded staged copying, exact publication, callback boundaries and borrowed source lifetime.</summary>
public sealed class StagedStreamExportTests
{
    /// <summary>A generated payload larger than the copy buffer preserves every byte, hash and cumulative progress.</summary>
    /// <returns>Completion after bounded output verification and independent file hashing.</returns>
    [Fact]
    public async Task LargeGeneratedPayloadUsesBoundedReadsAndRetainsItsOwner()
    {
        using var folder = new OriginalExportTestDirectory();
        const long length = 4 * 1024 * 1024 + 29;
        using var source = new GeneratedExportTestStream(length);
        var destination = Path.Combine(folder.Output, "large.bin");
        var token = TestContext.Current.CancellationToken;
        long previous = 0;
        var observations = 0;
        var result = await StagedStreamExport.WriteAsync(source, destination, length, computeSha256: true,
            progress: written =>
            {
                Assert.InRange(written - previous, 1, 65536);
                previous = written;
                observations++;
            }, cancellationToken: token);
        Assert.Equal(length, result.BytesWritten);
        Assert.Equal(length, previous);
        Assert.Equal(65, observations);
        Assert.Equal(65536, source.MaximumRequested);
        Assert.Equal(0, source.Disposals);
        await using var file = File.OpenRead(destination);
        Assert.Equal(Convert.ToHexStringLower(await SHA256.HashDataAsync(file, token)), result.Sha256);
        file.Position = 0;
        var actual = new byte[65536];
        var expected = new byte[65536];
        long position = 0;
        int count;
        while ((count = await file.ReadAsync(actual.AsMemory(), token)) != 0)
        {
            for (var index = 0; index < count; index++) expected[index] = unchecked((byte)((position + index) * 31 + 17));
            Assert.True(actual.AsSpan(0, count).SequenceEqual(expected.AsSpan(0, count)));
            position += count;
        }
        Assert.Equal(length, position);
        Assert.Single(Directory.GetFiles(folder.Output));
    }

    /// <summary>Cancellation after a successful temporary write preserves the original destination and borrowed source.</summary>
    /// <returns>Completion after cancellation and temporary cleanup are observed.</returns>
    [Fact]
    public async Task ProgressCancellationPreservesExistingDestination()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var source = new OriginalExportTestStream([1, 2, 3, 4], maximumRead: 2);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => StagedStreamExport.WriteAsync(
            source, destination, 4, overwrite: true, progress: _ => cancellation.Cancel(), cancellationToken: cancellation.Token));
        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(0, source.Disposals);
        Assert.Equal(1, source.ReadCalls);
    }

    /// <summary>Truncation, excess bytes and read failures cannot replace an existing destination.</summary>
    /// <param name="failureKind">The length mismatch or read failure to exercise.</param>
    /// <returns>Completion after the original destination and temporary cleanup are checked.</returns>
    [Theory]
    [InlineData("short")]
    [InlineData("excess")]
    [InlineData("read")]
    public async Task FailedCopyPreservesExistingDestination(string failureKind)
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var source = new OriginalExportTestStream([1, 2, 3, 4], maximumRead: 2,
            failAfterBytes: failureKind == "read" ? 2 : null);
        var expectedLength = failureKind == "short" ? 5 : failureKind == "excess" ? 3 : 4;
        // Executes the same captured copy when the assertion selects its expected exception type.
        Task<StagedStreamExportResult> Write() => StagedStreamExport.WriteAsync(source, destination,
            expectedLength, overwrite: true, cancellationToken: TestContext.Current.CancellationToken);
        if (failureKind == "short") await Assert.ThrowsAsync<EndOfStreamException>(Write);
        else if (failureKind == "excess") await Assert.ThrowsAsync<InvalidDataException>(Write);
        else Assert.Equal("Synthetic source failure.", (await Assert.ThrowsAsync<IOException>(Write)).Message);
        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Overwrite is explicit and optional hashing does not invent a digest when disabled.</summary>
    /// <returns>Completion after refusal and successful replacement are checked.</returns>
    [Fact]
    public async Task OverwritePolicyIsExplicit()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var source = new MemoryStream([1, 2, 3]);
        var token = TestContext.Current.CancellationToken;
        await Assert.ThrowsAsync<IOException>(() => StagedStreamExport.WriteAsync(source, destination, 3, cancellationToken: token));
        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.True(source.CanRead);
        source.Position = 0;
        var result = await StagedStreamExport.WriteAsync(source, destination, 3, overwrite: true, cancellationToken: token);
        Assert.Equal(3, result.BytesWritten);
        Assert.Null(result.Sha256);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
    }

    /// <summary>The final validator sees a closed temporary file and can reject publication or request cancellation.</summary>
    /// <param name="cancel">Whether the validator cancels instead of raising its original policy failure.</param>
    /// <returns>Completion after the final prepublication boundary and cleanup are checked.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidatorRunsBeforePublicationAndCanCancel(bool cancel)
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var source = new OriginalExportTestStream([1, 2, 3]);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var failure = new InvalidOperationException("Publication policy rejected this file.");
        var visited = false;
        var execution = StagedStreamExport.WriteAsync(source, destination, 3, overwrite: true,
            validateBeforePublish: () =>
            {
                visited = true;
                var temporary = Assert.Single(Directory.GetFiles(folder.Output, "*.tmp"));
                using var exclusive = File.Open(temporary, FileMode.Open, FileAccess.Read, FileShare.None);
                Assert.Equal(3, exclusive.Length);
                Assert.Equal("keep", File.ReadAllText(destination));
                if (cancel) cancellation.Cancel();
                else throw failure;
            }, cancellationToken: cancellation.Token);
        if (cancel) await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution);
        else Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => execution));
        Assert.True(visited);
        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>A broken stream cannot make invalid counts become output or progress.</summary>
    /// <param name="count">A negative or over-capacity count returned by the source.</param>
    /// <returns>Completion after malformed read rejection and temporary cleanup.</returns>
    [Theory]
    [InlineData(-1)]
    [InlineData(65537)]
    public async Task InvalidReadCountsAreRejected(int count)
    {
        using var folder = new OriginalExportTestDirectory();
        using var source = new GeneratedExportTestStream(1, count);
        await Assert.ThrowsAsync<InvalidDataException>(() => StagedStreamExport.WriteAsync(source,
            Path.Combine(folder.Output, "invalid.bin"), 1, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(folder.Output));
        Assert.Equal(0, source.Disposals);
    }
}
