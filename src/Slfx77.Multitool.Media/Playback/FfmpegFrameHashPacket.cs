using System.Security.Cryptography;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>One decoded packet's exact timing, size and SHA-256 association with the raw byte pipe.</summary>
internal sealed class FfmpegFrameHashPacket
{
    private readonly byte[] _digest;

    /// <summary>Retains validated packet scalars and copies its fixed-size digest.</summary>
    /// <param name="header">The immutable admitted stream format.</param>
    /// <param name="decodeTimestamp">The signed integer decode timestamp in header units.</param>
    /// <param name="presentationTimestamp">The signed integer presentation timestamp in header units.</param>
    /// <param name="duration">The positive authored packet duration in the same units.</param>
    /// <param name="byteCount">The positive bounded raw packet length.</param>
    /// <param name="sha256">Exactly 64 admitted hexadecimal characters.</param>
    internal FfmpegFrameHashPacket(FfmpegFrameHashHeader header, long decodeTimestamp, long presentationTimestamp,
        long duration, int byteCount, string sha256)
    {
        Header = header;
        DecodeTimestamp = decodeTimestamp;
        PresentationTimestamp = presentationTimestamp;
        Duration = duration;
        ByteCount = byteCount;
        Sha256 = sha256;
        _digest = Convert.FromHexString(sha256);
    }

    /// <summary>The exact stream time base and decoded format.</summary>
    internal FfmpegFrameHashHeader Header { get; }

    /// <summary>The original signed integer decode timestamp.</summary>
    internal long DecodeTimestamp { get; }

    /// <summary>The original signed integer presentation timestamp.</summary>
    internal long PresentationTimestamp { get; }

    /// <summary>The original positive integer presentation duration; no frame-rate estimate is substituted.</summary>
    internal long Duration { get; }

    /// <summary>The exact number of associated bytes to read from the raw pipe.</summary>
    internal int ByteCount { get; }

    /// <summary>The original hexadecimal SHA-256 association.</summary>
    internal string Sha256 { get; }

    /// <summary>Converts the exact rational start to ticks by integer truncation toward zero.</summary>
    /// <returns>The presentation time at the TimeSpan boundary.</returns>
    /// <exception cref="OverflowException">The exact timestamp lies outside TimeSpan.</exception>
    internal TimeSpan GetPresentationTime()
    {
        return TimeSpan.FromTicks(ToTicks(PresentationTimestamp));
    }

    /// <summary>Converts the exact rational endpoint without overflowing a 64-bit timestamp sum.</summary>
    /// <returns>The exclusive presentation endpoint at the TimeSpan boundary.</returns>
    /// <exception cref="OverflowException">The exact endpoint lies outside TimeSpan.</exception>
    internal TimeSpan GetEndTime()
    {
        return TimeSpan.FromTicks(ToTicks((Int128)PresentationTimestamp + Duration));
    }

    /// <summary>Subtracts converted endpoints so contiguous non-tick-aligned samples do not accumulate rounding drift.</summary>
    /// <returns>The exact endpoint difference at the TimeSpan boundary.</returns>
    /// <exception cref="OverflowException">A timestamp, endpoint or interval lies outside TimeSpan.</exception>
    internal TimeSpan GetDuration()
    {
        return GetEndTime() - GetPresentationTime();
    }

    /// <summary>Verifies the exact bounded raw bytes before a decoder publishes the associated timing.</summary>
    /// <param name="payload">One complete packet read from the separate raw pipe.</param>
    /// <exception cref="InvalidDataException">The byte count or SHA-256 differs from the metadata pipe.</exception>
    internal void VerifyPayload(ReadOnlySpan<byte> payload)
    {
        if (payload.Length != ByteCount)
        {
            throw new InvalidDataException("FFmpeg raw packet length differs from framehash metadata.");
        }

        Span<byte> actual = stackalloc byte[32];
        SHA256.HashData(payload, actual);
        if (!CryptographicOperations.FixedTimeEquals(actual, _digest))
        {
            throw new InvalidDataException("FFmpeg raw packet checksum differs from framehash metadata.");
        }
    }

    /// <summary>Performs exact intermediate arithmetic and rounds only at the presentation boundary.</summary>
    /// <param name="units">An authored timestamp or timestamp-plus-duration.</param>
    /// <returns>Signed ticks truncated toward zero.</returns>
    private long ToTicks(Int128 units)
    {
        return checked((long)(units * Header.TimeBaseNumerator * TimeSpan.TicksPerSecond /
                              Header.TimeBaseDenominator));
    }
}
