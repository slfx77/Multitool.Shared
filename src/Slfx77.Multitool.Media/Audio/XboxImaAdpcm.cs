// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Decodes Xbox IMA ADPCM blocks without owning input or allocating output.</summary>
/// <remarks>
///     Headers occupy four bytes per channel at the beginning of each block. Payload follows in alternating
///     four-byte channel words. Each channel emits its header predictor and 63 low-first nibbles; the final
///     high nibble is padding. Mono arithmetic is retained from the owned NMT implementation; see NOTICE.md.
///     A trailing incomplete block is ignored, never padded or decoded. Cancellation may leave output partially written.
/// </remarks>
public static class XboxImaAdpcm
{
    /// <summary>The WAVE_FORMAT_XBOX_ADPCM tag.</summary>
    public const int FormatTag = 0x0069;

    /// <summary>Encoded bytes per channel per block, including its four-byte header.</summary>
    public const int BlockAlignPerChannel = 36;

    /// <summary>Decoded frames per block.</summary>
    public const int SamplesPerBlock = 64;

    private const int MaximumStepIndex = 88;
    private static readonly int[] IndexTable = [-1, -1, -1, -1, 2, 4, 6, 8];

    private static readonly int[] StepTable =
    [
        7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45,
        50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230,
        253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963,
        1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327,
        3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442,
        11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767
    ];

    /// <summary>Validates all complete headers in block/channel order before decoding or output allocation.</summary>
    /// <param name="data">Borrowed encoded bytes; an incomplete final block is ignored.</param>
    /// <param name="channels">One or two channel lanes.</param>
    /// <param name="firstBlockIndex">Original absolute identity used in malformed-header diagnostics.</param>
    /// <param name="cancellationToken">Checked at every block and at completion.</param>
    /// <exception cref="ArgumentOutOfRangeException">Channels or absolute block identities are unsupported.</exception>
    /// <exception cref="InvalidDataException">An index exceeds 88 or a reserved byte is nonzero.</exception>
    public static void ValidateHeaders(ReadOnlySpan<byte> data, int channels, long firstBlockIndex = 0,
        CancellationToken cancellationToken = default)
    {
        if (channels is not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(nameof(channels), channels, "Xbox ADPCM supports 1 or 2 channels");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(firstBlockIndex);
        var blockAlign = BlockAlignPerChannel * channels;
        var blocks = data.Length / blockAlign;
        if (blocks > 0 && firstBlockIndex > long.MaxValue - (blocks - 1))
        {
            throw new ArgumentOutOfRangeException(nameof(firstBlockIndex));
        }

        for (var block = 0; block < blocks; block++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var channel = 0; channel < channels; channel++)
            {
                var header = block * blockAlign + channel * 4;
                var index = data[header + 2];
                if (index > MaximumStepIndex)
                {
                    throw new InvalidDataException(
                        $"Xbox ADPCM block {firstBlockIndex + block}, channel {channel} has invalid initial step index " +
                        $"{index} (expected 0..{MaximumStepIndex})");
                }

                var reserved = data[header + 3];
                if (reserved != 0)
                {
                    throw new InvalidDataException(
                        $"Xbox ADPCM block {firstBlockIndex + block}, channel {channel} has nonzero reserved byte 0x{reserved:X2}");
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Writes exact interleaved PCM16 for complete blocks and returns the sample count.</summary>
    /// <param name="data">Borrowed encoded window; trailing incomplete bytes are ignored.</param>
    /// <param name="channels">One or two channel lanes, retained in source order.</param>
    /// <param name="destination">Caller-owned space for all complete decoded blocks; excess space is untouched.</param>
    /// <param name="firstBlockIndex">Original first-block identity for diagnostics.</param>
    /// <param name="cancellationToken">Cancels validation and decoding at block boundaries.</param>
    /// <returns>The number of interleaved samples written, a multiple of 64 times channels.</returns>
    /// <exception cref="ArgumentException">The complete output does not fit the destination.</exception>
    public static int DecodeBlocks(ReadOnlySpan<byte> data, int channels, Span<short> destination,
        long firstBlockIndex = 0, CancellationToken cancellationToken = default)
    {
        ValidateHeaders(data, channels, firstBlockIndex, cancellationToken);
        var blockAlign = BlockAlignPerChannel * channels;
        var blocks = data.Length / blockAlign;
        var sampleCount = (long)blocks * SamplesPerBlock * channels;
        if (sampleCount > destination.Length)
        {
            throw new ArgumentException("The destination cannot hold all complete Xbox ADPCM blocks.",
                nameof(destination));
        }

        for (var block = 0; block < blocks; block++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var encoded = data.Slice(block * blockAlign, blockAlign);
            var output = destination.Slice(block * SamplesPerBlock * channels, SamplesPerBlock * channels);
            for (var channel = 0; channel < channels; channel++)
            {
                var predictor = (int)BinaryPrimitives.ReadInt16LittleEndian(encoded[(channel * 4)..]);
                var index = (int)encoded[channel * 4 + 2];
                output[channel] = (short)predictor;
                for (var frame = 1; frame < SamplesPerBlock; frame++)
                {
                    var nibbleIndex = frame - 1;
                    var byteIndex = nibbleIndex / 2;
                    var offset = 4 * channels + byteIndex / 4 * 4 * channels + channel * 4 + byteIndex % 4;
                    var value = encoded[offset];
                    var nibble = (nibbleIndex & 1) == 0 ? value & 15 : value >> 4;
                    var difference = ((2 * (nibble & 7) + 1) * StepTable[index]) >> 3;
                    predictor = Math.Clamp((nibble & 8) != 0 ? predictor - difference : predictor + difference,
                        short.MinValue, short.MaxValue);
                    index = Math.Clamp(index + IndexTable[nibble & 7], 0, MaximumStepIndex);
                    output[frame * channels + channel] = (short)predictor;
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return (int)sampleCount;
    }
}
