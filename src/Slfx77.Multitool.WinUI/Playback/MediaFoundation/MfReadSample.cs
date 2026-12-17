namespace Slfx77.Multitool.WinUI.Playback.MediaFoundation;

/// <summary>Owns the single reference retained from a source-reader callback, including sample-less stream events.</summary>
internal sealed class MfReadSample : IDisposable
{
    private nint _sample;

    /// <summary>Copies callback metadata and retains a borrowed sample until explicit retirement.</summary>
    internal MfReadSample(uint stream, uint flags, long timestamp, nint sample)
    {
        Stream = stream;
        Flags = flags;
        Timestamp = timestamp;
        if (sample != 0)
        {
            MfNative.AddRef(sample);
        }

        _sample = sample;
    }

    internal uint Stream { get; }
    internal uint Flags { get; }
    internal long Timestamp { get; }

    /// <summary>Borrows the retained native sample pointer, or zero for a sample-less event or after disposal.</summary>
    /// <remarks>
    ///     Does not add a reference or transfer ownership. Keep this owner alive and avoid concurrent disposal while
    ///     using the pointer.
    /// </remarks>
    internal nint Sample => _sample;

    /// <summary>Releases the retained native sample exactly once.</summary>
    public void Dispose()
    {
        var sample = Interlocked.Exchange(ref _sample, 0);
        if (sample != 0)
        {
            MfNative.Release(sample);
        }
    }
}
