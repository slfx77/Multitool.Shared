using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>
///     Prepares the existing native player from installed Windows codecs before consulting decoded fallback
///     providers.
/// </summary>
public static class WindowsFirstMediaInput
{
    /// <summary>The exception-data key retaining a preparation cleanup failure without replacing the original error.</summary>
    public const string CleanupFailureDataKey = "WindowsFirstMediaInput.CleanupFailure";

    /// <summary>The exception-data key retaining the owner whose failed cleanup needs an explicit retry.</summary>
    public const string RetirementDataKey = "WindowsFirstMediaInput.Retirement";

    /// <summary>Prepares a caller-selected decoding interpretation that platform codecs cannot supply.</summary>
    /// <param name="input">The immutable encoded input with its original occurrence identity.</param>
    /// <param name="inputOwner">Ownership transfers on entry, including cancellation and failed admission.</param>
    /// <param name="providers">Providers implementing the explicit interpretation, such as a selected MIDI sound bank.</param>
    /// <param name="waveformCache">Optional persistence keyed by the actual decoder and its admitted dependencies.</param>
    /// <param name="cancellationToken">Cancels source preparation and retains prerequisite-safe retirement.</param>
    /// <returns>A source for the same native player, transport, bounded delivery and independent waveform owner.</returns>
    /// <remarks>
    ///     Ordinary media still uses CreateAsync and Windows-first admission. This path is for explicit interpretation
    ///     options that a native file source cannot honor.
    /// </remarks>
    public static Task<PreparedMediaInput> CreateDecodedAsync(MediaDecoderInput input, IAsyncDisposable inputOwner,
        DecodedMediaProviderChain providers, MediaWaveformCacheOptions? waveformCache = null,
        CancellationToken cancellationToken = default)
    {
        return PrepareDecodedAsync(input, inputOwner, providers, waveformCache, cancellationToken);
    }

    /// <summary>Transfers one retained input through native admission or the ordered FFmpeg/application decoder chain.</summary>
    /// <param name="input">Immutable prepared bytes and their existing source identity.</param>
    /// <param name="inputOwner">Ownership transfers on entry, including after cancellation and failed preparation.</param>
    /// <param name="fallback">Ordered decoded providers, consulted only after a structured native unsupported-codec failure.</param>
    /// <param name="cancellationToken">The current source lifetime.</param>
    /// <returns>
    ///     A prepared source for NativeMediaSession.ReplaceAsync; its disposal drains playback before releasing input
    ///     ownership.
    /// </returns>
    /// <remarks>
    ///     Successful Windows admission never searches for or launches FFmpeg. Missing input, access failures,
    ///     cancellation, native timeouts and ordinary decode errors do not trigger provider fallthrough. The native probe
    ///     includes selected-track support; it does not claim all future packets in a damaged source will decode.
    ///     Failed native cleanup also blocks fallthrough and retains its owner before prepared input prerequisites.
    /// </remarks>
    public static Task<PreparedMediaInput> CreateAsync(MediaDecoderInput input, IAsyncDisposable inputOwner,
        DecodedMediaProviderChain fallback, CancellationToken cancellationToken = default)
    {
        return CreateAsync(input, inputOwner, fallback, null, cancellationToken);
    }

    /// <summary>
    ///     Prepares Windows-first playback and defers optional waveform persistence until the actual analysis decoder
    ///     opens.
    /// </summary>
    /// <param name="input">Immutable prepared content and original source occurrence.</param>
    /// <param name="inputOwner">Transferred input ownership, including failed preparation.</param>
    /// <param name="fallback">Ordered decoded providers used only after Windows declines.</param>
    /// <param name="waveformCache">Per-application storage; unknown decoder identity leaves waveform generation uncached.</param>
    /// <param name="cancellationToken">Cancels preparation and retains prerequisite-safe disposal.</param>
    public static Task<PreparedMediaInput> CreateAsync(MediaDecoderInput input, IAsyncDisposable inputOwner,
        DecodedMediaProviderChain fallback, MediaWaveformCacheOptions? waveformCache,
        CancellationToken cancellationToken = default)
    {
        return CreateAsync(input, inputOwner, fallback, waveformCache, null, cancellationToken);
    }

    /// <summary>
    ///     Optionally registers application recovery for a clean final decoded-provider decline after native playback
    ///     fails.
    /// </summary>
    /// <param name="input">The exact immutable prepared input and existing source identity.</param>
    /// <param name="inputOwner">Ownership transfers on entry, including cancellation and failed native admission.</param>
    /// <param name="fallback">Ordered decoded providers, consulted only when Windows explicitly declines.</param>
    /// <param name="waveformCache">Optional persistence for the actual analysis decoder.</param>
    /// <param name="finalDeclineRecovery">Optional late recovery; initial admission keeps its existing exception behavior.</param>
    /// <param name="cancellationToken">The selected-source lifetime.</param>
    /// <returns>The existing owning native or decoded input; recovered inputs have no automatic recursive registration.</returns>
    /// <remarks>
    ///     Successful Windows admission does not invoke the callback. The existing native session invokes it only
    ///     after native retirement and a direct, cleanup-safe final decoded decline. The callback receives a transferred
    ///     input lease and must retire or transfer it even when canceled, throwing, or returning null.
    /// </remarks>
    public static async Task<PreparedMediaInput> CreateAsync(MediaDecoderInput input, IAsyncDisposable inputOwner,
        DecodedMediaProviderChain fallback, MediaWaveformCacheOptions? waveformCache,
        NativeMediaFinalDeclineRecovery? finalDeclineRecovery, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inputOwner);
        var retained = inputOwner;
        try
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(fallback);
            cancellationToken.ThrowIfCancellationRequested();
            var sharedOwner = new MediaInputOwner(inputOwner);
            retained = sharedOwner;
            MediaFileMetadata metadata;
            try
            {
                metadata = await NativeFileMediaProbe.ReadAsync(input.PreparedPath, cancellationToken)
                    .ConfigureAwait(false);
                if (!input.Requirements.IsSatisfiedBy(metadata))
                {
                    throw NativeMediaUnsupportedException.FromProfileConstraint("required-track-admission",
                        "Windows did not establish the required selected media tracks.");
                }
            }
            catch (NativeMediaUnsupportedException failure) when (!HasPendingRetirement(failure))
            {
                retained = null;
                return await PrepareDecodedAsync(input, sharedOwner, fallback, waveformCache, cancellationToken)
                    .ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            var native = PreparedMediaInput.FromFile(input.PreparedPath, sharedOwner);
            retained = native;
            native.MediaMetadata = metadata;
            native.EnableFallback(input, sharedOwner, fallback, waveformCache, finalDeclineRecovery);
            native.WithNativeWaveformSource((track, catalog, token) =>
                    NativeWaveformDecoderFallback.OpenAsync(input, sharedOwner, fallback, track, catalog,
                        (lease, nativeToken) => NativeFilePcmSource.OpenAsync(input.PreparedPath, track, catalog,
                            lease, nativeToken), token),
                createSourceCache: waveformCache is null ? null : source => waveformCache.CreateNative(input, source));
            retained = null;
            return native;
        }
        catch (Exception failure)
        {
            if (retained is not null)
            {
                await RetireAfterFailureAsync(retained, failure).ConfigureAwait(false);
            }

            throw;
        }
    }

    /// <summary>Transfers the same retained input to the decoded chain for initial or late native unsupported-codec failure.</summary>
    /// <param name="input">The unchanged prepared path and original asset identity.</param>
    /// <param name="inputOwner">A root or acquired lease, transferred on entry even when preparation fails or is canceled.</param>
    /// <param name="fallback">The ordered decoded providers.</param>
    /// <param name="waveformCache">Optional application storage, used only with complete decoder identity.</param>
    /// <param name="cancellationToken">Current preparation lifetime.</param>
    /// <param name="nativeSelection">Optional complete native observations whose selected tracks must survive fallback.</param>
    /// <returns>A prepared decoded bridge with verified metadata and no further fallback registration.</returns>
    /// <remarks>
    ///     Each construction step becomes the retained cleanup owner before the next step starts. Failed cleanup
    ///     remains attached to the original exception through the documented retirement keys.
    /// </remarks>
    internal static async Task<PreparedMediaInput> PrepareDecodedAsync(MediaDecoderInput input,
        IAsyncDisposable inputOwner,
        DecodedMediaProviderChain fallback, MediaWaveformCacheOptions? waveformCache,
        CancellationToken cancellationToken,
        NativeMediaFallbackSelection? nativeSelection = null)
    {
        ArgumentNullException.ThrowIfNull(inputOwner);
        var retained = inputOwner;
        try
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(fallback);
            cancellationToken.ThrowIfCancellationRequested();
            // A late fallback may arrive as a lease whose original root already retired. This root
            // retains that exact lease and admits independent scans until its playback decoder closes.
            var scanOwner = inputOwner as MediaInputOwner ?? new MediaInputOwner(inputOwner);
            // OpenAsync assumes ownership before its first cancellation or provider check.
            retained = null;
            var decoder = await fallback.OpenAsync(input, scanOwner, cancellationToken).ConfigureAwait(false);
            retained = decoder;
            var session = new DecodedMediaSession(decoder);
            retained = session;
            if (nativeSelection is not null)
            {
                var requested = nativeSelection.Resolve(session.Description.Tracks);
                if (requested != session.Selection)
                {
                    var aligned = await session
                        .SeekAsync(new DecodedMediaSeekRequest(session.Description.TimelineOrigin, requested),
                            cancellationToken).ConfigureAwait(false);
                    if (session.Selection != requested || aligned.Selection != requested ||
                        aligned.Position != session.Description.TimelineOrigin)
                    {
                        throw new InvalidDataException(
                            "The fallback decoder did not align the corresponding tracks at their timeline origin.");
                    }
                }
            }

            var selection = session.Selection;
            var video = session.Description.Tracks.FirstOrDefault(track => track.Id == selection.VideoTrackId)?.Video;
            var metadata = new MediaFileMetadata(session.Description.Duration, selection.AudioTrackId is null ? 0 : 1,
                selection.VideoTrackId is null ? 0 : 1, video?.StoredWidth, video?.StoredHeight);
            cancellationToken.ThrowIfCancellationRequested();
            var decoded = PreparedMediaInput.FromDecoded(session);
            retained = decoded;
            decoded.MediaMetadata = metadata;

            // <summary>Opens a separately owned decoded session over the captured input using a new lease from its retained owner.</summary>
            // <param name="token">Cancellation forwarded to provider opening; acquired owners still follow the failure-retirement path.</param>
            // <returns>The independent session, which its caller must dispose after scanning.</returns>
            // <remarks>Delegates lease acquisition and cleanup to OpenIndependentAsync without transferring the active playback session.</remarks>
            ValueTask<IDecodedMediaSession> OpenIndependent(CancellationToken token)
            {
                return OpenIndependentAsync(input, scanOwner, fallback, token);
            }

            decoded.WithDecodedWaveformSource(OpenIndependent,
                createSourceCache: waveformCache is null
                    ? null
                    : (track, source) => waveformCache.CreateDecoded(input, session.Description, track, source));
            if (session.Description.Duration is null)
            {
                decoded.WithTimelineSource(OpenIndependent);
            }

            retained = null;
            return decoded;
        }
        catch (Exception failure)
        {
            if (retained is not null)
            {
                await RetireAfterFailureAsync(retained, failure).ConfigureAwait(false);
            }

            throw;
        }
    }

    /// <summary>Opens an independently owned decoder over the same leased bytes without touching the active playback session.</summary>
    private static async ValueTask<IDecodedMediaSession> OpenIndependentAsync(MediaDecoderInput input,
        MediaInputOwner owner, DecodedMediaProviderChain providers, CancellationToken cancellationToken)
    {
        IAsyncDisposable? retained = owner.AcquireLease();
        try
        {
            var lease = retained;
            retained = null;
            var decoder = await providers.OpenAsync(input, lease, cancellationToken).ConfigureAwait(false);
            retained = decoder;
            var session = new DecodedMediaSession(decoder);
            retained = null;
            return session;
        }
        catch (Exception failure)
        {
            if (retained is not null)
            {
                await RetireAfterFailureAsync(retained, failure).ConfigureAwait(false);
            }

            throw;
        }
    }

    /// <summary>Reports whether an original failure still owns decoder work whose cleanup must precede its input.</summary>
    /// <param name="failure">The original admission, capture or cancellation failure.</param>
    /// <returns>Whether the existing retirement key carries an unfinished prerequisite owner.</returns>
    internal static bool HasPendingRetirement(Exception failure)
    {
        return failure.Data[RetirementDataKey] is IAsyncDisposable;
    }

    /// <summary>Retains earlier failed decoder cleanup before the current input without retrying either during propagation.</summary>
    /// <param name="retained">Ownership transferred after every already marked dependent.</param>
    /// <param name="failure">The original failure, preserved as the thrown exception.</param>
    /// <param name="cleanup">An additional cleanup failure, if cleanup was actually attempted.</param>
    /// <remarks>
    ///     The existing ordered owner remembers successful cleanup, so a later explicit retry cannot release prepared
    ///     bytes or a source lease while an earlier native close remains unfinished. Reusing the exact marked owner
    ///     does not add a second reference or an automatic retry.
    /// </remarks>
    internal static void RetainAfterFailure(IAsyncDisposable retained, Exception failure, Exception? cleanup = null)
    {
        var previous = failure.Data[RetirementDataKey] as IAsyncDisposable;
        failure.Data[RetirementDataKey] = previous is not null && !ReferenceEquals(previous, retained)
            ? new MediaInputOwner(previous, retained)
            : retained;
        if (cleanup is null || ReferenceEquals(failure, cleanup))
        {
            return;
        }

        if (failure.Data[CleanupFailureDataKey] is not Exception previousCleanup)
        {
            failure.Data[CleanupFailureDataKey] = cleanup;
            return;
        }

        if (ReferenceEquals(previousCleanup, cleanup) ||
            (previousCleanup is AggregateException aggregate &&
             aggregate.InnerExceptions.Any(error => ReferenceEquals(error, cleanup))))
        {
            return;
        }

        failure.Data[CleanupFailureDataKey] = new AggregateException(previousCleanup, cleanup);
    }

    /// <summary>Attempts prerequisite-safe cleanup without replacing an opening, configuration or cancellation error.</summary>
    /// <param name="retained">The current owner of all still-borrowed input prerequisites.</param>
    /// <param name="failure">The original exception receiving any failed cleanup owner and error.</param>
    /// <returns>Completion after cleanup was attempted, or retained behind an already failed decoder cleanup.</returns>
    /// <remarks>An upstream retirement marker forbids immediate input cleanup and automatic retries while propagating.</remarks>
    internal static async Task RetireAfterFailureAsync(IAsyncDisposable retained, Exception failure)
    {
        if (HasPendingRetirement(failure))
        {
            RetainAfterFailure(retained, failure);
            return;
        }

        try
        {
            await retained.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception retirement)
        {
            RetainAfterFailure(retained, failure, retirement);
        }
    }
}
