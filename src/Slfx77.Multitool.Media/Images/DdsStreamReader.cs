// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Admits borrowed DDS streams and fills bounded caller storage without taking ownership.</summary>
internal static class DdsStreamReader
{
    /// <summary>Checks borrowed stream access and returns an initial position inside its available extent.</summary>
    /// <param name="input">The caller-owned DDS source.</param>
    /// <param name="cancellationToken">Cancels before source property access.</param>
    /// <returns>The incoming source position to restore in the enclosing operation.</returns>
    internal static long RequireStream([NotNull] Stream? input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        cancellationToken.ThrowIfCancellationRequested();
        if (!input.CanRead || !input.CanSeek)
        {
            throw new NotSupportedException("DDS mip inspection and decoding require a readable, seekable stream.");
        }

        var start = input.Position;
        if (start < 0 || start > input.Length)
        {
            throw new InvalidDataException("The DDS start is outside its borrowed stream.");
        }

        return start;
    }

    /// <summary>Fills bounded caller storage while honoring short reads and cancellation immediately after a read.</summary>
    /// <param name="input">The borrowed source, advanced only by bytes actually read.</param>
    /// <param name="destination">Header or encoded tile storage to fill.</param>
    /// <param name="cancellationToken">Cancels before and after every source read.</param>
    internal static void ReadExactly(Stream input, Span<byte> destination, CancellationToken cancellationToken)
    {
        while (!destination.IsEmpty)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = input.Read(destination[..Math.Min(destination.Length, 16 * 1024)]);
            cancellationToken.ThrowIfCancellationRequested();
            if (read == 0)
            {
                throw new InvalidDataException("The borrowed DDS source ended before its admitted extent.");
            }

            destination = destination[read..];
        }
    }
}
