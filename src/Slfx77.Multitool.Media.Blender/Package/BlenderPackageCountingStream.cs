// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Counts the existing entry writer's exact bytes without retaining payloads or opening output files.</summary>
internal sealed class BlenderPackageCountingStream(long maximumBytes, CancellationToken token) : Stream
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

    /// <summary>Charges before counting and keeps cancellation effective even for synchronous source writers.</summary>
    private void Charge(int count)
    {
        token.ThrowIfCancellationRequested();
        if (count > maximumBytes - _length)
        {
            throw new NotSupportedException(
                $"Blender package preflight exceeds its {maximumBytes}-byte counting allowance.");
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
    }

    /// <inheritdoc />
    public override void WriteByte(byte value)
    {
        Charge(1);
    }

    /// <inheritdoc />
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Charge(buffer.Length);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Write(buffer, offset, count);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override void Flush()
    {
        token.ThrowIfCancellationRequested();
    }

    /// <inheritdoc />
    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        token.ThrowIfCancellationRequested();
        return Task.CompletedTask;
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
