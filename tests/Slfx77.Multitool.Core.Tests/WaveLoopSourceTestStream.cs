namespace Slfx77.Multitool.Core.Tests;

/// <summary>Observes borrowed PCM reads while representing an unused tail without allocating it.</summary>
/// <param name="bytes">The physically available prefix and sample bytes.</param>
internal sealed class WaveLoopSourceTestStream(byte[] bytes) : MemoryStream(bytes, false)
{
    /// <summary>Optionally advertises a longer or truncated source extent.</summary>
    public long? DeclaredLength { get; init; }

    /// <summary>Allows admission tests to remove read capability without changing the payload.</summary>
    public bool SupportsRead { get; init; } = true;

    /// <summary>Limits actual progress independently of requested buffer size.</summary>
    public int MaximumReadBytes { get; init; } = int.MaxValue;

    /// <summary>Optionally fails a numbered read after previous reads have advanced the cursor.</summary>
    public int? FailOnRead { get; init; }

    /// <summary>Counts calls to the asynchronous read boundary.</summary>
    public int ReadCalls { get; private set; }

    /// <summary>Counts actual bytes consumed across all repeated ranges.</summary>
    public long BytesRead { get; private set; }

    /// <summary>Records the largest requested buffer independently of short reads.</summary>
    public int MaximumRequestedBytes { get; private set; }

    /// <summary>Combines the requested capability with the underlying borrowed-stream lifetime.</summary>
    public override bool CanRead => SupportsRead && base.CanRead;

    /// <summary>Returns the optional virtual extent, which need not occupy memory.</summary>
    public override long Length => DeclaredLength ?? base.Length;

    /// <summary>Performs an observed bounded read, or throws the requested deterministic I/O failure.</summary>
    /// <param name="buffer">The exporter's borrowed scratch space.</param>
    /// <param name="cancellationToken">Cancellation forwarded by the exporter.</param>
    /// <returns>The actual short-read count, including zero beyond physically available bytes.</returns>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ReadCalls++;
        MaximumRequestedBytes = Math.Max(MaximumRequestedBytes, buffer.Length);
        if (ReadCalls == FailOnRead)
        {
            throw new IOException("Synthetic PCM read failure.");
        }

        var count = await base.ReadAsync(buffer[..Math.Min(buffer.Length, MaximumReadBytes)], cancellationToken);
        BytesRead += count;
        return count;
    }
}
