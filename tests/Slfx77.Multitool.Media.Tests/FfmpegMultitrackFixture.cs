using System.IO.Compression;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Owns a tiny synthetic Matroska with two lossless videos and distinct mono/stereo PCM soundtracks.</summary>
/// <remarks>
///     Independently authored RGBA and PCM16 inputs were muxed with FFmpeg. Video 0 is 4x4 red/green at
///     2.000/2.250 seconds; default video 2 is 6x4 blue/yellow at 2.250/2.500 seconds. Every video frame lasts 250 ms.
///     Mono audio 1 has 3,000 samples of +0.25 at 8 kHz beginning at 2.125 seconds. Default stereo audio 3 has
///     2,000 frames of (-0.5,+0.5) at 8 kHz beginning at 2.500 seconds. No external media or game data is included.
/// </remarks>
internal static class FfmpegMultitrackFixture
{
    private const int Length = 15631;

    private const string Compressed =
        "H4sIAAAAAAAC/5Nyvb94sVNbI6PTdyD+1Mji9LmRw6mpIzexpCi/ODvRqR0o1NrIJBHckM7IAAI2twV9Z5cc2N8SEarV7ru7O3h1i6jnyrTgNY0LITyxkHXZQN573909QJ5QyOH04DVNTCshXJng3UDJJpvVbyCmMQQzUB+A3HNyf8uTev18resbm/mdHHwbenwSy9LMjPUM9QwNDMMdUbjFSybsjny1/9/STFFm3R3zaz12Bbl0djgsrQGbBvKP45b9LWpOz2rWQV3dcr2RsfhoR0h4153ql2oMcxoZlLbOaS7NS+loZGhrC4t3cwszbG5kVH7c3ML3bFPDgxkbGll2NbLMamQK2dTIErqhI3RjI0Pozkam0HeNDLCgYGJgSF60KkzyxYTeP3/2SHsar3u3a9W+Vi2/3z/cz2yo3m2VeWdLiXz8/i6eqvvyE+44wxzjcr2RCeiYwL17UlbINuigOqbXMT7A2Vff0y9E38czpLmR6eHE+Y2MWzsc9juANSelNAqAHAEzrPF6IzPQsOL1kxcwzWxvRhiGw1tsNPOW4/VGFqBLAp79Plk7eeJNJJdg9RMTpp9Aac+xa39LwCnNqcXF85MPNKSfmOm6uN3Vz9nfxTXIpR01FRRfTj7QnYyI1fQT85AVTwQqToYpVkhLKzNMP7HQdXGHS2iQY4inv59L+2QDAysQMtIzNYAChuLiGxBTYdGTfmIxsqnTUEwtSM6NLzY0y0klzmiog2GRRYGDzU0xHAwLeEodjDBa3nlbaUXO/pa53P0Bz5vYLyx+1MjA0PBXm4HxGAPzSwcFBjujygkMDPwMoutEme2WYghzL9/tOedmMpq4AEOoEne8oFADhjhv91zLxS4sTQy1DQwKo3AUjsKRCsHFwN7RYmAUjsKRXAyca2T4xVC7mj+Iy9H91bYLDAxcDHNvhwraLUUWOXgvvgPYzkAIcTNsn5I/CdjEQBb6wsEavPhRM8MvSAvGW4Gh1oChJtXyE6ipImXrzwVuwaAKs5g8dIC0YJDFBRiiNgaGQVowqOJMEscNwEXX39GiaxSOwhHegmG0HS0GRuEoHOnFwOh4xigchSO6GHAuaWIcHc8YhaOQrtnuUjPjF+D4AfNVxwt/z1/d/QI0EHAg+Kq33VIUoY5DNRrAfj6SGA8D3/UnDcA+PorY6opivcUeLC2MXxoYDjA4jOJRPIpH8SgexaN4ZGFQM4DJZLQZMIpH8SgexaN4FI/UZkDJaDNgFI/iUTyKR/EoHonNAHeXFqYto82AUTyKR/EoHsWjmAwM2m68en9LzrLQr7snbAZuOdzeBdzn/LGJxfJDI9fuiZubOE5t7/7eyAwWaeI4AwCfHHFhDz0AAA==";

    /// <summary>Expands exactly one bounded fixture and optionally marks one PCM occurrence as a valid unsupported codec.</summary>
    /// <param name="unsupportedAudioIndex">Absolute source audio index 1 or 3, or null to retain both PCM codecs.</param>
    /// <returns>A new owned 15,631-byte Matroska container.</returns>
    internal static byte[] Create(int? unsupportedAudioIndex = null)
    {
        if (unsupportedAudioIndex is not (null or 1 or 3))
        {
            throw new ArgumentOutOfRangeException(nameof(unsupportedAudioIndex));
        }

        using var source = new MemoryStream(Convert.FromBase64String(Compressed));
        using var gzip = new GZipStream(source, CompressionMode.Decompress);
        var bytes = new byte[Length];
        gzip.ReadExactly(bytes);
        if (gzip.ReadByte() != -1)
        {
            throw new InvalidDataException("The bounded multitrack fixture has excess output.");
        }

        if (unsupportedAudioIndex is { } index)
        {
            var offset = index == 1 ? 482 : 694;
            if (!bytes.AsSpan(offset, 13).SequenceEqual("A_PCM/INT/LIT"u8))
            {
                throw new InvalidDataException("The multitrack fixture's audio codec identity changed.");
            }

            "A_UNSUPPORTED"u8.CopyTo(bytes.AsSpan(offset, 13));
        }

        return bytes;
    }
}
