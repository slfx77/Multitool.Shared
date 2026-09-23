using System.Buffers.Binary;
using System.Globalization;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Streams selected FFmpeg tracks through the common decoder contract without creating a transcoded file.</summary>
/// <remarks>The enclosing decoded session serializes calls and retains the immutable input. Each selected track
/// has its own bounded process pipe so an audio request cannot deadlock behind unread video. Repositioning replays
/// the source and preserves original packet timestamps. Alternate tracks remain explicitly unadmitted.</remarks>
public sealed class FfmpegMediaDecoder : IDecodedMediaDecoder
{
    private const int MaximumVideoBytes = 64 * 1024 * 1024;
    private const int MaximumAudioBytes = 4 * 1024 * 1024;
    private readonly string _executable;
    private readonly string _inputPath;
    private readonly FfmpegMediaProbeTrack? _videoInfo;
    private readonly FfmpegMediaProbeTrack? _audioInfo;
    private FfmpegDecodedTrack? _video;
    private FfmpegDecodedTrack? _audio;
    private FfmpegDecodedPacket? _pendingVideo;
    private FfmpegDecodedPacket? _pendingAudio;
    private int _audioOffset;
    private long _audioFrames;
    private bool _ready;
    private bool _disposed;
    private Task? _retirement;
    private IAsyncDisposable? _failedTrackRetirement;

    /// <summary>Retains borrowed input identity before opening any selected decoder.</summary>
    private FfmpegMediaDecoder(string executable, string inputPath, FfmpegMediaProbeResult probe)
    {
        _executable = executable;
        _inputPath = inputPath;
        _videoInfo = Select(probe, DecodedMediaKind.Video);
        _audioInfo = Select(probe, DecodedMediaKind.Audio);
        Selection = new DecodedMediaTrackSelection(Id(_videoInfo), Id(_audioInfo));
        Description = new DecodedMediaDescription([], TimeSpan.Zero, probe.Duration, DecodedMediaSeekKind.Replay);
    }

    /// <inheritdoc />
    public DecodedMediaDescription Description { get; private set; }

    /// <inheritdoc />
    public DecodedMediaTrackSelection Selection { get; }

    /// <summary>Actually decodes the first selected packets before admitting the source; metadata recognition alone is insufficient.</summary>
    /// <param name="ffmpegPath">An explicit installed executable.</param>
    /// <param name="borrowedImmutableInputPath">Input retained unchanged until decoder disposal.</param>
    /// <param name="probe">Bounded metadata for exactly these bytes.</param>
    /// <param name="cancellationToken">Cancels admission and drains all started processes.</param>
    /// <returns>An owning decoder of its processes, or null when no audio/video track or a required decoder is available.</returns>
    public static async ValueTask<FfmpegMediaDecoder?> TryOpenAsync(string ffmpegPath, string borrowedImmutableInputPath,
        FfmpegMediaProbeResult probe, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(probe);
        var decoder = new FfmpegMediaDecoder(ffmpegPath, borrowedImmutableInputPath, probe);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (decoder._videoInfo is null && decoder._audioInfo is null) return null;
            await decoder.OpenTracksAsync(cancellationToken).ConfigureAwait(false);
            decoder.Description = decoder.Describe(probe);
            // Reuse the session's admission rather than maintaining a second format-validation policy.
            _ = DecodedMediaDescriptionValidation.Copy(decoder.Description, new DecodedMediaSessionLimits());
            decoder._ready = true;
            cancellationToken.ThrowIfCancellationRequested();
            return decoder;
        }
        catch (FfmpegDecoderUnavailableException unavailable)
        {
            await decoder.RetireAfterFailureAsync(unavailable).ConfigureAwait(false);
            if (unavailable.Data.Contains(IMediaDecoderProvider.PartialDecoderDataKey)) throw;
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
        catch (Exception failure)
        {
            await decoder.RetireAfterFailureAsync(failure).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc />
    public async ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        VerifyReady(cancellationToken);
        if (_video is null) return null;
        var packet = _pendingVideo ?? await _video.ReadAsync(cancellationToken).ConfigureAwait(false);
        _pendingVideo = null;
        if (packet is null) return null;
        var header = packet.Metadata.Header;
        return new VideoFrame(new DecodedImage(header.Width!.Value, header.Height!.Value, packet.Bytes),
            packet.Metadata.GetPresentationTime(), packet.Metadata.GetDuration());
    }

    /// <inheritdoc />
    public async ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        VerifyReady(cancellationToken);
        if (_audio is null) return new DecodedAudioReadResult(0, 0, Description.TimelineOrigin);
        var format = AudioFormat();
        if (samples.Length == 0 || samples.Length % format.Channels != 0)
            throw new ArgumentException("Audio reads require a nonempty complete-channel buffer.", nameof(samples));
        _pendingAudio ??= await _audio.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (_pendingAudio is null) return new DecodedAudioReadResult(_audioFrames, 0, Description.TimelineOrigin);
        var packet = _pendingAudio;
        var packetFrames = AudioFrameCount(packet, format);
        var count = Math.Min(samples.Length / format.Channels, packetFrames - _audioOffset);
        var timestamp = AudioTimestamp(packet, _audioOffset, format.SampleRate);
        var source = packet.Bytes.AsSpan(_audioOffset * format.Channels * sizeof(float), count * format.Channels * sizeof(float));
        for (var index = 0; index < count * format.Channels; index++)
            samples.Span[index] = BinaryPrimitives.ReadSingleLittleEndian(source.Slice(index * sizeof(float), sizeof(float)));
        var result = new DecodedAudioReadResult(_audioFrames, count, timestamp);
        _audioFrames = checked(_audioFrames + count);
        _audioOffset += count;
        if (_audioOffset == packetFrames) { _pendingAudio = null; _audioOffset = 0; }
        return result;
    }

    /// <inheritdoc />
    public async ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(request);
        if (request.Selection != Selection)
            throw new NotSupportedException("This decoder admits its initial audio/video selection only.");
        if (request.Position < Description.TimelineOrigin) throw new ArgumentOutOfRangeException(nameof(request));
        _ready = false;
        await CloseTracksAsync().ConfigureAwait(false);
        try
        {
            await OpenTracksAsync(cancellationToken).ConfigureAwait(false);
            while (_pendingVideo is { } video && video.Metadata.GetEndTime() <= request.Position)
                _pendingVideo = await _video!.ReadAsync(cancellationToken).ConfigureAwait(false);
            if (_audio is not null)
            {
                var format = AudioFormat();
                while (_pendingAudio is { } audio)
                {
                    var count = AudioFrameCount(audio, format);
                    var first = AudioTimestamp(audio, 0, format.SampleRate);
                    var delta = request.Position - first;
                    var skip = delta <= TimeSpan.Zero ? 0 : checked((long)(((Int128)delta.Ticks * format.SampleRate +
                        TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond));
                    if (skip < count)
                    {
                        _audioOffset = (int)skip;
                        _audioFrames = checked(_audioFrames + skip);
                        break;
                    }
                    _audioFrames = checked(_audioFrames + count);
                    _pendingAudio = await _audio.ReadAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            _ready = true;
            return new DecodedMediaPosition(request.Position, Selection);
        }
        catch (Exception failure)
        {
            _failedTrackRetirement = failure.Data["FfmpegDecodedTrack.Retirement"] as IAsyncDisposable;
            try { await CloseTracksAsync().ConfigureAwait(false); }
            catch (Exception retirement) { throw new AggregateException(failure, retirement); }
            throw;
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _disposed = true;
        if (_retirement is null || _retirement.IsFaulted || _retirement.IsCanceled) _retirement = CloseTracksAsync();
        return new ValueTask(_retirement);
    }

    /// <summary>Keeps partial process owners reachable when failed admission cannot yet drain its borrowed input.</summary>
    private async Task RetireAfterFailureAsync(Exception failure)
    {
        _failedTrackRetirement = failure.Data["FfmpegDecodedTrack.Retirement"] as IAsyncDisposable;
        try { await DisposeAsync().ConfigureAwait(false); }
        catch (Exception retirement)
        {
            failure.Data[IMediaDecoderProvider.PartialDecoderDataKey] = this;
            failure.Data["FfmpegMediaDecoder.CleanupFailure"] = retirement;
        }
    }

    /// <summary>Starts at most one bounded child per selected kind and retains their verified initial packets.</summary>
    private async Task OpenTracksAsync(CancellationToken cancellationToken)
    {
        if (_videoInfo is not null)
        {
            _video = await FfmpegDecodedTrack.OpenAsync(_executable, _inputPath, _videoInfo, MaximumVideoBytes,
                cancellationToken).ConfigureAwait(false);
            _pendingVideo = await _video.ReadAsync(cancellationToken).ConfigureAwait(false);
        }
        if (_audioInfo is not null)
        {
            _audio = await FfmpegDecodedTrack.OpenAsync(_executable, _inputPath, _audioInfo, MaximumAudioBytes,
                cancellationToken).ConfigureAwait(false);
            _pendingAudio = await _audio.ReadAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Drains both selected processes before releasing any borrowed input or buffered packet.</summary>
    private async Task CloseTracksAsync()
    {
        List<Exception>? failures = null;
        try
        {
            if (_failedTrackRetirement is not null) await _failedTrackRetirement.DisposeAsync().ConfigureAwait(false);
            _failedTrackRetirement = null;
        }
        catch (Exception error) { (failures ??= []).Add(error); }
        try { if (_video is not null) await _video.DisposeAsync().ConfigureAwait(false); }
        catch (Exception error) { (failures ??= []).Add(error); }
        try { if (_audio is not null) await _audio.DisposeAsync().ConfigureAwait(false); }
        catch (Exception error) { (failures ??= []).Add(error); }
        if (failures is not null) throw new AggregateException(failures);
        _video = null;
        _audio = null;
        _pendingVideo = null;
        _pendingAudio = null;
        _audioOffset = 0;
        _audioFrames = 0;
    }

    /// <summary>Creates format metadata only from admitted output headers while retaining unselected source occurrences.</summary>
    private DecodedMediaDescription Describe(FfmpegMediaProbeResult probe)
    {
        var tracks = new List<DecodedMediaTrack>();
        foreach (var track in probe.Tracks.Where(static item => item.Kind is not null))
        {
            var cursor = track == _videoInfo ? _video : track == _audioInfo ? _audio : null;
            var header = cursor?.Header;
            tracks.Add(new DecodedMediaTrack(Id(track)!, track.Kind!.Value, track.CodecName ?? "unknown", header is not null,
                header is null ? "Track was not admitted by this playback selection." : null,
                NativeIndex: track.StreamIndex, Video: header?.MediaType == "video" ? VideoFormat(header) : null,
                Audio: header?.MediaType == "audio" ? new DecodedAudioFormat(header.SampleRate!.Value,
                    track.Channels ?? throw new InvalidDataException("Decoded audio has no declared channel count.")) : null));
        }
        var starts = new[] { _pendingVideo?.Metadata.GetPresentationTime(), _pendingAudio?.Metadata.GetPresentationTime() }
            .Where(static value => value.HasValue).Select(static value => value!.Value).ToArray();
        var origin = starts.Length > 0 ? starts.Min() : probe.StartTime ?? TimeSpan.Zero;
        return new DecodedMediaDescription(tracks.AsReadOnly(), origin, probe.Duration, DecodedMediaSeekKind.Replay);
    }

    /// <summary>Preserves the actual output canvas and rational aspect as a reduced integer display rectangle.</summary>
    private static DecodedVideoFormat VideoFormat(FfmpegFrameHashHeader header)
    {
        var width = header.Width!.Value;
        var height = header.Height!.Value;
        if (header.SampleAspectNumerator is not > 0 || header.SampleAspectDenominator is not > 0)
            return new DecodedVideoFormat(width, height, width, height);
        var numerator = header.SampleAspectNumerator.Value;
        var denominator = header.SampleAspectDenominator.Value;
        var displayWidth = checked((long)width * numerator);
        var displayHeight = checked((long)height * denominator);
        var divisor = GreatestCommonDivisor(displayWidth, displayHeight);
        return new DecodedVideoFormat(width, height, checked((int)(displayWidth / divisor)),
            checked((int)(displayHeight / divisor)), (numerator, denominator));
    }

    /// <summary>Finds the selected audio's verified normalized format.</summary>
    private DecodedAudioFormat AudioFormat() => Description.Tracks.Single(item => item.Id == Selection.AudioTrackId).Audio!;

    /// <summary>Validates whole interleaved frames and exact PCM timing rather than guessing from packet size alone.</summary>
    private static int AudioFrameCount(FfmpegDecodedPacket packet, DecodedAudioFormat format)
    {
        var stride = checked(format.Channels * sizeof(float));
        if (packet.Bytes.Length % stride != 0) throw new InvalidDataException("FFmpeg PCM packet has a partial channel frame.");
        var count = packet.Bytes.Length / stride;
        if ((Int128)packet.Metadata.Duration * packet.Metadata.Header.TimeBaseNumerator * format.SampleRate !=
            (Int128)count * packet.Metadata.Header.TimeBaseDenominator)
            throw new InvalidDataException("FFmpeg PCM packet duration differs from its complete sample count.");
        return count;
    }

    /// <summary>Converts packet time plus a PCM offset once, avoiding independently rounded timestamp drift.</summary>
    private static TimeSpan AudioTimestamp(FfmpegDecodedPacket packet, int frameOffset, int sampleRate)
    {
        var clock = packet.Metadata.Header;
        var numerator = (Int128)packet.Metadata.PresentationTimestamp * clock.TimeBaseNumerator * sampleRate +
            (Int128)frameOffset * clock.TimeBaseDenominator;
        return TimeSpan.FromTicks(checked((long)(numerator * TimeSpan.TicksPerSecond /
            ((Int128)clock.TimeBaseDenominator * sampleRate))));
    }

    /// <summary>Chooses the first declared default, otherwise the first actual occurrence of the requested kind.</summary>
    private static FfmpegMediaProbeTrack? Select(FfmpegMediaProbeResult probe, DecodedMediaKind kind) =>
        probe.Tracks.FirstOrDefault(item => item.Kind == kind && item.IsDefault == true) ??
        probe.Tracks.FirstOrDefault(item => item.Kind == kind);

    /// <summary>Uses the absolute stream index as a stable identity within these retained input bytes.</summary>
    private static string? Id(FfmpegMediaProbeTrack? track) => track is null ? null :
        "stream:" + track.StreamIndex.ToString(CultureInfo.InvariantCulture);

    /// <summary>Reduces positive display dimensions without floating-point rounding.</summary>
    private static long GreatestCommonDivisor(long left, long right)
    {
        while (right != 0) (left, right) = (right, left % right);
        return left;
    }

    /// <summary>Rejects reads after cancellation, retirement or an incomplete coordinated seek.</summary>
    private void VerifyReady(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_ready) throw new InvalidOperationException("A successful coordinated seek is required before reading.");
    }
}
