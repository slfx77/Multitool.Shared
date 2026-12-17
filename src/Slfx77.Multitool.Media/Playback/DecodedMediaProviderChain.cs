using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Tries ordered decoded-media providers after the platform-native admission path has declined an input.</summary>
/// <remarks>
///     Register an available FFmpeg provider first, followed by application codecs. The chain neither discovers
///     nor downloads dependencies. A provider may explicitly decline with null. A decoder missing required
///     selected tracks also permits fallthrough after its complete successful retirement.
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
        if (_providers.Any(provider =>
                provider is null || string.IsNullOrWhiteSpace(provider.Id) || !identities.Add(provider.Id)))
        {
            throw new ArgumentException("Decoder providers require unique nonblank stable identifiers.",
                nameof(providers));
        }
    }

    /// <summary>Transfers input ownership on entry and returns the first decoder meeting selected-track requirements.</summary>
    /// <param name="input">Immutable prepared-file context borrowed by each provider.</param>
    /// <param name="inputOwner">The exclusive input lifetime, also released after cancellation, failure or universal decline.</param>
    /// <param name="cancellationToken">Caller opening/priming cancellation, checked before and after each provider.</param>
    /// <returns>An owning decoder suitable for the existing shared decoded-media session.</returns>
    /// <exception cref="MediaDecoderProvidersDeclinedException">
    ///     No registered provider admits all required selected tracks, or
    ///     a provider rethrows a nested marker with revoked eligibility.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     An invoked provider reports its own rejection; its original exception is
    ///     preserved.
    /// </exception>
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
        IAsyncDisposable? rejectedRetirement = null;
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
                if (decoder is null)
                {
                    continue;
                }

                if (input.Requirements.Tracks.Count == 0 ||
                    input.Requirements.IsSatisfiedBy(decoder.Description, decoder.Selection))
                {
                    return new OwnedMediaDecoder(decoder, inputOwner);
                }

                try
                {
                    await decoder.DisposeAsync().ConfigureAwait(false);
                }
                catch
                {
                    // This cleanup has already failed. Retain its decoder ahead of the input for explicit retry.
                    rejectedRetirement = OwnedMediaDecoder.RetainForRetirement(decoder, inputOwner);
                    throw;
                }

                decoder = null;
                cancellationToken.ThrowIfCancellationRequested();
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
            {
                foreach (var key in failure.Data.Keys)
                {
                    primary.Data[key] = failure.Data[key];
                }
            }

            if (rejectedRetirement is not null)
            {
                primary.Data[RetirementDataKey] = rejectedRetirement;
                if (!ReferenceEquals(primary, failure))
                {
                    throw primary;
                }

                throw;
            }

            var partial = failure.Data[IMediaDecoderProvider.PartialDecoderDataKey] as IAsyncDisposable;
            decoder ??= partial as IDecodedMediaDecoder;
            var retirement = inputOwner;
            if (decoder is not null)
            {
                retirement = new OwnedMediaDecoder(decoder, inputOwner);
            }
            else if (partial is not null)
            {
                retirement = new MediaInputOwner(partial, inputOwner);
            }

            try
            {
                await retirement.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception cleanup)
            {
                primary.Data[CleanupFailureDataKey] = cleanup;
                primary.Data[RetirementDataKey] = retirement;
            }

            if (!ReferenceEquals(primary, failure))
            {
                throw primary;
            }

            throw;
        }
    }
}
