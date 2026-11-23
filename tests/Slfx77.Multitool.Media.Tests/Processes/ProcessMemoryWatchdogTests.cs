using Slfx77.Multitool.Core.Concurrency;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Exercises real observer scheduling with byte-sized synthetic readings and no memory allocation pressure.</summary>
public sealed class ProcessMemoryWatchdogTests
{
    private const long Gibibyte = 1024L * 1024 * 1024;
    private static readonly TimeSpan FastPoll = TimeSpan.FromMilliseconds(10);

    /// <summary>Windows retains low resident readings while accepting exact commit reserve, then observes commit pressure.</summary>
    [Fact]
    public async Task WindowsCommitReserveReplacesPhysicalReserveAndRetainsPressureEvidence()
    {
        var admitted =
            new ProcessMemorySnapshot(new SystemMemoryCapacity(767180800L, 8 * Gibibyte, 10 * Gibibyte), 50, 60);
        var refused = new ProcessMemorySnapshot(new SystemMemoryCapacity(0L, 8 * Gibibyte + 1, 10 * Gibibyte), 55, 65);
        var samples = new Queue<ProcessMemorySnapshot>([admitted, refused]);
        var watchdog = new ProcessMemoryWatchdog();

        var error = await Assert.ThrowsAsync<ProcessMemoryLimitException>(() => watchdog.ObserveAsync(() => false,
            samples.Dequeue, 100, 2 * Gibibyte, FastPoll, TestContext.Current.CancellationToken));

        Assert.Empty(samples);
        Assert.Equal(refused, error.Snapshot);
        Assert.Equal(0L, watchdog.MinimumAvailablePhysicalMemoryBytes);
        Assert.Equal(2 * Gibibyte - 1, watchdog.MinimumAvailableCommitBytes);
        Assert.Equal(55, watchdog.PeakPrivateMemoryBytes);
        Assert.Equal(65, watchdog.PeakWorkingSetBytes);
    }

    /// <summary>Low resident availability does not stop a bounded pageable process while the full commit reserve remains.</summary>
    /// <param name="physicalBytes">Observed physical availability, retained exactly as telemetry.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(767180800L)]
    [InlineData(Gibibyte - 1)]
    public async Task WindowsPhysicalAvailabilityIsTelemetryWithSufficientCommit(long physicalBytes)
    {
        var sample = new ProcessMemorySnapshot(new SystemMemoryCapacity(physicalBytes, 0, 10 * Gibibyte), 50, 60);
        var watchdog = new ProcessMemoryWatchdog();
        var sampled = false;
        await watchdog.ObserveAsync(() => sampled, () =>
        {
            sampled = true;
            return sample;
        }, 100, 2 * Gibibyte, FastPoll, TestContext.Current.CancellationToken);
        Assert.Equal(sample, watchdog.LastSnapshot);
        Assert.Equal(physicalBytes, watchdog.MinimumAvailablePhysicalMemoryBytes);
        Assert.Equal(10 * Gibibyte, watchdog.MinimumAvailableCommitBytes);
        Assert.Equal(50, watchdog.PeakPrivateMemoryBytes);
        Assert.Equal(60, watchdog.PeakWorkingSetBytes);
    }

    /// <summary>A valid Windows system observation does not weaken either original process-memory ceiling.</summary>
    /// <param name="privateBytes">The observed private-process bytes.</param>
    /// <param name="residentBytes">The observed resident-process bytes.</param>
    [Theory]
    [InlineData(101L, 50L)]
    [InlineData(50L, 101L)]
    public async Task WindowsCommitPolicyRetainsPrivateAndResidentCeilings(long privateBytes, long residentBytes)
    {
        var sample = new ProcessMemorySnapshot(new SystemMemoryCapacity(0L, 0, 10 * Gibibyte),
            privateBytes, residentBytes);
        var watchdog = new ProcessMemoryWatchdog();
        var error = await Assert.ThrowsAsync<ProcessMemoryLimitException>(() => watchdog.ObserveAsync(() => false,
            () => sample, 100, 2 * Gibibyte, FastPoll, TestContext.Current.CancellationToken));
        Assert.Equal(sample, error.Snapshot);
        Assert.Contains("process private memory", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A missing Windows policy cannot silently turn later monitoring into physical-only admission.</summary>
    [Fact]
    public async Task PolicyChangeFailsWithoutReplacingTheLastValidObservation()
    {
        var first = new ProcessMemorySnapshot(new SystemMemoryCapacity(Gibibyte, 0, 10 * Gibibyte), 50, 60);
        var samples = new Queue<ProcessMemorySnapshot>([first, new ProcessMemorySnapshot(10 * Gibibyte, 50, 60)]);
        var watchdog = new ProcessMemoryWatchdog();
        await Assert.ThrowsAsync<IOException>(() => watchdog.ObserveAsync(() => false, samples.Dequeue, 100,
            2 * Gibibyte, FastPoll, TestContext.Current.CancellationToken));
        Assert.Empty(samples);
        Assert.Equal(first, watchdog.LastSnapshot);
        Assert.Equal(10 * Gibibyte, watchdog.MinimumAvailableCommitBytes);
    }

    /// <summary>The first watchdog observation must use the same policy that admitted the process.</summary>
    [Fact]
    public async Task FirstObservationCannotReplaceTheAdmissionPolicy()
    {
        var admitted = new SystemMemoryCapacity(Gibibyte, 0, 10 * Gibibyte);
        var watchdog = new ProcessMemoryWatchdog(admitted.PolicyId);
        await Assert.ThrowsAsync<IOException>(() => watchdog.ObserveAsync(() => false,
            () => new ProcessMemorySnapshot(10 * Gibibyte, 50, 60), 100, 2 * Gibibyte, FastPoll,
            TestContext.Current.CancellationToken));
        Assert.Null(watchdog.LastSnapshot);
    }

    /// <summary>A low first reading fails immediately and retains the observed values.</summary>
    [Fact]
    public async Task LowAvailabilityFailsBeforeFirstDelay()
    {
        var watchdog = new ProcessMemoryWatchdog();
        var observation = new ProcessMemorySnapshot(199, 50, 70);
        var operation = watchdog.ObserveAsync(() => false, () => observation, 100, 200,
            FastPoll, TestContext.Current.CancellationToken);

        Assert.True(operation.IsCompleted);
        var error = await Assert.ThrowsAsync<ProcessMemoryLimitException>(() => operation);
        Assert.Equal(observation, error.Snapshot);
        Assert.Equal(199, watchdog.MinimumAvailablePhysicalMemoryBytes);
        Assert.Equal(50, watchdog.PeakPrivateMemoryBytes);
        Assert.Equal(70, watchdog.PeakWorkingSetBytes);
        Assert.Contains("available physical memory", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Either process counter can breach the ceiling; neither is a replacement for the other.</summary>
    /// <param name="privateBytes">Synthetic private bytes.</param>
    /// <param name="residentBytes">Synthetic resident bytes.</param>
    [Theory]
    [InlineData(101, 50)]
    [InlineData(50, 101)]
    public async Task PrivateOrResidentLimitFailureIsTyped(long privateBytes, long residentBytes)
    {
        var watchdog = new ProcessMemoryWatchdog();
        var sample = new ProcessMemorySnapshot(500, privateBytes, residentBytes);
        var error = await Assert.ThrowsAsync<ProcessMemoryLimitException>(() => watchdog.ObserveAsync(
            () => false, () => sample, 100, 200, FastPoll, TestContext.Current.CancellationToken));
        Assert.Equal(sample, error.Snapshot);
        Assert.Equal(sample, watchdog.LastSnapshot);
    }

    /// <summary>An explicitly unavailable private counter remains unknown while RSS still enforces the ceiling.</summary>
    [Fact]
    public async Task MissingPrivateCounterStillEnforcesResidentLimit()
    {
        var watchdog = new ProcessMemoryWatchdog();
        var sample = new ProcessMemorySnapshot(500, null, 101);
        await Assert.ThrowsAsync<ProcessMemoryLimitException>(() => watchdog.ObserveAsync(() => false,
            () => sample, 100, 200, FastPoll, TestContext.Current.CancellationToken));
        Assert.Null(watchdog.PeakPrivateMemoryBytes);
        Assert.Equal(101, watchdog.PeakWorkingSetBytes);
    }

    /// <summary>Exact limits remain permitted, later samples update peaks, and normal completion needs observed exit.</summary>
    [Fact]
    public async Task EqualityIsAcceptedAndLaterReadingsRetainIndependentPeaks()
    {
        var samples = new Queue<ProcessMemorySnapshot>([
            new ProcessMemorySnapshot(200, 100, 60), new ProcessMemorySnapshot(250, 70, 100),
            new ProcessMemorySnapshot(225, 80, 80)
        ]);
        var watchdog = new ProcessMemoryWatchdog();
        await watchdog.ObserveAsync(() => samples.Count == 0, samples.Dequeue, 100, 200,
            FastPoll, TestContext.Current.CancellationToken);
        Assert.Equal(100, watchdog.PeakPrivateMemoryBytes);
        Assert.Equal(100, watchdog.PeakWorkingSetBytes);
        Assert.Equal(200, watchdog.MinimumAvailablePhysicalMemoryBytes);
        Assert.Null(watchdog.MinimumAvailableCommitBytes);
        Assert.Equal(new ProcessMemorySnapshot(225, 80, 80), watchdog.LastSnapshot);
    }

    /// <summary>A later pressure event ends observation and keeps the failing minimum, without allocating that amount.</summary>
    [Fact]
    public async Task LaterPressureIsObserved()
    {
        var samples = new Queue<ProcessMemorySnapshot>([
            new ProcessMemorySnapshot(250, 50, 60), new ProcessMemorySnapshot(0, 55, 65)
        ]);
        var watchdog = new ProcessMemoryWatchdog();
        await Assert.ThrowsAsync<ProcessMemoryLimitException>(() => watchdog.ObserveAsync(() => false,
            samples.Dequeue, null, 200, FastPoll, TestContext.Current.CancellationToken));
        Assert.Empty(samples);
        Assert.Equal(0, watchdog.MinimumAvailablePhysicalMemoryBytes);
    }

    /// <summary>Disabling the process ceiling preserves the system floor.</summary>
    [Fact]
    public async Task MissingProcessCeilingPermitsLargeSyntheticCounters()
    {
        var samples = 0;
        var watchdog = new ProcessMemoryWatchdog();
        await watchdog.ObserveAsync(() => samples == 1, () =>
        {
            samples++;
            return new ProcessMemorySnapshot(200, long.MaxValue, long.MaxValue);
        }, null, 200, FastPoll, TestContext.Current.CancellationToken);
        Assert.Equal(long.MaxValue, watchdog.PeakPrivateMemoryBytes);
    }

    /// <summary>A read failure on a live process propagates unchanged and is not represented as a memory-limit event.</summary>
    [Fact]
    public async Task ReadFailureIsNotAZeroSampleOrLimitViolation()
    {
        var failure = new IOException("synthetic unreadable counter");
        var watchdog = new ProcessMemoryWatchdog();
        var actual = await Assert.ThrowsAsync<IOException>(() => watchdog.ObserveAsync(() => false,
            () => throw failure, 100, 200, FastPoll, TestContext.Current.CancellationToken));
        Assert.Same(failure, actual);
        Assert.Null(watchdog.MinimumAvailablePhysicalMemoryBytes);
        Assert.Null(watchdog.LastSnapshot);
    }

    /// <summary>Default structs cannot silently manufacture known memory measurements.</summary>
    [Fact]
    public async Task UnknownDefaultSampleFails()
    {
        var watchdog = new ProcessMemoryWatchdog();
        await Assert.ThrowsAsync<IOException>(() => watchdog.ObserveAsync(() => false,
            () => default, 100, 200, FastPoll, TestContext.Current.CancellationToken));
        Assert.Null(watchdog.LastSnapshot);
    }

    /// <summary>A process that exits during the native read is a normal completed observation.</summary>
    [Fact]
    public async Task ExitDuringReadIsAcceptedWithoutInventingSample()
    {
        var exited = false;
        var watchdog = new ProcessMemoryWatchdog();
        await watchdog.ObserveAsync(() => exited, () =>
        {
            exited = true;
            throw new IOException("process exited while reading");
        }, 100, 200, FastPoll, TestContext.Current.CancellationToken);
        Assert.Null(watchdog.MinimumAvailablePhysicalMemoryBytes);
    }

    /// <summary>Cancellation interrupts the polling delay with the original supplied token.</summary>
    [Fact]
    public async Task CancellationRetainsIdentityAndStopsObservation()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var watchdog = new ProcessMemoryWatchdog();
        var operation = watchdog.ObserveAsync(() => false, () => new ProcessMemorySnapshot(500, 50, 60), 100, 200,
            ProcessMemoryWatchdog.DefaultPollInterval, cancellation.Token);
        Assert.False(operation.IsCompleted);
        await cancellation.CancelAsync();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        Assert.Equal(cancellation.Token, error.CancellationToken);
    }

    /// <summary>A pre-cancelled observer never reads memory.</summary>
    [Fact]
    public async Task PreCancellationDoesNotSample()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var watchdog = new ProcessMemoryWatchdog();
        var samples = 0;
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => watchdog.ObserveAsync(() => false,
            () =>
            {
                samples++;
                return new ProcessMemorySnapshot(500, 50, 60);
            }, 100, 200, FastPoll, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, samples);
    }

    /// <summary>A completed watchdog cannot mix another execution's memory observations into its report.</summary>
    [Fact]
    public async Task InstancesCannotObserveTwoExecutions()
    {
        var watchdog = new ProcessMemoryWatchdog();
        await watchdog.ObserveAsync(() => true, () => default, null, 200, FastPoll,
            TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidOperationException>(() => watchdog.ObserveAsync(() => true,
            () => default, null, 200, FastPoll, TestContext.Current.CancellationToken));
    }

    /// <summary>The observer itself rejects invalid or overly slow sampling policies.</summary>
    /// <param name="cap">Optional process ceiling.</param>
    /// <param name="floor">System availability floor.</param>
    /// <param name="milliseconds">Requested polling interval.</param>
    [Theory]
    [InlineData(0L, 200L, 10)]
    [InlineData(-1L, 200L, 10)]
    [InlineData(null, 0L, 10)]
    [InlineData(null, 200L, 9)]
    [InlineData(null, 200L, 5001)]
    public async Task InvalidPolicyFailsBeforeObservation(long? cap, long floor, int milliseconds)
    {
        var watchdog = new ProcessMemoryWatchdog();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => watchdog.ObserveAsync(() => true,
            () => default, cap, floor, TimeSpan.FromMilliseconds(milliseconds), TestContext.Current.CancellationToken));
    }
}
