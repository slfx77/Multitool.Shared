// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Forwards only the measured byte count to a borrowed destination and rejects short writes before publication.</summary>
internal sealed class BlenderPackageMeasuredWriteStream(Stream destination, long expectedBytes, CancellationToken token)
    : Stream
{
    private long _length;

    /// <inheritdoc />
    public override bool CanRead => false;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => true;

    /// <inheritdoc />
    public override long Length => _length;

    /// <inheritdoc />
    public override long Position
    {
        get => _length;
        set => throw new NotSupportedException();
    }

    /// <summary>Requires the callback to have emitted its complete measured range.</summary>
    internal void VerifyComplete()
    {
        token.ThrowIfCancellationRequested();
        if (_length != expectedBytes)
        {
            throw new InvalidDataException("Blender package entry length changed after its exact preflight.");
        }
    }

    /// <summary>Refuses extra bytes before forwarding them to the packed member or physical archive entry.</summary>
    private void Charge(int count)
    {
        token.ThrowIfCancellationRequested();
        if (count > expectedBytes - _length)
        {
            throw new InvalidDataException("Blender package entry exceeded its measured range before publication.");
        }

        _length += count;
    }

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        Write(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc />
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        Charge(buffer.Length);
        destination.Write(buffer);
    }

    /// <inheritdoc />
    public override void WriteByte(byte value)
    {
        Charge(1);
        destination.WriteByte(value);
    }

    /// <inheritdoc />
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Charge(buffer.Length);
        await destination.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        return WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <inheritdoc />
    public override void Flush()
    {
        token.ThrowIfCancellationRequested();
        destination.Flush();
    }

    /// <inheritdoc />
    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        token.ThrowIfCancellationRequested();
        return destination.FlushAsync(cancellationToken);
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }
}
