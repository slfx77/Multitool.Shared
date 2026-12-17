namespace Slfx77.Multitool.Media.Processes;

/// <summary>Provides borrowed, asynchronous, forward-only access to one owned decoder's stdout pipe.</summary>
internal sealed class StreamingMediaProcessOutput : Stream
{
    private readonly StreamingMediaProcess _owner;

    /// <summary>Associates the borrowed stream with the process that owns its lifetime.</summary>
    /// <param name="owner">The exclusive owner of the underlying pipe.</param>
    internal StreamingMediaProcessOutput(StreamingMediaProcess owner)
    {
        _owner = owner;
    }

    /// <summary>Whether this facade supports reading; actual reads also check the owner's lifetime.</summary>
    public override bool CanRead => true;

    /// <summary>Process output cannot seek.</summary>
    public override bool CanSeek => false;

    /// <summary>Process output cannot be written.</summary>
    public override bool CanWrite => false;

    /// <summary>Process output has no known length.</summary>
    public override long Length => throw new NotSupportedException();

    /// <summary>Process output has no seekable position.</summary>
    public override long Position
    {
        // Rejects seekable position queries.
        get => throw new NotSupportedException();
        // Rejects repositioning the process pipe.
        set => throw new NotSupportedException();
    }

    /// <summary>Reads directly into caller storage and validates process completion before returning EOF.</summary>
    /// <param name="buffer">Caller-owned storage retained until the returned operation completes.</param>
    /// <param name="cancellationToken">Cancellation aborts this decoder and preserves the original token.</param>
    /// <returns>The byte count, or zero after a successful process exit.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        return _owner.ReadAsync(buffer, cancellationToken);
    }

    /// <summary>Reads the requested array segment through the same process-owned asynchronous path.</summary>
    /// <param name="buffer">Caller-owned byte storage.</param>
    /// <param name="offset">The first writable index.</param>
    /// <param name="count">The maximum number of bytes.</param>
    /// <param name="cancellationToken">Cancellation aborts the decoder.</param>
    /// <returns>The bytes read, or zero following validated successful completion.</returns>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <summary>Rejects synchronous reads, which cannot provide the decoder's cancellation and completion contract.</summary>
    /// <param name="buffer">Unused destination.</param>
    /// <param name="offset">Unused offset.</param>
    /// <param name="count">Unused length.</param>
    /// <returns>Never returns.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("Use asynchronous process reads.");
    }

    /// <summary>Rejects seeking on a process pipe.</summary>
    /// <param name="offset">Unused offset.</param>
    /// <param name="origin">Unused origin.</param>
    /// <returns>Never returns.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects changing a process pipe's length.</summary>
    /// <param name="value">Unused length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects writes to process stdout.</summary>
    /// <param name="buffer">Unused data.</param>
    /// <param name="offset">Unused offset.</param>
    /// <param name="count">Unused length.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects flushing a read-only process pipe.</summary>
    public override void Flush()
    {
        throw new NotSupportedException();
    }

    /// <summary>Leaves the underlying borrowed pipe open; only its process owner may release it.</summary>
    /// <param name="disposing">Whether disposal was explicitly requested.</param>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
    }

    /// <summary>Leaves the borrowed pipe open without transferring process ownership.</summary>
    /// <returns>An already completed disposal operation.</returns>
    public override ValueTask DisposeAsync()
    {
        return base.DisposeAsync();
    }
}
