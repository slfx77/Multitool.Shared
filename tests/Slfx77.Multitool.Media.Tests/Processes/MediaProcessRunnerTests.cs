using System.Diagnostics;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Exercises actual owned binary pipes, byte limits and cancellation without invoking a codec or SDK.</summary>
public sealed class MediaProcessRunnerTests
{
    /// <summary>Omitting options preserves stderr-only execution and returns no captured stdout.</summary>
    [Fact]
    public async Task DefaultProfileRetainsStderrOnlyBehavior()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var start = fixture.Command("[Console]::Error.Write('diagnostic only');", "printf '%s' 'diagnostic only' >&2");
        start.RedirectStandardOutput = false;
        var result = await MediaProcessRunner.RunAsync(start, cancellationToken: cancellation.Token);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("diagnostic only", result.StandardError);
        Assert.True(result.StandardOutput.IsEmpty);
    }

    /// <summary>Binary stdout remains byte-exact through NUL, high bytes and newline sequences, even on failure exits.</summary>
    [Fact]
    public async Task BinaryBytesAndNonzeroExitRemainDistinctFromDiagnostics()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var start = fixture.Command(
            "$bytes = [byte[]](0, 255, 128, 13, 10, 65); $out = [Console]::OpenStandardOutput(); $out.Write($bytes, 0, $bytes.Length); $out.Flush(); [Console]::Error.Write('synthetic diagnostic'); exit 17;",
            "printf '\\000\\377\\200\\015\\012A'; printf '%s' 'synthetic diagnostic' >&2; exit 17");
        var result = await MediaProcessRunner.RunAsync(start, new MediaProcessOptions(6), cancellation.Token);

        Assert.Equal(17, result.ExitCode);
        Assert.Equal(new byte[] { 0, 255, 128, 13, 10, 65 }, result.StandardOutput.ToArray());
        Assert.Contains("synthetic diagnostic", result.StandardError, StringComparison.Ordinal);
    }

    /// <summary>Alternating binary and diagnostic blocks larger than pipe capacity require both drains to run concurrently.</summary>
    [Fact]
    public async Task LargeStdoutAndStderrDrainConcurrently()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        const int count = 4 * 65536;
        var start = fixture.Command(
            "$out = [Console]::OpenStandardOutput(); $bytes = New-Object byte[] 65536; " +
            "for ($i = 0; $i -lt 4; $i++) { [Console]::Error.Write('x' * 65536); [Console]::Error.Flush(); $out.Write($bytes, 0, $bytes.Length); $out.Flush() };",
            "for i in 1 2 3 4; do head -c 65536 /dev/zero | tr '\\000' x >&2; head -c 65536 /dev/zero; done");
        var result = await MediaProcessRunner.RunAsync(start, new MediaProcessOptions(count), cancellation.Token);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(new byte[count], result.StandardOutput.ToArray());
        Assert.Equal(new string('x', count), result.StandardError);
    }

    /// <summary>A capture accepts its exact configured byte boundary and never returns a truncated success above it.</summary>
    /// <param name="extraByte">Whether the child writes one byte beyond the admitted limit.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExactByteCapIsInclusiveAndOverflowFails(bool extraByte)
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        const int maximum = 65536;
        var count = maximum + (extraByte ? 1 : 0);
        var start = fixture.Command(
            $"$bytes = New-Object byte[] {count}; $out = [Console]::OpenStandardOutput(); $out.Write($bytes, 0, $bytes.Length); $out.Flush();",
            $"head -c {count} /dev/zero");
        var operation = MediaProcessRunner.RunAsync(start, new MediaProcessOptions(maximum), cancellation.Token);
        if (extraByte)
        {
            var error = await Assert.ThrowsAsync<InvalidDataException>(() => operation);
            Assert.Contains("stdout exceeded the configured byte limit", error.Message, StringComparison.Ordinal);
        }
        else
        {
            var result = await operation;
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(maximum, result.StandardOutput.Length);
        }
    }

    /// <summary>An enabled capture with no output reports owned empty data rather than a byte-count failure.</summary>
    [Fact]
    public async Task EmptyStdoutIsValidForTheGenericRunner()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var result = await MediaProcessRunner.RunAsync(fixture.Command("exit 0;", "exit 0"),
            new MediaProcessOptions(1), cancellation.Token);
        Assert.Equal(0, result.ExitCode);
        Assert.True(result.StandardOutput.IsEmpty);
    }

    /// <summary>Binary overflow ends a live tree even before any output EOF or parent exit can start completion grace.</summary>
    [Fact]
    public async Task StdoutOverflowFailsBeforeEitherPipeReachesEof()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var operation = MediaProcessRunner.RunAsync(fixture.Tree(overflowBeforeEof: true),
            new MediaProcessOptions(64, TimeSpan.FromSeconds(20)), cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            Assert.False(operation.IsCompleted);
            fixture.Release();
            var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
                operation.WaitAsync(TimeSpan.FromSeconds(8)));
            Assert.Contains("stdout exceeded the configured byte limit", error.Message, StringComparison.Ordinal);
            fixture.AssertExited();
        }
        finally
        {
            await CancelAndObserveAsync(cancellation, operation);
        }
    }

    /// <summary>
    ///     A quiet live tree has no whole-execution timeout; caller cancellation keeps its exact token and reaps the live
    ///     tree.
    /// </summary>
    [Fact]
    public async Task QuietLiveTreeWaitsForCallerCancellation()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var operation = MediaProcessRunner.RunAsync(fixture.Tree(),
            new MediaProcessOptions(64, TimeSpan.FromMilliseconds(500)), cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            await Task.Delay(1000, TestContext.Current.CancellationToken);
            fixture.AssertAlive();
            Assert.False(operation.IsCompleted, "Completion grace must not become a whole-execution deadline.");
            await cancellation.CancelAsync();
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                operation.WaitAsync(TimeSpan.FromSeconds(8)));
            Assert.Equal(cancellation.Token, error.CancellationToken);
            fixture.AssertExited();
        }
        finally
        {
            await CancelAndObserveAsync(cancellation, operation);
        }
    }

    /// <summary>Actual stdout EOF starts grace while a parent and child remain alive with stderr open.</summary>
    [Fact]
    public async Task StdoutEofBoundsCompletionAndReapsLiveParentTree()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var operation = MediaProcessRunner.RunAsync(fixture.Tree(true),
            new MediaProcessOptions(64, TimeSpan.FromSeconds(1)), cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            Assert.False(operation.IsCompleted);
            var elapsed = Stopwatch.StartNew();
            fixture.Release();
            await Assert.ThrowsAsync<TimeoutException>(() => operation.WaitAsync(TimeSpan.FromSeconds(8)));
            Assert.True(operation.IsCompleted, "Only the test watchdog expired; the runner did not finish its grace.");
            Assert.InRange(elapsed.Elapsed.TotalSeconds, 0.8, 8);
            fixture.AssertExited();
        }
        finally
        {
            await CancelAndObserveAsync(cancellation, operation);
        }
    }

    /// <summary>Independently proves the stdout-EOF fixture closes its actual pipe while both owned processes remain alive.</summary>
    [Fact]
    public async Task StdoutEofFixtureClosesThePipeWithoutExitingItsProcesses()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        using var process = new Process { StartInfo = fixture.Tree(true) };
        Assert.True(process.Start());
        using var output = new MemoryStream();
        var stdout = process.StandardOutput.BaseStream.CopyToAsync(output, cancellation.Token);
        var stderr = process.StandardError.ReadToEndAsync(cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            Assert.False(stdout.IsCompleted);
            fixture.Release();
            await stdout.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            fixture.AssertAlive();
            Assert.False(stderr.IsCompleted);
            Assert.Equal(0, output.Length);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(true);
            }

            await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(3));
            await CancelAndObserveAsync(cancellation, Task.WhenAll(stdout, stderr));
        }

        fixture.AssertExited();
    }

    /// <summary>A descendant retaining stdout after parent exit cannot make the runner wait beyond its completion grace.</summary>
    [Fact]
    public async Task InheritedStdoutAfterParentExitIsBoundedWithoutInventingOrphanOwnership()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var operation = MediaProcessRunner.RunAsync(fixture.Tree(exitParent: true),
            new MediaProcessOptions(64, TimeSpan.FromSeconds(1)), cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            fixture.Release();
            await Assert.ThrowsAsync<TimeoutException>(() => operation.WaitAsync(TimeSpan.FromSeconds(8)));
            Assert.True(operation.IsCompleted, "Inherited output bypassed the runner's bounded completion.");
            fixture.AssertOnlyChildAlive();
        }
        finally
        {
            await CancelAndObserveAsync(cancellation, operation);
        }
        // Fixture.Dispose reaps its retained child handle. The exited runner parent cannot discover that orphan.
    }

    /// <summary>A binary overflow remains observable after stderr EOF starts grace, instead of waiting for grace to expire.</summary>
    [Fact]
    public async Task StdoutFailureInterruptsGraceAfterTheOtherPipeCloses()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var operation = MediaProcessRunner.RunAsync(fixture.Tree(overflowAfterStderr: true),
            new MediaProcessOptions(64, TimeSpan.FromSeconds(20)), cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            fixture.Release();
            await fixture.WaitSignalAsync("stderr-closed");
            // Separate the first EOF from the later failure so the old WhenAll-only grace path is exercised.
            await Task.Delay(300, TestContext.Current.CancellationToken);
            fixture.AssertAlive();
            Assert.False(operation.IsCompleted);
            fixture.Release("overflow");
            var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
                operation.WaitAsync(TimeSpan.FromSeconds(8)));
            Assert.Contains("stdout exceeded the configured byte limit", error.Message, StringComparison.Ordinal);
            fixture.AssertExited();
        }
        finally
        {
            await CancelAndObserveAsync(cancellation, operation);
        }
    }

    /// <summary>A pre-canceled caller wins over null configuration and retains its own token before process creation.</summary>
    [Fact]
    public async Task PreCancellationWinsBeforeInvalidStartConfiguration()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            MediaProcessRunner.RunAsync(null!, cancellationToken: cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
    }

    /// <summary>Creates a test watchdog independent of the runner's completion grace.</summary>
    /// <returns>A linked token source canceled after cold startup and bounded cleanup allowances.</returns>
    private static CancellationTokenSource CompletionCancellation()
    {
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(45));
        return cancellation;
    }

    /// <summary>Cancels and observes only this test's runner task, including when an assertion interrupts normal cleanup.</summary>
    /// <param name="cancellation">The test-owned request lifetime.</param>
    /// <param name="operation">The owned process operation.</param>
    private static async Task CancelAndObserveAsync(CancellationTokenSource cancellation, Task operation)
    {
        await cancellation.CancelAsync();
        try
        {
            await operation.WaitAsync(TimeSpan.FromSeconds(8));
        }
        catch (Exception error) when (error is OperationCanceledException or InvalidDataException or TimeoutException)
        {
            if (!operation.IsCompleted)
            {
                _ = operation.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }
    }
}
