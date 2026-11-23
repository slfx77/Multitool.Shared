namespace Slfx77.Multitool.Core.Playback;

/// <summary>Retains one counted prepared-file reader and retries failed final cleanup without releasing twice.</summary>
internal sealed class PreparedMediaFileLease : IAsyncDisposable
{
    private readonly object _sync = new();
    private PreparedMediaFile? _owner;
    private bool _released;

    /// <summary>Captures the owner whose lease count is incremented by the acquiring operation.</summary>
    /// <param name="owner">The existing prepared-file owner.</param>
    internal PreparedMediaFileLease(PreparedMediaFile owner)
    {
        _owner = owner;
    }

    /// <summary>Releases this reader once and retains a retry path if final file deletion fails.</summary>
    /// <returns>Completion after any eligible deletion.</returns>
    /// <exception cref="IOException">Final deletion fails; calling this method again retries only cleanup.</exception>
    public ValueTask DisposeAsync()
    {
        lock (_sync)
        {
            if (_owner is null)
            {
                return ValueTask.CompletedTask;
            }

            if (_released)
            {
                _owner.RetryRetiredCleanup();
            }
            else
            {
                _released = true;
                _owner.ReleaseLease();
            }

            _owner = null;
        }

        return ValueTask.CompletedTask;
    }
}
