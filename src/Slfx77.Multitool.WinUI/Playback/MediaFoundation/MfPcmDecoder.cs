using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback.MediaFoundation;

/// <summary>Decodes one exact native audio occurrence through an independent, forward-only source reader.</summary>
/// <remarks>
///     The shared decoded session serializes reads and drains them before disposal. This adapter never
///     shares a player, changes its selection, transcodes a file, or derives timestamps from a timer.
/// </remarks>
internal sealed class MfPcmDecoder : IDecodedMediaDecoder, IAudioAnalysisIdentityProvider
{
    private const uint MaximumSampleBytes = 4 * 1024 * 1024;
    private readonly IAsyncDisposable _inputOwner;
    private readonly object _retirementGate = new();
    private MfSourceReaderCallback? _callback;
    private DecodedMediaDescription? _description;
    private bool _ended;
    private FileStream? _fileGuard;
    private long _framesRead;
    private MfPcmPacket? _packet;
    private nint _reader;
    private Task? _retirement;
    private DecodedMediaTrackSelection? _selection;
    private nint _source;
    private bool _sourceShutdown;
    private bool _started;
    private NativeFilePcmTrack? _track;

    /// <summary>Takes the retained immutable input before native initialization, including its failure path.</summary>
    internal MfPcmDecoder(IAsyncDisposable inputOwner)
    {
        _inputOwner = inputOwner;
    }

    /// <summary>The actual source descriptor bound from the complete native playback catalog without ID or index arithmetic.</summary>
    internal NativeFilePcmTrack Track =>
        _track ?? throw new InvalidOperationException("The native PCM source has not opened.");

    /// <inheritdoc />
    /// <summary>Gets the opened reader's audio description, source-origin timeline and declared duration.</summary>
    /// <exception cref="InvalidOperationException">The requested native metadata has not been initialized.</exception>
    public DecodedMediaDescription Description =>
        _description ?? throw new InvalidOperationException("The native PCM source has not opened.");

    /// <inheritdoc />
    /// <summary>Gets the audio-only selection negotiated when this independent reader opened.</summary>
    /// <exception cref="InvalidOperationException">The requested native metadata has not been initialized.</exception>
    public DecodedMediaTrackSelection Selection =>
        _selection ?? throw new InvalidOperationException("The native PCM source has not opened.");

    /// <summary>Fingerprints only this negotiated reader before its first PCM request; unknown paths disable persistence.</summary>
    /// <remarks>
    ///     The owning decoded session serializes this call with reads and retirement, retaining native owners until
    ///     hashing drains.
    /// </remarks>
    public ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_reader == 0 || _source == 0 || _fileGuard is null || _callback is null || _callback.HasRequested ||
            _retirement is not null)
        {
            return ValueTask.FromResult<AudioWaveformCacheKey?>(null);
        }

        return MfPcmAnalysisIdentity.ReadAsync(_source, _reader, _fileGuard, Track, cancellationToken);
    }

    /// <inheritdoc />
    /// <summary>Copies complete PCM frames from one retained native packet, requesting another packet when needed.</summary>
    /// <param name="samples">
    ///     Caller-owned writable interleaved memory with positive length divisible by the negotiated
    ///     channels.
    /// </param>
    /// <param name="cancellationToken">
    ///     Checked before packet work and passed to the callback wait; failure cleanup uses the
    ///     separate native flush path.
    /// </param>
    /// <returns>The cumulative native frame offset, copied frame count and source timestamp; zero frames denotes EOF.</returns>
    /// <exception cref="ArgumentException">The output memory is empty or not aligned to complete frames.</exception>
    /// <remarks>
    ///     The owning decoded session serializes calls. A partly consumed packet stays owned for the next read;
    ///     its native buffer is released after the packet is consumed. The caller keeps output memory valid until completion.
    /// </remarks>
    public async ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        var channels = Track.Channels!.Value;
        var rate = Track.SampleRate!.Value;
        if (samples.Length == 0 || samples.Length % channels != 0)
        {
            throw new ArgumentException("Native PCM reads require positive complete-frame memory.", nameof(samples));
        }

        cancellationToken.ThrowIfCancellationRequested();
        _callback!.ThrowIfFailed();
        while (_packet is null && !_ended)
        {
            var result = await _callback!.ReadAsync(_reader, (uint)Track.SourceStreamIndex, cancellationToken)
                .ConfigureAwait(false);
            AcceptSample(result, channels);
            cancellationToken.ThrowIfCancellationRequested();
            _callback.ThrowIfFailed();
        }

        if (_packet is null)
        {
            return new DecodedAudioReadResult(_framesRead, 0, TimeSpan.Zero);
        }

        using var apartment = new MfComApartment();
        var packet = _packet;
        var timestamp =
            checked((long)((Int128)packet.Timestamp + (Int128)packet.Offset * TimeSpan.TicksPerSecond / rate));
        var start = _framesRead;
        var frames = packet.CopyTo(samples, channels);
        _framesRead = checked(_framesRead + frames);
        if (packet.Offset == packet.Frames)
        {
            _ended = packet.EndsStream;
            packet.Dispose();
            _packet = null;
        }

        _callback.ThrowIfFailed();
        return new DecodedAudioReadResult(start, frames, TimeSpan.FromTicks(timestamp));
    }

    /// <inheritdoc />
    /// <summary>Reports no video frames from this audio-only reader after checking cancellation.</summary>
    /// <param name="cancellationToken">Cancellation checked before returning.</param>
    /// <returns>An already completed operation containing null; no native video request is issued.</returns>
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<VideoFrame?>(null);
    }

    /// <summary>Rejects repositioning: each waveform opens an independent cursor already at source origin.</summary>
    public ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotSupportedException(
            "The native PCM waveform cursor is forward-only; open another cursor to rescan.");
    }

    /// <summary>Drains native work and retires prerequisites in order, permitting explicit retries after cleanup failure.</summary>
    public ValueTask DisposeAsync()
    {
        lock (_retirementGate)
        {
            if (_retirement is null || _retirement.IsFaulted || _retirement.IsCanceled)
            {
                _retirement = RetireAsync();
            }

            return new ValueTask(_retirement);
        }
    }

    /// <summary>Opens on an initialized COM thread and validates stream identity before enabling PCM conversion.</summary>
    internal void Open(string path, DecodedMediaTrack selected, IReadOnlyList<DecodedMediaTrack> nativeAudioTracks,
        CancellationToken token)
    {
        using var apartment = new MfComApartment();
        token.ThrowIfCancellationRequested();
        _fileGuard = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.RandomAccess);
        MfNative.Startup();
        _started = true;
        try
        {
            _source = MfNative.OpenSource(path);
        }
        catch (COMException error) when (IsUnsupported(error.HResult))
        {
            throw NativeMediaUnsupportedException.TryCreate(0, error,
                      "Media Foundation cannot open this native audio source.") ??
                  new NotSupportedException("Media Foundation cannot open this native audio source.", error);
        }

        token.ThrowIfCancellationRequested();
        var tracks = MfPcmTrackCatalog.Read(_source, out var duration);
        try
        {
            _track = NativePcmTrackBinding.Resolve(nativeAudioTracks, tracks, selected.Id);
        }
        catch (NotSupportedException error)
        {
            error.Data["NativeFilePcmSource.SourceTracks"] = tracks;
            throw;
        }

        if (Track.SampleRate is not > 0 || Track.Channels is not > 0 or > AudioWaveformEnvelope.MaximumChannels)
        {
            throw new NotSupportedException(
                "The selected native source does not declare a supported fixed PCM geometry.");
        }

        _callback = new MfSourceReaderCallback();
        _reader = MfNative.CreateReader(_source, _callback.Pointer);
        MfNative.Select(_reader, 0xfffffffe, false);
        MfNative.Select(_reader, checked((uint)Track.SourceStreamIndex), true);
        ConfigurePcm(Track.SampleRate.Value, Track.Channels.Value);
        var track = selected with
        {
            IsSupported = true, UnsupportedReason = null, NativeIndex = Track.SourceStreamIndex,
            NativeId = Track.NativeId, Video = null,
            Audio = new DecodedAudioFormat(Track.SampleRate.Value, Track.Channels.Value)
        };
        _description = new DecodedMediaDescription([track], TimeSpan.Zero, duration, DecodedMediaSeekKind.None);
        _selection = new DecodedMediaTrackSelection(null, track.Id);
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Requests float PCM at the source's rate and channel count, then validates the actual negotiated format.</summary>
    private void ConfigurePcm(int rate, int channels)
    {
        var requested = MfNative.CreateAudioType((uint)rate, (uint)channels);
        try
        {
            MfNative.SetType(_reader, (uint)Track.SourceStreamIndex, requested);
            ValidatePcm(rate, channels);
        }
        catch (COMException error) when (IsUnsupported(error.HResult))
        {
            if (error.HResult == unchecked((int)0xC00D36B4))
            {
                throw NativeMediaUnsupportedException.FromProfileConstraint("native-float-pcm-original-geometry",
                          "Windows cannot negotiate float PCM at the selected track's original rate and channels.",
                          error) ??
                      (Exception)error;
            }

            throw NativeMediaUnsupportedException.TryCreate(0, error,
                      "Windows cannot negotiate float PCM for this selected audio track.") ??
                  new NotSupportedException("Windows cannot negotiate float PCM for this selected audio track.", error);
        }
        finally
        {
            MfNative.Release(requested);
        }
    }

    /// <summary>Accepts media-type notifications only when the actual output retains the agreed float PCM geometry.</summary>
    private void ValidatePcm(int rate, int channels)
    {
        var actual = MfNative.CurrentReaderType(_reader, (uint)Track.SourceStreamIndex);
        try
        {
            var major = MfNative.GetGuid(actual, MfNative.MajorType);
            var subtype = MfNative.GetGuid(actual, MfNative.Subtype);
            var actualRate = MfNative.GetUInt32(actual, MfNative.AudioRate);
            var actualChannels = MfNative.GetUInt32(actual, MfNative.AudioChannels);
            var bits = MfNative.GetUInt32(actual, MfNative.AudioBitsPerSample);
            var alignment = MfNative.GetUInt32(actual, MfNative.AudioBlockAlignment);
            if (major != MfNative.AudioMajor || actualRate == 0 ||
                actualChannels is 0 or > AudioWaveformEnvelope.MaximumChannels || bits == 0 || alignment == 0 ||
                (subtype == MfNative.FloatSubtype &&
                 (bits != 32 || alignment != actualChannels * sizeof(float))))
            {
                throw new NotSupportedException("Windows returned invalid native PCM output metadata.");
            }

            if (subtype != MfNative.FloatSubtype || actualRate != rate || actualChannels != channels ||
                bits != 32 || alignment != channels * sizeof(float))
            {
                throw NativeMediaUnsupportedException.FromProfileConstraint("native-float-pcm-original-geometry",
                    "Windows did not produce unchanged-rate, unchanged-channel float PCM for this track.");
            }
        }
        finally
        {
            MfNative.Release(actual);
        }
    }

    /// <summary>
    ///     Classifies only explicit unsupported type/codec failures; access, corruption and resource failures remain
    ///     original.
    /// </summary>
    private static bool IsUnsupported(int result)
    {
        return result is unchecked((int)0xC00D36B4) or
            unchecked((int)0xC00D5212) or unchecked((int)0xC00D36C4) or unchecked((int)0xC00D3E98);
    }

    /// <summary>Processes a callback result synchronously, transferring its ownership before any operation that may fail.</summary>
    private void AcceptSample(MfReadSample result, int channels)
    {
        using var apartment = new MfComApartment();
        var transferred = false;
        try
        {
            if (result.Stream != Track.SourceStreamIndex || (result.Flags & (1u | 4u)) != 0)
            {
                throw new InvalidDataException(FormattableString.Invariant(
                    $"The native PCM reader changed stream identity: expected {Track.SourceStreamIndex}, actual {result.Stream}, flags 0x{result.Flags:x}."));
            }

            if ((result.Flags & (16u | 32u)) != 0)
            {
                ValidatePcm(Track.SampleRate!.Value, channels);
            }

            if (result.Sample == 0)
            {
                _ended = (result.Flags & 2) != 0;
                return;
            }

            _packet = new MfPcmPacket(result);
            transferred = true;
            _packet.Open(channels, MaximumSampleBytes);
        }
        finally
        {
            if (!transferred)
            {
                result.Dispose();
            }
        }
    }

    /// <summary>Never releases an input lease while an unflushed reader, locked packet or unclosed native source remains.</summary>
    private async Task RetireAsync()
    {
        await Task.Yield();
        if (_reader != 0 && _callback!.HasRequested)
        {
            await _callback.FlushAsync(_reader, (uint)Track.SourceStreamIndex).ConfigureAwait(false);
            using (new MfComApartment())
            {
                _callback.DiscardDrainedRead();
            }
        }

        using (new MfComApartment())
        {
            _packet?.Dispose();
            _packet = null;
            if (_source != 0 && !_sourceShutdown)
            {
                MfNative.ShutdownSource(_source);
                _sourceShutdown = true;
            }

            if (_reader != 0)
            {
                MfNative.Release(_reader);
                _reader = 0;
            }

            if (_source != 0)
            {
                MfNative.Release(_source);
                _source = 0;
            }

            _callback?.Dispose();
            _callback = null;
            if (_started)
            {
                MfNative.Shutdown();
                _started = false;
            }
        }

        if (_fileGuard is not null)
        {
            await _fileGuard.DisposeAsync().ConfigureAwait(false);
            _fileGuard = null;
        }

        await _inputOwner.DisposeAsync().ConfigureAwait(false);
    }
}
