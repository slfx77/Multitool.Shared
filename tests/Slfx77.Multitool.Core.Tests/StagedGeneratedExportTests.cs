using System.Text;
using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bounded generated output, writer ownership and failure-safe publication.</summary>
public sealed class StagedGeneratedExportTests
{
    /// <summary>Large generated output can be written and checked in chunks without collecting its payload in memory.</summary>
    /// <returns>Completion after exact byte verification, publication and output disposal.</returns>
    [Fact]
    public async Task ChunkedGenerationPublishesExactBytesWithoutRetainingTheOutputStream()
    {
        using var folder = new OriginalExportTestDirectory();
        const int chunkSize = 4096;
        const int chunkCount = 1025;
        var destination = Path.Combine(folder.Output, "generated.bin");
        var token = TestContext.Current.CancellationToken;
        Stream? borrowedOutput = null;
        var result = await StagedStreamExport.WriteGeneratedAsync(destination, async (output, cancellationToken) =>
        {
            borrowedOutput = output;
            Assert.Equal(token, cancellationToken);
            Assert.False(File.Exists(destination));
            var bytes = new byte[chunkSize];
            for (var chunk = 0; chunk < chunkCount; chunk++)
            {
                Array.Fill(bytes, unchecked((byte)(chunk * 31 + 17)));
                await output.WriteAsync(bytes.AsMemory(), cancellationToken);
            }
        }, cancellationToken: token);

        Assert.Equal((long)chunkSize * chunkCount, result.BytesWritten);
        Assert.Null(result.Sha256);
        Assert.NotNull(borrowedOutput);
        Assert.False(borrowedOutput.CanWrite);
        Assert.Single(Directory.GetFiles(folder.Output));
        await using var actual = File.OpenRead(destination);
        var buffer = new byte[chunkSize];
        for (var chunk = 0; chunk < chunkCount; chunk++)
        {
            await actual.ReadExactlyAsync(buffer.AsMemory(), token);
            var expected = unchecked((byte)(chunk * 31 + 17));
            Assert.True(buffer.AsSpan().IndexOfAnyExcept(expected) < 0);
        }
        Assert.Equal(-1, actual.ReadByte());
    }

    /// <summary>Text producers control their encoding without a staging layer adding a byte-order mark.</summary>
    /// <returns>Completion after the producer's exact UTF-8 bytes and returned length are checked.</returns>
    [Fact]
    public async Task TextProducerRetainsItsNoBomEncoding()
    {
        using var folder = new OriginalExportTestDirectory();
        var destination = Path.Combine(folder.Output, "metadata.json");
        const string content = "{\"name\":\"Jérôme 日本\"}\n";
        var expected = Encoding.UTF8.GetBytes(content);
        var result = await StagedStreamExport.WriteGeneratedAsync(destination, async (output, cancellationToken) =>
        {
            await using var writer = new StreamWriter(output, new UTF8Encoding(false), 1024, leaveOpen: true);
            await writer.WriteAsync(content.AsMemory(), cancellationToken);
        }, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(expected.Length, result.BytesWritten);
        Assert.Equal(expected, File.ReadAllBytes(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
    }

    /// <summary>A binary writer may patch its header without making its final position the reported file length.</summary>
    /// <returns>Completion after all backpatched bytes and the final length are verified.</returns>
    [Fact]
    public async Task BackpatchingReportsFileLengthInsteadOfFinalPosition()
    {
        using var folder = new OriginalExportTestDirectory();
        var destination = Path.Combine(folder.Output, "patched.bin");
        var result = await StagedStreamExport.WriteGeneratedAsync(destination, async (output, cancellationToken) =>
        {
            await output.WriteAsync(new byte[] { 0, 0, 0, 0, 11, 12, 13, 14 }.AsMemory(), cancellationToken);
            output.Position = 0;
            await output.WriteAsync(new byte[] { 8, 0, 0, 0 }.AsMemory(), cancellationToken);
        }, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(8, result.BytesWritten);
        Assert.Equal(new byte[] { 8, 0, 0, 0, 11, 12, 13, 14 }, File.ReadAllBytes(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
    }

    /// <summary>An already canceled request never invokes the producer or creates its output directory.</summary>
    /// <returns>Completion after cancellation is observed without producer or filesystem effects.</returns>
    [Fact]
    public async Task CancellationBeforeGenerationDoesNotInvokeTheProducer()
    {
        using var folder = new OriginalExportTestDirectory();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var invoked = false;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => StagedStreamExport.WriteGeneratedAsync(
            Path.Combine(folder.Output, "canceled.bin"), (_, _) =>
            {
                invoked = true;
                return Task.CompletedTask;
            }, cancellationToken: cancellation.Token));

        Assert.False(invoked);
        Assert.False(Directory.Exists(folder.Output));
    }

    /// <summary>Cancellation in the producer or final validator prevents replacement and releases the temporary stream.</summary>
    /// <param name="duringValidation">Whether to cancel after the writer has completed and its temporary file is closed.</param>
    /// <returns>Completion after cancellation, destination retention and temporary cleanup are checked.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationBeforePublicationRetainsExistingOutput(bool duringValidation)
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Stream? borrowedOutput = null;
        var validated = false;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => StagedStreamExport.WriteGeneratedAsync(
            destination, async (output, cancellationToken) =>
            {
                borrowedOutput = output;
                Assert.Equal(cancellation.Token, cancellationToken);
                await output.WriteAsync(new byte[] { 1, 2, 3 }.AsMemory(), cancellationToken);
                if (!duringValidation) cancellation.Cancel();
            }, overwrite: true, validateBeforePublish: () =>
            {
                validated = true;
                Assert.NotNull(borrowedOutput);
                Assert.False(borrowedOutput.CanWrite);
                var temporary = Assert.Single(Directory.GetFiles(folder.Output, "*.tmp"));
                using var exclusive = File.Open(temporary, FileMode.Open, FileAccess.Read, FileShare.None);
                Assert.Equal(3, exclusive.Length);
                Assert.Equal("keep", File.ReadAllText(destination));
                cancellation.Cancel();
            }, cancellationToken: cancellation.Token));

        Assert.Equal(duringValidation, validated);
        Assert.NotNull(borrowedOutput);
        Assert.False(borrowedOutput.CanWrite);
        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
    }

    /// <summary>A producer failure after a partial write retains its exception and cannot publish incomplete output.</summary>
    /// <returns>Completion after exception identity, stream disposal and cleanup are checked.</returns>
    [Fact]
    public async Task PartialProducerFailurePreservesDestinationAndOriginalException()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        var failure = new InvalidDataException("Synthetic encoder failure.");
        Stream? borrowedOutput = null;
        var validated = false;
        var actual = await Assert.ThrowsAsync<InvalidDataException>(() => StagedStreamExport.WriteGeneratedAsync(
            destination, async (output, cancellationToken) =>
            {
                borrowedOutput = output;
                await output.WriteAsync(new byte[] { 1, 2, 3 }.AsMemory(), cancellationToken);
                throw failure;
            }, overwrite: true, validateBeforePublish: () => validated = true,
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(failure, actual);
        Assert.False(validated);
        Assert.NotNull(borrowedOutput);
        Assert.False(borrowedOutput.CanWrite);
        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
    }

    /// <summary>A final policy failure runs with the stage closed and preserves the existing destination.</summary>
    /// <returns>Completion after original exception identity, closed staging and cleanup are checked.</returns>
    [Fact]
    public async Task ValidatorFailurePreventsPublicationAfterClosingTheStage()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        var failure = new InvalidOperationException("Destination policy changed.");
        Stream? borrowedOutput = null;
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => StagedStreamExport.WriteGeneratedAsync(
            destination, async (output, cancellationToken) =>
            {
                borrowedOutput = output;
                await output.WriteAsync(new byte[] { 1, 2, 3 }.AsMemory(), cancellationToken);
            }, overwrite: true, validateBeforePublish: () =>
            {
                Assert.NotNull(borrowedOutput);
                Assert.False(borrowedOutput.CanWrite);
                var temporary = Assert.Single(Directory.GetFiles(folder.Output, "*.tmp"));
                using var exclusive = File.Open(temporary, FileMode.Open, FileAccess.Read, FileShare.None);
                Assert.Equal(3, exclusive.Length);
                Assert.Equal("keep", File.ReadAllText(destination));
                throw failure;
            }, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(failure, actual);
        Assert.NotNull(borrowedOutput);
        Assert.False(borrowedOutput.CanWrite);
        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
    }

    /// <summary>Generated exports require explicit replacement permission and release their stage after refusal.</summary>
    /// <param name="overwrite">Whether the completed generated payload may replace existing output.</param>
    /// <returns>Completion after the overwrite policy and temporary ownership are verified.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReplacementRequiresExplicitPermission(bool overwrite)
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        Stream? borrowedOutput = null;
        var execution = StagedStreamExport.WriteGeneratedAsync(destination, async (output, cancellationToken) =>
        {
            borrowedOutput = output;
            await output.WriteAsync(new byte[] { 1, 2, 3 }.AsMemory(), cancellationToken);
        }, overwrite: overwrite, cancellationToken: TestContext.Current.CancellationToken);

        if (overwrite)
        {
            var result = await execution;
            Assert.Equal(3, result.BytesWritten);
            Assert.Null(result.Sha256);
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(destination));
        }
        else
        {
            await Assert.ThrowsAsync<IOException>(() => execution);
            Assert.Equal("keep", File.ReadAllText(destination));
        }
        Assert.NotNull(borrowedOutput);
        Assert.False(borrowedOutput.CanWrite);
        Assert.Single(Directory.GetFiles(folder.Output));
    }
}
