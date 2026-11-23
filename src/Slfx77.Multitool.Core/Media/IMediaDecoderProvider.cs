namespace Slfx77.Multitool.Core.Media;

/// <summary>Admits a prepared media input to one portable or game-specific decoder without owning playback.</summary>
public interface IMediaDecoderProvider
{
    /// <summary>
    ///     Exception-data key carrying an IAsyncDisposable partial decoder or resource whose failed drain still borrows
    ///     the input.
    /// </summary>
    public const string PartialDecoderDataKey = "MediaDecoderProvider.PartialDecoder";

    /// <summary>A stable invariant registration identifier, independent of localized display text.</summary>
    string Id { get; }

    /// <summary>Recognizes source bytes and opens an implemented decoder while borrowing the caller-retained input.</summary>
    /// <param name="input">The immutable prepared file and original source context.</param>
    /// <param name="cancellationToken">Cancellation of opening/priming; canceled work must drain before returning.</param>
    /// <returns>An owned decoder, or null only when the input is unrecognized or the required decoder is unavailable.</returns>
    /// <exception cref="InvalidDataException">Recognized media is malformed; fallback must not conceal corruption.</exception>
    /// <exception cref="IOException">Input or process I/O fails.</exception>
    /// <exception cref="OperationCanceledException">Opening was canceled; preserve the original caller token.</exception>
    /// <remarks>
    ///     The returned decoder borrows the prepared file until disposal completes. Providers clean up any partial
    ///     decoder on failure and never release the caller's input owner. If partial cleanup fails, attach the still-owned
    ///     IAsyncDisposable to the original exception's Data under PartialDecoderDataKey, with cleanup diagnostics,
    ///     so the owning chain can retain the input and retry retirement. This may be an IDecodedMediaDecoder or a
    ///     file/cursor owner when opening fails before a complete decoder exists. An unsupported codec/revision may return
    ///     null;
    ///     unsupported tracks in an otherwise admitted stream remain explicitly described. Providers must not download tools.
    /// </remarks>
    ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input,
        CancellationToken cancellationToken = default);
}
