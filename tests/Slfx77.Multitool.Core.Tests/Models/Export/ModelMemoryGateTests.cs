using Slfx77.Multitool.Core.Concurrency;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Exercises exact memory policy and retired action accounting using synthetic counters and manually advanced
///     timers.
/// </summary>
public sealed class ModelMemoryGateTests
{
    private const long GiB = 1024L * 1024 * 1024;

    /// <summary>The estimate retains its evidence and never lowers the fixed admission floor.</summary>
    [Fact]
    public void EstimateUsesCheckedSourceExpansionAndMandatoryReserve()
    {
        var small = new ModelMemoryEstimate(0, 0, "Empty synthetic source with no companions.");
        var large = new ModelMemoryEstimate(GiB, GiB / 4, "Known source length and NIF companion allowance.");
        Assert.Equal(4 * GiB, small.RequiredAvailableBytes);
        Assert.Equal(10 * GiB + GiB / 4, large.RequiredAvailableBytes);
        Assert.Equal(GiB, large.SourceBytes);
        Assert.Equal(GiB / 4, large.CompanionBytes);
        Assert.Contains("NIF", large.Evidence, StringComparison.Ordinal);
        Assert.Throws<OverflowException>(() => new ModelMemoryEstimate(long.MaxValue, 0, "Overflow."));
        Assert.Throws<OverflowException>(() => new ModelMemoryEstimate(0, long.MaxValue, "Overflow."));
    }

    /// <summary>Invalid evidence and negative counters cannot silently become permissive admission estimates.</summary>
    [Fact]
    public void InvalidEstimatesAndObservationsRejectAtConstruction()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelMemoryEstimate(-1, 0, "Negative source."));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelMemoryEstimate(0, -1, "Negative companion."));
        Assert.Throws<ArgumentException>(() => new ModelMemoryEstimate(0, 0, " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelMemoryEstimate(0, 0, new string('x', 4097)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelMemorySample(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelMemorySample(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelMemorySample(0, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelMemoryUsage(Estimate(), 0, 0, -1, TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ModelMemoryUsage(Estimate(), 0, 0, 0, TimeSpan.FromTicks(-1)));
        Assert.Throws<ArgumentNullException>(() => new ModelMemorySample((SystemMemoryCapacity)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelMemorySample(new SystemMemoryCapacity(GiB), -1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ModelMemoryUsage(Estimate(), 0, 0, 0, TimeSpan.Zero, null, -1));
    }

    /// <summary>Legacy samples retain physical-only admission even when created on a Windows host.</summary>
    [Fact]
    public void LegacySampleExplicitlyRetainsPhysicalPolicy()
    {
        var sample = new ModelMemorySample(3 * GiB, 100, 200);
        Assert.Equal("physical", sample.Capacity.PolicyId);
        Assert.False(sample.Capacity.UsesCommitHeadroom);
        Assert.Null(sample.Capacity.AvailableCommitBytes);
        Assert.Equal(3 * GiB, sample.AvailablePhysicalBytes);
        Assert.False(sample.Capacity.MeetsRequirement(Estimate().RequiredAvailableBytes));
    }

    /// <summary>Windows admission accepts exact physical and current-commit boundaries for the unchanged estimate.</summary>
    /// <param name="sourceBytes">Source bytes determining the unchanged expanded requirement.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(GiB)]
    public async Task WindowsAdmissionUsesExactCommitAndPhysicalBoundaries(long sourceBytes)
    {
        var estimate = new ModelMemoryEstimate(sourceBytes, 0, "Measured synthetic source.");
        var capacity = new SystemMemoryCapacity(GiB, 8 * GiB, 8 * GiB + estimate.RequiredAvailableBytes);
        var gate = new ModelMemoryGate(() => new ModelMemorySample(capacity, 100, 200));
        var result = await gate.RunAsync(estimate, _ => Task.FromResult("converted"), TestContext.Current.CancellationToken);
        Assert.True(result.Admitted);
        Assert.False(result.MemoryPressure);
        Assert.Null(result.Failure);
        Assert.Equal("converted", result.Result);
        Assert.Same(capacity, result.Usage.AdmissionCapacity);
        Assert.Same(capacity, result.Usage.LastCapacity);
        Assert.Equal("windows-current-commit", result.Usage.PolicyId);
        Assert.Equal(GiB, result.Usage.MinimumAvailableBytes);
        Assert.Equal(GiB, result.Usage.RequiredPhysicalBytes);
        Assert.Equal(estimate.RequiredAvailableBytes, result.Usage.RequiredCommitBytes);
        Assert.Equal(estimate.RequiredAvailableBytes, result.Usage.MinimumAvailableCommitBytes);
    }

    /// <summary>Abundant commit cannot replace the physical floor, and abundant RAM cannot replace current commit.</summary>
    /// <param name="physicalPressure">Selects the independently insufficient capacity counter.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WindowsAdmissionRefusesEitherInsufficientCapacity(bool physicalPressure)
    {
        var clock = new ModelMemoryTimeProvider();
        var capacity = new SystemMemoryCapacity(physicalPressure ? GiB - 1 : 8 * GiB, 8 * GiB,
            8 * GiB + (physicalPressure ? 8 * GiB : 4 * GiB - 1));
        var gate = new ModelMemoryGate(() => new ModelMemorySample(capacity), clock);
        var run = gate.RunAsync<string>(Estimate(), _ => throw new InvalidOperationException("Input must stay unopened."),
            TestContext.Current.CancellationToken);
        for (var index = 0; index < 12; index++)
        {
            await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
            clock.Advance(TimeSpan.FromSeconds(5));
        }

        var result = await run;
        Assert.False(result.Admitted);
        Assert.True(result.MemoryPressure);
        Assert.False(result.Canceled);
        Assert.Null(result.Failure);
        Assert.Null(result.Usage.AdmissionCapacity);
        Assert.Same(capacity, result.Usage.LastCapacity);
        Assert.Equal(TimeSpan.FromSeconds(60), result.Usage.AdmissionWait);
    }

    /// <summary>Each Windows capacity constraint independently cancels and drains a running operation.</summary>
    /// <param name="physicalPressure">Selects physical rather than commit reserve pressure.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WindowsWatchdogStopsOnEitherCapacityConstraint(bool physicalPressure)
    {
        var clock = new ModelMemoryTimeProvider();
        var admission = new SystemMemoryCapacity(4 * GiB, 8 * GiB, 16 * GiB);
        var pressure = new SystemMemoryCapacity(physicalPressure ? GiB - 1 : 4 * GiB, 8 * GiB,
            8 * GiB + (physicalPressure ? 8 * GiB : 2 * GiB - 1));
        var sample = new ModelMemorySample(admission);
        var started = Signal();
        var gate = new ModelMemoryGate(() => Volatile.Read(ref sample), clock);
        var run = gate.RunAsync<string>(Estimate(), async token =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return "unreachable";
        }, TestContext.Current.CancellationToken);
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
        Volatile.Write(ref sample, new ModelMemorySample(pressure));
        clock.Advance(TimeSpan.FromSeconds(5));
        var result = await run;
        Assert.True(result.Admitted);
        Assert.True(result.MemoryPressure);
        Assert.False(result.Canceled);
        Assert.Null(result.Result);
        Assert.Null(result.Failure);
        Assert.Same(admission, result.Usage.AdmissionCapacity);
        Assert.Same(pressure, result.Usage.LastCapacity);
        Assert.Equal(pressure.AvailablePhysicalBytes, result.Usage.MinimumAvailableBytes);
        Assert.Equal(pressure.AvailableCommitBytes, result.Usage.MinimumAvailableCommitBytes);
    }

    /// <summary>The Windows execution reserve accepts equality without reinstating the larger admission requirement.</summary>
    [Fact]
    public async Task WindowsExecutionRetainsExactReserveAndPhysicalFloor()
    {
        var clock = new ModelMemoryTimeProvider();
        var sample = new ModelMemorySample(new SystemMemoryCapacity(GiB, 8 * GiB, 12 * GiB));
        var finish = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new ModelMemoryGate(() => Volatile.Read(ref sample), clock);
        var run = gate.RunAsync(Estimate(), _ => finish.Task, TestContext.Current.CancellationToken);
        await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
        Volatile.Write(ref sample, new ModelMemorySample(new SystemMemoryCapacity(GiB, 10 * GiB, 12 * GiB)));
        clock.Advance(TimeSpan.FromSeconds(5));
        await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
        finish.TrySetResult("done");
        var result = await run;
        Assert.Equal("done", result.Result);
        Assert.False(result.MemoryPressure);
        Assert.Null(result.Failure);
        Assert.Equal(GiB, result.Usage.MinimumAvailableBytes);
        Assert.Equal(2 * GiB, result.Usage.MinimumAvailableCommitBytes);
        Assert.Equal(4 * GiB, result.Usage.AdmissionCapacity!.AvailableCommitBytes);
        Assert.Equal(2 * GiB, result.Usage.LastCapacity!.AvailableCommitBytes);
    }

    /// <summary>Caller cancellation ends a Windows commit-capacity wait without executing or recording pressure.</summary>
    [Fact]
    public async Task CallerCancellationRetiresWindowsAdmissionWait()
    {
        var clock = new ModelMemoryTimeProvider();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var capacity = new SystemMemoryCapacity(8 * GiB, 10 * GiB, 12 * GiB);
        var gate = new ModelMemoryGate(() => new ModelMemorySample(capacity), clock);
        var run = gate.RunAsync<string>(Estimate(), _ => throw new InvalidOperationException("Input must stay unopened."),
            cancellation.Token);
        await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        var result = await run;
        Assert.False(result.Admitted);
        Assert.True(result.Canceled);
        Assert.False(result.MemoryPressure);
        Assert.Null(result.Failure);
        Assert.Null(result.Usage.AdmissionCapacity);
        Assert.Same(capacity, result.Usage.LastCapacity);
    }

    /// <summary>A policy change fails either phase without replacing the last accepted tuple or aggregate observations.</summary>
    /// <param name="windowsFirst">Whether the first accepted sample uses current commit rather than physical availability.</param>
    /// <param name="admitted">Whether the change occurs after admission rather than during its wait.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PolicyChangeRejectsSampleBeforeUpdatingEvidence(bool windowsFirst, bool admitted)
    {
        var clock = new ModelMemoryTimeProvider();
        var initialCommitLimit = (admitted ? 16 : 11) * GiB;
        var initialPhysicalCapacity = (admitted ? 8 : 3) * GiB;
        var original = windowsFirst
            ? new SystemMemoryCapacity(8 * GiB, 8 * GiB, initialCommitLimit)
            : new SystemMemoryCapacity(initialPhysicalCapacity);
        var changed = windowsFirst
            ? new SystemMemoryCapacity(4 * GiB)
            : new SystemMemoryCapacity(GiB, 8 * GiB, 12 * GiB);
        var sample = new ModelMemorySample(original, 100, 200);
        var started = Signal();
        var gate = new ModelMemoryGate(() => Volatile.Read(ref sample), clock);
        var run = gate.RunAsync<string>(Estimate(), async token =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return "unreachable";
        }, TestContext.Current.CancellationToken);
        if (admitted) await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
        Volatile.Write(ref sample, new ModelMemorySample(changed, 300, 400));
        clock.Advance(TimeSpan.FromSeconds(5));

        var result = await run;
        Assert.IsType<IOException>(result.Failure);
        Assert.Equal(admitted, result.Admitted);
        Assert.Equal(admitted, started.Task.IsCompleted);
        Assert.False(result.MemoryPressure);
        Assert.False(result.Canceled);
        Assert.Null(result.Result);
        Assert.Same(original, result.Usage.LastCapacity);
        if (admitted) Assert.Same(original, result.Usage.AdmissionCapacity);
        else Assert.Null(result.Usage.AdmissionCapacity);
        Assert.Equal(original.PolicyId, result.Usage.PolicyId);
        Assert.Equal(original.AvailablePhysicalBytes, result.Usage.MinimumAvailableBytes);
        Assert.Equal(original.AvailableCommitBytes, result.Usage.MinimumAvailableCommitBytes);
        Assert.Equal(100, result.Usage.PeakPrivateBytes);
        Assert.Equal(200, result.Usage.PeakWorkingSetBytes);
    }

    /// <summary>An absent system observation cannot become zero counters or permissive admission.</summary>
    [Fact]
    public async Task UnknownCapacityFailsBeforeExecution()
    {
        var gate = new ModelMemoryGate(() => null!);
        var result = await gate.RunAsync<string>(Estimate(), _ => throw new InvalidOperationException("Input must stay unopened."),
            TestContext.Current.CancellationToken);
        Assert.False(result.Admitted);
        Assert.False(result.MemoryPressure);
        Assert.IsType<InvalidOperationException>(result.Failure);
        Assert.Null(result.Usage.LastCapacity);
        Assert.Null(result.Usage.PolicyId);
        Assert.Null(result.Usage.RequiredPhysicalBytes);
        Assert.Null(result.Usage.MinimumAvailableCommitBytes);
    }

    /// <summary>
    ///     Persistently low availability prevents the action, polls for one minute and reports pressure rather than
    ///     fabricated failure.
    /// </summary>
    [Fact]
    public async Task AdmissionTimesOutAfterTwelveFiveSecondWaits()
    {
        var clock = new ModelMemoryTimeProvider();
        var captures = 0;
        var executions = 0;
        var gate = new ModelMemoryGate(() =>
        {
            Interlocked.Increment(ref captures);
            return new ModelMemorySample(3 * GiB);
        }, clock);
        var run = gate.RunAsync(Estimate(), _ =>
        {
            executions++;
            return Task.FromResult("unexpected");
        }, TestContext.Current.CancellationToken);
        for (var index = 0; index < 12; index++)
        {
            await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
            clock.Advance(TimeSpan.FromSeconds(5));
        }

        var result = await run;
        Assert.False(result.Admitted);
        Assert.False(result.Canceled);
        Assert.True(result.MemoryPressure);
        Assert.Null(result.Failure);
        Assert.Null(result.Result);
        Assert.Equal(0, executions);
        Assert.Equal(13, captures);
        Assert.Equal(TimeSpan.FromSeconds(60), result.Usage.AdmissionWait);
        Assert.Equal(3 * GiB, result.Usage.MinimumAvailableBytes);
    }

    /// <summary>Recovered availability admits exactly one action without losing low-water evidence from the wait.</summary>
    [Fact]
    public async Task AdmissionRecoversAtTheNextPoll()
    {
        var clock = new ModelMemoryTimeProvider();
        var available = 3 * GiB;
        var gate = new ModelMemoryGate(() => new ModelMemorySample(Interlocked.Read(ref available)), clock);
        var run = gate.RunAsync(Estimate(), _ => Task.FromResult("converted"), TestContext.Current.CancellationToken);
        await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
        Interlocked.Exchange(ref available, 4 * GiB);
        clock.Advance(TimeSpan.FromSeconds(5));
        var result = await run;
        Assert.True(result.Admitted);
        Assert.Equal("converted", result.Result);
        Assert.Null(result.Failure);
        Assert.False(result.MemoryPressure);
        Assert.Equal(TimeSpan.FromSeconds(5), result.Usage.AdmissionWait);
        Assert.Equal(3 * GiB, result.Usage.MinimumAvailableBytes);
        Assert.Null(result.Usage.PeakPrivateBytes);
        Assert.Null(result.Usage.PeakWorkingSetBytes);
    }

    /// <summary>A pre-canceled caller neither samples memory nor invokes application work.</summary>
    [Fact]
    public async Task PreCanceledRunDoesNotObserveOrExecute()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        var gate = new ModelMemoryGate(() => throw new InvalidOperationException("Observer must not run."));
        var result = await gate.RunAsync<string>(Estimate(),
            _ => throw new InvalidOperationException("Action must not run."), cancellation.Token);
        Assert.True(result.Canceled);
        Assert.False(result.Admitted);
        Assert.Null(result.Failure);
        Assert.Null(result.Usage.MinimumAvailableBytes);
    }

    /// <summary>A missing mandatory physical counter prevents admission and preserves its actual diagnostic.</summary>
    [Fact]
    public async Task AdmissionObservationFailurePreventsTheAction()
    {
        var failure = new IOException("Operating-system observation unavailable.");
        var gate = new ModelMemoryGate(() => throw failure);
        var result = await gate.RunAsync<string>(Estimate(),
            _ => throw new InvalidOperationException("Action must not run."),
            TestContext.Current.CancellationToken);
        Assert.Same(failure, result.Failure);
        Assert.False(result.Admitted);
        Assert.False(result.MemoryPressure);
        Assert.Null(result.Usage.MinimumAvailableBytes);
    }

    /// <summary>
    ///     A running item crossing the 2 GiB reserve receives cancellation and reports pressure for the batch stop
    ///     decision.
    /// </summary>
    [Fact]
    public async Task WatchdogCancelsRunningWorkBelowReserve()
    {
        var clock = new ModelMemoryTimeProvider();
        var available = 8 * GiB;
        var started = Signal();
        var gate = new ModelMemoryGate(() => new ModelMemorySample(Interlocked.Read(ref available)), clock);
        var run = gate.RunAsync<string>(Estimate(), async token =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return "unreachable";
        }, TestContext.Current.CancellationToken);
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
        Interlocked.Exchange(ref available, GiB);
        clock.Advance(TimeSpan.FromSeconds(5));
        var result = await run;
        Assert.True(result.Admitted);
        Assert.True(result.MemoryPressure);
        Assert.False(result.Canceled);
        Assert.Null(result.Result);
        Assert.Null(result.Failure);
        Assert.Equal(GiB, result.Usage.MinimumAvailableBytes);
    }

    /// <summary>
    ///     Loss of the physical-memory observer cancels an active action and retains that failure independently of
    ///     pressure.
    /// </summary>
    [Fact]
    public async Task MonitorObservationFailureCancelsTheAction()
    {
        var clock = new ModelMemoryTimeProvider();
        var fail = 0;
        var failure = new IOException("Counter disappeared.");
        var started = Signal();
        var gate = new ModelMemoryGate(
            () => Volatile.Read(ref fail) == 0 ? new ModelMemorySample(8 * GiB) : throw failure, clock);
        var run = gate.RunAsync<string>(Estimate(), async token =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return "unreachable";
        }, TestContext.Current.CancellationToken);
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
        Volatile.Write(ref fail, 1);
        clock.Advance(TimeSpan.FromSeconds(5));
        var result = await run;
        Assert.Same(failure, result.Failure);
        Assert.True(result.Admitted);
        Assert.False(result.MemoryPressure);
        Assert.False(result.Canceled);
    }

    /// <summary>
    ///     Sampled peaks retain unavailable counters as unknown and do not impose the admission threshold during active
    ///     work.
    /// </summary>
    [Fact]
    public async Task UsageCollectsIndependentProcessPeaksAndPhysicalMinimum()
    {
        var clock = new ModelMemoryTimeProvider();
        var sample = new ModelMemorySample(8 * GiB, 100, 200);
        var finish = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new ModelMemoryGate(() => Volatile.Read(ref sample), clock);
        var run = gate.RunAsync(Estimate(), _ => finish.Task, TestContext.Current.CancellationToken);
        await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
        Volatile.Write(ref sample, new ModelMemorySample(3 * GiB, 300, 150));
        clock.Advance(TimeSpan.FromSeconds(5));
        await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
        finish.TrySetResult("done");
        var result = await run;
        Assert.Equal("done", result.Result);
        Assert.False(result.MemoryPressure);
        Assert.Equal(300, result.Usage.PeakPrivateBytes);
        Assert.Equal(200, result.Usage.PeakWorkingSetBytes);
        Assert.Equal(3 * GiB, result.Usage.MinimumAvailableBytes);
    }

    /// <summary>Synchronous caller cancellation is visible to the active reader before the caller's Cancel method returns.</summary>
    [Fact]
    public async Task CallerCancellationImmediatelyMarksTheActiveItemToken()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var gate = new ModelMemoryGate(() => new ModelMemorySample(8 * GiB));
        var result = await gate.RunAsync<string>(Estimate(), token =>
        {
            cancellation.Cancel();
            Assert.True(token.IsCancellationRequested);
            token.ThrowIfCancellationRequested();
            return Task.FromResult("The canceled reader must not continue.");
        }, cancellation.Token);

        Assert.True(result.Admitted);
        Assert.True(result.Canceled);
        Assert.False(result.MemoryPressure);
        Assert.Null(result.Result);
        Assert.Null(result.Failure);
    }

    /// <summary>The gate keeps a committed return value and waits for in-flight token callbacks before ending a canceled run.</summary>
    [Fact]
    public async Task CancellationDrainsCallbacksAndPreservesReturnedPublication()
    {
        var clock = new ModelMemoryTimeProvider();
        var callbackEntered = Signal();
        using var callbackReleased = new ManualResetEventSlim();
        var actionRegistered = Signal();
        var finishAction = Signal();
        var actionReturned = Signal();
        var testCancellation = TestContext.Current.CancellationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var gate = new ModelMemoryGate(() => new ModelMemorySample(8 * GiB), clock);
        var run = gate.RunAsync(Estimate(), async token =>
        {
            using var registration = token.Register(() =>
            {
                callbackEntered.TrySetResult();
                callbackReleased.Wait(testCancellation);
            });
            actionRegistered.TrySetResult();
            await finishAction.Task.WaitAsync(testCancellation);
            actionReturned.TrySetResult();
            return "committed";
        }, cancellation.Token);
        try
        {
            await actionRegistered.Task.WaitAsync(TestContext.Current.CancellationToken);
            await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
            await cancellation.CancelAsync();
            await callbackEntered.Task.WaitAsync(TestContext.Current.CancellationToken);
            finishAction.TrySetResult();
            await actionReturned.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(run.IsCompleted);
        }
        finally
        {
            finishAction.TrySetResult();
            callbackReleased.Set();
        }

        var result = await run;
        Assert.Equal("committed", result.Result);
        Assert.True(result.Canceled);
        Assert.True(result.Admitted);
        Assert.False(result.MemoryPressure);
        Assert.Null(result.Failure);
    }

    /// <summary>A reserve drop between admission and the immediate execution sample cancels before the action opens its input.</summary>
    [Fact]
    public async Task ImmediateReserveDropPreventsAdmittedAction()
    {
        var captures = 0;
        var gate = new ModelMemoryGate(() =>
            new ModelMemorySample(Interlocked.Increment(ref captures) == 1 ? 8 * GiB : GiB));
        var result = await gate.RunAsync<string>(Estimate(),
            _ => throw new InvalidOperationException("Input must remain unopened."),
            TestContext.Current.CancellationToken);
        Assert.True(result.Admitted);
        Assert.True(result.MemoryPressure);
        Assert.Null(result.Result);
        Assert.Null(result.Failure);
        Assert.Equal(2, captures);
    }

    /// <summary>
    ///     A writer that finishes its commit while pressure cancellation arrives keeps its successful returned
    ///     publication.
    /// </summary>
    [Fact]
    public async Task PressurePreservesReturnedPublication()
    {
        var clock = new ModelMemoryTimeProvider();
        var available = 8 * GiB;
        var started = Signal();
        var gate = new ModelMemoryGate(() => new ModelMemorySample(Interlocked.Read(ref available)), clock);
        var run = gate.RunAsync(Estimate(), async token =>
        {
            started.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }

            return "committed";
        }, TestContext.Current.CancellationToken);
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
        Interlocked.Exchange(ref available, GiB);
        clock.Advance(TimeSpan.FromSeconds(5));
        var result = await run;
        Assert.Equal("committed", result.Result);
        Assert.True(result.MemoryPressure);
        Assert.Null(result.Failure);
    }

    /// <summary>
    ///     Exceptions from owned token callbacks are observed after those callbacks drain, alongside a returned action
    ///     result.
    /// </summary>
    [Fact]
    public async Task CancellationCallbackFailureIsRetained()
    {
        var clock = new ModelMemoryTimeProvider();
        var registered = Signal();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var gate = new ModelMemoryGate(() => new ModelMemorySample(8 * GiB), clock);
        var run = gate.RunAsync(Estimate(), async token =>
        {
            var wait = Task.Delay(Timeout.InfiniteTimeSpan, token);
            using var registration = token.Register(() => throw new IOException("Callback failure."));
            registered.TrySetResult();
            try
            {
                await wait;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }

            return "committed";
        }, cancellation.Token);
        await registered.Task.WaitAsync(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        var result = await run;
        Assert.Equal("committed", result.Result);
        Assert.True(result.Canceled);
        Assert.Contains(Assert.IsType<AggregateException>(result.Failure).InnerExceptions,
            error => error is IOException { Message: "Callback failure." });
    }

    /// <summary>Independent attempts do not inherit earlier pressure or failure observations.</summary>
    [Fact]
    public async Task LaterRunDoesNotInheritPriorObservationFailure()
    {
        var failed = true;
        var gate = new ModelMemoryGate(() =>
            failed ? throw new IOException("Transient observation failure.") : new ModelMemorySample(8 * GiB));
        var first = await gate.RunAsync(Estimate(), _ => Task.FromResult(1), TestContext.Current.CancellationToken);
        failed = false;
        var second = await gate.RunAsync(Estimate(), _ => Task.FromResult(2), TestContext.Current.CancellationToken);
        Assert.IsType<IOException>(first.Failure);
        Assert.Equal(2, second.Result);
        Assert.Null(second.Failure);
        Assert.True(second.Admitted);
        Assert.False(second.MemoryPressure);
    }

    /// <summary>Supplies a small, documented synthetic estimate with the fixed 4 GiB admission floor.</summary>
    private static ModelMemoryEstimate Estimate()
    {
        return new ModelMemoryEstimate(16, 0, "Synthetic source; no companion allocations.");
    }

    /// <summary>Creates a continuation-safe lifecycle marker for asynchronous ownership assertions.</summary>
    private static TaskCompletionSource Signal()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
