// SPDX-License-Identifier: 0BSD

using System.Buffers;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Adapts one unpublished pixel rental to the existing asynchronous retained-cleanup path.</summary>
/// <param name="buffer">The original unpublished rental, exclusively owned until its release succeeds.</param>
/// <remarks>
///     MediaInputOwner and RetainedAsyncDisposal track successful release and explicit failed-cleanup retry.
///     This adapter does not close a pool, add another ownership share, or suppress a buffer-release failure.
/// </remarks>
internal sealed class MapRasterBufferRetirement(IMemoryOwner<byte> buffer) : IAsyncDisposable
{
    /// <summary>Attempts release of the original rental without treating a throwing release as successful.</summary>
    /// <returns>Completed release when the synchronous buffer owner returns successfully.</returns>
    /// <exception cref="Exception">The buffer owner's original release failure propagates for explicit retry.</exception>
    public ValueTask DisposeAsync()
    {
        buffer.Dispose();
        return ValueTask.CompletedTask;
    }
}
