using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.Core.Media;

/// <summary>Supplies optional persistent identity for an independently opened audio analysis cursor.</summary>
/// <remarks>
///     Identity must cover the actual decoder implementation, runtime configuration and every external
///     decoding dependency not contained in the retained primary file. Shared adds primary bytes, source occurrence,
///     selected-track metadata, timeline and envelope options. Unknown or incomplete identity disables persistence.
///     Implementations must not read audio, seek, borrow the interactive player, or change decoder selection.
/// </remarks>
public interface IAudioAnalysisIdentityProvider
{
    /// <summary>Identifies the actual admitted decoding path before analysis reads begin.</summary>
    /// <param name="cancellationToken">Cancels bounded identity work; callers retain the cursor until it drains.</param>
    /// <returns>A complete decoder/dependency fingerprint, or null when persistence cannot be established.</returns>
    ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(CancellationToken cancellationToken = default);
}
