using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Reads the tracks admitted by Windows playback from a borrowed immutable local file.</summary>
public static class NativeFileMediaProbe
{
    /// <summary>Opens a muted offscreen player and returns owned metadata after releasing all native source owners.</summary>
    /// <param name="borrowedImmutablePath">An absolute local file path kept unchanged and alive until this task completes.</param>
    /// <param name="cancellationToken">Cancels opening and prevents publication after source retirement.</param>
    /// <returns>Duration when known, actual resolved audio/video track counts and available natural video dimensions.</returns>
    /// <exception cref="ArgumentException">The path is blank, relative or is not a file URI.</exception>
    /// <exception cref="InvalidDataException">Windows rejects the source or reports inconsistent media metadata.</exception>
    /// <exception cref="TimeoutException">Opening does not finish within the native operation's 20-second deadline.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; its original token is preserved.</exception>
    /// <remarks>
    ///     No codec support is inferred from the filename. This reports tracks resolved by the installed Windows
    ///     media stack, not a complete inventory of unsupported container tracks. The caller owns any snapshot or source
    ///     lease.
    /// </remarks>
    public static async Task<MediaFileMetadata> ReadAsync(string borrowedImmutablePath,
        CancellationToken cancellationToken = default)
    {
        var result = await NativeFileMediaOperation.ReadAsync(borrowedImmutablePath, null, cancellationToken)
            .ConfigureAwait(false);
        return result.Metadata;
    }
}
