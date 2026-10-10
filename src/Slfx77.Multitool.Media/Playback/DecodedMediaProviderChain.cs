using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Tries ordered decoded-media providers after the platform-native admission path has declined an input.</summary>
/// <remarks>
///     Register an available FFmpeg provider first, followed by application codecs. The chain neither discovers
///     nor downloads dependencies. Only a provider's explicit null result permits fallthrough.
/// </remarks>
public sealed class DecodedMediaProviderChain
{
    /// <summary>The exception-data key carrying a cleanup failure without replacing an opening/cancellation error.</summary>
    public const string CleanupFailureDataKey = "DecodedMediaProviderChain.CleanupFailure";

    /// <summary>The exception-data key carrying the retained IAsyncDisposable owner for a later cleanup retry.</summary>
    public const string RetirementDataKey = "DecodedMediaProviderChain.Retirement";

    private readonly IMediaDecoderProvider[] _providers;

    /// <summary>Snapshots the provider order and validates unique stable identifiers.</summary>
    /// <param name="providers">Borrowed reusable providers in fallback order; an empty chain is allowed.</param>
    /// <exception cref="ArgumentException">A provider is null, has a blank identifier or repeats an identifier.</exception>
    public DecodedMediaProviderChain(IEnumerable<IMediaDecoderProvider> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        _providers = providers.ToArray();
        var identities = new HashSet<string>(StringComparer.Ordinal);
        foreach (var provider in _providers)
        {
            if (provider is null || string.IsNullOrWhiteSpace(provider.Id) || !identities.Add(provider.Id))
                throw new ArgumentException("Decoder providers require unique nonblank stable identifiers.",
                    nameof(providers));
        }
    }

    /// <summary>Transfers input ownership on entry and returns the first admitted decoder with ordered input retirement.</summary>
    /// <param name="input">Immutable prepared-file context borrowed by each provider.</param>
    /// <param name="inputOwner">The exclusive input lifetime, also released after cancellation, failure or universal decline.</param>
    /// <param name="cancellationToken">Caller opening/priming cancellation, checked before and after each provider.</param>
    /// <returns>An owning decoder suitable for the existing shared decoded-media session.</returns>
    /// <exception cref="MediaDecoderProvidersDeclinedException">Every registered provider returns null, or a provider rethrows a nested marker with revoked eligibility.</exception>
    /// <exception cref="NotSupportedException">An invoked provider reports its own rejection; its original exception is preserved.</exception>
    /// <exception cref="OperationCanceledException">Opening is canceled; the original caller token is retained.</exception>
    /// <remarks>
    ///     Malformed input and I/O failures propagate without trying another provider. If cleanup itself fails,
    ///     the primary exception retains its type and carries both the cleanup error and retryable owner under the documented
    ///     data keys.
    /// </remarks>
    public async ValueTask<IDecodedMediaDecoder> OpenAsync(MediaDecoderInput input, IAsyncDisposable inputOwner,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inputOwner);
        IDecodedMediaDecoder? decoder = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(input);
            foreach (var provider in _providers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    decoder = await provider.TryOpenAsync(input, cancellationToken).ConfigureAwait(false);
                }
                catch (MediaDecoderProvidersDeclinedException providerFailure)
                {
                    // A composite codec may throw a nested chain's marker. It remains this provider's failure.
                    providerFailure.MarkProviderFailure();
                    throw;
                }
                cancellationToken.ThrowIfCancellationRequested();
                if (decoder != null) return new OwnedMediaDecoder(decoder, inputOwner);
            }

            throw new MediaDecoderProvidersDeclinedException(input.OriginalFileName);
        }
        catch (Exception failure)
        {
            var primary = failure is OperationCanceledException canceled && cancellationToken.IsCancellationRequested &&
                          canceled.CancellationToken != cancellationToken
                ? new OperationCanceledException(cancellationToken)
                : failure;
            if (!ReferenceEquals(primary, failure))
                foreach (var key in failure.Data.Keys)
                    primary.Data[key] = failure.Data[key];
            decoder ??= failure.Data[IMediaDecoderProvider.PartialDecoderDataKey] as IDecodedMediaDecoder;
            var retirement = decoder is null ? inputOwner : new OwnedMediaDecoder(decoder, inputOwner);
            try
            {
                await retirement.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception cleanup)
            {
                primary.Data[CleanupFailureDataKey] = cleanup;
                primary.Data[RetirementDataKey] = retirement;
            }

            if (!ReferenceEquals(primary, failure)) throw primary;
            throw;
        }
    }
}
