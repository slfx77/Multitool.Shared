// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Serializes legacy packed sixteen-bit DDS headers and pixels into a caller-owned output stream.</summary>
/// <remarks>
///     Applications own dimension/chain admission, output planning and publication. These primitives do not
///     resample, reinterpret or allocate complete pixel payloads, close the borrowed output, or create directories.
/// </remarks>
public static class DdsExporter
{
    private const int BufferBytes = 64 * 1024;

    /// <summary>Writes a fixed legacy DDS header using the selected exact packed-pixel masks.</summary>
    /// <param name="output">The borrowed writable destination, left open after success or failure.</param>
    /// <param name="width">The original width serialized as an unchecked word; consistency is caller-owned.</param>
    /// <param name="height">The original height serialized as an unchecked word; consistency is caller-owned.</param>
    /// <param name="format">One supported exact RGB/ARGB mask profile.</param>
    /// <param name="mipMapCount">Counts above one declare mips; all other counts retain zero count and ordinary texture caps.</param>
    /// <exception cref="ArgumentNullException">The output stream is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The mask profile is unsupported.</exception>
    /// <exception cref="IOException">The borrowed destination fails while writing the fixed header.</exception>
    /// <remarks>
    ///     No dimension, payload-length or chain consistency checks occur here. This preserves the adapter's
    ///     existing admission and failure ordering; a stream failure retains its original exception and partial bytes.
    /// </remarks>
    public static void WritePacked16Header(Stream output, int width, int height, DdsPacked16Format format,
        int mipMapCount = 0)
    {
        ArgumentNullException.ThrowIfNull(output);
        Span<byte> header = stackalloc byte[DdsHeaderWriter.LegacyHeaderBytes];
        DdsHeaderWriter.WritePacked16(header, width, height, format, mipMapCount);
        output.Write(header);
    }

    /// <summary>Writes borrowed packed pixels as exact little-endian words in bounded stream slices.</summary>
    /// <param name="output">The borrowed writable destination, left open after success, cancellation or failure.</param>
    /// <param name="pixels">The original packed words in caller-selected surface/mip order; values remain unchanged.</param>
    /// <param name="cancellationToken">Checked before processing and around each at-most 64 KiB destination write.</param>
    /// <exception cref="ArgumentNullException">The output stream is null.</exception>
    /// <exception cref="OperationCanceledException">The requested output is canceled with the original caller token.</exception>
    /// <exception cref="IOException">The destination fails; its original exception and already written bytes are preserved.</exception>
    /// <remarks>
    ///     These bytes are appended without header or dimension validation. A failed/canceled direct output
    ///     remains the caller's partial file; no rollback, flush or destination disposal is performed. Little-endian
    ///     hosts write the stable borrowed words directly; big-endian hosts reuse one bounded conversion buffer.
    /// </remarks>
    public static void WritePacked16Pixels(Stream output, ReadOnlySpan<ushort> pixels,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        cancellationToken.ThrowIfCancellationRequested();
        if (pixels.IsEmpty)
        {
            return;
        }

        var bytes = BitConverter.IsLittleEndian
            ? null
            : new byte[(int)Math.Min(BufferBytes, (long)pixels.Length * sizeof(ushort))];
        var wordsPerBuffer = BufferBytes / sizeof(ushort);
        while (!pixels.IsEmpty)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(wordsPerBuffer, pixels.Length);
            if (bytes is null)
            {
                output.Write(MemoryMarshal.AsBytes(pixels[..count]));
            }
            else
            {
                var target = bytes.AsSpan(0, count * sizeof(ushort));
                for (var index = 0; index < count; index++)
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(target.Slice(index * sizeof(ushort), sizeof(ushort)),
                        pixels[index]);
                }

                output.Write(target);
            }

            cancellationToken.ThrowIfCancellationRequested();
            pixels = pixels[count..];
        }
    }
}
