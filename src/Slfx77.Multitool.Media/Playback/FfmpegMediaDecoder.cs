using System.Buffers.Binary;
using System.Globalization;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Streams selected FFmpeg tracks through the common decoder contract without creating a transcoded file.</summary>
/// <remarks>
///     The enclosing decoded session serializes calls and retains the immutable input. Each selected track
///     has its own bounded process pipe so an audio request cannot deadlock behind unread video. Repositioning replays
///     the source and preserves original packet timestamps. Alternate occurrences are verified sequentially before
///     exposure, and changing selection retains the source's original common timeline.
/// </remarks>
public sealed class FfmpegMediaDecoder : IDecodedMediaDecoder, IAudioAnalysisIdentityProvider,
    IVideoAnalysisIdentityProvider
{
    private const int MaximumVideoBytes = 64 * 1024 * 1024;
    private const int MaximumAudioBytes = 4 * 1024 * 1024;
    private readonly (long Length, long WriteTicks)? _analysisExecutableStamp;
    private readonly string? _analysisFormatName;
    private readonly string _executable;
    private readonly string _inputPath;
    private readonly Dictionary<string, FfmpegAdmittedTrack> _tracks = new(StringComparer.Ordinal);
    private FfmpegDecodedTrack? _audio;
    private long _audioFrames;
    private int _audioOffset;
    private bool _disposed;
    private IAsyncDisposable? _failedTrackRetirement;
    private FfmpegDecodedPacket? _pendingAudio;
    private FfmpegDecodedPacket? _pendingVideo;
    private bool _ready;
    private Task? _retirement;
    private FfmpegDecodedTrack? _video;

    /// <summary>Retains borrowed input identity before opening any selected decoder.</summary>
    private FfmpegMediaDecoder(string executable, string inputPath, FfmpegMediaProbeResult probe)
    {
        _executable = executable;
        _inputPath = inputPath;
        _analysisFormatName = probe.FormatName;
        _analysisExecutableStamp = FfmpegAnalysisIdentity.CaptureExecutableStamp(executable);
        Selection = new DecodedMediaTrackSelection(Id(Select(probe, DecodedMediaKind.Video)),
            Id(Select(probe, DecodedMediaKind.Audio)));
        Description = new DecodedMediaDescription([], TimeSpan.Zero, probe.Duration, DecodedMediaSeekKind.Replay);
    }

    /// <inheritdoc />
    public DecodedMediaDescription Description { get; private set; }

    /// <inheritdoc />
    public DecodedMediaTrackSelection Selection { get; private set; }

    /// <summary>
    ///     Optionally fingerprints this admitted static executable and self-contained source format without reading or
    ///     seeking media.
    /// </summary>
    /// <param name="cancellationToken">Cancels bounded executable hashing and version discovery before waveform scanning.</param>
    /// <returns>A complete supported implementation identity, or null when persistence cannot be established.</returns>
    /// <remarks>
    ///     The owning analysis session serializes this call. Missing dependencies or changed executable evidence
    ///     disable caching without changing media selection, sample queues, or the original description.
    /// </remarks>
    public ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_disposed || !_ready || Selection.AudioTrackId is null)
        {
            return ValueTask.FromResult<AudioWaveformCacheKey?>(null);
        }

        return FfmpegAudioAnalysisIdentity.ReadAsync(_executable, _analysisFormatName, _analysisExecutableStamp,
            cancellationToken);
    }

    /// <inheritdoc />
    /// <summary>Returns the pending or next normalized video packet with its source presentation time and duration.</summary>
    /// <param name="cancellationToken">Checked before reading and passed to the selected video track.</param>
    /// <returns>A decoded frame, or null for no selected video or the end of its stream.</returns>
    /// <remarks>Reads require a ready decoder; the enclosing session serializes access.</remarks>
    public async ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        VerifyReady(cancellationToken);
        if (_video is null)
        {
            return null;
        }

        var packet = _pendingVideo ?? await _video.ReadAsync(cancellationToken).ConfigureAwait(false);
        _pendingVideo = null;
        if (packet is null)
        {
            return null;
        }

        var header = packet.Metadata.Header;
        return new VideoFrame(new DecodedImage(header.Width!.Value, header.Height!.Value, packet.Bytes),
            packet.Metadata.GetPresentationTime(), packet.Metadata.GetDuration());
    }

    /// <inheritdoc />
    /// <summary>Copies complete interleaved PCM frames from one pending packet while retaining any unread remainder.</summary>
    /// <param name="samples">A nonempty destination aligned to the selected audio channel count.</param>
    /// <param name="cancellationToken">Checked before reading and passed to the selected audio track.</param>
    /// <returns>The decoded frame range and packet-derived timestamp, or a zero count when no audio remains.</returns>
    /// <remarks>
    ///     No selected audio returns a zero count before destination validation; packet offsets advance only for copied
    ///     frames.
    /// </remarks>
    public async ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        VerifyReady(cancellationToken);
        if (_audio is null)
        {
            return new DecodedAudioReadResult(0, 0, Description.TimelineOrigin);
        }

        var format = AudioFormat();
        if (samples.Length == 0 || samples.Length % format.Channels != 0)
        {
            throw new ArgumentException("Audio reads require a nonempty complete-channel buffer.", nameof(samples));
        }

        _pendingAudio ??= await _audio.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (_pendingAudio is null)
        {
            return new DecodedAudioReadResult(_audioFrames, 0, Description.TimelineOrigin);
        }

        var packet = _pendingAudio;
        var packetFrames = AudioFrameCount(packet, format);
        var count = Math.Min(samples.Length / format.Channels, packetFrames - _audioOffset);
        var timestamp = AudioTimestamp(packet, _audioOffset, format.SampleRate);
        var source = packet.Bytes.AsSpan(_audioOffset * format.Channels * sizeof(float),
            count * format.Channels * sizeof(float));
        for (var index = 0; index < count * format.Channels; index++)
        {
            samples.Span[index] =
                BinaryPrimitives.ReadSingleLittleEndian(source.Slice(index * sizeof(float), sizeof(float)));
        }

        var result = new DecodedAudioReadResult(_audioFrames, count, timestamp);
        _audioFrames = checked(_audioFrames + count);
        _audioOffset += count;
        if (_audioOffset == packetFrames)
        {
            _pendingAudio = null;
            _audioOffset = 0;
        }

        return result;
    }

    /// <inheritdoc />
    /// <summary>Retires the old track processes and replays the requested selection to the common timeline position.</summary>
    /// <param name="request">The admitted tracks and requested position at or after the timeline origin.</param>
    /// <param name="cancellationToken">Cancels replacement admission and replay after the previous tracks retire.</param>
    /// <returns>The aligned position, including complete-PCM-frame rounding, and the successfully selected tracks.</returns>
    /// <remarks>
    ///     A failed seek leaves the decoder unready and retains any process owner whose cleanup failed for later
    ///     retirement.
    /// </remarks>
    public async ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(request);
        DecodedMediaDescriptionValidation.Selection(Description, request.Selection);
        if (request.Position < Description.TimelineOrigin)
        {
            throw new ArgumentOutOfRangeException(nameof(request));
        }

        _ready = false;
        try
        {
            // Replacement never overlaps the old selection's process or borrowed-input users.
            await CloseTracksAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await OpenTracksAsync(request.Selection, cancellationToken).ConfigureAwait(false);
            var actualPosition = request.Position;
            if (_audio is not null)
            {
                var format = AudioFormat(request.Selection);
                while (_pendingAudio is { } audio)
                {
                    var count = AudioFrameCount(audio, format);
                    var first = AudioTimestamp(audio, 0, format.SampleRate);
                    var delta = request.Position - first;
                    var skip = delta <= TimeSpan.Zero
                        ? 0
                        : checked((long)(((Int128)delta.Ticks * format.SampleRate +
                            TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond));
                    if (skip < count)
                    {
                        _audioOffset = (int)skip;
                        _audioFrames = checked(_audioFrames + skip);
                        // Keep deliberate source gaps, but report the actual complete PCM frame inside audio.
                        actualPosition = delta > TimeSpan.Zero
                            ? AudioTimestamp(audio, _audioOffset, format.SampleRate)
                            : request.Position;
                        break;
                    }

                    _audioFrames = checked(_audioFrames + count);
                    _pendingAudio = await _audio.ReadAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            // PCM rounding can cross a video boundary, so select the covering frame after establishing the clock.
            while (_pendingVideo is { } video && video.Metadata.GetEndTime() <= actualPosition)
            {
                _pendingVideo = await _video!.ReadAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            Selection = request.Selection;
            _ready = true;
            return new DecodedMediaPosition(actualPosition, Selection);
        }
        catch (Exception failure)
        {
            RetainFailedTrack(failure);
            try
            {
                await CloseTracksAsync().ConfigureAwait(false);
            }
            catch (Exception retirement)
            {
                failure.Data["FfmpegMediaDecoder.CleanupFailure"] = retirement;
            }

            throw;
        }
    }

    /// <inheritdoc />
    /// <summary>Rejects subsequent decoder work and retires active or partially failed track processes.</summary>
    /// <returns>The shared current retirement attempt, or a new attempt after a previous fault or cancellation.</returns>
    public ValueTask DisposeAsync()
    {
        _disposed = true;
        if (_retirement is null || _retirement.IsFaulted || _retirement.IsCanceled)
        {
            _retirement = CloseTracksAsync();
        }

        return new ValueTask(_retirement);
    }

    /// <summary>
    ///     Identifies this selected video's actual admitted decoder and normalized RGBA conversion without reading
    ///     frames.
    /// </summary>
    /// <param name="cancellationToken">
    ///     Cancels bounded executable hashing and runtime inspection while the session retains
    ///     ownership.
    /// </param>
    /// <returns>A complete pixel-decoder key, or null when optional persistence cannot be established.</returns>
    public ValueTask<ThumbnailCacheKey?> GetVideoAnalysisIdentityAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_disposed || !_ready || Selection.VideoTrackId is null)
        {
            return ValueTask.FromResult<ThumbnailCacheKey?>(null);
        }

        return FfmpegVideoAnalysisIdentity.ReadAsync(_executable, _analysisFormatName, _analysisExecutableStamp,
            cancellationToken);
    }

    /// <summary>
    ///     Verifies every candidate's decoded output before exposure; a required unavailable default permits provider
    ///     fallback.
    /// </summary>
    /// <param name="ffmpegPath">An explicit installed executable.</param>
    /// <param name="borrowedImmutableInputPath">Input retained unchanged until decoder disposal.</param>
    /// <param name="probe">Bounded metadata for exactly these bytes.</param>
    /// <param name="cancellationToken">Cancels admission and drains all started processes.</param>
    /// <returns>An owning decoder of its processes, or null when no audio/video track or a required decoder is available.</returns>
    public static async ValueTask<FfmpegMediaDecoder?> TryOpenAsync(string ffmpegPath,
        string borrowedImmutableInputPath,
        FfmpegMediaProbeResult probe, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(probe);
        var decoder = new FfmpegMediaDecoder(ffmpegPath, borrowedImmutableInputPath, probe);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (decoder.Selection.VideoTrackId is null && decoder.Selection.AudioTrackId is null)
            {
                return null;
            }

            await decoder.AdmitTracksAsync(probe, cancellationToken).ConfigureAwait(false);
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
            if (unavailable.Data.Contains(IMediaDecoderProvider.PartialDecoderDataKey))
            {
                throw;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
        catch (Exception failure)
        {
            await decoder.RetireAfterFailureAsync(failure).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Keeps partial process owners reachable when failed admission cannot yet drain its borrowed input.</summary>
    private async Task RetireAfterFailureAsync(Exception failure)
    {
        RetainFailedTrack(failure);
        try
        {
            await DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception retirement)
        {
            failure.Data[IMediaDecoderProvider.PartialDecoderDataKey] = this;
            failure.Data["FfmpegMediaDecoder.CleanupFailure"] = retirement;
        }
    }

    /// <summary>Verifies alternates one at a time, then retains the initial required pair, with at most two live children.</summary>
    /// <param name="probe">The bounded ordered source occurrences.</param>
    /// <param name="cancellationToken">Cancels admission while retaining unfinished owners for complete retirement.</param>
    private async Task AdmitTracksAsync(FfmpegMediaProbeResult probe, CancellationToken cancellationToken)
    {
        var candidates = probe.Tracks.Where(static item => item.Kind is not null).ToArray();
        // Detect ambiguous native identities before retaining or starting any process.
        foreach (var track in candidates)
        {
            if (!_tracks.TryAdd(Id(track)!,
                    new FfmpegAdmittedTrack(track, null, null, "Track admission has not completed.")))
            {
                throw new InvalidDataException("FFmpeg source stream identities are not unique.");
            }
        }

        foreach (var track in candidates.Where(track => !IsSelected(track, Selection)))
        {
            await AdmitTrackAsync(track, false, cancellationToken).ConfigureAwait(false);
        }

        foreach (var track in candidates.Where(track => IsSelected(track, Selection)))
        {
            await AdmitTrackAsync(track, true, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    ///     Publishes support only after output-header and first-packet verification; nonselected cursors retire
    ///     immediately.
    /// </summary>
    /// <param name="track">The exact source occurrence.</param>
    /// <param name="retain">Whether this required initial occurrence remains open for playback.</param>
    /// <param name="cancellationToken">Cancels decoding or retirement-dependent admission.</param>
    private async Task AdmitTrackAsync(FfmpegMediaProbeTrack track, bool retain, CancellationToken cancellationToken)
    {
        FfmpegDecodedTrack? cursor = null;
        try
        {
            cursor = await FfmpegDecodedTrack.OpenAsync(_executable, _inputPath, track,
                track.Kind == DecodedMediaKind.Video ? MaximumVideoBytes : MaximumAudioBytes,
                cancellationToken).ConfigureAwait(false);
            var packet = await cursor.ReadAsync(cancellationToken).ConfigureAwait(false);
            var admitted = new FfmpegAdmittedTrack(track, cursor.Header, packet?.Metadata.GetPresentationTime(), null);
            _tracks[Id(track)!] = admitted;
            if (retain)
            {
                if (track.Kind == DecodedMediaKind.Video)
                {
                    _video = cursor;
                    _pendingVideo = packet;
                }
                else
                {
                    _audio = cursor;
                    _pendingAudio = packet;
                }

                cursor = null;
            }
            else
            {
                // Keep the exact cursor reachable if disposal cannot yet release its input prerequisites.
                _failedTrackRetirement = cursor;
                await cursor.DisposeAsync().ConfigureAwait(false);
                _failedTrackRetirement = null;
                cursor = null;
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (FfmpegDecoderUnavailableException unavailable) when (!retain &&
                                                                    unavailable.TransportCapability is null &&
                                                                    !unavailable.Data.Contains(
                                                                        "FfmpegDecodedTrack.Retirement"))
        {
            _tracks[Id(track)!] = new FfmpegAdmittedTrack(track, null, null, unavailable.Message);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception failure)
        {
            if (cursor is not null)
            {
                _failedTrackRetirement = cursor;
            }

            RetainFailedTrack(failure);
            throw;
        }
    }

    /// <summary>Starts the verified requested pair and rejects output changes in the retained immutable source.</summary>
    /// <param name="selection">A supported same-kind selection already validated against the description.</param>
    /// <param name="cancellationToken">Cancels both track opening and subsequent replay through their cursor lifetimes.</param>
    private async Task OpenTracksAsync(DecodedMediaTrackSelection selection, CancellationToken cancellationToken)
    {
        if (selection.VideoTrackId is { } videoId)
        {
            var admitted = _tracks[videoId];
            _video = await FfmpegDecodedTrack.OpenAsync(_executable, _inputPath, admitted.Source, MaximumVideoBytes,
                cancellationToken).ConfigureAwait(false);
            if (_video.Header != admitted.Header)
            {
                throw new InvalidDataException("The admitted video output format changed during replay.");
            }

            _pendingVideo = await _video.ReadAsync(cancellationToken).ConfigureAwait(false);
        }

        if (selection.AudioTrackId is { } audioId)
        {
            var admitted = _tracks[audioId];
            _audio = await FfmpegDecodedTrack.OpenAsync(_executable, _inputPath, admitted.Source, MaximumAudioBytes,
                cancellationToken).ConfigureAwait(false);
            if (_audio.Header != admitted.Header)
            {
                throw new InvalidDataException("The admitted audio output format changed during replay.");
            }

            _pendingAudio = await _audio.ReadAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Retains a partial factory result without dropping an earlier cursor whose cleanup still needs retrying.</summary>
    /// <param name="failure">The actual cursor failure carrying its exact unfinished owner.</param>
    private void RetainFailedTrack(Exception failure)
    {
        if (failure.Data["FfmpegDecodedTrack.Retirement"] is IAsyncDisposable partial)
        {
            _failedTrackRetirement ??= partial;
        }
    }

    /// <summary>Drains both selected processes before releasing any borrowed input or buffered packet.</summary>
    private async Task CloseTracksAsync()
    {
        List<Exception>? failures = null;
        try
        {
            if (_failedTrackRetirement is not null)
            {
                await _failedTrackRetirement.DisposeAsync().ConfigureAwait(false);
            }

            _failedTrackRetirement = null;
        }
        catch (Exception error)
        {
            (failures ??= []).Add(error);
        }

        try
        {
            if (_video is not null)
            {
                await _video.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception error)
        {
            (failures ??= []).Add(error);
        }

        try
        {
            if (_audio is not null)
            {
                await _audio.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception error)
        {
            (failures ??= []).Add(error);
        }

        if (failures is not null)
        {
            throw new AggregateException(failures);
        }

        _video = null;
        _audio = null;
        _pendingVideo = null;
        _pendingAudio = null;
        _audioOffset = 0;
        _audioFrames = 0;
    }

    /// <summary>
    ///     Creates every verified format and one stable source origin, retaining unavailable occurrences and their
    ///     reasons.
    /// </summary>
    private DecodedMediaDescription Describe(FfmpegMediaProbeResult probe)
    {
        var tracks = new List<DecodedMediaTrack>();
        foreach (var track in probe.Tracks.Where(static item => item.Kind is not null))
        {
            var admitted = _tracks[Id(track)!];
            var header = admitted.Header;
            tracks.Add(new DecodedMediaTrack(Id(track)!, track.Kind!.Value, track.CodecName ?? "unknown",
                header is not null,
                admitted.UnsupportedReason,
                track.StreamIndex, track.NativeId, Language: track.Language,
                Video: header?.MediaType == "video" ? VideoFormat(header) : null,
                Audio: header?.MediaType == "audio"
                    ? new DecodedAudioFormat(header.SampleRate!.Value,
                        track.Channels ??
                        throw new InvalidDataException("Decoded audio has no declared channel count."))
                    : null));
        }

        var starts = _tracks.Values.Where(static item => item.Header is not null)
            .Select(item => FfmpegMediaTimeline.Start(item, probe.StartTime))
            .Where(static value => value.HasValue).Select(static value => value!.Value).ToArray();
        var origin = starts.Length > 0 ? starts.Min() : probe.StartTime ?? TimeSpan.Zero;
        return new DecodedMediaDescription(tracks.AsReadOnly(), origin,
            FfmpegMediaTimeline.Duration(probe, _tracks.Values, origin), DecodedMediaSeekKind.Replay);
    }

    /// <summary>Preserves the actual output canvas and rational aspect as a reduced integer display rectangle.</summary>
    private static DecodedVideoFormat VideoFormat(FfmpegFrameHashHeader header)
    {
        var width = header.Width!.Value;
        var height = header.Height!.Value;
        if (header.SampleAspectNumerator is not > 0 || header.SampleAspectDenominator is not > 0)
        {
            return new DecodedVideoFormat(width, height, width, height);
        }

        var numerator = header.SampleAspectNumerator.Value;
        var denominator = header.SampleAspectDenominator.Value;
        var displayWidth = checked((long)width * numerator);
        var displayHeight = checked((long)height * denominator);
        var divisor = GreatestCommonDivisor(displayWidth, displayHeight);
        return new DecodedVideoFormat(width, height, checked((int)(displayWidth / divisor)),
            checked((int)(displayHeight / divisor)), (numerator, denominator));
    }

    /// <summary>Finds the selected audio's verified normalized format.</summary>
    private DecodedAudioFormat AudioFormat()
    {
        return AudioFormat(Selection);
    }

    /// <summary>Finds a replacement audio's verified format before publishing its successful coordinated selection.</summary>
    /// <param name="selection">The pending or active selection whose audio occurrence is required.</param>
    private DecodedAudioFormat AudioFormat(DecodedMediaTrackSelection selection)
    {
        return Description.Tracks.Single(item => item.Id == selection.AudioTrackId).Audio!;
    }

    /// <summary>Validates whole interleaved frames and exact PCM timing rather than guessing from packet size alone.</summary>
    private static int AudioFrameCount(FfmpegDecodedPacket packet, DecodedAudioFormat format)
    {
        var stride = checked(format.Channels * sizeof(float));
        if (packet.Bytes.Length % stride != 0)
        {
            throw new InvalidDataException("FFmpeg PCM packet has a partial channel frame.");
        }

        var count = packet.Bytes.Length / stride;
        if ((Int128)packet.Metadata.Duration * packet.Metadata.Header.TimeBaseNumerator * format.SampleRate !=
            (Int128)count * packet.Metadata.Header.TimeBaseDenominator)
        {
            throw new InvalidDataException("FFmpeg PCM packet duration differs from its complete sample count.");
        }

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
    private static FfmpegMediaProbeTrack? Select(FfmpegMediaProbeResult probe, DecodedMediaKind kind)
    {
        return probe.Tracks.FirstOrDefault(item => item.Kind == kind && item.IsDefault == true) ??
               probe.Tracks.FirstOrDefault(item => item.Kind == kind);
    }

    /// <summary>Uses the absolute stream index as a stable identity within these retained input bytes.</summary>
    private static string? Id(FfmpegMediaProbeTrack? track)
    {
        return track is null ? null : "stream:" + track.StreamIndex.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Identifies an initial required occurrence without confusing codec names or same-kind alternatives.</summary>
    /// <param name="track">The original source occurrence.</param>
    /// <param name="selection">The required initial pair.</param>
    private static bool IsSelected(FfmpegMediaProbeTrack track, DecodedMediaTrackSelection selection)
    {
        return Id(track) == selection.VideoTrackId || Id(track) == selection.AudioTrackId;
    }

    /// <summary>Reduces positive display dimensions without floating-point rounding.</summary>
    private static long GreatestCommonDivisor(long left, long right)
    {
        while (right != 0)
        {
            (left, right) = (right, left % right);
        }

        return left;
    }

    /// <summary>Rejects reads after cancellation, retirement or an incomplete coordinated seek.</summary>
    private void VerifyReady(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_ready)
        {
            throw new InvalidOperationException("A successful coordinated seek is required before reading.");
        }
    }
}
