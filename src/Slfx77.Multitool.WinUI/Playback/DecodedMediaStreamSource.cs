using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Slfx77.Multitool.Core.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.MediaProperties;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Feeds owned decoded audio and video into the native player's single presentation clock.</summary>
/// <remarks>
/// The initially selected track descriptors are fixed. Changing tracks requires a newly prepared input.
/// Every native sample receives a private buffer; decoded owners are never exposed to Windows. Count and
/// logical-byte reservations include submitted samples until Processed within the active seek generation.
/// An explicit start retires tracking for discarded samples; Windows may retain those independent buffers
/// after a seek or closure without reporting Processed. They are never reused. Those deferred native copies,
/// pool bucket rounding, decoder scratch space, object overhead and garbage-collection timing are outside
/// the active-generation logical budget; it is not a hard process-memory limit.
/// </remarks>
public sealed class DecodedMediaStreamSource : IAsyncDisposable
{
    private const int AudioFramesPerSample = 2048;
    private const int MaximumPendingRequests = 16;
    private readonly object _gate = new();
    private readonly IDecodedMediaSession _session;
    private readonly MediaStreamSource _stream;
    private readonly VideoStreamDescriptor? _video;
    private readonly AudioStreamDescriptor? _audio;
    private readonly DecodedVideoFormat? _videoFormat;
    private readonly DecodedAudioFormat? _audioFormat;
    private readonly NativeMediaBufferBudget? _videoBudget;
    private readonly NativeMediaBufferBudget? _audioBudget;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly HashSet<NativeDecodedMediaRequest> _requests = [];
    private readonly Dictionary<MediaStreamSample, NativeMediaBufferReservation> _submitted = [];
    private TaskCompletionSource _drained = CompletedDrain();
    private Task _ready = Task.CompletedTask;
    private Task? _shutdown;
    private long _version;
    private bool _started;
    private bool _readStarted;
    private bool _closed;
    private Exception? _failure;
    private NativeDecodedStartingState? _startingState;
    private bool _videoReady;
    private bool _audioReady;
    private TimeSpan? _lastVideoEnd;
    private TimeSpan? _lastAudioEnd;
    private MediaPlaybackSession? _presentation;

    /// <summary>Configures native descriptors for a session aligned at TimelineOrigin without transferring ownership on failure.</summary>
    private DecodedMediaStreamSource(IDecodedMediaSession session, int maximumSamples, long maximumBytes)
    {
        _session = session;
        Description = session.Description;
        Selection = session.Selection;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumSamples);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        _videoFormat = SelectedTrack(Selection.VideoTrackId, DecodedMediaKind.Video)?.Video;
        _audioFormat = SelectedTrack(Selection.AudioTrackId, DecodedMediaKind.Audio)?.Audio;
        if (Selection.VideoTrackId is not null && _videoFormat is null ||
            Selection.AudioTrackId is not null && _audioFormat is null)
            throw new InvalidDataException("The selected decoded track has no presentation format.");
        (_videoBudget, _audioBudget) = CreateBudgets(maximumSamples, maximumBytes);
        _video = _videoFormat is { } video ? CreateVideoDescriptor(video) : null;
        _audio = _audioFormat is { } audio ? CreateAudioDescriptor(audio) : null;
        _stream = (_video, _audio) switch
        {
            ({ } videoDescriptor, { } audioDescriptor) => new MediaStreamSource(videoDescriptor, audioDescriptor),
            ({ } videoDescriptor, null) => new MediaStreamSource(videoDescriptor),
            (null, { } audioDescriptor) => new MediaStreamSource(audioDescriptor),
            _ => throw new ArgumentException("Native playback requires a selected supported track.", nameof(session))
        };
        _stream.CanSeek = Description.SeekKind != DecodedMediaSeekKind.None;
        if (Description.Duration is { } duration) _stream.Duration = duration;
        _stream.BufferTime = TimeSpan.Zero;
        _stream.SampleRequested += OnSampleRequested;
        _stream.Starting += OnStarting;
        _stream.Closed += OnClosed;
        try { Source = MediaSource.CreateFromMediaStreamSource(_stream); }
        catch
        {
            _stream.SampleRequested -= OnSampleRequested;
            _stream.Starting -= OnStarting;
            _stream.Closed -= OnClosed;
            _lifetime.Dispose();
            throw;
        }
    }

    /// <summary>The native source borrowed by PreparedMediaInput and its player; this bridge owns disposal.</summary>
    public MediaSource Source { get; }

    /// <summary>All original track metadata, including tracks present but unsupported by the adapter.</summary>
    public DecodedMediaDescription Description { get; }

    /// <summary>The fixed supported selection represented by the native descriptors.</summary>
    public DecodedMediaTrackSelection Selection { get; }

    /// <summary>The original decoder or native request failure, if any, rather than an invented end of stream.</summary>
    public Exception? Failure { get { lock (_gate) return _failure; } }

    /// <summary>Publishes explicit native seek identity before the decoder or a native completion can advance it.</summary>
    internal event Action<DecodedMediaStreamSource, NativeDecodedStartingState>? StartingRequested;

    /// <summary>Reports the aligned primary track's target only after its native sample deferral completes, with its exact seek identity.</summary>
    internal event Action<DecodedMediaStreamSource, NativeDecodedStartingState>? StartingReady;

    /// <summary>The coherent current seek state, or null before the first explicit native start.</summary>
    internal NativeDecodedStartingState? StartingState { get { lock (_gate) return _startingState; } }

    /// <summary>Checks readiness without accepting samples from an earlier seek or a retired source.</summary>
    internal bool IsStartingReady(long version)
    {
        lock (_gate) return !_closed && _failure is null && _startingState is { IsReady: true } state && state.Version == version;
    }

    /// <summary>Creates the common native bridge, taking session ownership only when construction succeeds.</summary>
    /// <param name="session">An exclusively owned session with all selected tracks aligned at TimelineOrigin and no samples consumed.
    /// The first native zero start preserves that warmed state; callers must reset or seek an already consumed session before adoption.</param>
    /// <param name="maximumSamples">Maximum decoded, converted and active-generation in-flight sample reservations.</param>
    /// <param name="maximumBytes">Maximum reserved logical sample bytes, including decoded data and its native copy;
    /// allocator overhead and native copies retained after a seek or closure are additional.</param>
    /// <returns>The owning bridge, disposed after its player detaches.</returns>
    /// <exception cref="NotSupportedException">The selected track is unsupported.</exception>
    public static DecodedMediaStreamSource Create(IDecodedMediaSession session,
        int maximumSamples = 8, long maximumBytes = 128L * 1024 * 1024)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new DecodedMediaStreamSource(session, maximumSamples, maximumBytes);
    }

    /// <summary>Stops new requests and drains native deferrals before releasing the decoder and its retained inputs.</summary>
    /// <returns>The same shutdown operation for repeated calls, including any native closure or decoder failure.</returns>
    public ValueTask DisposeAsync() => new(BeginShutdown());

    /// <summary>Finds the exact selected occurrence without hiding present but unsupported alternatives.</summary>
    private DecodedMediaTrack? SelectedTrack(string? id, DecodedMediaKind kind)
    {
        if (id is null) return null;
        var track = Description.Tracks.SingleOrDefault(item => item.Id == id && item.Kind == kind)
            ?? throw new ArgumentException("The selected decoded track does not exist.");
        if (!track.IsSupported) throw new NotSupportedException(track.UnsupportedReason ?? "The selected track is unsupported.");
        return track;
    }

    /// <summary>Retains stored pixels, display aspect and an optional rate hint while sample timing remains authoritative.</summary>
    private static VideoStreamDescriptor CreateVideoDescriptor(DecodedVideoFormat format)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.StoredWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.StoredHeight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.DisplayWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.DisplayHeight);
        var properties = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8,
            checked((uint)format.StoredWidth), checked((uint)format.StoredHeight));
        var numerator = checked((long)format.DisplayWidth * format.StoredHeight);
        var denominator = checked((long)format.DisplayHeight * format.StoredWidth);
        var divisor = GreatestCommonDivisor(numerator, denominator);
        if (format.PixelAspect is { } aspect && (aspect.Numerator <= 0 || aspect.Denominator <= 0 ||
            (Int128)numerator * aspect.Denominator != (Int128)denominator * aspect.Numerator))
            throw new InvalidDataException("Decoded pixel aspect contradicts the declared display geometry.");
        properties.PixelAspectRatio.Numerator = checked((uint)(numerator / divisor));
        properties.PixelAspectRatio.Denominator = checked((uint)(denominator / divisor));
        if (format.NominalFrameRate is { Numerator: > 0, Denominator: > 0 } rate)
        {
            properties.FrameRate.Numerator = checked((uint)rate.Numerator);
            properties.FrameRate.Denominator = checked((uint)rate.Denominator);
        }
        return new VideoStreamDescriptor(properties);
    }

    /// <summary>Creates IEEE float PCM descriptors matching the interleaved decoded source.</summary>
    private static AudioStreamDescriptor CreateAudioDescriptor(DecodedAudioFormat format)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.SampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.Channels);
        var properties = AudioEncodingProperties.CreatePcm(checked((uint)format.SampleRate),
            checked((uint)format.Channels), 32);
        properties.Subtype = MediaEncodingSubtypes.Float;
        return new AudioStreamDescriptor(properties);
    }

    /// <summary>Reserves independent track capacity so video prefetch cannot starve audio needed for native presentation.</summary>
    private (NativeMediaBufferBudget? Video, NativeMediaBufferBudget? Audio) CreateBudgets(int maximumSamples, long maximumBytes)
    {
        if (_videoFormat is null) return (null, new NativeMediaBufferBudget(maximumSamples, maximumBytes));
        if (_audioFormat is null) return (new NativeMediaBufferBudget(maximumSamples, maximumBytes), null);
        if (maximumSamples < 2)
            throw new ArgumentOutOfRangeException(nameof(maximumSamples), "Audio/video playback requires capacity for both tracks.");
        var videoPeak = checked((long)_videoFormat.StoredWidth * _videoFormat.StoredHeight * 8);
        var audioPeak = checked((long)AudioFramesPerSample * _audioFormat.Channels * sizeof(float) * 2);
        if (videoPeak <= 0 || audioPeak <= 0 || videoPeak > maximumBytes - audioPeak)
            throw new InvalidDataException("The native playback budget cannot hold one sample from each selected track.");
        var audioCount = Math.Min(2, maximumSamples - 1);
        var audioBytes = Math.Min(maximumBytes - videoPeak, checked(audioPeak * audioCount));
        return (new NativeMediaBufferBudget(maximumSamples - audioCount, maximumBytes - audioBytes),
            new NativeMediaBufferBudget(audioCount, audioBytes));
    }

    /// <summary>Reduces positive display dimensions before fitting Windows' unsigned rational fields.</summary>
    private static long GreatestCommonDivisor(long left, long right)
    {
        while (right != 0) (left, right) = (right, left % right);
        return left;
    }

    /// <summary>Defers sample requests onto workers without blocking the native pipeline thread.</summary>
    private void OnSampleRequested(MediaStreamSource sender, MediaStreamSourceSampleRequestedEventArgs args)
    {
        MediaStreamSourceSampleRequestDeferral? deferral = null;
        NativeDecodedMediaRequest? request;
        Task ready;
        lock (_gate)
        {
            if (_closed) return;
            ready = _ready;
            request = AddRequest(() => deferral?.Complete());
        }
        if (request is null) { ReportRequestLimit(); return; }
        try { deferral = args.Request.GetDeferral(); }
        catch (Exception error) { ReportFailure(error); FinishRequest(request); return; }
        _ = Task.Run(() => RunRequestAsync(request, async () =>
        {
            await ready.WaitAsync(request.Token).ConfigureAwait(false);
            ValidateRequest(request);
            if (args.Request.StreamDescriptor is VideoStreamDescriptor && _video is not null)
                await ProvideVideoAsync(args.Request, request).ConfigureAwait(false);
            else if (args.Request.StreamDescriptor is AudioStreamDescriptor && _audio is not null)
                await ProvideAudioAsync(args.Request, request).ConfigureAwait(false);
            else throw new NotSupportedException("The native player requested an unregistered decoded track.");
        }));
    }

    /// <summary>Continues null starts unchanged and performs explicit seeks as one coordinated audio/video operation.</summary>
    private void OnStarting(MediaStreamSource sender, MediaStreamSourceStartingEventArgs args)
    {
        MediaStreamSourceStartingRequestDeferral? deferral = null;
        NativeDecodedMediaRequest[] obsolete = [];
        KeyValuePair<MediaStreamSample, NativeMediaBufferReservation>[] discarded = [];
        NativeDecodedMediaRequest? request;
        var position = args.Request.StartPosition;
        Task previousReady;
        bool initial;
        NativeDecodedStartingState? announced = null;
        lock (_gate)
        {
            if (_closed) return;
            previousReady = _ready;
            initial = !_started && !_readStarted;
            _started = true;
            if (position is not null)
            {
                _version++;
                obsolete = [.. _requests];
                discarded = [.. _submitted];
                _submitted.Clear();
                // The flushed tail is gone; the end may follow the next published sample, never the old one.
                _lastVideoEnd = null;
                _lastAudioEnd = null;
                _videoReady = _video is null;
                _audioReady = _audio is null;
                announced = _startingState = new NativeDecodedStartingState(_version, position.Value, null, false);
            }
            request = AddRequest(() => deferral?.Complete());
            if (position is not null && request is not null) _ready = request.Completion.Task;
        }
        if (announced is not null)
        {
            var retirementFailure = RetireSubmittedSamples(discarded);
            System.Diagnostics.Trace.WriteLine(FormattableString.Invariant(
                $"DecodedSeek Starting-retired version={announced.Version} samples={discarded.Length}"));
            if (retirementFailure is not null) ReportFailure(retirementFailure);
        }
        if (request is null) { ReportRequestLimit(); return; }
        try
        {
            deferral = args.Request.GetDeferral();
            if (announced is not null) StartingRequested?.Invoke(this, announced);
        }
        catch (Exception error) { ReportFailure(error); FinishRequest(request); return; }
        _ = Task.Run(() => RunRequestAsync(request, async () =>
        {
            foreach (var prior in obsolete)
            {
                try { prior.Cancel(); }
                catch (Exception error) { ReportFailure(error); }
            }
            if (position is null)
            {
                await previousReady.WaitAsync(request.Token).ConfigureAwait(false);
                return;
            }
            var actual = position.Value;
            if (!(initial && actual == TimeSpan.Zero))
            {
                var result = await _session.SeekAsync(new DecodedMediaSeekRequest(
                    Description.TimelineOrigin + actual, Selection), request.Token).ConfigureAwait(false);
                if (result.Selection != Selection)
                    throw new NotSupportedException("Track switching requires a newly prepared native input.");
                actual = result.Position - Description.TimelineOrigin;
            }
            ValidateRequest(request);
            lock (_gate)
            {
                ValidateRequest(request);
                _startingState = _startingState! with { ActualPosition = actual };
            }
            args.Request.SetActualStartPosition(actual);
        }));
    }

    /// <summary>Bounds concurrent native deferrals separately from retained sample storage.</summary>
    private NativeDecodedMediaRequest? AddRequest(Action complete)
    {
        if (_requests.Count >= MaximumPendingRequests)
            return null;
        var request = new NativeDecodedMediaRequest(_version, complete, _lifetime.Token);
        if (_requests.Count == 0) _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _requests.Add(request);
        return request;
    }

    /// <summary>Observes decoder failures and completes every accepted native deferral on every exit path.</summary>
    private async Task RunRequestAsync(NativeDecodedMediaRequest request, Func<Task> work)
    {
        try { await work().ConfigureAwait(false); }
        catch (OperationCanceledException) when (IsObsolete(request)) { }
        catch (Exception error) { ReportFailure(error); }
        finally { FinishRequest(request); }
    }

    /// <summary>Completes native work outside the state lock before signaling that source prerequisites can retire.</summary>
    private void FinishRequest(NativeDecodedMediaRequest request)
    {
        try
        {
            request.Dispose();
            if (request.TargetSample is { } target)
            {
                var ready = MarkTrackReady(request, target.Video, target.Timestamp, target.Duration);
                if (ready is not null) StartingReady?.Invoke(this, ready);
            }
        }
        catch (OperationCanceledException) when (IsObsolete(request)) { }
        catch (Exception error) { ReportFailure(error); }
        lock (_gate)
        {
            _requests.Remove(request);
            if (_requests.Count == 0) _drained.TrySetResult();
        }
    }

    /// <summary>Rejects an excessive native request without creating an unbounded deferral queue.</summary>
    private void ReportRequestLimit() =>
        ReportFailure(new InvalidOperationException("The native source exceeded its pending request limit."));

    /// <summary>Recognizes superseded work even before its cancellation callback has reached the decoder.</summary>
    private bool IsObsolete(NativeDecodedMediaRequest request)
    {
        lock (_gate) return _closed || request.Version != _version || request.Token.IsCancellationRequested;
    }

    /// <summary>Copies one bounded RGBA frame to an independent native BGRA sample with unchanged timing.</summary>
    private async Task ProvideVideoAsync(MediaStreamSourceSampleRequest native, NativeDecodedMediaRequest request)
    {
        var format = _videoFormat!;
        var bytes = checked((long)format.StoredWidth * format.StoredHeight * 4);
        NativeMediaBufferReservation? reservation = await _videoBudget!.AcquireAsync(checked(bytes * 2), request.Token).ConfigureAwait(false);
        try
        {
            ValidateRequest(request);
            await using var decoded = await _session.ReadVideoAsync(request.Token).ConfigureAwait(false);
            if (decoded is null) { await HoldEndAsync(true, request.Token).ConfigureAwait(false); PublishEnd(native, request, true); return; }
            ValidateSample(request, decoded.Generation);
            if (decoded.Image.Width != format.StoredWidth || decoded.Image.Height != format.StoredHeight)
                throw new InvalidDataException("A decoded video frame changed the registered canvas geometry.");
            var pixels = decoded.Image.Pixels.ToArray();
            for (var offset = 0; offset < pixels.Length; offset += 4)
                (pixels[offset], pixels[offset + 2]) = (pixels[offset + 2], pixels[offset]);
            request.Token.ThrowIfCancellationRequested();
            await decoded.DisposeAsync().ConfigureAwait(false);
            var sample = MediaStreamSample.CreateFromBuffer(pixels.AsBuffer(), decoded.Timestamp - Description.TimelineOrigin);
            sample.Duration = decoded.Duration;
            sample.KeyFrame = true;
            PublishSample(native, request, sample, reservation, true, decoded.Timestamp - Description.TimelineOrigin, decoded.Duration);
            reservation = null;
        }
        finally { reservation?.Dispose(); }
    }

    /// <summary>Copies bounded interleaved IEEE float PCM, preserving the decoder's integer-frame-derived timeline.</summary>
    private async Task ProvideAudioAsync(MediaStreamSourceSampleRequest native, NativeDecodedMediaRequest request)
    {
        var format = _audioFormat!;
        var bytes = checked((long)AudioFramesPerSample * format.Channels * sizeof(float));
        NativeMediaBufferReservation? reservation = await _audioBudget!.AcquireAsync(checked(bytes * 2), request.Token).ConfigureAwait(false);
        try
        {
            ValidateRequest(request);
            await using var decoded = await _session.ReadAudioAsync(AudioFramesPerSample, request.Token).ConfigureAwait(false);
            if (decoded is null) { await HoldEndAsync(false, request.Token).ConfigureAwait(false); PublishEnd(native, request, false); return; }
            ValidateSample(request, decoded.Generation);
            if (decoded.Channels != format.Channels || decoded.SampleRate != format.SampleRate ||
                decoded.FrameCount > AudioFramesPerSample)
                throw new InvalidDataException("Decoded audio does not match the registered bounded PCM format.");
            var pcm = MemoryMarshal.AsBytes(decoded.Samples.Span).ToArray();
            await decoded.DisposeAsync().ConfigureAwait(false);
            var sample = MediaStreamSample.CreateFromBuffer(pcm.AsBuffer(), decoded.Timestamp - Description.TimelineOrigin);
            sample.Duration = decoded.Duration;
            sample.KeyFrame = true;
            PublishSample(native, request, sample, reservation, false, decoded.Timestamp - Description.TimelineOrigin, decoded.Duration);
            reservation = null;
        }
        finally { reservation?.Dispose(); }
    }

    /// <summary>Rejects canceled, retired and stale requests before touching the native source or decoder.</summary>
    private void ValidateRequest(NativeDecodedMediaRequest request)
    {
        lock (_gate)
        {
            request.Token.ThrowIfCancellationRequested();
            if (_closed || request.Version != _version) throw new OperationCanceledException(request.Token);
            if (_failure is not null) throw new InvalidOperationException("The native decoded source has failed.", _failure);
            if (_session.Selection != Selection)
                throw new NotSupportedException("Track switching requires a newly prepared native input.");
            _readStarted = true;
        }
    }

    /// <summary>Rejects samples produced before the latest coordinated decoder seek.</summary>
    private void ValidateSample(NativeDecodedMediaRequest request, long generation)
    {
        ValidateRequest(request);
        if (generation != _session.Generation) throw new OperationCanceledException(request.Token);
    }

    /// <summary>Lets the owning native session lend its presentation clock so the end can wait for the queued tail.</summary>
    /// <param name="presentation">The player's playback session, or null when the player is retired.</param>
    internal void AttachPresentation(MediaPlaybackSession? presentation) => Volatile.Write(ref _presentation, presentation);

    /// <summary>Defers a track's end until the presentation clock has passed its last published sample.</summary>
    /// <param name="video">Whether the ended track is the video track.</param>
    /// <param name="token">The request's token; a seek, stop or shutdown retires the deferral through it.</param>
    /// <remarks>See <see cref="NativeEndOfStreamGate" /> for why the pipeline must not learn of the end early.</remarks>
    private async Task HoldEndAsync(bool video, CancellationToken token)
    {
        TimeSpan? lastEnd;
        lock (_gate) lastEnd = video ? _lastVideoEnd : _lastAudioEnd;
        var presentation = Volatile.Read(ref _presentation);
        if (lastEnd is null || presentation is null) return;
        var held = new System.Diagnostics.Stopwatch();
        TimeSpan? budget = null;
        TimeSpan? clock = null;
        var polls = 0;
        while (true)
        {
            var running = false;
            try
            {
                clock = presentation.Position;
                running = presentation.PlaybackState == MediaPlaybackState.Playing;
            }
            catch (Exception failure) when (failure is System.Runtime.InteropServices.COMException or ObjectDisposedException or InvalidOperationException)
            {
                clock = null;
            }
            if (budget is null && clock is { } first) budget = NativeEndOfStreamGate.HoldBudget(lastEnd.Value, first);
            if (NativeEndOfStreamGate.MayPublish(lastEnd, clock, running, held.Elapsed, budget ?? TimeSpan.Zero)) break;
            if (running) held.Start();
            else held.Stop();
            polls++;
            await Task.Delay(10, token).ConfigureAwait(false);
        }
        System.Diagnostics.Trace.WriteLine(FormattableString.Invariant(
            $"DecodedEnd published track={(video ? "video" : "audio")} lastEnd={lastEnd.Value.Ticks} clock={clock?.Ticks} heldRunning={held.ElapsedMilliseconds} polls={polls}"));
    }

    /// <summary>Publishes real end-of-stream only for a current successful decoder read.</summary>
    private void PublishEnd(MediaStreamSourceSampleRequest native, NativeDecodedMediaRequest request, bool video)
    {
        ValidateRequest(request);
        native.Sample = null;
        request.TargetSample = new NativeDecodedTargetSample(video, null, null);
    }

    /// <summary>Transfers reservation tracking only after native sample assignment succeeds.</summary>
    private void PublishSample(MediaStreamSourceSampleRequest native, NativeDecodedMediaRequest request,
        MediaStreamSample sample, NativeMediaBufferReservation reservation, bool video, TimeSpan timestamp, TimeSpan duration)
    {
        ValidateRequest(request);
        sample.Processed += OnSampleProcessed;
        try
        {
            lock (_gate)
            {
                ValidateRequest(request);
                _submitted.Add(sample, reservation);
                if (video) _lastVideoEnd = timestamp + duration;
                else _lastAudioEnd = timestamp + duration;
            }
            // A new native Starting invalidates its earlier sample requests. Never hold the state lock
            // across assignment: Windows may synchronously dispatch Processed on another thread.
            native.Sample = sample;
            request.TargetSample = new NativeDecodedTargetSample(video, timestamp, duration);
        }
        catch
        {
            lock (_gate) _submitted.Remove(sample);
            sample.Processed -= OnSampleProcessed;
            throw;
        }
    }

    /// <summary>Publishes target readiness only after its native sample deferral has completed successfully.</summary>
    private NativeDecodedStartingState? MarkTrackReady(NativeDecodedMediaRequest request, bool video,
        TimeSpan? timestamp = null, TimeSpan? duration = null)
    {
        lock (_gate)
        {
            ValidateRequest(request);
            if (_startingState is not { IsReady: false, ActualPosition: { } actual } state ||
                state.Version != request.Version) return null;
            if (timestamp is { } start && (start > actual || duration is not { Ticks: > 0 } length || actual - start >= length))
                return null;
            if (video) _videoReady = true;
            else _audioReady = true;
            if (!(_video is not null ? _videoReady : _audioReady)) return null;
            return _startingState = state with { IsReady = true };
        }
    }

    /// <summary>Releases current-generation capacity when Windows reports that its private buffer is no longer needed.</summary>
    private void OnSampleProcessed(MediaStreamSample sender, object args)
    {
        NativeMediaBufferReservation? reservation;
        lock (_gate) _submitted.Remove(sender, out reservation);
        if (reservation is null) return;
        try { sender.Processed -= OnSampleProcessed; }
        catch (Exception error) { ReportFailure(error); }
        finally { reservation.Dispose(); }
    }

    /// <summary>Retains the original failure and asks the native player to report a decoding error.</summary>
    private void ReportFailure(Exception error)
    {
        bool notify;
        lock (_gate)
        {
            _failure ??= error;
            notify = !_closed;
        }
        if (!notify) return;
        try { _stream.NotifyError(MediaStreamSourceErrorStatus.DecodeError); }
        catch (Exception nativeError)
        {
            lock (_gate) _failure = new AggregateException(_failure!, nativeError);
        }
    }

    /// <summary>Detaches every source event as soon as Windows closes the stream.</summary>
    private void OnClosed(MediaStreamSource sender, MediaStreamSourceClosedEventArgs args) => _ = BeginShutdown();

    /// <summary>Starts one shutdown, synchronously rejecting new source callbacks before asynchronous cleanup.</summary>
    private Task BeginShutdown()
    {
        lock (_gate)
        {
            if (_shutdown is not null) return _shutdown;
            _closed = true;
            var drain = _drained.Task;
            _shutdown = Task.Run(() => ShutdownAsync(drain));
            return _shutdown;
        }
    }

    /// <summary>Closes native ownership, drains callbacks and releases independent copies without awaiting discarded Processed events.</summary>
    /// <remarks>A native close failure retains the decoded session, so its input prerequisites remain alive for failure handling.</remarks>
    private async Task ShutdownAsync(Task drain)
    {
        Exception? closeFailure = null;
        try { _stream.SampleRequested -= OnSampleRequested; }
        catch (Exception error) { closeFailure = error; }
        try { _stream.Starting -= OnStarting; }
        catch (Exception error) { closeFailure = Combine(closeFailure, error); }
        try { _stream.Closed -= OnClosed; }
        catch (Exception error) { closeFailure = Combine(closeFailure, error); }
        try { _lifetime.Cancel(); }
        catch (Exception error) { closeFailure = Combine(closeFailure, error); }
        await drain.ConfigureAwait(false);
        try { Source.Dispose(); }
        catch (Exception error) { closeFailure = closeFailure is null ? error : new AggregateException(closeFailure, error); }
        KeyValuePair<MediaStreamSample, NativeMediaBufferReservation>[] submitted;
        lock (_gate)
        {
            submitted = [.. _submitted];
            _submitted.Clear();
        }
        if (RetireSubmittedSamples(submitted) is { } retirementFailure)
            closeFailure = Combine(closeFailure, retirementFailure);
        _lifetime.Dispose();
        if (closeFailure is not null)
        {
            ReportFailure(closeFailure);
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(closeFailure).Throw();
        }
        try { await _session.DisposeAsync().ConfigureAwait(false); }
        catch (Exception error) { ReportFailure(error); throw; }
    }

    /// <summary>Retires discarded sample accounting without reusing buffers still independently owned by Windows.</summary>
    /// <remarks>Seek and closure can discard samples without Processed notifications. Call outside the state lock
    /// after removing their tracking entries; native event removal can reenter source callbacks.</remarks>
    private Exception? RetireSubmittedSamples(
        KeyValuePair<MediaStreamSample, NativeMediaBufferReservation>[] submitted)
    {
        Exception? failure = null;
        foreach (var entry in submitted)
        {
            try { entry.Key.Processed -= OnSampleProcessed; }
            catch (Exception error) { failure = Combine(failure, error); }
            finally { entry.Value.Dispose(); }
        }
        return failure;
    }

    /// <summary>Preserves both failures when independent native retirement steps fail.</summary>
    private static Exception Combine(Exception? previous, Exception next) =>
        previous is null ? next : new AggregateException(previous, next);

    /// <summary>Creates the already drained state used before the first native request.</summary>
    private static TaskCompletionSource CompletedDrain()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        completion.SetResult();
        return completion;
    }
}
