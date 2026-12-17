// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Owns one real exclusive file cursor while controlling only its close and exact-file deletion failures.</summary>
internal sealed class StagedOutputTestStorage(
    Exception? closeFailure = null,
    int closeFailures = 0,
    Exception? deleteFailure = null,
    int deleteFailures = 0) : Stream, IStagedExportOutputStorage
{
    private FileStream? _output;

    /// <summary>The exact exporter-selected path; no fixture path substitution occurs.</summary>
    internal string? Temporary { get; private set; }

    /// <summary>Counts actual first and explicit retry close attempts.</summary>
    internal int CloseAttempts { get; private set; }

    /// <summary>Counts deletion attempts, all occurring after successful output close.</summary>
    internal int DeleteAttempts { get; private set; }

    /// <summary>Gets whether the real exclusive file cursor has closed successfully.</summary>
    internal bool Closed { get; private set; }

    /// <summary>Optionally gates or observes close before its controlled failure decision.</summary>
    internal Func<ValueTask>? BeforeClose { get; init; }

    /// <summary>Gets only the real opened cursor.</summary>
    private FileStream Output => _output ?? throw new InvalidOperationException("No output cursor was opened.");

    /// <summary>Retains the production stream's write-only capability.</summary>
    public override bool CanRead => false;

    /// <summary>Retains real file seeking for generated header finalization.</summary>
    public override bool CanSeek => !Closed && Output.CanSeek;

    /// <summary>Retains real file writability.</summary>
    public override bool CanWrite => !Closed && Output.CanWrite;

    /// <summary>The actual staged file length.</summary>
    public override long Length => Output.Length;

    /// <summary>The actual writable file cursor position.</summary>
    public override long Position
    {
        get => Output.Position;
        set => Output.Position = value;
    }

    /// <summary>Opens exactly one newly created exclusive writable file and transfers this observable cursor.</summary>
    /// <param name="temporary">The unchanged exporter-selected sibling path.</param>
    /// <returns>This wrapper over the real FileStream.</returns>
    public Stream OpenNew(string temporary)
    {
        if (_output is not null)
        {
            throw new InvalidOperationException("The fixture cannot replace or reopen its output cursor.");
        }

        _output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        Temporary = temporary;
        return this;
    }

    /// <summary>Refuses premature or unrelated deletion, then fails or deletes only the exact owned file.</summary>
    /// <param name="temporary">The exact same path supplied during output creation.</param>
    public void Delete(string temporary)
    {
        if (!Closed || !StringComparer.Ordinal.Equals(Temporary, temporary))
        {
            throw new InvalidOperationException("Deletion must follow close and use only the exact opened path.");
        }

        DeleteAttempts++;
        if (DeleteAttempts <= deleteFailures)
        {
            throw deleteFailure ?? new IOException("Controlled exact-temporary deletion failure.");
        }

        File.Delete(temporary);
    }

    /// <summary>Preserves failed close ownership until a later explicit invocation succeeds.</summary>
    /// <returns>The actual close outcome, with no fixture retry or cursor replacement.</returns>
    public override async ValueTask DisposeAsync()
    {
        if (Closed || _output is null)
        {
            await base.DisposeAsync();
            return;
        }

        CloseAttempts++;
        if (BeforeClose is { } beforeClose)
        {
            await beforeClose();
        }

        if (CloseAttempts <= closeFailures)
        {
            throw closeFailure ?? new IOException("Controlled output close failure.");
        }

        await _output.DisposeAsync();
        Closed = true;
        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>Flushes the same real output cursor.</summary>
    public override void Flush()
    {
        Output.Flush();
    }

    /// <summary>Flushes asynchronously using the original operation token.</summary>
    /// <param name="cancellationToken">The exact staging token.</param>
    /// <returns>The real flush task.</returns>
    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        return Output.FlushAsync(cancellationToken);
    }

    /// <summary>Writes directly to the real file without buffering in the fixture.</summary>
    /// <param name="buffer">Borrowed source bytes.</param>
    /// <param name="offset">First byte.</param>
    /// <param name="count">Byte count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        Output.Write(buffer, offset, count);
    }

    /// <summary>Writes the borrowed memory using the original operation token.</summary>
    /// <param name="buffer">Borrowed source bytes.</param>
    /// <param name="cancellationToken">The staging token.</param>
    /// <returns>The actual output write.</returns>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        return Output.WriteAsync(buffer, cancellationToken);
    }

    /// <summary>Seeks the real cursor for generated header finalization.</summary>
    /// <param name="offset">The original displacement.</param>
    /// <param name="origin">The original origin.</param>
    /// <returns>The actual position.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        return Output.Seek(offset, origin);
    }

    /// <summary>Sets only the real staged file length.</summary>
    /// <param name="value">The requested length.</param>
    public override void SetLength(long value)
    {
        Output.SetLength(value);
    }

    /// <summary>Refuses reads, matching production's write-only output.</summary>
    /// <param name="buffer">Unused buffer.</param>
    /// <param name="offset">Unused offset.</param>
    /// <param name="count">Unused count.</param>
    /// <returns>No bytes; output is not readable.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
