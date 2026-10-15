// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Opens independent waveform PCM using native admission before the existing ordered decoded providers.</summary>
/// <remarks>This has no player, clock, scheduler or source owner. A fallback session owns only a fresh lease over the same bytes.
/// Native waveform cache factories intentionally leave fallback sources uncached rather than attach a native decoder identity.</remarks>
internal static class NativeWaveformDecoderFallback
{
    private static readonly string[] UnsafeNativeKeys =
    [
        "NativeFilePcmSource.Retirement", "NativeFilePcmSource.CleanupFailure",
        "WindowsFirstMediaInput.Retirement", "WindowsFirstMediaInput.CleanupFailure",
        DecodedMediaProviderChain.RetirementDataKey, DecodedMediaProviderChain.CleanupFailureDataKey,
        DecodedMediaAudioSource.RetainedSessionDataKey, DecodedMediaAudioSource.CleanupFailureDataKey
    ];

    /// <summary>Opens one native PCM cursor or a corresponding independently owned decoded cursor after clean native refusal.</summary>
    /// <param name="input">The same immutable prepared input and original occurrence identity.</param>
    /// <param name="inputOwner">Borrowed existing root; each attempt acquires an independent exact input lease.</param>
    /// <param name="providers">Existing optional FFmpeg then application provider order; only explicit provider decline falls through.</param>
    /// <param name="selectedAudio">The selected original audio occurrence, never its index or label.</param>
    /// <param name="nativeCatalog">Complete original observations, copied before the first yield.</param>
    /// <param name="openNative">Consumes its supplied lease on entry, including failure; returns only after native cleanup or marked retirement.</param>
    /// <param name="cancellationToken">Cancels preparation/alignment with the original source lifetime.</param>
    /// <returns>Native PCM unchanged, or bounded decoded PCM for the exact corresponding occurrence at source origin.</returns>
    /// <remarks>Only a structured unsupported/profile refusal with no pending cleanup permits fallback. I/O, malformed input,
    /// ambiguous correspondence and cancellation remain errors. The active native player and its selected tracks are never touched.</remarks>
    internal static async ValueTask<IAudioSource> OpenAsync(MediaDecoderInput input, MediaInputOwner inputOwner,
        DecodedMediaProviderChain providers, DecodedMediaTrack selectedAudio,
        IReadOnlyList<DecodedMediaTrack> nativeCatalog,
        Func<IAsyncDisposable, CancellationToken, ValueTask<IAudioSource>> openNative,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(inputOwner);
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(selectedAudio);
        ArgumentNullException.ThrowIfNull(nativeCatalog);
        ArgumentNullException.ThrowIfNull(openNative);
        cancellationToken.ThrowIfCancellationRequested();
        var catalog = nativeCatalog.ToArray();
        try
        {
            return await openNative(inputOwner.AcquireLease(), cancellationToken).ConfigureAwait(false);
        }
        catch (NativeMediaUnsupportedException failure) when (!HasFailedNativeRetirement(failure))
        {
            // The native factory has already retired its supplied lease. Never release or retry it here.
            cancellationToken.ThrowIfCancellationRequested();
        }

        var selection = new NativeMediaFallbackSelection(catalog,
            new DecodedMediaTrackSelection(null, selectedAudio.Id));
        IAsyncDisposable? retained = null;
        try
        {
            var decoder = await providers.OpenAsync(input, inputOwner.AcquireLease(), cancellationToken)
                .ConfigureAwait(false);
            retained = decoder;
            var session = new DecodedMediaSession(decoder);
            retained = session;
            var description = session.Description;
            var corresponding = selection.Resolve(description.Tracks);
            return await DecodedMediaAudioSource.OpenAsync(_ =>
            {
                // The existing factory assumes session ownership only when invoked; prechecks still belong here.
                retained = null;
                return ValueTask.FromResult<IDecodedMediaSession>(session);
            }, description, corresponding.AudioTrackId!, cancellationToken).ConfigureAwait(false);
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

    /// <summary>Refuses fallback when native opening still owns cleanup or reports independent cleanup failure.</summary>
    /// <param name="failure">The original structured native refusal, including any owned cleanup markers.</param>
    /// <returns>True when another decoder cannot safely start on these prerequisites.</returns>
    private static bool HasFailedNativeRetirement(Exception failure)
    {
        return UnsafeNativeKeys.Any(failure.Data.Contains);
    }

    /// <summary>Retires an untransferred decoder/session without replacing its original validation or cancellation failure.</summary>
    /// <param name="retained">The current existing owning decoder/session, never the active player's owner.</param>
    /// <param name="failure">The exact primary error receiving an ordered retry owner and independent cleanup diagnostic.</param>
    /// <returns>Completion after cleanup or after retaining an already unsafe prerequisite without retrying it.</returns>
    private static async Task RetireAfterFailureAsync(IAsyncDisposable retained, Exception failure)
    {
        if (failure.Data[DecodedMediaProviderChain.RetirementDataKey] is IAsyncDisposable pending)
        {
            failure.Data[DecodedMediaProviderChain.RetirementDataKey] = ReferenceEquals(pending, retained)
                ? retained : new MediaInputOwner(pending, retained);
            return;
        }
        try
        {
            await retained.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception cleanup)
        {
            failure.Data[DecodedMediaProviderChain.RetirementDataKey] = retained;
            var previous = failure.Data[DecodedMediaProviderChain.CleanupFailureDataKey] as Exception;
            failure.Data[DecodedMediaProviderChain.CleanupFailureDataKey] = previous is null
                ? cleanup : new AggregateException(previous, cleanup);
        }
    }
}
