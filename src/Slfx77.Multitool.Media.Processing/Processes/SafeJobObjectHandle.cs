using Microsoft.Win32.SafeHandles;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Owns the noninherited, unnamed job handle whose final close ends its associated processes.</summary>
internal sealed class SafeJobObjectHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    /// <summary>Creates the empty owner required by the native return-value marshaller.</summary>
    public SafeJobObjectHandle() : base(true)
    {
    }

    /// <summary>Closes the owned native job handle and returns the Windows close result to SafeHandle.</summary>
    /// <returns>Whether the native handle closed successfully.</returns>
    /// <remarks>
    ///     Closing the last handle to a job configured with kill-on-close ends its associated processes.
    ///     This callback performs no separate process-drain wait and does not translate failure into a Win32Exception.
    /// </remarks>
    protected override bool ReleaseHandle()
    {
        return WindowsJobNativeMethods.CloseHandle(handle);
    }
}
