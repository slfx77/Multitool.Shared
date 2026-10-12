using Slfx77.Multitool.Core.Concurrency;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks opt-in conversion limits and retirement through the existing single process owner.</summary>
public sealed class MediaOwnedBoundedProcessTests
{
    private const long Gibibyte = 1024L * 1024 * 1024;
    private const long TestMemoryCeiling = 512L * 1024 * 1024;

    /// <summary>Bounded diagnostic conversion retains nonzero exit, actual memory evidence and original input ownership.</summary>
    [Fact]
    public async Task DiagnosticConversionReportsBothPipesAndMemoryAfterReleasingInput()
    {
        RequireProcessAdmission();
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new MediaProcessOwnedRunnerTestLease();
        var result = await MediaProcessRunner.RunOwnedDiagnosticsAsync(fixture.Command(
                "[Threading.Thread]::Sleep(400); [Console]::Out.Write('completed'); [Console]::Error.Write('observed'); exit 7;",
                "sleep 0.4; printf completed; printf observed >&2; exit 7"),
            lease, Limits(TimeSpan.FromSeconds(25)), cancellationToken: cancellation.Token);

        Assert.Equal(7, result.ExitCode);
        Assert.Equal("completed", result.StandardOutputText);
        Assert.Equal("observed", result.StandardError);
        Assert.True(result.StandardOutput.IsEmpty);
        var memory = Assert.IsType<MediaProcessMemoryUsage>(result.MemoryUsage);
        Assert.IsType<SystemMemoryCapacity>(memory.AdmissionCapacity);
        Assert.Equal(MediaProcessExecutionLimits.MinimumAdmissionBytes, memory.RequiredAvailableCapacityBytes);
        Assert.True(memory.PeakWorkingSetBytes is > 0);
        if (OperatingSystem.IsWindows())
        {
            Assert.True(memory.PeakJobMemoryBytes is > 0);
        }
        else
        {
            Assert.Null(memory.PeakJobMemoryBytes);
        }
        Assert.Equal(1, lease.Attempts);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>Null limits leave quiet work untimed even when it exceeds the separate post-exit completion grace.</summary>
    [Fact]
    public async Task QuietDiagnosticConversionWithoutLimitsHasNoWholeRunDeadline()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new MediaProcessOwnedRunnerTestLease();
        var result = await MediaProcessRunner.RunOwnedDiagnosticsAsync(fixture.Command(
                "[Threading.Thread]::Sleep(600); [Console]::Out.Write('completed');",
                "sleep 0.6; printf completed"), lease,
            completionGrace: TimeSpan.FromMilliseconds(200), cancellationToken: cancellation.Token);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("completed", result.StandardOutputText);
        Assert.Null(result.MemoryUsage);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>The explicit whole-run deadline stops quiet work and surfaces a timeout rather than an internal token.</summary>
    [Fact]
    public async Task ExplicitDeadlineRetiresQuietProcessBeforeInputRelease()
    {
        RequireProcessAdmission();
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new MediaProcessOwnedRunnerTestLease();
        var operation = MediaProcessRunner.RunOwnedDiagnosticsAsync(fixture.Command(
                "[Threading.Thread]::Sleep(60000);", "sleep 60"), lease,
            Limits(TimeSpan.FromSeconds(4)), completionGrace: TimeSpan.FromSeconds(20),
            diagnosticName: "Bounded diagnostic fixture", cancellationToken: cancellation.Token);
        try
        {
            var failure = await Assert.ThrowsAsync<TimeoutException>(() =>
                operation.WaitAsync(TimeSpan.FromSeconds(12), TestContext.Current.CancellationToken));
            Assert.True(operation.IsCompleted, "The whole-run deadline did not complete owned cleanup.");
            Assert.Contains("whole-run deadline", failure.Message, StringComparison.Ordinal);
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            await CancelAndObserveAsync(cancellation, operation);
        }
    }

    /// <summary>Caller cancellation keeps its token and the same retryable owner when prepared input cannot yet retire.</summary>
    [Fact]
    public async Task CancellationPreservesOriginalTokenAndFailedInputRetirement()
    {
        RequireProcessAdmission();
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var rejectRelease = true;
        var expected = new IOException("Diagnostic conversion input is still held.");
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            if (rejectRelease)
            {
                throw expected;
            }
        });
        var operation = MediaProcessRunner.RunOwnedDiagnosticsAsync(fixture.Tree(), lease,
            Limits(TimeSpan.FromSeconds(40)), cancellationToken: cancellation.Token);
        StreamingMediaProcess? retirement = null;
        try
        {
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            await cancellation.CancelAsync();
            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                operation.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.Same(expected, failure.Data["StreamingMediaProcess.CleanupFailure"]);
            retirement = Assert.IsType<StreamingMediaProcess>(failure.Data[StreamingMediaProcess.RetirementDataKey]);
            fixture.AssertExited();
            Assert.Equal(0, lease.CompletedReleases);
            var failedAttempts = lease.Attempts;
            Assert.True(failedAttempts > 0);
            rejectRelease = false;

            await retirement.DisposeAsync();
            Assert.Equal(failedAttempts + 1, lease.Attempts);
            Assert.Equal(1, lease.CompletedReleases);
            await retirement.DisposeAsync();
            Assert.Equal(failedAttempts + 1, lease.Attempts);
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            rejectRelease = false;
            if (retirement is not null)
            {
                await retirement.DisposeAsync();
            }
            await CancelAndObserveAsync(cancellation, operation);
        }
    }

    /// <summary>The borrowed Windows job remains owned until a pipe-holding child exits before prepared input releases.</summary>
    [Fact]
    public async Task WindowsBorrowedJobRetiresPipeHoldingChildBeforeInputRelease()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Confirmed exited-parent descendant retirement uses the assigned Windows job.");
            return;
        }
        RequireProcessAdmission();
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new MediaProcessOwnedRunnerTestLease(fixture.AssertExitedWithoutWaiting);
        var operation = MediaProcessRunner.RunOwnedDiagnosticsAsync(fixture.Tree(exitParent: true), lease,
            Limits(TimeSpan.FromSeconds(40)), completionGrace: TimeSpan.FromSeconds(1),
            cancellationToken: cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            fixture.Release();
            await Assert.ThrowsAsync<TimeoutException>(() =>
                operation.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
            Assert.True(operation.IsCompleted, "The assigned child escaped the post-exit completion grace.");
            fixture.AssertExitedWithoutWaiting();
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            await CancelAndObserveAsync(cancellation, operation);
        }
    }

    /// <summary>Creates a small fixture ceiling and reserve without lowering the fixed platform admission floor.</summary>
    /// <param name="deadline">The explicit whole-run bound for the identified fixture process.</param>
    /// <returns>Frequent memory observation with the existing four-GiB admission requirement.</returns>
    private static MediaProcessExecutionLimits Limits(TimeSpan deadline)
    {
        return new MediaProcessExecutionLimits(deadline, TestMemoryCeiling, 2 * Gibibyte,
            TimeSpan.FromMilliseconds(50));
    }

    /// <summary>Skips bounded process execution when the current host cannot satisfy the unchanged capacity policy.</summary>
    private static void RequireProcessAdmission()
    {
        Assert.SkipUnless(SystemAvailableMemory.CaptureCapacity().MeetsRequirement(
                MediaProcessExecutionLimits.MinimumAdmissionBytes),
            "Owned execution-limit integration requires the unchanged four-GiB capacity floor under the current OS policy.");
    }

    /// <summary>Bounds test execution separately from conversion completion grace and explicit execution limits.</summary>
    /// <returns>A caller-owned cancellation source retaining the test runner's lifetime.</returns>
    private static CancellationTokenSource Watchdog()
    {
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(45));
        return cancellation;
    }

    /// <summary>Observes the exact test-owned operation after canceling it without replacing an earlier assertion.</summary>
    /// <param name="cancellation">The original caller source to end.</param>
    /// <param name="operation">The exact owned conversion whose cleanup must remain observed.</param>
    private static async Task CancelAndObserveAsync(CancellationTokenSource cancellation, Task operation)
    {
        await cancellation.CancelAsync();
        try
        {
            await operation.WaitAsync(TimeSpan.FromSeconds(8), CancellationToken.None);
        }
        catch (Exception failure)
        {
            if (failure.Data[StreamingMediaProcess.RetirementDataKey] is IAsyncDisposable retained)
            {
                await retained.DisposeAsync();
            }
            if (!operation.IsCompleted)
            {
                _ = operation.ContinueWith(ObserveFault, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }
    }

    /// <summary>Observes a retained delayed failure without locating or altering any unrelated process.</summary>
    /// <param name="operation">The exact faulted conversion task owned by this test.</param>
    private static void ObserveFault(Task operation)
    {
        _ = operation.Exception;
    }
}
