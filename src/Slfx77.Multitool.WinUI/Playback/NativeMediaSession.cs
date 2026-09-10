using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.Core.Localization;
using System.Globalization;
using Windows.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns prepared native playback while one existing stock preview borrows its current player.</summary>
/// <remarks>Call public methods on the preview's dispatcher thread. The session does not own or dispose the preview.</remarks>
public sealed class NativeMediaSession : IAsyncDisposable
{
    private readonly NativeMediaPreview _preview;
    private readonly OwnedPreparation<PreparedMediaInput> _preparation = new();
    private readonly List<Task> _retired = [];
    private PreparedMediaInput? _input;
    private MediaPlayer? _player;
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
        finally { _retired.Remove(retirement); }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        if (_disposed || version != _version || cancellationToken.IsCancellationRequested) return;
        await _preparation.RunAsync(prepare, input =>
        {
            // The preparation helper retains input ownership if activation throws.
            Activate(input, autoPlay && wasActive && _preview.IsPresentationActive &&
                presentationVersion == _preview.PresentationVersion);
        }, cancellationToken);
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
    private void Activate(PreparedMediaInput input, bool autoPlay)
    {
        var player = new MediaPlayer { AutoPlay = false, Volume = _preview.Volume };
        player.MediaFailed += OnMediaFailed;
        try
        {
            _player = player;
            player.Source = input.Source;
            _preview.SetPlayer(player);
            if (autoPlay) player.Play();
            _input = input;
        }
        catch
        {
            _player = null;
            try { _preview.SetPlayer(null); }
            finally { ReleasePlayer(player); }
            throw;
        }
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
        _player = null;
        _input = null;
        Exception? failure = null;
        try { _preview.SetPlayer(null); }
        catch (Exception ex) { failure = ex; }
        if (player is not null)
        {
            try { ReleasePlayer(player); }
            catch (Exception ex) { failure = failure is null ? ex : new AggregateException(failure, ex); }
        }
        var cleanup = ReleaseInputAsync(input, failure);
        _retired.Add(cleanup);
        return cleanup;
    }

    /// <summary>Starts cleanup before a public method returns, retaining its task for shutdown.</summary>
    private void TrackRetirement() => _ = RetireCurrentAsync();

    /// <summary>Releases the player before any prepared file can be deleted.</summary>
    private void ReleasePlayer(MediaPlayer player)
    {
        player.MediaFailed -= OnMediaFailed;
        try { player.Pause(); }
        finally
        {
            try { player.Source = null; }
            finally { player.Dispose(); }
        }
    }

    /// <summary>Disposes the retained input even when prior native teardown failed.</summary>
    private static async Task ReleaseInputAsync(PreparedMediaInput? input, Exception? failure)
    {
        if (input is not null)
        {
            try { await input.DisposeAsync(); }
            catch (Exception ex) { failure = failure is null ? ex : new AggregateException(failure, ex); }
        }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    /// <summary>Waits for the currently retained cleanup tasks before removing successfully observed entries.</summary>
    private async Task DrainRetirementsAsync()
    {
        var tasks = _retired.ToArray();
        try { await Task.WhenAll(tasks); }
        finally { foreach (var task in tasks) _retired.Remove(task); }
    }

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
