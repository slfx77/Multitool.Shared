using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Files;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Files;

/// <summary>Qualifies exact output bytes, existing-file protection and ordered retryable writer retirement.</summary>
public sealed class MediaOutputFileWriterTests
{
    /// <summary>The exact observed writer-retry sequence followed by the caller's source retirement.</summary>
    private static readonly string[] WriterBeforeSourceHistory = ["writer", "writer", "writer", "source"];

    /// <summary>The exact upstream-retry sequence required before the writer can retire.</summary>
    private static readonly string[] UpstreamBeforeWriterHistory = ["upstream", "upstream", "writer"];

    /// <summary>Successful writing closes the real file, and a second CreateNew attempt preserves its original bytes.</summary>
    [Fact]
    public void RealPathClosesExactOutputAndRejectsExistingFile()
    {
        var directory = Directory.CreateTempSubdirectory("multitool-output-test-").FullName;
        var path = Path.Combine(directory, "stage.wav");
        byte[] expected = [0, 1, 128, 255];
        try
        {
            MediaOutputFileWriter.Write(path, writer => writer.Write(expected),
                cancellationToken: TestContext.Current.CancellationToken);
            using (var reader = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.Equal(expected.Length, reader.Length);
                var actual = new byte[expected.Length];
                reader.ReadExactly(actual);
                Assert.Equal(expected, actual);
            }

            var invoked = false;
            Assert.Throws<IOException>(() => MediaOutputFileWriter.Write(path, _ => invoked = true,
                cancellationToken: TestContext.Current.CancellationToken));
            Assert.False(invoked);
            Assert.Equal(expected, File.ReadAllBytes(path));
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(directory, false);
        }
    }

    /// <summary>Producer identity and the chosen cleanup key survive failed closure, with the caller lease retiring last.</summary>
    /// <param name="cleanupKey">The default Shared key or preserved original application diagnostic key.</param>
    /// <returns>Completion after a failed ordered retry and final successful writer-before-source retirement.</returns>
    [Theory]
    [InlineData("MediaOutputFileWriter.CleanupFailure")]
    [InlineData("XboxPcmDecoder.OutputCleanupFailure")]
    public async Task ProducerFailureRetainsCleanupAndLaterSource(string cleanupKey)
    {
        var history = new List<string>();
        var primary = new IOException("Original content failure.");
        var cleanup = new IOException("Writer cannot yet close.");
        using var writer = new MediaOutputFileWriterTestStream("writer", history)
        {
            CloseFailure = cleanup, CloseFailuresRemaining = 2
        };
        using var source = new MediaOutputFileWriterTestStream("source", history);
        var actual = Assert.Throws<IOException>(() => MediaOutputFileWriter.Write(() => writer, output =>
        {
            output.Write([7, 8]);
            throw primary;
        }, cleanupKey, TestContext.Current.CancellationToken));

        Assert.Same(primary, actual);
        Assert.Same(cleanup, actual.Data[cleanupKey]);
        Assert.Equal(1, writer.CloseAttempts);
        Assert.False(writer.Closed);
        var retained = Assert.IsAssignableFrom<IAsyncDisposable>(actual.Data[StreamingMediaProcess.RetirementDataKey]);
        var ordered = new MediaInputOwner(retained, source);
        Assert.Same(cleanup, await Assert.ThrowsAsync<IOException>(() => ordered.DisposeAsync().AsTask()));
        Assert.Equal(0, source.CloseAttempts);
        await ordered.DisposeAsync();
        Assert.Equal(WriterBeforeSourceHistory, history);
        Assert.True(writer.Closed);
        Assert.True(source.Closed);
        Assert.Equal(new byte[] { 7, 8 }, writer.Bytes);
    }

    /// <summary>
    ///     Caller cancellation preserves existing diagnostic data and failed-close ownership after foreign-token
    ///     translation.
    /// </summary>
    /// <returns>Completion after explicit retry of the exact retained writer.</returns>
    [Fact]
    public async Task CallerCancellationCopiesDiagnosticsAndRetirement()
    {
        using var cancellation = new CancellationTokenSource();
        var primary = new OperationCanceledException(CancellationToken.None);
        var diagnostic = new object();
        primary.Data["fixture-diagnostic"] = diagnostic;
        var cleanup = new IOException("Canceled writer still needs retirement.");
        using var writer = new MediaOutputFileWriterTestStream { CloseFailure = cleanup, CloseFailuresRemaining = 1 };
        var actual = Assert.Throws<OperationCanceledException>(() => MediaOutputFileWriter.Write(() => writer, output =>
        {
            output.Write([3]);
            cancellation.Cancel();
            throw primary;
        }, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, actual.CancellationToken);
        Assert.Same(primary, actual.InnerException);
        Assert.Same(diagnostic, actual.Data["fixture-diagnostic"]);
        Assert.Same(cleanup, actual.Data[MediaOutputFileWriter.CleanupFailureDataKey]);
        Assert.Equal(1, writer.CloseAttempts);
        var retained = Assert.IsAssignableFrom<IAsyncDisposable>(actual.Data[StreamingMediaProcess.RetirementDataKey]);
        await retained.DisposeAsync();
        Assert.True(writer.Closed);
    }

    /// <summary>An upstream process owner remains ahead of the untouched writer until explicit ordered retirement succeeds.</summary>
    /// <returns>Completion after the controlled upstream failure and final upstream-before-writer retry.</returns>
    [Fact]
    public async Task ExistingUpstreamRetiresBeforeWriter()
    {
        var history = new List<string>();
        var primary = new IOException("Upstream content task has not retired.");
        var pending = new IOException("Upstream is still live.");
        using var upstream = new MediaOutputFileWriterTestStream("upstream", history)
        {
            CloseFailure = pending, CloseFailuresRemaining = 1
        };
        using var writer = new MediaOutputFileWriterTestStream("writer", history);
        primary.Data[StreamingMediaProcess.RetirementDataKey] = new MediaInputOwner(upstream);
        var actual = Assert.Throws<IOException>(() => MediaOutputFileWriter.Write(() => writer, _ => throw primary,
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(primary, actual);
        Assert.Equal(0, upstream.CloseAttempts);
        Assert.Equal(0, writer.CloseAttempts);
        var retained = Assert.IsAssignableFrom<IAsyncDisposable>(actual.Data[StreamingMediaProcess.RetirementDataKey]);
        Assert.Same(pending, await Assert.ThrowsAsync<IOException>(() => retained.DisposeAsync().AsTask()));
        Assert.Equal(0, writer.CloseAttempts);
        await retained.DisposeAsync();
        Assert.Equal(UpstreamBeforeWriterHistory, history);
    }

    /// <summary>A failed routine close is attempted once and remains owned until the caller explicitly retries.</summary>
    /// <returns>Completion after explicit release of the retained output writer.</returns>
    [Fact]
    public async Task RoutineCloseFailureDoesNotEagerlyRetry()
    {
        var failure = new IOException("Routine close failed.");
        using var writer = new MediaOutputFileWriterTestStream { CloseFailure = failure, CloseFailuresRemaining = 1 };
        var actual = Assert.Throws<IOException>(() => MediaOutputFileWriter.Write(() => writer,
            output => output.Write([9]), cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(failure, actual);
        Assert.Equal(1, writer.FlushAttempts);
        Assert.Equal(1, writer.CloseAttempts);
        Assert.Null(actual.Data[MediaOutputFileWriter.CleanupFailureDataKey]);
        Assert.False(writer.Closed);
        var retained = Assert.IsAssignableFrom<IAsyncDisposable>(actual.Data[StreamingMediaProcess.RetirementDataKey]);
        await retained.DisposeAsync();
        Assert.Equal(2, writer.CloseAttempts);
        Assert.True(writer.Closed);
    }

    /// <summary>An original flush error survives successful closure without publishing an unnecessary retained owner.</summary>
    [Fact]
    public void FlushFailureRetainsIdentityAndClosesOnce()
    {
        var failure = new IOException("Original output flush failed.");
        using var writer = new MediaOutputFileWriterTestStream { FlushFailure = failure };
        var actual = Assert.Throws<IOException>(() => MediaOutputFileWriter.Write(() => writer,
            output => output.Write([1]), cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(failure, actual);
        Assert.Equal(1, writer.FlushAttempts);
        Assert.Equal(1, writer.CloseAttempts);
        Assert.True(writer.Closed);
        Assert.Null(actual.Data[StreamingMediaProcess.RetirementDataKey]);
    }

    /// <summary>Pre-cancellation prevents both writer creation and content admission with the original caller token.</summary>
    /// <returns>Completion after cancellation and zero-access assertions.</returns>
    [Fact]
    public async Task PreCancellationDoesNotCreateWriter()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        using var writer = new MediaOutputFileWriterTestStream();
        var creations = 0;
        var callbacks = 0;
        var actual = Assert.Throws<OperationCanceledException>(() => MediaOutputFileWriter.Write(() =>
        {
            creations++;
            return writer;
        }, _ => callbacks++, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, actual.CancellationToken);
        Assert.Equal(0, creations);
        Assert.Equal(0, callbacks);
        Assert.Equal(0, writer.CloseAttempts);
    }
}
