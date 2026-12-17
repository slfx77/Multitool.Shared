namespace Slfx77.Multitool.Media.Tests;

/// <summary>Provides deterministic short reads, extent changes and read-time cancellation without large files.</summary>
internal sealed class SourceReadBoundedTestStream : MemoryStream
{
    private readonly CancellationTokenSource? _cancelAfterFirstRead;
    private readonly long? _declaredLength;
    private readonly long? _lengthAfterFirstRead;
    private readonly int _maximumRead;
    private readonly List<int> _readRequests = [];

    /// <summary>Wraps a small owned fixture buffer with independently controlled stream observations.</summary>
    /// <param name="bytes">The actual readable bytes.</param>
    /// <param name="maximumRead">Maximum bytes returned from one payload read.</param>
    /// <param name="declaredLength">Optional initial extent that differs from the actual buffer.</param>
    /// <param name="lengthAfterFirstRead">Optional extent reported after payload reading begins.</param>
    /// <param name="cancelAfterFirstRead">Optional caller-owned cancellation source canceled after the first payload read.</param>
    public SourceReadBoundedTestStream(byte[] bytes, int maximumRead = int.MaxValue,
        long? declaredLength = null, long? lengthAfterFirstRead = null,
        CancellationTokenSource? cancelAfterFirstRead = null)
        : base(bytes, false)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumRead);
        _maximumRead = maximumRead;
        _declaredLength = declaredLength;
        _lengthAfterFirstRead = lengthAfterFirstRead;
        _cancelAfterFirstRead = cancelAfterFirstRead;
    }

    /// <summary>Gets the requested payload sizes, excluding the final EOF probe.</summary>
    public IReadOnlyList<int> ReadRequests => _readRequests;

    /// <summary>Gets the number of single-byte EOF probes.</summary>
    public int EofProbeCount { get; private set; }

    /// <summary>Gets whether the borrower incorrectly disposed this stream.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Gets the configured initial or changed extent without modifying the actual readable buffer.</summary>
    public override long Length => _readRequests.Count > 0 && _lengthAfterFirstRead is { } changed
        ? changed
        : _declaredLength ?? base.Length;

    /// <summary>Records a payload request, returns a bounded prefix and optionally cancels its owner.</summary>
    /// <param name="buffer">The destination requested by the production read loop.</param>
    /// <returns>The actual bytes supplied by the fixture, including zero at its physical end.</returns>
    public override int Read(Span<byte> buffer)
    {
        _readRequests.Add(buffer.Length);
        var read = base.Read(buffer[..Math.Min(buffer.Length, _maximumRead)]);
        if (_readRequests.Count == 1)
        {
            _cancelAfterFirstRead?.Cancel();
        }

        return read;
    }

    /// <summary>Records the EOF probe while preserving the actual buffer's result.</summary>
    /// <returns>The next actual byte, or minus one at EOF.</returns>
    public override int ReadByte()
    {
        EofProbeCount++;
        return base.ReadByte();
    }

    /// <summary>Records disposal and releases the fixture's memory stream.</summary>
    /// <param name="disposing">True for explicit caller disposal.</param>
    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }
}
