namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Bounds retained logical sample bytes without reusing buffers still owned by Windows.</summary>
/// <remarks>Pool bucket rounding, decoder scratch space and allocator overhead are additional.</remarks>
internal sealed class NativeMediaBufferBudget
{
    private readonly object _gate = new();
    private readonly long _maximumBytes;
    private readonly int _maximumSamples;
    private long _bytes;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _samples;

    /// <summary>Sets positive sample and byte limits for one playback source.</summary>
    public NativeMediaBufferBudget(int maximumSamples, long maximumBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumSamples);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        _maximumSamples = maximumSamples;
        _maximumBytes = maximumBytes;
    }

    /// <summary>Waits until both limits admit the complete sample, including its temporary conversion storage.</summary>
    /// <param name="bytes">Conservative peak storage retained until native processing completes.</param>
    /// <param name="cancellationToken">Cancels queued admission without consuming capacity.</param>
    /// <returns>A reservation released once when processing or source retirement makes its tracking unnecessary.</returns>
    /// <exception cref="InvalidDataException">One sample exceeds the configured byte budget.</exception>
    public async ValueTask<NativeMediaBufferReservation> AcquireAsync(long bytes, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bytes);
        if (bytes > _maximumBytes)
        {
            throw new InvalidDataException("The decoded media sample exceeds the native playback buffer budget.");
        }

        while (true)
        {
            Task changed;
            lock (_gate)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_samples < _maximumSamples && bytes <= _maximumBytes - _bytes)
                {
                    _samples++;
                    _bytes += bytes;
                    return new NativeMediaBufferReservation(this, bytes);
                }

                changed = _changed.Task;
            }

            await changed.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Returns one reservation and wakes producers waiting for either limit.</summary>
    internal void Release(long bytes)
    {
        TaskCompletionSource changed;
        lock (_gate)
        {
            _samples--;
            _bytes -= bytes;
            changed = _changed;
            _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        changed.TrySetResult();
    }
}
