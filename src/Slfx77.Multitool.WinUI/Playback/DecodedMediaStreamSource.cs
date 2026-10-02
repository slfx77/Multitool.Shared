using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Security.Cryptography;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Playback;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Feeds owned decoded audio and video into the native player's single presentation clock.</summary>
/// <remarks>
///     The initially selected track descriptors are fixed. Changing tracks requires a newly prepared input.
///     Every native sample receives a private buffer; decoded owners are never exposed to Windows. Count and
///     logical-byte reservations include submitted samples until Processed within the active seek generation.
///     An explicit start retires tracking for discarded samples; Windows may retain those independent buffers
///     after a seek or closure without reporting Processed. They are never reused. Those deferred native copies,
///     pool bucket rounding, decoder scratch space, object overhead and garbage-collection timing are outside
///     the active-generation logical budget; it is not a hard process-memory limit.
///     The declared native canvas is <see cref="PresentationScale" /> times the stored canvas on each axis: every frame
///     is enlarged nearest-neighbor into its private sample, with the red/blue swap folded into that pass, so a
///     pixel-perfect presenter has no fractional resampling left to do. A bridge that does not own its session (see
///     <see cref="Create" />) leaves the session alive for the next bridge at the next scale.
/// </remarks>
public sealed class DecodedMediaStreamSource : IAsyncDisposable
{
    private const int AudioFramesPerSample = 2048;
    private const int MaximumPendingRequests = 16;
    private const int MaximumSampleTraces = 8;
    private static long _nextTraceSource;
    private readonly AudioStreamDescriptor? _audio;
    private readonly NativeMediaBufferBudget? _audioBudget;
    private readonly DecodedAudioFormat? _audioFormat;
    private readonly object _gate = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly bool _ownsSession;
    private readonly HashSet<NativeDecodedMediaRequest> _requests = [];
    private readonly IDecodedMediaSession _session;
    private readonly MediaStreamSource _stream;
    private readonly Dictionary<MediaStreamSample, NativeMediaBufferReservation> _submitted = [];
    private readonly bool _sampleTraceEnabled = Environment.GetEnvironmentVariable("BMT_DECODED_SAMPLE_TRACE") == "1";
    private readonly long _traceSource = Interlocked.Increment(ref _nextTraceSource);
    private readonly ConditionalWeakTable<NativeDecodedMediaRequest, SampleTrace> _requestTraces = new();
    private readonly ConditionalWeakTable<MediaStreamSample, SampleTrace> _sampleTraces = new();
    private readonly VideoStreamDescriptor? _video;
    private readonly NativeMediaBufferBudget? _videoBudget;
    private readonly DecodedVideoFormat? _videoFormat;
    private bool _audioReady;
    private bool _closed;
    private TaskCompletionSource _drained = CompletedDrain();
    private Exception? _failure;
    private TimeSpan? _lastAudioEnd;
    private TimeSpan? _lastVideoEnd;
    private MediaPlaybackSession? _presentation;
    private Task? _quiescence;
    private bool _readStarted;
    private Task _ready = Task.CompletedTask;
    private Exception? _requestRetirementFailure;
    private Task? _shutdown;
    private bool _started;
    private NativeDecodedStartingState? _startingState;
    private long _version;
    private bool _videoReady;
    private int _sampleTraceCount;
    private long _clockPresentationEpoch;
    private int _clockTraceStarted;
    private PresentationTrace? _clockPresentation;

    /// <summary>Diagnostic attachment identity; never changes native ownership.</summary>
    private sealed record PresentationTrace(MediaPlaybackSession Session, long Epoch);

    /// <summary>Bounded diagnostic metadata only; never retains decoded pixels or a native sample.</summary>
    private sealed class SampleTrace(int order, long version, long admitted)
    {
        internal int Order { get; } = order;
        internal long Version { get; } = version;
        internal long Admitted { get; } = admitted;
        internal long? DecodedTimestamp { get; set; }
        internal long? DecodedDuration { get; set; }
        internal long? Timestamp { get; set; }
        internal long? Duration { get; set; }
        internal string? PixelSha256 { get; set; }
    }

    /// <summary>
    ///     Configures native descriptors for a session aligned at TimelineOrigin without transferring ownership on
    ///     failure.
    /// </summary>
    private DecodedMediaStreamSource(IDecodedMediaSession session, int maximumSamples, long maximumBytes,
        int presentationScale, bool ownsSession)
    {
        _session = session;
        Description = session.Description;
        Selection = session.Selection;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumSamples);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(presentationScale);
        PresentationScale = presentationScale;
        _ownsSession = ownsSession;
        _videoFormat = SelectedTrack(Selection.VideoTrackId, DecodedMediaKind.Video)?.Video;
        _audioFormat = SelectedTrack(Selection.AudioTrackId, DecodedMediaKind.Audio)?.Audio;
        if ((Selection.VideoTrackId is not null && _videoFormat is null) ||
            (Selection.AudioTrackId is not null && _audioFormat is null))
            throw new InvalidDataException("The selected decoded track has no presentation format.");
        (_videoBudget, _audioBudget) = CreateBudgets(maximumSamples, maximumBytes);
        _video = _videoFormat is { } video ? CreateVideoDescriptor(video, presentationScale) : null;
        _audio = _audioFormat is { } audio ? CreateAudioDescriptor(audio) : null;
        _stream = (_video, _audio) switch
        {
            ({ } videoDescriptor, { } audioDescriptor) => new MediaStreamSource(videoDescriptor, audioDescriptor),
            ({ } videoDescriptor, null) => new MediaStreamSource(videoDescriptor),
            (null, { } audioDescriptor) => new MediaStreamSource(audioDescriptor),
            _ => throw new ArgumentException("Native playback requires a selected supported track.", nameof(session))
        };
        if (Description.Duration is { } duration) _stream.Duration = duration;
        PresentationDuration = Description.Duration;
        // Windows requires an assigned duration for native seeking. Decoder replay support alone
        // cannot provide a native seek range, and an unknown duration must not become a fabricated limit.
        _stream.CanSeek = Description.SeekKind != DecodedMediaSeekKind.None && Description.Duration is { Ticks: > 0 };
        _stream.BufferTime = TimeSpan.Zero;
        _stream.SampleRequested += OnSampleRequested;
        _stream.Starting += OnStarting;
        _stream.Closed += OnClosed;
        try
        {
            Source = MediaSource.CreateFromMediaStreamSource(_stream);
        }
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

    /// <summary>The positive whole factor by which each stored frame is enlarged before it reaches Windows.</summary>
    /// <remarks>
    ///     The video descriptor declares PresentationScale times the stored width and height; the player's
    ///     natural video size reports that enlarged canvas, while sample timing is unchanged.
    /// </remarks>
    public int PresentationScale { get; }

    /// <summary>The original decoder or native request failure, if any, rather than an invented end of stream.</summary>
    public Exception? Failure
    {
        get
        {
            lock (_gate) return _failure;
        }
    }

    /// <summary>The coherent current seek state, or null before the first explicit native start.</summary>
    internal NativeDecodedStartingState? StartingState
    {
        get
        {
            lock (_gate) return _startingState;
        }
    }

    /// <summary>Whether this native presentation has both decoder seeking and an established Windows timeline range.</summary>
    internal bool CanSeek => _stream.CanSeek;

    /// <summary>Established native presentation span, including a completed independent scan when source metadata was unknown.</summary>
    internal TimeSpan? PresentationDuration { get; private set; }

    /// <summary>Stops new requests and drains native deferrals before releasing the decoder and its retained inputs.</summary>
    /// <returns>The same shutdown operation for repeated calls, including any native closure or decoder failure.</returns>
    public ValueTask DisposeAsync()
    {
        return new ValueTask(BeginShutdown());
    }

    /// <summary>Publishes explicit native seek identity before the decoder or a native completion can advance it.</summary>
    internal event Action<DecodedMediaStreamSource, NativeDecodedStartingState>? StartingRequested;

    /// <summary>
    ///     Reports the aligned primary track's target only after its native sample deferral completes, with its exact
    ///     seek identity.
    /// </summary>
    internal event Action<DecodedMediaStreamSource, NativeDecodedStartingState>? StartingReady;

    /// <summary>Checks readiness without accepting samples from an earlier seek or a retired source.</summary>
    internal bool IsStartingReady(long version)
    {
        lock (_gate)
            return !_closed && _failure is null && _startingState is { IsReady: true } state &&
                   state.Version == version;
    }

    /// <summary>Creates the common native bridge, taking session ownership only when construction succeeds.</summary>
    /// <param name="session">
    ///     An exclusively owned session with all selected tracks aligned at TimelineOrigin and no samples consumed.
    ///     The first native zero start preserves that warmed state; callers must reset or seek an already consumed session
    ///     before adoption.
    /// </param>
    /// <param name="maximumSamples">Maximum decoded, converted and active-generation in-flight sample reservations.</param>
    /// <param name="maximumBytes">
    ///     Maximum reserved logical sample bytes, including decoded data and its native copy at the
    ///     presentation scale (see <see cref="VideoPresentationFit.SampleBytes" />); allocator overhead and native copies
    ///     retained after a seek or closure are additional.
    /// </param>
    /// <param name="presentationScale">
    ///     The positive whole factor by which each stored frame is enlarged, nearest-neighbor,
    ///     before it is handed to Windows. The declared canvas is this many times the stored canvas on each axis, and each
    ///     native sample carries that many squared times the stored pixel bytes.
    /// </param>
    /// <param name="ownsSession">
    ///     Whether shutdown disposes the session. False lets an owner present the same session
    ///     through another bridge at another scale; that owner must seek the session back to TimelineOrigin before
    ///     adopting it again, because the first zero Starting of a bridge skips the seek and trusts the warmed state.
    /// </param>
    /// <returns>
    ///     The bridge, disposed after its player detaches; it owns the session only when <paramref name="ownsSession" />
    ///     is true.
    /// </returns>
    /// <exception cref="NotSupportedException">The selected track is unsupported.</exception>
    public static DecodedMediaStreamSource Create(IDecodedMediaSession session,
        int maximumSamples = 8, long maximumBytes = 128L * 1024 * 1024, int presentationScale = 1,
        bool ownsSession = true)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(presentationScale);
        return new DecodedMediaStreamSource(session, maximumSamples, maximumBytes, presentationScale, ownsSession);
    }

    /// <summary>
    ///     Rejects new requests immediately, then cancels and drains accepted native deferrals without disposing their
    ///     owners.
    /// </summary>
    /// <returns>The shared quiescence task, including any cancellation or native deferral-completion failure.</returns>
    /// <remarks>
    ///     Await this phase before detaching or closing a player that can wait for outstanding source requests.
    ///     This phase does not dispose Source or the decoder, unsubscribe events, or retire submitted-sample accounting.
    ///     Concurrent
    ///     disposal and native Closed reuse this phase; a failed phase remains failed for every caller.
    /// </remarks>
    internal Task QuiesceAsync()
    {
        lock (_gate)
        {
            if (_quiescence is not null) return _quiescence;
            _closed = true;
            Volatile.Write(ref _presentation, null);
            Volatile.Write(ref _clockPresentation, null);
            var drain = _drained.Task;
            _quiescence = Task.Run(() => QuiesceCoreAsync(drain));
            return _quiescence;
        }
    }

    /// <summary>
    ///     Admits completed extents without rebasing timestamps, altering original metadata or fabricating a native
    ///     range.
    /// </summary>
    internal void ApplyTimeline(DecodedMediaTimeline timeline)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        if (timeline.TimelineOrigin != Description.TimelineOrigin ||
            timeline.Extents.Count != Description.Tracks.Count ||
            !timeline.Extents.Select(extent => extent.TrackId).Order(StringComparer.Ordinal)
                .SequenceEqual(Description.Tracks.Select(track => track.Id).Order(StringComparer.Ordinal)))
            throw new InvalidDataException("Observed timeline identities do not match the retained native input.");
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closed, this);
        }

        if (Description.Duration is not null || timeline.Duration is not { } duration) return;
        // Native setters may raise callbacks; never hold the source/request gate across those calls.
        _stream.Duration = duration;
        _stream.CanSeek = Description.SeekKind != DecodedMediaSeekKind.None && duration > TimeSpan.Zero;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closed, this);
            PresentationDuration = duration;
        }
    }

    /// <summary>Finds the exact selected occurrence without hiding present but unsupported alternatives.</summary>
    private DecodedMediaTrack? SelectedTrack(string? id, DecodedMediaKind kind)
    {
        if (id is null) return null;
        var track = Description.Tracks.SingleOrDefault(item => item.Id == id && item.Kind == kind)
                    ?? throw new ArgumentException("The selected decoded track does not exist.");
        if (!track.IsSupported)
            throw new NotSupportedException(track.UnsupportedReason ?? "The selected track is unsupported.");
        return track;
    }

    /// <summary>
    ///     Declares the enlarged canvas, the display aspect and an optional rate hint while sample timing remains
    ///     authoritative.
    /// </summary>
    /// <param name="format">The decoded geometry.</param>
    /// <param name="presentationScale">
    ///     The whole enlargement applied to each axis; the pixel aspect is unaffected because it
    ///     cancels.
    /// </param>
    private static VideoStreamDescriptor CreateVideoDescriptor(DecodedVideoFormat format, int presentationScale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.StoredWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.StoredHeight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.DisplayWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.DisplayHeight);
        var properties = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8,
            checked((uint)(presentationScale * format.StoredWidth)),
            checked((uint)(presentationScale * format.StoredHeight)));
        var numerator = checked((long)format.DisplayWidth * format.StoredHeight);
        var denominator = checked((long)format.DisplayHeight * format.StoredWidth);
        var divisor = GreatestCommonDivisor(numerator, denominator);
        if (format.PixelAspect is { } aspect && (aspect.Numerator <= 0 || aspect.Denominator <= 0 ||
                                                 (Int128)numerator * aspect.Denominator !=
                                                 (Int128)denominator * aspect.Numerator))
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

    /// <summary>The audio reservations <see cref="CreateBudgets" /> carves out of a combined budget beside a video track.</summary>
    /// <param name="audio">The selected audio format.</param>
    /// <param name="videoSamples">The positive sample count planned for the video track alone.</param>
    /// <returns>The samples and bytes to add to a video-only plan so the video track keeps exactly that plan.</returns>
    /// <remarks>
    ///     CreateBudgets takes Math.Min(2, maximumSamples - 1) audio samples of one peak each; with this allowance
    ///     added, maximumSamples - 1 is at least 2, so it takes exactly these two and the planned video budget is untouched.
    /// </remarks>
    internal static (int Samples, long Bytes) AudioAllowance(DecodedAudioFormat audio, int videoSamples)
    {
        ArgumentNullException.ThrowIfNull(audio);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(videoSamples);
        const int audioSamples = 2;
        var audioPeak = checked((long)AudioFramesPerSample * audio.Channels * sizeof(float) * 2);
        return (audioSamples, checked(audioPeak * audioSamples));
    }

    /// <summary>Reserves independent track capacity so video prefetch cannot starve audio needed for native presentation.</summary>
    private (NativeMediaBufferBudget? Video, NativeMediaBufferBudget? Audio) CreateBudgets(int maximumSamples,
        long maximumBytes)
    {
        if (_videoFormat is null) return (null, new NativeMediaBufferBudget(maximumSamples, maximumBytes));
        if (_audioFormat is null) return (new NativeMediaBufferBudget(maximumSamples, maximumBytes), null);
        if (maximumSamples < 2)
            throw new ArgumentOutOfRangeException(nameof(maximumSamples),
                "Audio/video playback requires capacity for both tracks.");
        var videoPeak =
            VideoPresentationFit.SampleBytes(_videoFormat.StoredWidth, _videoFormat.StoredHeight, PresentationScale);
        var audioPeak = checked((long)AudioFramesPerSample * _audioFormat.Channels * sizeof(float) * 2);
        if (videoPeak <= 0 || audioPeak <= 0 || videoPeak > maximumBytes - audioPeak)
            throw new InvalidDataException(
                "The native playback budget cannot hold one sample from each selected track.");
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
        var traceVideo = IsDiagnosticVideoRequest(args.Request);
        Task ready;
        lock (_gate)
        {
            if (_closed) return;
            ready = _ready;
            request = AddRequest(() => deferral?.Complete());
            if (request is not null && traceVideo && _sampleTraceCount < MaximumSampleTraces)
                _requestTraces.Add(request, new SampleTrace(++_sampleTraceCount, request.Version, Stopwatch.GetTimestamp()));
        }

        if (request is null)
        {
            ReportRequestLimit();
            return;
        }

        TraceSampleRequest(request, "admitted");

        try
        {
            deferral = args.Request.GetDeferral();
        }
        catch (Exception error)
        {
            ReportFailure(error);
            FinishRequest(request);
            return;
        }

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
        lock (_gate)
        {
            if (_closed) return;
        }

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
            Trace.WriteLine(FormattableString.Invariant(
                $"DecodedSeek Starting-retired version={announced.Version} samples={discarded.Length}"));
            if (retirementFailure is not null) ReportFailure(retirementFailure);
        }

        if (request is null)
        {
            ReportRequestLimit();
            return;
        }

        try
        {
            deferral = args.Request.GetDeferral();
            if (announced is not null) StartingRequested?.Invoke(this, announced);
        }
        catch (Exception error)
        {
            ReportFailure(error);
            FinishRequest(request);
            return;
        }

        _ = Task.Run(() => RunRequestAsync(request, async () =>
        {
            foreach (var prior in obsolete)
            {
                try
                {
                    prior.Cancel();
                }
                catch (Exception error)
                {
                    ReportFailure(error);
                }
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
        if (_requests.Count == 0)
            _drained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _requests.Add(request);
        return request;
    }

    /// <summary>Observes decoder failures and completes every accepted native deferral on every exit path.</summary>
    private async Task RunRequestAsync(NativeDecodedMediaRequest request, Func<Task> work)
    {
        try
        {
            await work().ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (IsObsolete(request))
        {
        }
        catch (Exception error)
        {
            ReportFailure(error);
        }
        finally
        {
            FinishRequest(request);
        }
    }

    /// <summary>Completes native work outside the state lock before signaling that source prerequisites can retire.</summary>
    private void FinishRequest(NativeDecodedMediaRequest request)
    {
        var completed = false;
        try
        {
            request.Dispose();
            completed = true;
            TraceSampleRequest(request, "deferral-completed");
        }
        catch (Exception error)
        {
            TraceSampleRequest(request, "deferral-failed");
            lock (_gate) _requestRetirementFailure = Combine(_requestRetirementFailure, error);
            ReportFailure(error);
        }

        try
        {
            if (completed && request.TargetSample is { } target)
            {
                var ready = MarkTrackReady(request, target.Video, target.Timestamp, target.Duration);
                if (ready is not null) StartingReady?.Invoke(this, ready);
            }
        }
        catch (OperationCanceledException) when (IsObsolete(request))
        {
        }
        catch (Exception error)
        {
            ReportFailure(error);
        }

        lock (_gate)
        {
            _requests.Remove(request);
            if (_requests.Count == 0) _drained.TrySetResult();
        }
    }

    /// <summary>Rejects an excessive native request without creating an unbounded deferral queue.</summary>
    private void ReportRequestLimit()
    {
        ReportFailure(new InvalidOperationException("The native source exceeded its pending request limit."));
    }

    /// <summary>Recognizes superseded work even before its cancellation callback has reached the decoder.</summary>
    private bool IsObsolete(NativeDecodedMediaRequest request)
    {
        lock (_gate) return _closed || request.Version != _version || request.Token.IsCancellationRequested;
    }

    /// <summary>
    ///     Enlarges one bounded RGBA frame by the presentation scale into an independent native BGRA sample with
    ///     unchanged timing.
    /// </summary>
    private async Task ProvideVideoAsync(MediaStreamSourceSampleRequest native, NativeDecodedMediaRequest request)
    {
        var format = _videoFormat!;
        var bytes = VideoPresentationFit.SampleBytes(format.StoredWidth, format.StoredHeight, PresentationScale);
        var reservation = await _videoBudget!.AcquireAsync(bytes, request.Token).ConfigureAwait(false);
        try
        {
            ValidateRequest(request);
            await using var decoded = await _session.ReadVideoAsync(request.Token).ConfigureAwait(false);
            if (decoded is null)
            {
                TraceSampleRequest(request, "decoded-end");
                await HoldEndAsync(true, request.Token).ConfigureAwait(false);
                PublishEnd(native, request, true);
                return;
            }

            ValidateSample(request, decoded.Generation);
            if (_requestTraces.TryGetValue(request, out var trace))
            {
                trace.DecodedTimestamp = decoded.Timestamp.Ticks;
                trace.DecodedDuration = decoded.Duration.Ticks;
                TraceSample(trace, "decoded");
            }
            // The geometry check is against the stored canvas; the enlargement is this bridge's, not the decoder's.
            if (decoded.Image.Width != format.StoredWidth || decoded.Image.Height != format.StoredHeight)
                throw new InvalidDataException("A decoded video frame changed the registered canvas geometry.");
            // Tightly packed BGRA8 at PresentationScale times the stored canvas (stride PresentationScale * StoredWidth * 4).
            var pixels =
                new byte[checked((int)NearestNeighborUpscaler.ScaledByteCount(format.StoredWidth, format.StoredHeight,
                    PresentationScale))];
            NearestNeighborUpscaler.Upscale(decoded.Image.Pixels.Span, format.StoredWidth, format.StoredHeight,
                PresentationScale, pixels, true);
            request.Token.ThrowIfCancellationRequested();
            await decoded.DisposeAsync().ConfigureAwait(false);
            var sample =
                MediaStreamSample.CreateFromBuffer(pixels.AsBuffer(), decoded.Timestamp - Description.TimelineOrigin);
            sample.Duration = decoded.Duration;
            sample.KeyFrame = true;
            PrepareSampleTrace(request, sample, pixels);
            PublishSample(native, request, sample, reservation, true, decoded.Timestamp - Description.TimelineOrigin,
                decoded.Duration);
            reservation = null;
        }
        finally
        {
            reservation?.Dispose();
        }
    }

    /// <summary>Copies bounded interleaved IEEE float PCM, preserving the decoder's integer-frame-derived timeline.</summary>
    private async Task ProvideAudioAsync(MediaStreamSourceSampleRequest native, NativeDecodedMediaRequest request)
    {
        var format = _audioFormat!;
        var bytes = checked((long)AudioFramesPerSample * format.Channels * sizeof(float));
        var reservation = await _audioBudget!.AcquireAsync(checked(bytes * 2), request.Token).ConfigureAwait(false);
        try
        {
            ValidateRequest(request);
            await using var decoded =
                await _session.ReadAudioAsync(AudioFramesPerSample, request.Token).ConfigureAwait(false);
            if (decoded is null)
            {
                await HoldEndAsync(false, request.Token).ConfigureAwait(false);
                PublishEnd(native, request, false);
                return;
            }

            ValidateSample(request, decoded.Generation);
            if (decoded.Channels != format.Channels || decoded.SampleRate != format.SampleRate ||
                decoded.FrameCount > AudioFramesPerSample)
                throw new InvalidDataException("Decoded audio does not match the registered bounded PCM format.");
            var pcm = MemoryMarshal.AsBytes(decoded.Samples.Span).ToArray();
            await decoded.DisposeAsync().ConfigureAwait(false);
            var sample =
                MediaStreamSample.CreateFromBuffer(pcm.AsBuffer(), decoded.Timestamp - Description.TimelineOrigin);
            sample.Duration = decoded.Duration;
            sample.KeyFrame = true;
            PublishSample(native, request, sample, reservation, false, decoded.Timestamp - Description.TimelineOrigin,
                decoded.Duration);
            reservation = null;
        }
        finally
        {
            reservation?.Dispose();
        }
    }

    /// <summary>Rejects canceled, retired and stale requests before touching the native source or decoder.</summary>
    private void ValidateRequest(NativeDecodedMediaRequest request)
    {
        lock (_gate)
        {
            request.Token.ThrowIfCancellationRequested();
            if (_closed || request.Version != _version) throw new OperationCanceledException(request.Token);
            if (_failure is not null)
                throw new InvalidOperationException("The native decoded source has failed.", _failure);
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
    internal void AttachPresentation(MediaPlaybackSession? presentation)
    {
        Volatile.Write(ref _presentation, presentation);
        if (!_sampleTraceEnabled) return;
        Volatile.Write(ref _clockPresentation, presentation is null ? null :
            new PresentationTrace(presentation, Interlocked.Increment(ref _clockPresentationEpoch)));
        if (presentation is null || Interlocked.Exchange(ref _clockTraceStarted, 1) != 0) return;
        try { _ = Task.Run(TracePresentationClockAsync); }
        catch (Exception) { /* Diagnostic scheduling cannot fail presentation attachment. */ }
    }

    /// <summary>Samples at most 600 native clock observations over 60 seconds without altering playback.</summary>
    private async Task TracePresentationClockAsync()
    {
        try
        {
            var started = Stopwatch.GetTimestamp();
            for (var ordinal = 1; ordinal <= 600 && Stopwatch.GetElapsedTime(started).TotalSeconds < 60; ordinal++)
            {
                var attached = Volatile.Read(ref _clockPresentation);
                if (attached is null || Volatile.Read(ref _presentation) is null) return;
                var begin = Stopwatch.GetTimestamp();
                long beforeVersion;
                lock (_gate)
                {
                    if (_closed) return;
                    beforeVersion = _version;
                }
                long? position = null;
                var beforeState = "Unavailable";
                var afterState = "Unavailable";
                var status = "observed";
                try
                {
                    beforeState = attached.Session.PlaybackState.ToString();
                    position = attached.Session.Position.Ticks;
                    afterState = attached.Session.PlaybackState.ToString();
                }
                catch (Exception error) { status = error.GetType().Name; }
                long afterVersion;
                lock (_gate)
                {
                    afterVersion = _version;
                    if (_closed) status = "retired";
                }
                if (!ReferenceEquals(attached, Volatile.Read(ref _clockPresentation)) ||
                    !ReferenceEquals(attached.Session, Volatile.Read(ref _presentation))) status = "replaced";
                if (beforeVersion != afterVersion) status = "source-version-changed";
                var end = Stopwatch.GetTimestamp();
                Trace.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"DecodedSeek event=DiagnosticClock ticks={begin} clockEndTicks={end} qpcFrequency={Stopwatch.Frequency} " +
                    $"source={_traceSource} presentation={attached.Epoch} ordinal={ordinal} sourceVersion={beforeVersion} sourceVersionAfter={afterVersion} " +
                    $"nativePosition={position} nativeStateBefore={beforeState} nativeStateAfter={afterState} clockStatus={status}"));
                await Task.Delay(100).ConfigureAwait(false);
            }
        }
        catch (Exception) { /* Observation and listener failures must not become playback failures. */ }
    }

    /// <summary>Defers a track's end until the presentation clock has passed its last published sample.</summary>
    /// <param name="video">Whether the ended track is the video track.</param>
    /// <param name="token">The request's token; a seek, stop or shutdown retires the deferral through it.</param>
    /// <remarks>See <see cref="NativeEndOfStreamGate" /> for why the pipeline must not learn of the end early.</remarks>
    private async Task HoldEndAsync(bool video, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        TimeSpan? lastEnd;
        lock (_gate) lastEnd = video ? _lastVideoEnd : _lastAudioEnd;
        var presentation = Volatile.Read(ref _presentation);
        if (lastEnd is null || presentation is null) return;
        var held = new Stopwatch();
        TimeSpan? budget = null;
        TimeSpan? clock = null;
        var polls = 0;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(presentation, Volatile.Read(ref _presentation))) return;
            var running = false;
            try
            {
                clock = presentation.Position;
                running = presentation.PlaybackState == MediaPlaybackState.Playing;
            }
            catch (Exception failure) when (failure is COMException or ObjectDisposedException
                                                or InvalidOperationException)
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

        Trace.WriteLine(FormattableString.Invariant(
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
        MediaStreamSample sample, NativeMediaBufferReservation reservation, bool video, TimeSpan timestamp,
        TimeSpan duration)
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
            TraceSampleRequest(request, "assignment-enter");
            native.Sample = sample;
            TraceSampleRequest(request, "assignment-returned");
            request.TargetSample = new NativeDecodedTargetSample(video, timestamp, duration);
        }
        catch
        {
            TraceSampleRequest(request, "assignment-failed");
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
            // A future sample establishes a real leading gap; waiting for a sample that covers that
            // gap would never finish. Earlier preroll must still reach or extend past the target.
            if (timestamp is { } start &&
                (duration is not { Ticks: > 0 } length || (start <= actual && actual - start >= length)))
                return null;
            if (video) _videoReady = true;
            else _audioReady = true;
            if (!(_videoReady && _audioReady)) return null;
            return _startingState = state with { IsReady = true };
        }
    }

    /// <summary>Releases current-generation capacity when Windows reports that its private buffer is no longer needed.</summary>
    private void OnSampleProcessed(MediaStreamSample sender, object args)
    {
        if (_sampleTraces.TryGetValue(sender, out var trace))
        {
            TraceSample(trace, "processed");
            _sampleTraces.Remove(sender);
        }
        NativeMediaBufferReservation? reservation;
        lock (_gate) _submitted.Remove(sender, out reservation);
        if (reservation is null) return;
        try
        {
            sender.Processed -= OnSampleProcessed;
        }
        catch (Exception error)
        {
            ReportFailure(error);
        }
        finally
        {
            reservation.Dispose();
        }
    }

    /// <summary>Checks the track only for an explicitly enabled diagnostic; observation failure leaves playback alone.</summary>
    private bool IsDiagnosticVideoRequest(MediaStreamSourceSampleRequest request)
    {
        if (!_sampleTraceEnabled) return false;
        try { return request.StreamDescriptor is VideoStreamDescriptor && _video is not null; }
        catch (Exception) { return false; }
    }

    /// <summary>Associates the first eight admitted video requests with a stable identity of the independently owned BGRA sample.</summary>
    private void PrepareSampleTrace(NativeDecodedMediaRequest request, MediaStreamSample sample, byte[] pixels)
    {
        if (!_requestTraces.TryGetValue(request, out var trace)) return;
        try
        {
            trace.Timestamp = sample.Timestamp.Ticks;
            trace.Duration = sample.Duration.Ticks;
            trace.PixelSha256 = Convert.ToHexStringLower(SHA256.HashData(pixels));
            _sampleTraces.Add(sample, trace);
        }
        catch (Exception) { TraceSample(trace, "pixel-identity-unavailable"); }
    }

    /// <summary>Records one stage without retaining or changing the native request.</summary>
    private void TraceSampleRequest(NativeDecodedMediaRequest request, string stage)
    {
        if (_requestTraces.TryGetValue(request, out var trace)) TraceSample(trace, stage);
    }

    /// <summary>Samples the borrowed native clock outside bridge locks; tracing failures do not become playback failures.</summary>
    private void TraceSample(SampleTrace trace, string stage)
    {
        try
        {
            var qpc = Stopwatch.GetTimestamp();
            long? position = null;
            var state = "Unavailable";
            var clockStatus = "not-attached";
            var presentation = Volatile.Read(ref _presentation);
            if (presentation is not null)
            {
                try
                {
                    position = presentation.Position.Ticks;
                    state = presentation.PlaybackState.ToString();
                    clockStatus = ReferenceEquals(presentation, Volatile.Read(ref _presentation)) ? "observed" : "replaced";
                }
                catch (Exception error) { clockStatus = error.GetType().Name; }
            }

            Trace.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"DecodedSample ticks={qpc} clockEndTicks={Stopwatch.GetTimestamp()} thread={Environment.CurrentManagedThreadId} " +
                $"source={_traceSource} request={trace.Order} admitted={trace.Admitted} version={trace.Version} track=video stage={stage} " +
                $"decodedTimestamp={trace.DecodedTimestamp} decodedDuration={trace.DecodedDuration} sampleTimestamp={trace.Timestamp} duration={trace.Duration} " +
                $"pixelSha256={trace.PixelSha256} nativePosition={position} nativeState={state} clockStatus={clockStatus}"));
        }
        catch (Exception) { /* Diagnostic output must not change sample completion or source retirement. */ }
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
        try
        {
            _stream.NotifyError(MediaStreamSourceErrorStatus.DecodeError);
        }
        catch (Exception nativeError)
        {
            lock (_gate) _failure = new AggregateException(_failure!, nativeError);
        }
    }

    /// <summary>Shares quiescence and final cleanup when Windows independently closes the stream.</summary>
    private void OnClosed(MediaStreamSource sender, MediaStreamSourceClosedEventArgs args)
    {
        _ = BeginShutdown();
    }

    /// <summary>Shares one final shutdown after the same request-quiescence phase used by native-player retirement.</summary>
    /// <returns>The shared final cleanup task, retaining every original quiescence and closure failure.</returns>
    private Task BeginShutdown()
    {
        lock (_gate)
        {
            if (_shutdown is not null) return _shutdown;
            var quiescence = QuiesceAsync();
            _shutdown = Task.Run(() => ShutdownAsync(quiescence));
            return _shutdown;
        }
    }

    /// <summary>Cancels outside the state lock and waits for all accepted workers to complete their native deferrals.</summary>
    /// <param name="drain">The stable request drain captured after admission was closed.</param>
    /// <returns>Completion without disposing any native source, decoder, sample accounting or retained input.</returns>
    private async Task QuiesceCoreAsync(Task drain)
    {
        Exception? failure = null;
        try
        {
            _lifetime.Cancel();
        }
        catch (Exception error)
        {
            failure = error;
        }

        await drain.ConfigureAwait(false);
        lock (_gate)
        {
            if (_requestRetirementFailure is { } retirementFailure)
                failure = Combine(failure, retirementFailure);
        }

        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    /// <summary>
    ///     Closes native ownership, drains callbacks and releases independent copies without awaiting discarded Processed
    ///     events.
    /// </summary>
    /// <param name="quiescence">The shared cancellation and deferral-drain phase that must finish before native cleanup.</param>
    /// <returns>Completion after native cleanup and, when owned, decoder disposal.</returns>
    /// <remarks>
    ///     A native close failure retains the decoded session, so its input prerequisites remain alive for failure handling.
    ///     A bridge that does not own its session never disposes it; the owner does, after this shutdown has drained.
    /// </remarks>
    private async Task ShutdownAsync(Task quiescence)
    {
        Exception? closeFailure = null;
        try
        {
            await quiescence.ConfigureAwait(false);
        }
        catch (Exception error)
        {
            closeFailure = error;
        }

        try
        {
            _stream.SampleRequested -= OnSampleRequested;
        }
        catch (Exception error)
        {
            closeFailure = Combine(closeFailure, error);
        }

        try
        {
            _stream.Starting -= OnStarting;
        }
        catch (Exception error)
        {
            closeFailure = Combine(closeFailure, error);
        }

        try
        {
            _stream.Closed -= OnClosed;
        }
        catch (Exception error)
        {
            closeFailure = Combine(closeFailure, error);
        }

        try
        {
            Source.Dispose();
        }
        catch (Exception error)
        {
            closeFailure = closeFailure is null ? error : new AggregateException(closeFailure, error);
        }

        KeyValuePair<MediaStreamSample, NativeMediaBufferReservation>[] submitted;
        lock (_gate)
        {
            submitted = [.. _submitted];
            _submitted.Clear();
        }

        if (RetireSubmittedSamples(submitted) is { } retirementFailure)
            closeFailure = Combine(closeFailure, retirementFailure);
        try
        {
            _lifetime.Dispose();
        }
        catch (Exception error)
        {
            closeFailure = Combine(closeFailure, error);
        }

        if (closeFailure is not null)
        {
            ReportFailure(closeFailure);
            ExceptionDispatchInfo.Capture(closeFailure).Throw();
        }

        if (!_ownsSession) return;
        try
        {
            await _session.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception error)
        {
            ReportFailure(error);
            throw;
        }
    }

    /// <summary>Retires discarded sample accounting without reusing buffers still independently owned by Windows.</summary>
    /// <remarks>
    ///     Seek and closure can discard samples without Processed notifications. Call outside the state lock
    ///     after removing their tracking entries; native event removal can reenter source callbacks.
    /// </remarks>
    private Exception? RetireSubmittedSamples(
        KeyValuePair<MediaStreamSample, NativeMediaBufferReservation>[] submitted)
    {
        Exception? failure = null;
        foreach (var entry in submitted)
        {
            try
            {
                entry.Key.Processed -= OnSampleProcessed;
            }
            catch (Exception error)
            {
                failure = Combine(failure, error);
            }
            finally
            {
                entry.Value.Dispose();
            }
        }

        return failure;
    }

    /// <summary>Preserves both failures when independent native retirement steps fail.</summary>
    private static Exception Combine(Exception? previous, Exception next)
    {
        return previous is null ? next : new AggregateException(previous, next);
    }

    /// <summary>Creates the already drained state used before the first native request.</summary>
    private static TaskCompletionSource CompletedDrain()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        completion.SetResult();
        return completion;
    }
}
