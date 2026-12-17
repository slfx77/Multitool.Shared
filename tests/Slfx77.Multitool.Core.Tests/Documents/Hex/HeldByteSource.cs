// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Tests.IO;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     A synthetic byte source whose reads wait for one release, so a test can hold a read in flight. Byte i is
///     i mod 251, as in <see cref="ByteSourceProbe" />. It records each read's offset and the most reads that ran at once.
/// </summary>
/// <param name="length">The source length.</param>
internal sealed class HeldByteSource(long length) : IByteSource
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _readsGate = new();
    private readonly List<long> _reads = [];
    private int _active;
    private int _maximumActive;

    /// <summary>Completed when the first read has started and is waiting for the release.</summary>
    internal TaskCompletionSource ReadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The offsets of the reads started so far, in order.</summary>
    internal IReadOnlyList<long> Reads
    {
        get
        {
            lock (_readsGate)
            {
                return [.. _reads];
            }
        }
    }

    /// <summary>The most reads that were in flight at the same time.</summary>
    internal int MaximumConcurrentReads
    {
        get
        {
            lock (_readsGate)
            {
                return _maximumActive;
            }
        }
    }

    /// <summary>The source length.</summary>
    public long Length => length;

    /// <summary>Always <see cref="ByteSourceAccess.RandomAccess" />.</summary>
    public ByteSourceAccess Access => ByteSourceAccess.RandomAccess;

    /// <summary>Never canceled.</summary>
    public CancellationToken SourceCancellation => CancellationToken.None;

    /// <summary>Lets every held and later read finish.</summary>
    internal void Release()
    {
        _gate.TrySetResult();
    }

    /// <summary>Records the read, waits for the release, then fills the destination with the synthetic bytes.</summary>
    /// <param name="offset">The first byte, from zero through the length.</param>
    /// <param name="destination">The buffer to fill.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The count copied.</returns>
    public async ValueTask<int> ReadAsync(long offset, Memory<byte> destination, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, length);
        lock (_readsGate)
        {
            _reads.Add(offset);
            _active++;
            _maximumActive = Math.Max(_maximumActive, _active);
        }

        ReadStarted.TrySetResult();
        try
        {
            await _gate.Task.WaitAsync(cancellationToken);
            var count = (int)Math.Min(destination.Length, length - offset);
            for (var index = 0; index < count; index++)
            {
                destination.Span[index] = ByteSourceProbe.ByteAt(offset + index);
            }

            return count;
        }
        finally
        {
            lock (_readsGate)
            {
                _active--;
            }
        }
    }

    /// <summary>Does nothing; the source holds nothing to release.</summary>
    /// <returns>A completed task.</returns>
    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }
}
