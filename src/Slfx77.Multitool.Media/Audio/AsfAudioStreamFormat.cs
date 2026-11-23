// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Literal stream flags and the sixteen base WAVE-format bytes of an admitted ASF audio declaration.</summary>
/// <param name="StreamFlags">
///     The complete original stream-number/flags word, without interpreting reserved or encrypted
///     flags.
/// </param>
/// <param name="FormatTag">The original codec tag; a declaration does not establish decoder availability.</param>
/// <param name="Channels">The original unsigned channel count.</param>
/// <param name="SampleRate">The original unsigned sample rate, including values above Int32.MaxValue.</param>
/// <param name="AverageBytesPerSecond">The original unsigned average byte rate, without deriving or validating it.</param>
/// <param name="BlockAlign">The original codec block alignment, without assuming PCM frames.</param>
/// <param name="BitsPerSample">The original sample-width declaration, including zero for non-PCM formats.</param>
/// <remarks>Codec-specific extension bytes are not captured. Applications retain codec interpretation and track selection.</remarks>
public readonly record struct AsfAudioStreamFormat(
    ushort StreamFlags,
    ushort FormatTag,
    ushort Channels,
    uint SampleRate,
    uint AverageBytesPerSecond,
    ushort BlockAlign,
    ushort BitsPerSample)
{
    /// <summary>Gets the original seven-bit stream number independently of the retained flags.</summary>
    public byte StreamNumber => (byte)(StreamFlags & 0x7F);
}
