// SPDX-License-Identifier: 0BSD
// Adapted from AWE Multitool; see NOTICE.md for source provenance.

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Copies one original asset with a bounded copy buffer and commits without overwriting existing output.</summary>
/// <remarks>
///     The source is borrowed. Callers retain a BrowserLease or equivalent owner until completion and
///     supply an export token independently of preview or source replacement. Source decoding costs remain
///     the adapter's responsibility; output checks enumerate directory entries. The caller-selected root is trusted;
///     existing linked descendants are refused. Checks do not exclude concurrent directory replacement.
///     Each opened cursor is owned and must close before output publication. Failed cursor cleanup is available
///     from StagedStreamExport.GetInputRetirement and must remain ahead of the caller's original source lease.
/// </remarks>
public sealed class
    OriginalAssetExportOperation : IExecutableOperation<OriginalAssetExportRequest, OriginalAssetExportResult>
{
    /// <summary>Streams, validates and hashes the payload before publishing its planned output.</summary>
    /// <param name="request">The retained source, expected length, planned output and optional progress sink.</param>
    /// <param name="cancellationToken">Cancels opening, block copying, flushing or the pre-publication boundary.</param>
    /// <returns>The exact identity, path, byte count and lowercase SHA-256 after successful publication.</returns>
    /// <exception cref="ArgumentException">The request contains an invalid identity, length or relative output path.</exception>
    /// <exception cref="InvalidDataException">The source length differs from its declared length.</exception>
    /// <exception cref="IOException">Reading, output checks, publication or temporary-file cleanup fails.</exception>
    /// <exception cref="OperationCanceledException">This export was canceled before publication.</exception>
    public async Task<OriginalAssetExportResult> ExecuteAsync(OriginalAssetExportRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Source);
        ArgumentNullException.ThrowIfNull(request.Reference);
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(request.ExpectedLength);
        if (!StringComparer.Ordinal.Equals(request.Reference.SourceId, request.Source.Id))
        {
            throw new ArgumentException("The export reference belongs to a different source.", nameof(request));
        }

        var (root, relative, destination) = OriginalAssetExportPath.Resolve(request.OutputRoot, request.RelativePath);
        var directory = Path.GetDirectoryName(destination)!;
        OriginalAssetExportPath.EnsureDirectory(root, directory);
        OriginalAssetExportPath.RefuseExisting(destination);
        var input =
            await request.Source.OpenReadAsync(request.Reference, cancellationToken).ConfigureAwait(false);
        try
        {
            var result = await StagedStreamExport.WriteOwnedAsync(input, destination, request.ExpectedLength,
                true,
                written => request.Progress?.Report(
                    new OriginalAssetExportProgress(request.Reference, written, request.ExpectedLength)),
                () =>
                {
                    OriginalAssetExportPath.EnsureDirectory(root, directory);
                    OriginalAssetExportPath.RefuseExisting(destination);
                }, cancellationToken).ConfigureAwait(false);
            return new OriginalAssetExportResult(request.Reference, relative, destination, result.BytesWritten,
                result.Sha256!);
        }
        catch (EndOfStreamException error) when ((error.Data[StagedStreamExport.InputRetirementDataKey] is null
                                                  || error.Data[StagedStreamExport.InputCleanupFailureDataKey] is
                                                      Exception)
                                                 && (error.Data[StagedStreamExport.OutputRetirementDataKey] is null
                                                     || error.Data[StagedStreamExport.OutputCleanupFailureDataKey] is
                                                         Exception))
        {
            var failure = new InvalidDataException("Cabinet entry ended before its declared decoded size.", error);
            if (error.Data[StagedStreamExport.InputRetirementDataKey] is { } retirement)
            {
                failure.Data[StagedStreamExport.InputRetirementDataKey] = retirement;
            }

            if (error.Data[StagedStreamExport.InputCleanupFailureDataKey] is { } cleanup)
            {
                failure.Data[StagedStreamExport.InputCleanupFailureDataKey] = cleanup;
            }

            if (error.Data[StagedStreamExport.OutputRetirementDataKey] is { } outputRetirement)
            {
                failure.Data[StagedStreamExport.OutputRetirementDataKey] = outputRetirement;
            }

            if (error.Data[StagedStreamExport.OutputCleanupFailureDataKey] is { } outputCleanup)
            {
                failure.Data[StagedStreamExport.OutputCleanupFailureDataKey] = outputCleanup;
            }

            throw failure;
        }
    }
}
