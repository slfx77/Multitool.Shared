namespace Slfx77.Multitool.Media.Tests.Files;

/// <summary>Records exact output bytes and controlled flush or retryable asynchronous close failures.</summary>
internal sealed class MediaOutputFileWriterTestStream : Stream
{
    private readonly List<string>? _history;
    private readonly string _name;
    private readonly MemoryStream _output = new();

    /// <summary>Creates one small output fixture, optionally recording retirement order.</summary>
    /// <param name="name">The stable resource name recorded for each admitted close attempt.</param>
    /// <param name="history">The optional caller-owned ordered retirement observations.</param>
    internal MediaOutputFileWriterTestStream(string name = "writer", List<string>? history = null)
    {
        _name = name;
        _history = history;
    }

    /// <summary>Gets the exact written fixture bytes, which remain inspectable after successful close.</summary>
    internal byte[] Bytes => _output.ToArray();

    /// <summary>Gets the number of actual asynchronous close attempts before successful retirement.</summary>
    internal int CloseAttempts { get; private set; }

    /// <summary>Gets the number of requested flush operations.</summary>
    internal int FlushAttempts { get; private set; }

    /// <summary>Gets whether the exact output resource has successfully retired.</summary>
    internal bool Closed { get; private set; }

    /// <summary>Gets or sets how many close attempts fail before successful resource retirement.</summary>
    internal int CloseFailuresRemaining { get; set; }

    /// <summary>Gets or initializes the original exception thrown by controlled asynchronous close failure.</summary>
    internal Exception? CloseFailure { get; init; }

    /// <summary>Gets or initializes the original exception thrown by controlled flushing failure.</summary>
    internal Exception? FlushFailure { get; init; }

    /// <summary>False because this output fixture does not support reads.</summary>
    public override bool CanRead => false;

    /// <summary>False because producers write sequentially.</summary>
    public override bool CanSeek => false;

    /// <summary>Whether the exact output remains available for writes.</summary>
    public override bool CanWrite => !Closed;

    /// <summary>Gets the number of fixture bytes written so far.</summary>
    public override long Length => _output.Length;

    /// <summary>Rejects source-style cursor access on the sequential output fixture.</summary>
    public override long Position
    {
        /// <summary>Rejects reading a sequential writer's position.</summary>
        get => throw new NotSupportedException();
        /// <summary>Rejects repositioning the sequential writer.</summary>
        set => throw new NotSupportedException();
    }

    /// <summary>Records a flush and throws the exact configured failure when present.</summary>
    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(Closed, this);
        FlushAttempts++;
        if (FlushFailure is { } failure)
        {
            throw failure;
        }
    }

    /// <summary>Appends a validated caller buffer to the small deterministic output.</summary>
    /// <param name="buffer">The caller-owned bytes.</param>
    /// <param name="offset">The first byte in that buffer.</param>
    /// <param name="count">The number of bytes to append.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        Write(buffer.AsSpan(offset, count));
    }

    /// <summary>Appends the exact borrowed bytes while the writer is still live.</summary>
    /// <param name="buffer">The small deterministic fixture payload.</param>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(Closed, this);
        _output.Write(buffer);
    }

    /// <summary>Rejects reading from the output-only fixture.</summary>
    /// <param name="buffer">The unsupported destination.</param>
    /// <param name="offset">Its unsupported starting position.</param>
    /// <param name="count">The unsupported requested length.</param>
    /// <returns>No value; output reads are unsupported.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects repositioning the output-only fixture.</summary>
    /// <param name="offset">The unsupported displacement.</param>
    /// <param name="origin">The unsupported coordinate origin.</param>
    /// <returns>No value; output seeks are unsupported.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects resizing the output-only fixture.</summary>
    /// <param name="value">The unsupported requested length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Fails the configured number of close attempts without releasing the exact output resource early.</summary>
    /// <returns>Successful closure, or the original configured failure on this one attempt.</returns>
    public override async ValueTask DisposeAsync()
    {
        if (!Closed)
        {
            CloseAttempts++;
            _history?.Add(_name);
            if (CloseFailuresRemaining > 0 && CloseFailure is { } failure)
            {
                CloseFailuresRemaining--;
                throw failure;
            }

            Closed = true;
            await _output.DisposeAsync().ConfigureAwait(false);
        }

        await base.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Allows test-scope cleanup through the same explicit resource retirement path.</summary>
    /// <param name="disposing">Whether managed fixture resources are being released.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !Closed)
        {
            DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        base.Dispose(disposing);
    }
}
