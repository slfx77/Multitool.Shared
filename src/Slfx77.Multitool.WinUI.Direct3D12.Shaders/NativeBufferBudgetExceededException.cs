// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Reports a measured committed-buffer request that cannot fit the owner's remaining physical byte budget.</summary>
#pragma warning disable CA1032, RCS1194 // Recovery requires measured byte counts; message-only constructors cannot supply this contract.
public sealed class NativeBufferBudgetExceededException : InvalidOperationException
{
    /// <summary>Records the rejected complete native allocation and the fixed byte ceiling.</summary>
    /// <param name="requestedBytes">Positive adapter-reported committed allocation size, including alignment.</param>
    /// <param name="maximumBytes">Positive configured physical ceiling, including allocations awaiting release.</param>
    /// <exception cref="ArgumentOutOfRangeException">Either count is not positive.</exception>
    public NativeBufferBudgetExceededException(long requestedBytes, long maximumBytes)
        : base(
            $"A native buffer allocation of {requestedBytes} bytes cannot fit the remaining capacity within the {maximumBytes}-byte budget.")
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requestedBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        RequestedBytes = requestedBytes;
        MaximumBytes = maximumBytes;
    }

    /// <summary>Gets the rejected block's complete adapter-reported physical charge.</summary>
    public long RequestedBytes { get; }

    /// <summary>Gets the owner's fixed physical ceiling, rather than its currently available bytes.</summary>
    public long MaximumBytes { get; }
}
#pragma warning restore CA1032, RCS1194
