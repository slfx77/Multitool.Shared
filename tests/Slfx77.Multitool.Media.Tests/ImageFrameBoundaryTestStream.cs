// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Observes short borrowed reads and optionally rejects access beyond an exact encoded boundary.</summary>
/// <param name="bytes">Immutable fixture storage, including any prefix before its encoded origin.</param>
/// <param name="readBoundary">Exclusive physical offset after which reads must fail.</param>
/// <param name="failure">The original exception to throw at the boundary.</param>
/// <param name="afterRead">Optional callback after a successful physical read.</param>
internal sealed class ImageFrameBoundaryTestStream(
    byte[] bytes,
    long readBoundary = long.MaxValue,
    IOException? failure = null,
    Action? afterRead = null) : MemoryStream(bytes, false)
{
    private readonly byte[] _scratch = new byte[64];

    /// <summary>Gets the number of completed physical reads.</summary>
    internal int ReadCount { get; private set; }

    /// <summary>Gets the greatest exclusive physical offset actually read.</summary>
    internal long FurthestReadEnd { get; private set; }

    /// <summary>Gets the number of attempted reads at or beyond the prohibited boundary.</summary>
    internal int BlockedReadAttempts { get; private set; }

    /// <summary>Gets the number of attempts to retire this caller-owned cursor.</summary>
    internal int DisposeAttempts { get; private set; }

    /// <summary>Returns a short fixture fragment and observes its physical extent before any callback.</summary>
    /// <param name="buffer">The borrowed read destination.</param>
    /// <returns>The number of bytes copied within the permitted source extent.</returns>
    /// <exception cref="IOException">The exact supplied failure, or a boundary violation, is reported.</exception>
    public override int Read(Span<byte> buffer)
    {
        if (buffer.IsEmpty)
        {
            return 0;
        }

        if (Position >= readBoundary)
        {
            BlockedReadAttempts++;
            throw failure ?? new IOException("An unselected image payload was read.");
        }

        var count = (int)Math.Min(Math.Min(buffer.Length, _scratch.Length), readBoundary - Position);
        var read = base.Read(_scratch, 0, count);
        _scratch.AsSpan(0, read).CopyTo(buffer);
        ReadCount++;
        FurthestReadEnd = Math.Max(FurthestReadEnd, Position);
        afterRead?.Invoke();
        return read;
    }

    /// <summary>Routes array reads through the same exact physical boundary.</summary>
    /// <param name="buffer">The borrowed read destination.</param>
    /// <param name="offset">Its first writable byte.</param>
    /// <param name="count">The maximum requested byte count.</param>
    /// <returns>The number of permitted bytes copied.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Observes individual marker reads without bypassing the boundary or callback.</summary>
    /// <returns>The next permitted byte, or minus one at the physical end.</returns>
    public override int ReadByte()
    {
        Span<byte> value = stackalloc byte[1];
        return Read(value) == 0 ? -1 : value[0];
    }

    /// <summary>Preserves cancellation and observations if a caller switches to memory-based asynchronous reads.</summary>
    /// <param name="buffer">The borrowed destination.</param>
    /// <param name="cancellationToken">The original read request token.</param>
    /// <returns>The observed synchronous read as a completed value task.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Read(buffer.Span));
    }

    /// <summary>Routes asynchronous array reads through the same cancellation and boundary observations.</summary>
    /// <param name="buffer">The borrowed destination.</param>
    /// <param name="offset">Its first writable byte.</param>
    /// <param name="count">The maximum requested byte count.</param>
    /// <param name="cancellationToken">The original read request token.</param>
    /// <returns>Completion of the observed read.</returns>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <summary>Records disposal attempts before retiring the fixture cursor.</summary>
    /// <param name="disposing">Whether managed resources are being retired.</param>
    protected override void Dispose(bool disposing)
    {
        DisposeAttempts++;
        base.Dispose(disposing);
    }
}
