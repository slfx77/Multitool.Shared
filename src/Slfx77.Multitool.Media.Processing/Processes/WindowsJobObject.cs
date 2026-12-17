using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Owns a Windows job containing one launched process and its subsequently created descendants.</summary>
/// <remarks>
///     Assign immediately after <see cref="Process.Start()" />. Processes created before assignment are not
///     retroactively captured. Closing this owner ends the job even when the original process has already exited.
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class WindowsJobObject : IDisposable
{
    private readonly SafeJobObjectHandle _handle;
    private readonly object _sync = new();
    private bool _drained;

    /// <summary>Takes ownership only after limits and assignment both succeeded.</summary>
    /// <param name="handle">The assigned job's sole owned handle.</param>
    private WindowsJobObject(SafeJobObjectHandle handle)
    {
        _handle = handle;
    }

    /// <summary>Closes the sole job handle, ending remaining associated processes without checking parent liveness.</summary>
    public void Dispose()
    {
        lock (_sync)
        {
            _handle.Dispose();
        }
    }

    /// <summary>Configures and assigns a noninherited job, failing closed if setup or assignment fails.</summary>
    /// <param name="process">The exact newly started, caller-owned process.</param>
    /// <param name="maximumMemoryBytes">Optional positive committed-memory cap for both each process and the entire job.</param>
    /// <returns>The job owner, which must be disposed on every completion path.</returns>
    /// <exception cref="Win32Exception">Windows rejected job creation, configuration or assignment.</exception>
    /// <exception cref="PlatformNotSupportedException">The current platform is not Windows.</exception>
    public static WindowsJobObject Assign(Process process, long? maximumMemoryBytes)
    {
        return AssignCore(process, maximumMemoryBytes, false)!;
    }

    /// <summary>Assigns a live streaming process, or returns no job when the root has already exited.</summary>
    /// <param name="process">The exact newly started, caller-owned process.</param>
    /// <param name="maximumMemoryBytes">Optional positive per-process and aggregate commitment ceiling.</param>
    /// <returns>The assigned owner, or null for a root confirmed exited before fail-closed cleanup.</returns>
    /// <exception cref="Win32Exception">Job configuration or assignment of a still-live root fails.</exception>
    /// <remarks>Children created before successful assignment remain outside this job's ownership.</remarks>
    internal static WindowsJobObject? AssignIfRunning(Process process, long? maximumMemoryBytes)
    {
        return AssignCore(process, maximumMemoryBytes, true);
    }

    /// <summary>Creates and assigns a job while distinguishing natural root exit from failed setup cleanup.</summary>
    /// <param name="process">The borrowed started process whose liveness is checked before any failure cleanup.</param>
    /// <param name="maximumMemoryBytes">Optional validated commitment ceiling.</param>
    /// <param name="allowExitedRoot">Whether an already-exited streaming root may proceed without an assigned job.</param>
    /// <returns>The assigned owner, or null only when the permitted root is confirmed exited.</returns>
    /// <exception cref="Win32Exception">Job creation, configuration or live-root assignment fails.</exception>
    /// <exception cref="PlatformNotSupportedException">The current platform is not Windows.</exception>
    private static WindowsJobObject? AssignCore(Process process, long? maximumMemoryBytes, bool allowExitedRoot)
    {
        ArgumentNullException.ThrowIfNull(process);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Windows job objects require Windows.");
        }

        var limits = CreateLimits(maximumMemoryBytes);
        if (allowExitedRoot && process.HasExited)
        {
            return null;
        }

        SafeJobObjectHandle? handle = null;
        try
        {
            handle = WindowsJobNativeMethods.CreateJobObject(0, 0);
            if (handle.IsInvalid)
            {
                throw NativeFailure("create the owned process job");
            }

            if (!WindowsJobNativeMethods.SetInformationJobObject(handle,
                    WindowsJobNativeMethods.ExtendedLimitInformation, in limits,
                    (uint)Marshal.SizeOf<JobExtendedLimitInformation>()))
            {
                throw NativeFailure("configure the owned process job");
            }

            if (!WindowsJobNativeMethods.AssignProcessToJobObject(handle, process.SafeHandle))
            {
                var failure = NativeFailure("assign the owned process to its job");
                if (allowExitedRoot && process.HasExited)
                {
                    handle.Dispose();
                    return null;
                }

                throw failure;
            }

            return new WindowsJobObject(handle);
        }
        catch
        {
            handle?.Dispose();
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(true);
                }
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception or NotSupportedException)
            {
                // The caller's cleanup still owns the exact process and must retry termination as appropriate.
                // Never return a usable unsandboxed process after failed job setup.
            }

            throw;
        }
    }

    /// <summary>Returns peak aggregate committed job bytes, or null after this owner closes.</summary>
    /// <returns>The Windows job peak, including descendants.</returns>
    /// <exception cref="Win32Exception">Windows cannot query a still-owned job.</exception>
    public long? GetPeakMemoryBytes()
    {
        lock (_sync)
        {
            if (_handle.IsClosed)
            {
                return null;
            }

            if (!WindowsJobNativeMethods.QueryInformationJobObject(_handle,
                    WindowsJobNativeMethods.ExtendedLimitInformation, out var information,
                    (uint)Marshal.SizeOf<JobExtendedLimitInformation>(), 0))
            {
                throw NativeFailure("read owned process job memory");
            }

            return checked((long)information.PeakJobMemoryUsed);
        }
    }

    /// <summary>Ends all associated processes and closes the job; repeated termination or disposal is harmless.</summary>
    /// <exception cref="Win32Exception">Explicit termination failed; the job is still closed to trigger kill-on-close.</exception>
    public void Terminate()
    {
        lock (_sync)
        {
            if (_handle.IsClosed)
            {
                return;
            }

            try
            {
                if (!WindowsJobNativeMethods.TerminateJobObject(_handle, 1))
                {
                    throw NativeFailure("terminate the owned process job");
                }
            }
            finally
            {
                _handle.Dispose();
            }
        }
    }

    /// <summary>Terminates assigned processes and retains the job until Windows reports none active.</summary>
    /// <param name="timeout">The positive maximum time spent awaiting assigned-process retirement.</param>
    /// <param name="cancellationToken">Cancels this attempt without closing the retained job.</param>
    /// <returns>Completion after zero-active-process accounting and handle closure; successful retries are harmless.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The timeout is not positive.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; termination may already have been requested.</exception>
    /// <exception cref="TimeoutException">Assigned processes remain active after the bounded wait.</exception>
    /// <exception cref="Win32Exception">Windows rejects termination or accounting; the handle remains retained.</exception>
    /// <exception cref="ObjectDisposedException">Legacy disposal closed the job without confirming retirement.</exception>
    /// <remarks>
    ///     Failure leaves this owner retryable. Do not concurrently close it through legacy Dispose or Terminate.
    ///     Only processes assigned to this job are covered; preassignment children are not retroactively captured.
    /// </remarks>
    public async ValueTask TerminateAndDrainAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        lock (_sync)
        {
            if (_drained)
            {
                return;
            }

            ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
            if (TryCompleteRetirement())
            {
                return;
            }

            if (!WindowsJobNativeMethods.TerminateJobObject(_handle, 1))
            {
                throw NativeFailure("terminate the retained process job");
            }
        }

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lock (_sync)
            {
                if (_drained)
                {
                    return;
                }

                ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
                if (TryCompleteRetirement())
                {
                    return;
                }
            }

            var remaining = timeout - Stopwatch.GetElapsedTime(started);
            if (remaining <= TimeSpan.Zero)
            {
                throw new TimeoutException("Assigned process job retirement did not finish within the bounded wait.");
            }

            await Task.Delay(remaining < TimeSpan.FromMilliseconds(25) ? remaining : TimeSpan.FromMilliseconds(25),
                cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Closes a job only after native accounting proves every assigned process has retired.</summary>
    /// <returns>Whether zero active processes were observed and the job was closed.</returns>
    /// <exception cref="Win32Exception">Native accounting fails; the job handle remains open.</exception>
    /// <remarks>The caller holds the ownership lock. Closing an unconfirmed handle is never treated as zero accounting.</remarks>
    private bool TryCompleteRetirement()
    {
        if (!WindowsJobNativeMethods.QueryBasicAccountingInformation(_handle,
                WindowsJobNativeMethods.BasicAccountingInformation, out var information,
                (uint)Marshal.SizeOf<JobBasicAccountingInformation>(), 0))
        {
            throw NativeFailure("read retained process job accounting");
        }

        if (information.ActiveProcesses != 0)
        {
            return false;
        }

        _handle.Dispose();
        _drained = true;
        return true;
    }

    /// <summary>Creates native limits without permitting breakaway or handle inheritance.</summary>
    /// <param name="maximumMemoryBytes">Optional per-process and aggregate commitment ceiling.</param>
    /// <returns>Validated native job limits.</returns>
    internal static JobExtendedLimitInformation CreateLimits(long? maximumMemoryBytes)
    {
        if (maximumMemoryBytes is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumMemoryBytes));
        }

        var information = new JobExtendedLimitInformation
        {
            BasicLimitInformation = new JobBasicLimitInformation
            {
                LimitFlags = WindowsJobNativeMethods.KillOnJobClose | WindowsJobNativeMethods.DieOnUnhandledException
            }
        };
        if (maximumMemoryBytes is { } maximum)
        {
            if ((ulong)maximum > nuint.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumMemoryBytes));
            }

            information.BasicLimitInformation.LimitFlags |=
                WindowsJobNativeMethods.ProcessMemory | WindowsJobNativeMethods.JobMemory;
            information.ProcessMemoryLimit = (nuint)maximum;
            information.JobMemoryLimit = (nuint)maximum;
        }

        return information;
    }

    /// <summary>Captures the last P/Invoke error before any cleanup call can replace it.</summary>
    /// <param name="operation">The native operation that failed.</param>
    /// <returns>The original native error with context.</returns>
    private static Win32Exception NativeFailure(string operation)
    {
        return new Win32Exception(Marshal.GetLastPInvokeError(), "Could not " + operation + ".");
    }
}
