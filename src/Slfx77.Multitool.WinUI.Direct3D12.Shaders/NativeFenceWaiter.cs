// SPDX-License-Identifier: 0BSD
// Adapted from owned BethesdaMultitool D3D12FenceWaiter with caller-selected waits and verified completion.

using System.Runtime.InteropServices;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Waits for an exact native fence value without pumping the owning UI thread's messages.</summary>
public static class NativeFenceWaiter
{
    /// <summary>Default duration of one recorder wait, in milliseconds; callers may explicitly override it.</summary>
    public const uint DefaultTimeoutMilliseconds = 5_000;

    /// <summary>Waits only when needed and verifies an ordinary completed value after the native event signals.</summary>
    /// <param name="fence">Borrowed fence; device-removal sentinel values never prove completion.</param>
    /// <param name="value">Exact signal to wait for, or zero for a no-op.</param>
    /// <param name="waitEvent">Exclusively used event, retained until any registered fence wait has retired.</param>
    /// <param name="milliseconds">
    ///     Positive timeout, or uint.MaxValue for an unlimited wait; timeout grants no retirement
    ///     permission.
    /// </param>
    /// <returns>Observed healthy completion value, or zero for the no-op request.</returns>
    /// <exception cref="ArgumentNullException">The fence or event is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The target is the terminal sentinel or timeout is zero.</exception>
    /// <exception cref="TimeoutException">The GPU did not reach the requested fence within the bounded wait.</exception>
    /// <exception cref="InvalidOperationException">The native wait failed or ordinary completion was not observed.</exception>
    public static ulong WaitForFence(ID3D12Fence fence, ulong value, AutoResetEvent waitEvent,
        uint milliseconds = DefaultTimeoutMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(fence);
        ArgumentNullException.ThrowIfNull(waitEvent);
        ArgumentOutOfRangeException.ThrowIfEqual(value, ulong.MaxValue);
        ArgumentOutOfRangeException.ThrowIfZero(milliseconds);
        if (value == 0)
        {
            return 0;
        }

        var completed = ReadHealthyCompletion(fence);
        if (completed >= value)
        {
            return completed;
        }

        var handle = waitEvent.SafeWaitHandle;
        var retained = false;
        try
        {
            handle.DangerousAddRef(ref retained);
#pragma warning disable S3869 // The event handle stays pinned until this non-pumping native wait returns.
            var raw = handle.DangerousGetHandle();
#pragma warning restore S3869
            fence.SetEventOnCompletion(value, raw).CheckError();
            var result = WaitForSingleObject(raw, milliseconds);
            if (result == 258)
            {
                throw new TimeoutException("The native frame fence did not complete before the wait deadline.");
            }

            if (result != 0)
            {
                throw new InvalidOperationException(
                    $"Native frame fence wait failed: 0x{result:X8} (last error {Marshal.GetLastWin32Error()}).");
            }
        }
        finally
        {
            if (retained)
            {
                handle.DangerousRelease();
            }
        }

        completed = ReadHealthyCompletion(fence);
        if (completed < value)
        {
            throw new InvalidOperationException(
                "The native event signaled without proving the requested fence completion.");
        }

        return completed;
    }

    /// <summary>Rejects device removal as an ordinary numeric completion value.</summary>
    /// <param name="fence">Borrowed native completion source.</param>
    /// <returns>An ordinary observed completion value.</returns>
    private static ulong ReadHealthyCompletion(ID3D12Fence fence)
    {
        var completed = fence.CompletedValue;
        if (completed == ulong.MaxValue)
        {
            throw new InvalidOperationException("Device removal is not ordinary native fence completion.");
        }

        return completed;
    }

    /// <summary>Blocks without the STA message pumping performed by managed WaitHandle waits.</summary>
    /// <param name="handle">Event handle pinned for the complete native call.</param>
    /// <param name="milliseconds">Positive timeout or uint.MaxValue for the Win32 unlimited-wait policy.</param>
    /// <returns>The native completion, timeout, or failure result.</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
}
