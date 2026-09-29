using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.Core.Media;

/// <summary>Supplies optional persistent identity for an independently opened video analysis cursor.</summary>
/// <remarks>
///     Identity covers the actual pixel decoder, runtime configuration, conversion recipe and every
///     external decoding dependency not contained in the retained primary file. Shared adds primary content,
///     source occurrence, selected track, display geometry, poster timing and image reduction options. Unknown
///     or incomplete identity disables persistence. Inspection must not read frames, seek, borrow an interactive
///     player or change decoder selection; the caller retains the cursor until the operation drains.
/// </remarks>
public interface IVideoAnalysisIdentityProvider
{
    /// <summary>Identifies the actual admitted pixel-decoding path before poster analysis begins.</summary>
    /// <param name="cancellationToken">Cancels bounded decoder identity work without releasing its owner prematurely.</param>
    /// <returns>A complete decoder/dependency fingerprint, or null when the poster must remain uncached.</returns>
    ValueTask<ThumbnailCacheKey?> GetVideoAnalysisIdentityAsync(CancellationToken cancellationToken = default);
}
