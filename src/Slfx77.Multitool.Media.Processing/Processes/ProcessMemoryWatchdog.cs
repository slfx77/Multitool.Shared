using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Observes one process immediately and periodically, retaining peaks and failing on memory pressure.</summary>
/// <remarks>
///     This observer does not terminate processes. Its owner must observe its task and end the owned process
///     or job on failure. One instance observes at most one execution. Read failures remain failures rather than zero
///     samples.
/// </remarks>
public sealed class ProcessMemoryWatchdog
{
    /// <summary>The normal interval prescribed for memory observations.</summary>
    public static readonly TimeSpan DefaultPollInterval = TimeSpan.FromSeconds(5);

    private readonly object _sync = new();
    private ProcessMemorySnapshot? _lastSnapshot;
    private long? _minimumAvailable;
    private long? _minimumAvailableCommit;
    private long? _peakPrivate;
    private long _peakResident;
    private string? _policyId;
    private int _started;

    /// <summary>Creates an observer whose first valid capacity sample establishes its platform policy.</summary>
    public ProcessMemoryWatchdog() : this(null)
    {
    }

    /// <summary>Creates an observer that must retain the exact policy used by process admission.</summary>
    /// <param name="policyId">The admitted policy identifier, or null to adopt the first valid observation.</param>
    internal ProcessMemoryWatchdog(string? policyId)
    {
        _policyId = policyId;
    }

    /// <summary>Gets the largest observed private byte count, or null before a reading or when the OS has no counter.</summary>
    public long? PeakPrivateMemoryBytes
    {
        get
        {
            lock (_sync)
            {
                return _peakPrivate;
            }
        }
    }

    /// <summary>Gets the largest observed resident byte count, or zero before a valid observation.</summary>
    public long PeakWorkingSetBytes
    {
        get
        {
            lock (_sync)
            {
                return _peakResident;
            }
        }
    }

    /// <summary>Gets the least available physical bytes observed, or null before a valid observation.</summary>
    public long? MinimumAvailablePhysicalMemoryBytes
    {
        get
        {
            lock (_sync)
            {
                return _minimumAvailable;
            }
        }
    }

    /// <summary>Gets the least current system commit headroom observed, or null without a Windows capacity sample.</summary>
    public long? MinimumAvailableCommitBytes
    {
        get
        {
            lock (_sync)
            {
                return _minimumAvailableCommit;
            }
        }
    }

    /// <summary>Gets the latest valid observation, including an observation that triggered a limit failure.</summary>
    public ProcessMemorySnapshot? LastSnapshot
    {
        get
        {
            lock (_sync)
            {
                return _lastSnapshot;
            }
        }
    }

    /// <summary>Observes memory until the exact process exits, caller cancellation, a threshold breach, or a read failure.</summary>
    /// <param name="process">The exact launched process; its lifetime remains the caller's responsibility.</param>
    /// <param name="maximumMemoryBytes">Optional positive ceiling for either private or resident process bytes.</param>
    /// <param name="minimumAvailablePhysicalMemoryBytes">
    ///     Positive execution reserve: current commit headroom on Windows, physical availability otherwise.
    ///     Equality is permitted; the name remains for source compatibility.
    /// </param>
    /// <param name="pollInterval">Observation interval from 10 milliseconds through five seconds.</param>
    /// <param name="cancellationToken">Stops the observer and retains cancellation identity.</param>
    /// <returns>A task that completes normally only after the exact process has exited.</returns>
    /// <exception cref="ProcessMemoryLimitException">A measured memory threshold was violated.</exception>
    public Task ObserveAsync(Process process, long? maximumMemoryBytes, long minimumAvailablePhysicalMemoryBytes,
        TimeSpan pollInterval, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(process);
        return ObserveAsync(() => process.HasExited, () => ProcessMemorySnapshot.Capture(process), maximumMemoryBytes,
            minimumAvailablePhysicalMemoryBytes, pollInterval, cancellationToken);
    }

    /// <summary>Runs the observer with replaceable readings so threshold behavior is testable without memory pressure.</summary>
    /// <param name="hasExited">Observes exact parent liveness.</param>
    /// <param name="capture">Reads one validated memory observation.</param>
    /// <param name="maximumMemoryBytes">Optional process memory ceiling.</param>
    /// <param name="minimumAvailablePhysicalMemoryBytes">
    ///     Available-capacity reserve under the sample's explicit platform
    ///     policy.
    /// </param>
    /// <param name="pollInterval">Bounded interval between readings.</param>
    /// <param name="cancellationToken">Stops observation.</param>
    /// <returns>The single observer execution task.</returns>
    internal async Task ObserveAsync(Func<bool> hasExited, Func<ProcessMemorySnapshot> capture,
        long? maximumMemoryBytes, long minimumAvailablePhysicalMemoryBytes, TimeSpan pollInterval,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hasExited);
        ArgumentNullException.ThrowIfNull(capture);
        if (maximumMemoryBytes is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumMemoryBytes));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumAvailablePhysicalMemoryBytes);
        if (pollInterval < TimeSpan.FromMilliseconds(10) || pollInterval > DefaultPollInterval)
        {
            throw new ArgumentOutOfRangeException(nameof(pollInterval),
                "Memory polling must be between 10 milliseconds and five seconds.");
        }

        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            throw new InvalidOperationException("A process memory watchdog can observe only one execution.");
        }

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (hasExited())
            {
                return;
            }

            ProcessMemorySnapshot snapshot;
            try
            {
                snapshot = capture();
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception or IOException)
            {
                // Exit between the liveness check and OS query is normal; a failure on a still-live process is not.
                cancellationToken.ThrowIfCancellationRequested();
                if (hasExited())
                {
                    return;
                }

                throw;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (snapshot.Capacity is null || snapshot.PrivateMemoryBytes is <= 0 || snapshot.WorkingSetBytes <= 0 ||
                snapshot.AvailablePhysicalMemoryBytes < 0)
            {
                throw new IOException("The process memory watchdog received an unknown memory observation.");
            }

            lock (_sync)
            {
                if (_policyId is { } policy && !StringComparer.Ordinal.Equals(policy, snapshot.Capacity.PolicyId))
                {
                    throw new IOException(
                        "The process memory watchdog received a different system-capacity policy during one execution.");
                }

                _policyId = snapshot.Capacity.PolicyId;
                _lastSnapshot = snapshot;
                if (snapshot.PrivateMemoryBytes is { } privateBytes)
                {
                    _peakPrivate = Math.Max(_peakPrivate ?? 0, privateBytes);
                }

                _peakResident = Math.Max(_peakResident, snapshot.WorkingSetBytes);
                _minimumAvailable = Math.Min(_minimumAvailable ?? long.MaxValue, snapshot.AvailablePhysicalMemoryBytes);
                if (snapshot.Capacity.AvailableCommitBytes is { } commitBytes)
                {
                    _minimumAvailableCommit = Math.Min(_minimumAvailableCommit ?? long.MaxValue, commitBytes);
                }
            }

            if (!snapshot.Capacity.MeetsRequirement(minimumAvailablePhysicalMemoryBytes))
            {
                throw new ProcessMemoryLimitException("Process memory watchdog: available physical memory " +
                                                      $"{snapshot.AvailablePhysicalMemoryBytes} bytes; required physical memory " +
                                                      $"{snapshot.Capacity.GetRequiredPhysicalBytes(minimumAvailablePhysicalMemoryBytes)} bytes; " +
                                                      $"current commit headroom {snapshot.Capacity.AvailableCommitBytes?.ToString(CultureInfo.InvariantCulture) ?? "not applicable"}; " +
                                                      $"required capacity {minimumAvailablePhysicalMemoryBytes} bytes under {snapshot.Capacity.PolicyId}.",
                    snapshot);
            }

            if (maximumMemoryBytes is { } maximum &&
                (snapshot.PrivateMemoryBytes > maximum || snapshot.WorkingSetBytes > maximum))
            {
                throw new ProcessMemoryLimitException("Process memory watchdog: process private memory " +
                                                      $"{snapshot.PrivateMemoryBytes?.ToString(CultureInfo.InvariantCulture) ?? "unavailable"} bytes or resident memory " +
                                                      $"{snapshot.WorkingSetBytes} bytes exceeds the {maximum} byte limit.",
                    snapshot);
            }

            await Task.Delay(pollInterval, cancellationToken).ConfigureAwait(false);
        }
    }
}
