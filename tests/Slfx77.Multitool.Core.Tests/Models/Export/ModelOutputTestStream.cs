namespace Slfx77.Multitool.Core.Tests;

/// <summary>Observes probe reads and exact stream retirement without owning the source fixture.</summary>
internal sealed class ModelOutputTestStream : MemoryStream
{
    private readonly Action _onDispose;
    private readonly Action? _onRead;
    private bool _disposed;

    /// <summary>Creates a read-only owned probe stream over the fixture payload.</summary>
    /// <param name="bytes">The fixture's stable bytes.</param>
    /// <param name="onRead">An optional cancellation or failure action after each successful read.</param>
    /// <param name="onDispose">The retirement observer, invoked once.</param>
    internal ModelOutputTestStream(byte[] bytes, Action? onRead, Action onDispose) : base(bytes, false)
    {
        _onRead = onRead;
        _onDispose = onDispose;
    }

    /// <summary>Reads fixture bytes and exposes the point at which cancellation can race completed I/O.</summary>
    /// <param name="buffer">The bounded candidate buffer.</param>
    /// <param name="cancellationToken">The exact caller cancellation token.</param>
    /// <returns>The bytes obtained before invoking the observation callback.</returns>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var count = await base.ReadAsync(buffer, cancellationToken);
        _onRead?.Invoke();
        return count;
    }

    /// <summary>Retires this stream once while leaving its borrowed source alive.</summary>
    /// <param name="disposing">Whether managed cleanup was requested.</param>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _onDispose();
    }
}
