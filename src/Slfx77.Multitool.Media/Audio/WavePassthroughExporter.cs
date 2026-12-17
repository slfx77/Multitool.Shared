using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Validates ordinary WAVE framing while streaming the exact original bytes into a staged export.</summary>
/// <remarks>
///     This is container pass-through, not PCM decoding. Any positive format tag is admitted, including compressed
///     and extensible formats. The last format chunk before the first data chunk supplies the metadata. Parsing stops
///     at that first data payload; all remaining bytes are copied unchanged, even if they are malformed trailing chunks
///     or omit data padding. The source is consumed once from its current cursor through EOF without seeking.
/// </remarks>
public static class WavePassthroughExporter
{
    /// <summary>Publishes a complete admitted WAVE container with bounded memory and explicit overwrite policy.</summary>
    /// <param name="borrowedSource">The readable source positioned at its RIFF header; it remains caller-owned.</param>
    /// <param name="destination">The planned output path whose parent may be created by shared staging.</param>
    /// <param name="expectedLength">Optional exact bytes from the current cursor through EOF, independent of RIFF size.</param>
    /// <param name="overwrite">Whether a complete validated export may replace an existing destination.</param>
    /// <param name="validateBeforePublish">Optional policy or input-close callback after validated EOF and staging close.</param>
    /// <param name="cancellationToken">Cancels source reads, staging writes, validation and prepublication work.</param>
    /// <returns>The committed byte count with no invented content hash.</returns>
    /// <exception cref="ArgumentException">The source cannot read or the destination is empty.</exception>
    /// <exception cref="ArgumentNullException">The source or destination is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The captured length is negative.</exception>
    /// <exception cref="InvalidWaveContainerException">Required WAVE framing or declared container bounds are invalid.</exception>
    /// <exception cref="EndOfStreamException">Actual EOF precedes the captured expected length.</exception>
    /// <exception cref="InvalidDataException">Actual input exceeds the captured length or returns an invalid read count.</exception>
    /// <exception cref="IOException">Source I/O, staging, callback, publication or cleanup fails.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels before publication.</exception>
    /// <exception cref="AggregateException">An operation failure and temporary cleanup failure both occur.</exception>
    /// <remarks>
    ///     Uses one 64 KiB buffer; never queries source Length or Position and never closes the borrowed source.
    ///     The final callback runs only after every suffix byte and all length/container checks finish. It may close
    ///     a caller-owned cursor before replacing the same file. Source stability and ownership remain the caller's
    ///     responsibility. Successful publication has no subsequent cancellation check.
    /// </remarks>
    public static Task<StagedStreamExportResult> WriteAsync(Stream borrowedSource, string destination,
        long? expectedLength = null, bool overwrite = false, Action? validateBeforePublish = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(borrowedSource);
        ArgumentNullException.ThrowIfNull(destination);
        if (!borrowedSource.CanRead)
        {
            throw new ArgumentException("WAVE input must be readable.", nameof(borrowedSource));
        }

        if (expectedLength is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedLength));
        }

        return StagedStreamExport.WriteGeneratedAsync(destination,
            (output, token) => WaveContainerReader.ReadAndCopyAsync(borrowedSource, output, expectedLength, token),
            overwrite, validateBeforePublish, cancellationToken);
    }
}
