// SPDX-License-Identifier: MIT
// Adapted from AWE Multitool; see NOTICE.md and LICENSE.AWT.txt in this directory.
using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Copies one original asset with a bounded copy buffer and commits without overwriting existing output.</summary>
/// <remarks>The source is borrowed. Callers retain a BrowserLease or equivalent owner until completion and
/// supply an export token independently of preview or source replacement. Source decoding costs remain
/// the adapter's responsibility; output checks enumerate directory entries. The caller-selected root is trusted;
/// existing linked descendants are refused. Checks do not exclude concurrent directory replacement.</remarks>
public sealed class OriginalAssetExportOperation : IExecutableOperation<OriginalAssetExportRequest, OriginalAssetExportResult>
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
            throw new ArgumentException("The export reference belongs to a different source.", nameof(request));
        var (root, relative, destination) = OriginalAssetExportPath.Resolve(request.OutputRoot, request.RelativePath);
        var directory = Path.GetDirectoryName(destination)!;
        OriginalAssetExportPath.EnsureDirectory(root, directory);
        OriginalAssetExportPath.RefuseExisting(destination);
        var temporary = Path.Combine(directory, ".awe-export-" + Guid.NewGuid().ToString("N") + ".tmp");
        await using var input = await request.Source.OpenReadAsync(request.Reference, cancellationToken).ConfigureAwait(false);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
        try
        {
            long written = 0;
            await using (output)
            {
                var buffer = new byte[65536];
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var count = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                    if (count == 0) break;
                    if (count < 0 || count > buffer.Length)
                        throw new InvalidDataException("The source returned an invalid byte count.");
                    if (count > request.ExpectedLength - written)
                        throw new InvalidDataException("Cabinet entry exceeded its declared decoded size.");
                    written += count;
                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
                    request.Progress?.Report(new OriginalAssetExportProgress(request.Reference, written, request.ExpectedLength));
                }
                if (written != request.ExpectedLength)
                    throw new InvalidDataException("Cabinet entry ended before its declared decoded size.");
                await output.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            cancellationToken.ThrowIfCancellationRequested();
            OriginalAssetExportPath.EnsureDirectory(root, directory);
            OriginalAssetExportPath.RefuseExisting(destination);
            File.Move(temporary, destination, overwrite: false);
            return new OriginalAssetExportResult(request.Reference, relative, destination, written,
                Convert.ToHexStringLower(hash.GetHashAndReset()));
        }
        finally { File.Delete(temporary); }
    }
}
