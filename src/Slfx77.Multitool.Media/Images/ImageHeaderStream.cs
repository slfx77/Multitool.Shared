// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Performs bounded borrowed-image header reads and validated skips without taking source ownership.</summary>
internal static class ImageHeaderStream
{
    /// <summary>Reads bounded metadata, preserving caller failures and checking cancellation on each physical read.</summary>
    internal static int ReadAtMost(Stream source, Span<byte> destination, CancellationToken token)
    {
        var read = 0;
        while (read < destination.Length)
        {
            token.ThrowIfCancellationRequested();
            var count = source.Read(destination[read..]);
            token.ThrowIfCancellationRequested();
            if (count == 0)
            {
                break;
            }

            read += count;
        }

        return read;
    }

    /// <summary>Reads one exact bounded header field with physical-read cancellation.</summary>
    internal static void ReadHeaderBytes(Stream source, Span<byte> bytes, CancellationToken token)
    {
        if (ReadAtMost(source, bytes, token) != bytes.Length)
        {
            throw new EndOfStreamException("The image source header is truncated.");
        }
    }

    /// <summary>Skips an existing metadata extent without copying it, never seeking beyond borrowed input.</summary>
    internal static void SkipHeaderBytes(Stream source, long count, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (count < 0 || count > source.Length - source.Position)
        {
            throw new EndOfStreamException("The image metadata extent is truncated.");
        }

        source.Position += count;
        token.ThrowIfCancellationRequested();
    }
}
