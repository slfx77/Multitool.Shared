using System.Globalization;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Parses bounded stderr chunks into exact framehash metadata while the caller drains the separate raw pipe.</summary>
/// <remarks>
///     Authored from https://ffmpeg.org/ffmpeg-formats.html#framehash and generated version-two fixtures.
///     No FFmpeg implementation is incorporated. Ordinary diagnostic lines are left to the process owner's bounded
///     diagnostic buffer.
///     Use the framehash tee sink before the raw sink so packet metadata is available before a large raw write blocks.
/// </remarks>
internal sealed class FfmpegFrameHashParser
{
    private readonly FfmpegFrameHashHeaderBuilder _builder = new();
    private readonly char[] _line;
    private readonly int _maximumPacketBytes;
    private readonly Func<FfmpegFrameHashHeader, CancellationToken, ValueTask> _onHeader;
    private readonly Func<FfmpegFrameHashPacket, CancellationToken, ValueTask> _onPacket;
    private int _busy;
    private bool _completed;
    private bool _failed;
    private FfmpegFrameHashHeader? _header;
    private int _lineLength;

    /// <summary>Reserves one bounded line buffer; metadata callbacks may apply bounded channel backpressure.</summary>
    /// <param name="maximumPacketBytes">The positive maximum admitted raw packet size.</param>
    /// <param name="onHeader">Called once after complete header admission, before any packet.</param>
    /// <param name="onPacket">Called in stream order with exact packet associations.</param>
    /// <param name="maximumLineCharacters">A fixed line bound between 128 and 65536 characters.</param>
    /// <exception cref="ArgumentException">A callback or bound is invalid.</exception>
    internal FfmpegFrameHashParser(int maximumPacketBytes,
        Func<FfmpegFrameHashHeader, CancellationToken, ValueTask> onHeader,
        Func<FfmpegFrameHashPacket, CancellationToken, ValueTask> onPacket, int maximumLineCharacters = 4096)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPacketBytes);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumLineCharacters, 128);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumLineCharacters, 65536);
        ArgumentNullException.ThrowIfNull(onHeader);
        ArgumentNullException.ThrowIfNull(onPacket);
        _maximumPacketBytes = maximumPacketBytes;
        _onHeader = onHeader;
        _onPacket = onPacket;
        _line = new char[maximumLineCharacters];
    }

    /// <summary>Whether any protocol header or packet was observed, distinguishing decoder absence from malformed framing.</summary>
    internal bool HasProtocolData { get; private set; }

    /// <summary>Consumes arbitrarily split chunks without retaining the caller's memory after completion.</summary>
    /// <param name="text">Borrowed stderr characters, valid until this operation returns.</param>
    /// <param name="cancellationToken">Cancels parsing and blocked publication; callbacks receive the same token.</param>
    /// <returns>Completion after all full lines in this chunk have been admitted and published.</returns>
    /// <exception cref="InvalidDataException">A line exceeds the fixed bound or packet metadata is malformed.</exception>
    /// <exception cref="NotSupportedException">Metadata carries an unrepresented format, stream or side-data field.</exception>
    /// <exception cref="InvalidOperationException">The parser is terminal or another caller is using it.</exception>
    internal async ValueTask AppendAsync(ReadOnlyMemory<char> text, CancellationToken cancellationToken = default)
    {
        Enter();
        try
        {
            for (var index = 0; index < text.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var value = text.Span[index];
                if (value == '\n')
                {
                    var line = new string(_line, 0, _lineLength).Trim();
                    _lineLength = 0;
                    await ReadLineAsync(line, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    if (_lineLength == _line.Length)
                    {
                        throw new InvalidDataException("FFmpeg framehash stderr line exceeds its fixed bound.");
                    }

                    _line[_lineLength++] = value;
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
        catch
        {
            _failed = true;
            throw;
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    /// <summary>Marks native stderr EOF only after all published metadata callbacks have completed.</summary>
    /// <exception cref="InvalidDataException">The final line or required header is incomplete.</exception>
    /// <exception cref="InvalidOperationException">The parser is terminal or a callback remains active.</exception>
    internal void Complete()
    {
        Enter();
        try
        {
            if (_lineLength != 0 || _header is null)
            {
                throw new InvalidDataException("FFmpeg framehash ended with incomplete metadata.");
            }

            _completed = true;
        }
        catch
        {
            _failed = true;
            throw;
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    /// <summary>Separates admitted protocol lines from ordinary diagnostics without changing process diagnostics.</summary>
    /// <param name="line">One bounded trimmed line.</param>
    /// <param name="token">The caller's cancellation and publication lifetime.</param>
    /// <returns>Completion after any associated callback drains.</returns>
    private async ValueTask ReadLineAsync(string line, CancellationToken token)
    {
        if (line.Length == 0)
        {
            return;
        }

        if (line.StartsWith('#'))
        {
            HasProtocolData = true;
            if (_header is not null)
            {
                throw new InvalidDataException("FFmpeg framehash header changed after packet admission.");
            }

            if (line.StartsWith("#stream#", StringComparison.Ordinal))
            {
                if (line.Replace(" ", "", StringComparison.Ordinal) != "#stream#,dts,pts,duration,size,hash")
                {
                    throw new NotSupportedException("FFmpeg framehash packet columns are not represented.");
                }

                _header = _builder.Build(_maximumPacketBytes);
                await _onHeader(_header, token).ConfigureAwait(false);
            }
            else
            {
                _builder.Add(line);
            }

            return;
        }

        var comma = line.IndexOf(',');
        if (comma < 0 || !(char.IsAsciiDigit(line[0]) || line[0] is '-' or '+' ||
                           line.StartsWith("N/A,", StringComparison.Ordinal)))
        {
            return;
        }

        HasProtocolData = true;
        var packet = ReadPacket(line);
        await _onPacket(packet, token).ConfigureAwait(false);
    }

    /// <summary>Validates six exact packet fields without accepting unknown durations, side data or another selected stream.</summary>
    /// <param name="line">A complete bounded packet line.</param>
    /// <returns>The immutable packet association; no raw payload is allocated here.</returns>
    private FfmpegFrameHashPacket ReadPacket(string line)
    {
        if (_header is null)
        {
            throw new InvalidDataException("FFmpeg framehash packet precedes its complete header.");
        }

        var fields = line.Split(',', 7, StringSplitOptions.TrimEntries);
        if (fields.Length != 6)
        {
            throw new NotSupportedException("FFmpeg framehash packet side data or columns are not represented.");
        }

        if (fields[0] != "0")
        {
            throw new NotSupportedException("FFmpeg framehash requires exactly selected output stream zero.");
        }

        var dts = Signed(fields[1]);
        var pts = Signed(fields[2]);
        var duration = Signed(fields[3]);
        if (duration <= 0)
        {
            throw new InvalidDataException("FFmpeg framehash packet duration is absent or nonpositive.");
        }

        if (!int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out var size) || size <= 0 ||
            size > _maximumPacketBytes)
        {
            throw new InvalidDataException("FFmpeg framehash packet exceeds its decoded byte budget.");
        }

        if ((_header.MediaType == "video" && size != (long)_header.Width!.Value * _header.Height!.Value * 4) ||
            (_header.MediaType == "audio" && size % sizeof(float) != 0))
        {
            throw new InvalidDataException("FFmpeg framehash packet does not match the admitted raw sample format.");
        }

        if (fields[5].Length != 64 || !fields[5].All(char.IsAsciiHexDigit))
        {
            throw new InvalidDataException("FFmpeg framehash requires one complete SHA256 digest.");
        }

        return new FfmpegFrameHashPacket(_header, dts, pts, duration, size, fields[5]);
    }

    /// <summary>Reads signed source time units without locale-dependent formatting or floating-point rounding.</summary>
    /// <param name="text">The exact bounded numeric field.</param>
    /// <returns>The authored signed integer.</returns>
    private static long Signed(string text)
    {
        return long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidDataException("FFmpeg framehash requires exact integer timestamps and durations.");
    }

    /// <summary>Rejects concurrent parsing and any reuse after EOF, malformed input, cancellation or callback failure.</summary>
    private void Enter()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
        {
            throw new InvalidOperationException("FFmpeg framehash parser is already in use.");
        }

        if (!_completed && !_failed)
        {
            return;
        }

        Volatile.Write(ref _busy, 0);
        throw new InvalidOperationException("FFmpeg framehash parser is terminal.");
    }
}
