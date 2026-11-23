using System.Diagnostics;
using Slfx77.Multitool.Core.Concurrency;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Exercises opt-in execution deadlines, memory observations and owned descendant cleanup.</summary>
public sealed class MediaProcessExecutionTests
{
    private const long Gibibyte = 1024L * 1024 * 1024;
    private const long TestMemoryCeiling = 512L * 1024 * 1024;

    /// <summary>Execution bounds remain opt-in, while their selected defaults include a complete-run deadline.</summary>
    [Fact]
    public void ExecutionLimitsAreOptionalAndHaveExplicitDefaults()
    {
        var options = new MediaProcessOptions();
        var limits = new MediaProcessExecutionLimits();

        Assert.Null(options.ExecutionLimits);
        Assert.Equal(TimeSpan.FromMinutes(10), limits.Deadline);
        Assert.Equal(4 * Gibibyte, limits.MaximumMemoryBytes);
        Assert.Equal(2 * Gibibyte, limits.MinimumAvailablePhysicalMemoryBytes);
        Assert.Equal(TimeSpan.FromSeconds(5), limits.MemoryPollInterval);
        Assert.Equal(6 * Gibibyte, limits.RequiredAvailablePhysicalMemoryBytes);
        Assert.Equal(6 * Gibibyte, limits.RequiredAvailableCapacityBytes);
        Assert.Equal(2 * Gibibyte, limits.MinimumAvailableCapacityBytes);
        Assert.Same(limits, new MediaProcessOptions { ExecutionLimits = limits }.ExecutionLimits);
    }

    /// <summary>Windows admission uses measured commit headroom while preserving the full process cap and reserve.</summary>
    /// <param name="physicalBytes">Observed resident availability, retained without an independent admission veto.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(767180800L)]
    [InlineData(Gibibyte)]
    public async Task WindowsAdmissionRetainsThresholdsAndCapacityEvidenceWithoutLaunchingAProcess(long physicalBytes)
    {
        var capacity = new SystemMemoryCapacity(physicalBytes, 4 * Gibibyte, 10 * Gibibyte);
        var limits = new MediaProcessExecutionLimits();
        await using var execution = new MediaProcessExecution(limits, "capacity fixture", () => capacity,
            TestContext.Current.CancellationToken);
        var memory = await execution.CompleteObservationsAsync();

        Assert.Same(capacity, memory.AdmissionCapacity);
        Assert.Same(capacity, memory.LastCapacity);
        Assert.Equal(capacity.PolicyId, memory.PolicyId);
        Assert.Equal(0L, memory.RequiredPhysicalBytes);
        Assert.Equal(physicalBytes, memory.AdmissionCapacity!.AvailablePhysicalBytes);
        Assert.Equal(6 * Gibibyte, memory.RequiredCommitBytes);
        Assert.Equal(6 * Gibibyte, memory.RequiredAvailableCapacityBytes);
        Assert.Equal(6 * Gibibyte, memory.MinimumAvailableCommitBytes);
        Assert.Equal(4 * Gibibyte, limits.MaximumMemoryBytes);
        Assert.Equal(2 * Gibibyte, limits.MinimumAvailableCapacityBytes);
        Assert.Equal(TimeSpan.FromMinutes(10), limits.Deadline);
        Assert.Null(memory.MinimumAvailablePhysicalMemoryBytes);
        Assert.Null(memory.PeakPrivateMemoryBytes);
        Assert.Null(memory.PeakWorkingSetBytes);
        Assert.Null(memory.PeakJobMemoryBytes);
    }

    /// <summary>Resident availability cannot substitute for the unchanged Windows commit requirement.</summary>
    /// <param name="physicalBytes">Available resident capacity.</param>
    /// <param name="committedBytes">Current system commitment under a ten-GiB limit.</param>
    [Theory]
    [InlineData(0L, 4 * Gibibyte + 1)]
    [InlineData(10 * Gibibyte, 4 * Gibibyte + 1)]
    public void WindowsAdmissionRejectsCommitShortageRegardlessOfPhysicalMemory(long physicalBytes, long committedBytes)
    {
        var capacity = new SystemMemoryCapacity(physicalBytes, committedBytes, 10 * Gibibyte);
        Assert.Throws<ProcessMemoryLimitException>(() => new MediaProcessExecution(new MediaProcessExecutionLimits(),
            "capacity fixture", () => capacity, TestContext.Current.CancellationToken));
    }

    /// <summary>Physical-only observers retain the original six-GiB default threshold and report no invented commit evidence.</summary>
    [Fact]
    public async Task PhysicalOnlyAdmissionRetainsOriginalThreshold()
    {
        var limits = new MediaProcessExecutionLimits();
        Assert.Throws<ProcessMemoryLimitException>(() => new MediaProcessExecution(limits, "capacity fixture",
            () => new SystemMemoryCapacity(6 * Gibibyte - 1), TestContext.Current.CancellationToken));
        var capacity = new SystemMemoryCapacity(6 * Gibibyte);
        await using var execution = new MediaProcessExecution(limits, "capacity fixture", () => capacity,
            TestContext.Current.CancellationToken);
        var memory = await execution.CompleteObservationsAsync();
        Assert.Equal(6 * Gibibyte, memory.RequiredPhysicalBytes);
        Assert.Null(memory.RequiredCommitBytes);
        Assert.Null(memory.MinimumAvailableCommitBytes);
        Assert.Same(capacity, memory.AdmissionCapacity);
    }

    /// <summary>Unknown admission readings fail without starting timers or manufacturing a physical-only observation.</summary>
    [Fact]
    public void AdmissionObservationFailurePropagatesAndNullIsRejected()
    {
        var failure = new IOException("Windows commit counters unavailable");
        var limits = new MediaProcessExecutionLimits();
        var actual = Assert.Throws<IOException>(() => new MediaProcessExecution(limits, "capacity fixture",
            () => throw failure, TestContext.Current.CancellationToken));
        Assert.Same(failure, actual);
        Assert.Throws<IOException>(() => new MediaProcessExecution(limits, "capacity fixture",
            () => null!, TestContext.Current.CancellationToken));
    }

    /// <summary>A selected deadline rejects nonpositive durations and values outside a cancellation timer's range.</summary>
    /// <param name="milliseconds">An invalid complete-run deadline.</param>
    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(4294967295d)]
    public void InvalidDeadlineIsRejected(double milliseconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MediaProcessExecutionLimits(TimeSpan.FromMilliseconds(milliseconds)));
    }

    /// <summary>The watchdog cannot request polling intervals below the supported ten-millisecond floor.</summary>
    /// <param name="milliseconds">An invalid observation interval.</param>
    [Theory]
    [InlineData(-1d)]
    [InlineData(0d)]
    [InlineData(9d)]
    public void TooShortMemoryPollingIsRejected(double milliseconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MediaProcessExecutionLimits(memoryPollInterval: TimeSpan.FromMilliseconds(milliseconds)));
    }

    /// <summary>The observation cadence admits five seconds and rejects a delay that would exceed it.</summary>
    [Fact]
    public void MemoryPollingHasAnInclusiveFiveSecondMaximum()
    {
        Assert.Equal(TimeSpan.FromSeconds(5),
            new MediaProcessExecutionLimits(memoryPollInterval: TimeSpan.FromSeconds(5)).MemoryPollInterval);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MediaProcessExecutionLimits(memoryPollInterval: TimeSpan.FromMilliseconds(5001)));
    }

    /// <summary>Monitoring requires a positive available-memory reserve rather than treating zero as a bypass.</summary>
    /// <param name="bytes">An invalid physical-memory reserve.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void NonpositiveAvailableMemoryReserveIsRejected(long bytes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MediaProcessExecutionLimits(minimumAvailablePhysicalMemoryBytes: bytes));
    }

    /// <summary>Admission arithmetic preserves its hard floor and rejects a ceiling plus reserve that would overflow.</summary>
    [Fact]
    public void AdmissionCannotBeReducedBelowFourGibibytesOrOverflow()
    {
        Assert.Equal(4 * Gibibyte, new MediaProcessExecutionLimits(maximumMemoryBytes: 1,
            minimumAvailablePhysicalMemoryBytes: 1).RequiredAvailablePhysicalMemoryBytes);
        Assert.Equal(5 * Gibibyte, new MediaProcessExecutionLimits(maximumMemoryBytes: 3 * Gibibyte,
            minimumAvailablePhysicalMemoryBytes: 2 * Gibibyte).RequiredAvailablePhysicalMemoryBytes);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MediaProcessExecutionLimits(maximumMemoryBytes: long.MaxValue,
                minimumAvailablePhysicalMemoryBytes: 1));
    }

    /// <summary>Disabling the process ceiling does not disable physical-memory admission or memory observations.</summary>
    [Fact]
    public void ProcessMemoryCeilingCanBeDisabledExplicitly()
    {
        var limits = new MediaProcessExecutionLimits(maximumMemoryBytes: null,
            memoryPollInterval: TimeSpan.FromMilliseconds(10));

        Assert.Null(limits.MaximumMemoryBytes);
        Assert.Equal(2 * Gibibyte, limits.MinimumAvailablePhysicalMemoryBytes);
        Assert.Equal(TimeSpan.FromMilliseconds(10), limits.MemoryPollInterval);
        Assert.Equal(4 * Gibibyte, limits.RequiredAvailablePhysicalMemoryBytes);
    }

    /// <summary>A quiet process times out without needing a first pipe EOF or parent exit to start completion grace.</summary>
    [Fact]
    public async Task QuietProcessReachesExecutionDeadlineBeforePipeCompletion()
    {
        RequireProcessAdmission();
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var start = fixture.Command("[Threading.Thread]::Sleep(60000);", "sleep 60");
        var options = Options(TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(20));
        var elapsed = Stopwatch.StartNew();
        var operation = MediaProcessRunner.RunAsync(start, options, cancellation.Token);

        try
        {
            await Assert.ThrowsAsync<TimeoutException>(() =>
                operation.WaitAsync(TimeSpan.FromSeconds(12), TestContext.Current.CancellationToken));
            Assert.True(operation.IsCompleted,
                "The test watchdog expired before the execution deadline ended the runner.");
            Assert.True(fixture.IsReady, "The fixture did not start before the execution deadline.");
            Assert.InRange(elapsed.Elapsed.TotalSeconds, 3.5, 12);
        }
        finally
        {
            await CancelAndObserveAsync(cancellation, operation);
        }
    }

    /// <summary>Canceling an admitted process preserves the caller's original token and ends its live descendants.</summary>
    [Fact]
    public async Task ExecutionMonitoringPreservesTheCallerCancellationToken()
    {
        RequireProcessAdmission();
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var operation = MediaProcessRunner.RunAsync(fixture.Tree(),
            Options(TimeSpan.FromSeconds(35)), cancellation.Token);

        try
        {
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            Assert.False(operation.IsCompleted);
            await cancellation.CancelAsync();

            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                operation.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
            Assert.Equal(cancellation.Token, error.CancellationToken);
            fixture.AssertExited();
        }
        finally
        {
            await CancelAndObserveAsync(cancellation, operation);
        }
    }

    /// <summary>Successful bounded execution returns memory evidence alongside unchanged bytes, diagnostics and exit status.</summary>
    [Fact]
    public async Task SuccessfulExecutionReportsObservedMemoryUsage()
    {
        RequireProcessAdmission();
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var start = fixture.Command(
            "[Threading.Thread]::Sleep(200); [Console]::Out.Write('done'); [Console]::Error.Write('observed'); exit 7;",
            "sleep 0.2; printf done; printf observed >&2; exit 7");
        var result = await MediaProcessRunner.RunAsync(start,
            Options(TimeSpan.FromSeconds(20)), cancellation.Token);

        Assert.Equal(7, result.ExitCode);
        Assert.Equal("observed", result.StandardError);
        Assert.Equal(new byte[] { 100, 111, 110, 101 }, result.StandardOutput.ToArray());
        var memory = Assert.IsType<MediaProcessMemoryUsage>(result.MemoryUsage);
        var workingSetBytes = Assert.IsType<long>(memory.PeakWorkingSetBytes);
        var availableBytes = Assert.IsType<long>(memory.MinimumAvailablePhysicalMemoryBytes);
        Assert.True(workingSetBytes > 0);
        if (OperatingSystem.IsMacOS())
        {
            Assert.Null(memory.PeakPrivateMemoryBytes);
        }
        else
        {
            Assert.InRange(Assert.IsType<long>(memory.PeakPrivateMemoryBytes), 1, TestMemoryCeiling);
        }

        if (OperatingSystem.IsWindows())
        {
            Assert.True(availableBytes >= SystemMemoryCapacity.WindowsMinimumPhysicalBytes);
            Assert.True(memory.MinimumAvailableCommitBytes >= 2 * Gibibyte);
            Assert.True(Assert.IsType<SystemMemoryCapacity>(memory.LastCapacity).UsesCommitHeadroom);
            Assert.True(memory.PeakJobMemoryBytes is > 0);
        }
        else
        {
            Assert.True(availableBytes >= 2 * Gibibyte);
            Assert.Null(memory.MinimumAvailableCommitBytes);
            Assert.False(Assert.IsType<SystemMemoryCapacity>(memory.LastCapacity).UsesCommitHeadroom);
            Assert.Null(memory.PeakJobMemoryBytes);
        }
    }

    /// <summary>
    ///     A Windows job retains descendant ownership after parent exit and closes inherited pipes during bounded
    ///     cleanup.
    /// </summary>
    [Fact]
    public async Task WindowsJobReapsPipeHoldingChildAfterParentExit()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(),
            "Descendant ownership after parent exit uses a Windows job object.");
        RequireProcessAdmission();
        using var fixture = new MediaProcessFixture();
        using var cancellation = CompletionCancellation();
        var operation = MediaProcessRunner.RunAsync(fixture.Tree(exitParent: true),
            Options(TimeSpan.FromSeconds(35), TimeSpan.FromSeconds(1)), cancellation.Token);

        try
        {
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            fixture.Release();
            await Assert.ThrowsAsync<TimeoutException>(() =>
                operation.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
            Assert.True(operation.IsCompleted, "Inherited stdout escaped the runner's completion grace.");
            fixture.AssertExited();
        }
        finally
        {
            await CancelAndObserveAsync(cancellation, operation);
        }
    }

    /// <summary>Creates a small real-process limit profile without lowering the runner's platform-capacity admission floor.</summary>
    /// <param name="deadline">The maximum duration from preparation through output completion.</param>
    /// <param name="completionGrace">An optional shorter bound after a pipe closes or the parent exits.</param>
    /// <returns>Captured-output options with frequent bounded observations and room for the fixture's two shell processes.</returns>
    private static MediaProcessOptions Options(TimeSpan deadline, TimeSpan? completionGrace = null)
    {
        return new MediaProcessOptions(64, completionGrace, "Execution fixture")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(deadline, TestMemoryCeiling,
                2 * Gibibyte, TimeSpan.FromMilliseconds(50))
        };
    }

    /// <summary>Skips actual child execution when this host cannot satisfy the non-overridable admission floor.</summary>
    private static void RequireProcessAdmission()
    {
        var capacity = SystemAvailableMemory.CaptureCapacity();
        Assert.SkipUnless(capacity.MeetsRequirement(4 * Gibibyte),
            "Execution-limit integration requires the unchanged four-GiB capacity floor under the current OS policy.");
    }

    /// <summary>Creates an independent test cancellation source with allowances for cold shell startup and cleanup.</summary>
    /// <returns>A caller-owned source linked to the test lifetime.</returns>
    private static CancellationTokenSource CompletionCancellation()
    {
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(45));
        return cancellation;
    }

    /// <summary>Ends and observes the test-owned operation after either a completed assertion or an early assertion failure.</summary>
    /// <param name="cancellation">The original caller lifetime to cancel.</param>
    /// <param name="operation">The runner operation whose fault must be observed without replacing the assertion result.</param>
    private static async Task CancelAndObserveAsync(CancellationTokenSource cancellation, Task operation)
    {
        await cancellation.CancelAsync();
        try
        {
            await operation.WaitAsync(TimeSpan.FromSeconds(8));
        }
        catch (Exception)
        {
            if (!operation.IsCompleted)
            {
                _ = operation.ContinueWith(ObserveFault, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }
    }

    /// <summary>Observes a delayed cleanup failure without querying or terminating unrelated processes.</summary>
    /// <param name="operation">The exact faulted operation retained by this test.</param>
    private static void ObserveFault(Task operation)
    {
        _ = operation.Exception;
    }
}
