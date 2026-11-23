using System.Diagnostics;
using System.Globalization;
using Slfx77.Multitool.Core.Concurrency;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Owns optional execution observation and either owns or borrows the runner's Windows process job.</summary>
internal sealed class MediaProcessExecution : IAsyncDisposable
{
    private readonly SystemMemoryCapacity _admissionCapacity;
    private readonly CancellationTokenSource _deadline;
    private readonly CancellationTokenSource _execution;
    private readonly TaskCompletionSource _failure = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly MediaProcessExecutionLimits _limits;
    private readonly CancellationTokenSource _monitorCancellation;
    private readonly ProcessMemoryWatchdog _watchdog;
    private WindowsJobObject? _job;
    private Task? _monitor;
    private bool _ownsJob;

    /// <summary>Checks the OS capacity policy before starting the operation deadline.</summary>
    /// <param name="limits">Validated immutable execution policy.</param>
    /// <param name="diagnosticName">Stable operation label used in failure text.</param>
    /// <param name="cancellationToken">Caller cancellation linked to execution and monitoring.</param>
    /// <exception cref="ProcessMemoryLimitException">Available memory is below the fixed admission requirement.</exception>
    public MediaProcessExecution(MediaProcessExecutionLimits limits, string diagnosticName,
        CancellationToken cancellationToken) : this(limits, diagnosticName, SystemAvailableMemory.CaptureCapacity,
        cancellationToken)
    {
    }

    /// <summary>Checks replaceable system capacity without starting a process or substituting unknown counters.</summary>
    /// <param name="limits">The unchanged capacity requirement, process ceiling, reserve and deadlines.</param>
    /// <param name="diagnosticName">Stable operation label retained in admission failures.</param>
    /// <param name="capture">A validated platform observation; failures propagate before timers or process ownership exist.</param>
    /// <param name="cancellationToken">Cancels before observation and before admitting execution.</param>
    internal MediaProcessExecution(MediaProcessExecutionLimits limits, string diagnosticName,
        Func<SystemMemoryCapacity> capture, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentNullException.ThrowIfNull(capture);
        cancellationToken.ThrowIfCancellationRequested();
        var capacity = capture() ??
                       throw new IOException("The process admission observer returned no system-capacity observation.");
        cancellationToken.ThrowIfCancellationRequested();
        if (!capacity.MeetsRequirement(limits.RequiredAvailableCapacityBytes))
        {
            throw new ProcessMemoryLimitException(
                $"{diagnosticName} process was not started: available physical memory " +
                $"{capacity.AvailablePhysicalBytes} bytes; required physical memory " +
                $"{capacity.GetRequiredPhysicalBytes(limits.RequiredAvailableCapacityBytes)} bytes; " +
                $"current commit headroom {capacity.AvailableCommitBytes?.ToString(CultureInfo.InvariantCulture) ?? "not applicable"}; " +
                $"required capacity {limits.RequiredAvailableCapacityBytes} bytes under {capacity.PolicyId}.");
        }

        _limits = limits;
        _admissionCapacity = capacity;
        _watchdog = new ProcessMemoryWatchdog(capacity.PolicyId);
        _deadline = new CancellationTokenSource(limits.Deadline);
        _execution = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _deadline.Token);
        _monitorCancellation = CancellationTokenSource.CreateLinkedTokenSource(_execution.Token);
    }

    /// <summary>Cancellation from the caller or whole-run deadline, distinct from a pipe-completion timeout.</summary>
    public CancellationToken Token => _execution.Token;

    /// <summary>Whether the whole-run deadline expired.</summary>
    public bool DeadlineExpired => _deadline.IsCancellationRequested;

    /// <summary>A signal that faults only when observation fails; successful parent exit leaves it pending.</summary>
    public Task Failure => _failure.Task;

    /// <summary>Retires any remaining job and observation ownership, then releases cancellation registrations.</summary>
    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _monitorCancellation.Dispose();
        _execution.Dispose();
        _deadline.Dispose();
    }

    /// <summary>Immediately assigns the launched Windows process and starts independent memory observation.</summary>
    /// <param name="process">The exact process just started by the runner.</param>
    public void Attach(Process process)
    {
        if (OperatingSystem.IsWindows())
        {
            _job = WindowsJobObject.Assign(process, _limits.MaximumMemoryBytes);
        }

        _ownsJob = true;
        _monitor = ObserveAsync(process);
    }

    /// <summary>Observes the exact process while borrowing its already-assigned job from the streaming lifecycle owner.</summary>
    /// <param name="process">The exact process started and retired by the streaming owner.</param>
    /// <param name="borrowedJob">The same assigned Windows job, or null when no job was assigned.</param>
    /// <remarks>Observation never assigns another job, closes this handle or claims descendant retirement.</remarks>
    internal void Attach(Process process, WindowsJobObject? borrowedJob)
    {
        ArgumentNullException.ThrowIfNull(process);
        _job = borrowedJob;
        _ownsJob = false;
        _monitor = ObserveAsync(process);
    }

    /// <summary>Stops sampling after successful pipe completion and returns actual observations.</summary>
    /// <returns>Nullable parent observations and the Windows job peak when available.</returns>
    public async Task<MediaProcessMemoryUsage> CompleteObservationsAsync()
    {
        await _monitorCancellation.CancelAsync().ConfigureAwait(false);
        if (_monitor is not null)
        {
            await _monitor.ConfigureAwait(false);
        }

        if (_failure.Task.IsCompleted)
        {
            await _failure.Task.ConfigureAwait(false);
        }

        var sampled = _watchdog.LastSnapshot.HasValue;
        return new MediaProcessMemoryUsage(sampled ? _watchdog.PeakPrivateMemoryBytes : null,
            sampled ? _watchdog.PeakWorkingSetBytes : null, _watchdog.MinimumAvailablePhysicalMemoryBytes,
            OperatingSystem.IsWindows() ? _job?.GetPeakMemoryBytes() : null)
        {
            AdmissionCapacity = _admissionCapacity,
            LastCapacity = _watchdog.LastSnapshot?.Capacity ?? _admissionCapacity,
            MinimumAvailableCommitBytes = _admissionCapacity.AvailableCommitBytes is { } admittedCommit
                ? Math.Min(admittedCommit, _watchdog.MinimumAvailableCommitBytes ?? admittedCommit)
                : null,
            RequiredAvailableCapacityBytes = _limits.RequiredAvailableCapacityBytes
        };
    }

    /// <summary>Closes only a legacy owned job, then joins observation while leaving a borrowed job to its lifecycle owner.</summary>
    public async Task StopAsync()
    {
        if (_ownsJob && OperatingSystem.IsWindows())
        {
            _job?.Dispose();
        }

        await _monitorCancellation.CancelAsync().ConfigureAwait(false);
        if (_monitor is not null)
        {
            await _monitor.ConfigureAwait(false);
        }

        _ = _failure.Task.Exception;
    }

    /// <summary>Routes observation failures to a separate task so quiet output and held pipes cannot mask them.</summary>
    /// <param name="process">The exact process whose lifetime is owned by the runner.</param>
    private async Task ObserveAsync(Process process)
    {
        try
        {
            await _watchdog.ObserveAsync(process, _limits.MaximumMemoryBytes,
                _limits.MinimumAvailableCapacityBytes, _limits.MemoryPollInterval,
                _monitorCancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_monitorCancellation.IsCancellationRequested)
        {
            // Caller cancellation, deadlines and normal cleanup are observed separately by the runner.
        }
        catch (Exception error)
        {
            _failure.TrySetException(error);
        }
    }
}
