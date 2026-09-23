using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.Core.Localization;
using System.Globalization;
using Windows.Media.Playback;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns prepared native playback while one existing stock preview borrows its current player.</summary>
/// <remarks>Call public methods on the preview's dispatcher thread. The session does not own or dispose the preview.</remarks>
public sealed class NativeMediaSession : IAsyncDisposable
{
    private readonly NativeMediaPreview _preview;
    private readonly OwnedPreparation<PreparedMediaInput> _preparation = new();
    private readonly NativeMediaRetirements _retired = new();
    private PreparedMediaInput? _input;
    private MediaPlayer? _player;
    private NativeWaveformPreparation? _waveform;
    private NativeDecodedSeekCoordinator? _seekCommands;
    private CancellationTokenRegistration _sourceRetirement;
    private long _version;
    private bool _disposed;
    private Task? _shutdown;

    /// <summary>Binds ownership to an existing native preview without creating another presentation surface.</summary>
    /// <param name="preview">The persistent stock preview borrowing this session's player.</param>
    public NativeMediaSession(NativeMediaPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        _preview = preview;
    }

    /// <summary>The borrowed current player, or null during preparation and after clearing.</summary>
    public MediaPlayer? Player => _player;

    /// <summary>Reports native failure on the owning dispatcher only while the originating player is current.</summary>
    public event EventHandler<string>? Failed;

    /// <summary>Requests playback, retaining that intent across a pending custom-codec seek.</summary>
    /// <remarks>Programmatic callers use this method instead of the borrowed player's Play when seek coordination is required.</remarks>
    public void Play()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_preview.IsPresentationActive) return;
        if (_seekCommands is { } commands) commands.Play();
        else _player?.Play();
    }

    /// <summary>Pauses native playback and cancels any Play retained for an unfinished custom-codec seek.</summary>
    public void Pause()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_seekCommands is { } commands) commands.Pause();
        else _player?.Pause();
    }

    /// <summary>Seeks the current native source and optionally resumes once its aligned custom-codec target is ready.</summary>
    /// <param name="position">Nonnegative elapsed native position, relative to the source timeline origin.
    /// Custom decoded sources clamp it to their known duration; an unknown duration remains seekable without an invented limit.</param>
    /// <param name="resumePlayback">Retains explicit Play intent for this target; false preserves ordinary native seek state.</param>
    /// <exception cref="NotSupportedException">The current native source does not support seeking.</exception>
    public void Seek(TimeSpan position, bool resumePlayback = false)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfLessThan(position, TimeSpan.Zero);
        if (_player is not { } player) return;
        if (_seekCommands is { } commands) commands.Seek(position, resumePlayback);
        else
        {
            if (!player.PlaybackSession.CanSeek) throw new NotSupportedException("The native media source does not support seeking.");
            player.PlaybackSession.Position = position;
            if (resumePlayback && _preview.IsPresentationActive) player.Play();
        }
    }

    /// <summary>Clears the old source, prepares a replacement, and disposes any canceled or superseded result.</summary>
    /// <param name="prepare">Returns an independently owned input. Failed factories must release their partial resources.</param>
    /// <param name="autoPlay">Starts only if the same presentation has remained active throughout preparation.</param>
    /// <param name="cancellationToken">The exact selected-source lifetime.</param>
    /// <returns>Completes after adoption or after canceled/stale result disposal; cancellation alone is not an error.</returns>
    /// <remarks>A same-selection preparation may finish paused after departure. Returning never restores autoplay.</remarks>
    public async Task ReplaceAsync(Func<CancellationToken, Task<PreparedMediaInput>> prepare, bool autoPlay = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        var version = ++_version;
        _sourceRetirement.Dispose();
        _sourceRetirement = cancellationToken.Register(() => _preview.DispatcherQueue.TryEnqueue(() =>
            _ = ClearCancelledSourceAsync(version)));
        var presentationVersion = _preview.PresentationVersion;
        var wasActive = _preview.IsPresentationActive;
        Exception? failure = null;
        Task retirement;
        try { _preparation.Cancel(); }
        catch (Exception ex) { failure = ex; }
        finally { retirement = RetireCurrentAsync(); }
        try { await retirement; }
        catch (Exception ex) { failure = failure is null ? ex : new AggregateException(failure, ex); }
        finally { _retired.RemoveSuccessful(retirement); }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        if (_disposed || version != _version || cancellationToken.IsCancellationRequested) return;
        Exception? activationFailure = null;
        var adopted = await _preparation.RunAsync(prepare, input =>
        {
            // Ordinary failure throws and leaves input with preparation. Failed native retirement instead
            // transfers input to our retained failure entry, then reports after this callback returns normally.
            activationFailure = Activate(input, autoPlay && wasActive && _preview.IsPresentationActive &&
                presentationVersion == _preview.PresentationVersion);
        }, cancellationToken);
        if (activationFailure is not null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(activationFailure).Throw();
        if (adopted && !_disposed && version == _version && !cancellationToken.IsCancellationRequested)
            StartWaveform(version, cancellationToken);
    }

    /// <summary>Cancels pending preparation and detaches playback before releasing its input and source owners.</summary>
    /// <returns>The current resource-release operation.</returns>
    public ValueTask ClearAsync()
    {
        VerifyAccess();
        _version++;
        _sourceRetirement.Dispose();
        try { _preparation.Cancel(); }
        finally { TrackRetirement(); }
        return new ValueTask(DrainRetirementsAsync());
    }

    /// <summary>Detaches synchronously, rejects new work, and drains preparation and all resource cleanup.</summary>
    /// <returns>The same shutdown operation for repeated calls.</returns>
    public ValueTask DisposeAsync()
    {
        VerifyAccess();
        if (_shutdown is not null) return new ValueTask(_shutdown);
        _disposed = true;
        _version++;
        _sourceRetirement.Dispose();
        TrackRetirement();
        _shutdown = ShutdownAsync();
        return new ValueTask(_shutdown);
    }

    /// <summary>Creates the native player with failure observation in place before assigning its source.</summary>
    private AggregateException? Activate(PreparedMediaInput input, bool autoPlay)
    {
        var player = new MediaPlayer();
        try
        {
            player.AutoPlay = false;
            player.Volume = _preview.Volume;
            player.MediaFailed += OnMediaFailed;
            _player = player;
            if (input.DecodedStream is { } decoded)
            {
                _seekCommands = new NativeDecodedSeekCoordinator(decoded, player, _preview,
                    error => ReportSeekFailure(player, error));
                decoded.AttachPresentation(player.PlaybackSession);
            }
            player.Source = input.Source;
            _preview.SetPlayer(player);
            if (autoPlay) Play();
            _input = input;
            return null;
        }
        catch (Exception activationFailure)
        {
            _player = null;
            _input = null;
            var commands = _seekCommands;
            _seekCommands = null;
            Exception? retirementFailure = null;
            try { commands?.Dispose(); }
            catch (Exception error) { retirementFailure = error; }
            try { _preview.SetPlayer(null); }
            catch (Exception error) { retirementFailure = retirementFailure is null ? error : new AggregateException(retirementFailure, error); }
            try { ReleasePlayer(player); }
            catch (Exception error)
            {
                retirementFailure = retirementFailure is null ? error : new AggregateException(retirementFailure, error);
            }
            if (retirementFailure is null) throw;
            var failure = new AggregateException(activationFailure, retirementFailure);
            _retired.AddFailed(failure, (player, input, commands));
            return failure;
        }
    }

    /// <summary>Starts optional scanning only after input ownership transfers and native playback can proceed independently.</summary>
    private void StartWaveform(long version, CancellationToken sourceLifetime)
    {
        if (_player is not { } player || _input?.OpenWaveformSource is not { } openWaveform) return;
        _preview.AudioWaveform.SetAvailable(true);
        try
        {
            var waveform = new NativeWaveformPreparation(openWaveform,
                (envelope, token) => PublishWaveformAsync(player, version, envelope, token), sourceLifetime,
                _input.WaveformCache);
            _waveform = waveform;
            _ = ObserveWaveformAsync(waveform, player, version);
        }
        catch (Exception error) { _preview.AudioWaveform.SetFailure(error.Message); }
    }

    /// <summary>Rejects native errors from any retired player before publishing them on the UI thread.</summary>
    private void OnMediaFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args)
    {
        var message = args.ErrorMessage;
        var error = args.Error;
        var extended = args.ExtendedErrorCode;
        var extendedMessage = extended?.Message;
        var extendedCode = extended?.HResult;
        _preview.DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed && ReferenceEquals(sender, _player))
                Failed?.Invoke(this, DescribeFailure(message, extendedMessage, error, extendedCode));
        });
    }

    /// <summary>Reports an asynchronous retained command failure only while its originating player remains current.</summary>
    private void ReportSeekFailure(MediaPlayer player, Exception error) => _preview.DispatcherQueue.TryEnqueue(() =>
    {
        if (!_disposed && ReferenceEquals(player, _player)) Failed?.Invoke(this, error.Message);
    });

    /// <summary>Preserves native error text or supplies a localized fallback with the actual native error identity.</summary>
    /// <param name="message">The platform's preferred description, which can be blank for malformed media.</param>
    /// <param name="extendedMessage">The optional platform exception's detail.</param>
    /// <param name="error">The native category, retained as an invariant identifier.</param>
    /// <param name="extendedCode">The optional original HRESULT, displayed as eight invariant hexadecimal digits.</param>
    /// <returns>A nonblank current-language description without changing native category or error-code identity.</returns>
    private string DescribeFailure(string? message, string? extendedMessage, MediaPlayerError error, int? extendedCode)
    {
        if (!string.IsNullOrWhiteSpace(message)) return message;
        var identity = extendedCode is { } code
            ? string.Create(CultureInfo.InvariantCulture, $"{error} (0x{unchecked((uint)code):X8})")
            : error.ToString();
        var detail = string.IsNullOrWhiteSpace(extendedMessage) ? identity : $"{identity}: {extendedMessage}";
        var language = Localization.Localization.GetContext(_preview)?.Language;
        return SharedStrings.Create(language?.Culture, language?.IsPseudoLocalized ?? false)
            .Format("Playback.Error", detail);
    }

    /// <summary>Retires only the source whose cancellation callback reached the owning dispatcher.</summary>
    private async Task ClearCancelledSourceAsync(long version)
    {
        if (_disposed || version != _version) return;
        try { await ClearAsync(); }
        catch (Exception ex)
        {
            if (!_disposed && _version == version + 1) Failed?.Invoke(this, ex.Message);
        }
    }

    /// <summary>Detaches the borrowed player immediately and returns the remaining resource cleanup.</summary>
    private Task RetireCurrentAsync()
    {
        var player = _player;
        var input = _input;
        var waveform = _waveform;
        var commands = _seekCommands;
        _player = null;
        _input = null;
        _waveform = null;
        _seekCommands = null;
        Exception? failure = null;
        try { input?.DecodedStream?.AttachPresentation(null); }
        catch (Exception ex) { failure = ex; }
        try { commands?.Dispose(); }
        catch (Exception ex) { failure = failure is null ? ex : new AggregateException(failure, ex); }
        try { _preview.SetPlayer(null); }
        catch (Exception ex) { failure = failure is null ? ex : new AggregateException(failure, ex); }
        if (player is not null)
        {
            try { ReleasePlayer(player); }
            catch (Exception ex) { failure = failure is null ? ex : new AggregateException(failure, ex); }
        }
        var cleanup = NativeMediaInputRetirement.ReleaseAsync(input, waveform, failure);
        _retired.Add(cleanup, (player, input, waveform, commands));
        return cleanup;
    }

    /// <summary>Starts cleanup before a public method returns, retaining its task for shutdown.</summary>
    private void TrackRetirement() => _ = RetireCurrentAsync();

    /// <summary>Releases the player before any prepared file can be deleted.</summary>
    private void ReleasePlayer(MediaPlayer player)
    {
        Exception? failure = null;
        try { player.MediaFailed -= OnMediaFailed; }
        catch (Exception error) { failure = error; }
        try { player.Pause(); }
        catch (Exception error) { failure = failure is null ? error : new AggregateException(failure, error); }
        try { player.Source = null; }
        catch (Exception error) { failure = failure is null ? error : new AggregateException(failure, error); }
        try { player.Dispose(); }
        catch (Exception error) { failure = failure is null ? error : new AggregateException(failure, error); }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    /// <summary>Applies backpressure to one dispatcher publication and rejects every canceled or replaced source.</summary>
    private async ValueTask PublishWaveformAsync(MediaPlayer player, long version,
        AudioWaveformEnvelope envelope, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));
        if (!_preview.DispatcherQueue.TryEnqueue(() =>
        {
            if (!cancellationToken.IsCancellationRequested && !_disposed && version == _version && ReferenceEquals(player, _player))
            {
                try { _preview.AudioWaveform.SetEnvelope(envelope); }
                catch (Exception error) { completion.TrySetException(error); return; }
            }
            completion.TrySetResult();
        })) completion.TrySetCanceled(CancellationToken.None);
        await completion.Task.ConfigureAwait(false);
    }

    /// <summary>Reports optional decoder failure only on the matching player, leaving native playback usable.</summary>
    private async Task ObserveWaveformAsync(NativeWaveformPreparation waveform, MediaPlayer player, long version)
    {
        await waveform.Completion;
        if (!_disposed && version == _version && ReferenceEquals(player, _player) && waveform.Failure is { } failure)
            _preview.AudioWaveform.SetFailure(failure.Message);
    }

    /// <summary>Waits for the currently retained cleanup tasks before removing successfully observed entries.</summary>
    private Task DrainRetirementsAsync() => _retired.DrainAsync();

    /// <summary>Drains pending preparation and existing player/input releases without skipping either on failure.</summary>
    private async Task ShutdownAsync()
    {
        var preparation = _preparation.DisposeAsync().AsTask();
        var retirement = DrainRetirementsAsync();
        await Task.WhenAll(preparation, retirement);
    }

    /// <summary>Rejects calls that would mutate retained native controls from a foreign thread.</summary>
    private void VerifyAccess()
    {
        if (!_preview.DispatcherQueue.HasThreadAccess)
            throw new InvalidOperationException("Native media ownership must be changed on its preview dispatcher.");
    }
}
