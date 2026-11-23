// SPDX-License-Identifier: 0BSD

using System.IO.Compression;
using System.Text.Json;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     Writes the versioned ZIP package Blender's import script consumes: a deterministic archive of manifest,
///     streams and images.
/// </summary>
/// <remarks>
///     Entry order is fixed (<c>manifest.json</c>, original source snapshot, streams in document order, images by
///     SHA-256), every entry is
///     stored uncompressed with the MS-DOS epoch timestamp, and identical documents produce identical bytes. The plan
///     is built completely before the file is created; any failure after that deletes the partial file. Requests carrying
///     completed hierarchy evidence stage beside their destination and atomically publish under its candidate revision
///     guard. No image is decoded or re-encoded, and no process is started.
/// </remarks>
public static class BlenderPackageWriter
{
    /// <summary>The first entry of every package.</summary>
    public const string ManifestEntryName = "manifest.json";

    /// <summary>The timestamp stamped on every entry: the start of the MS-DOS range, so no write time leaks into the bytes.</summary>
    public static readonly DateTimeOffset EntryTimestamp = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Plans the manifest without writing anything.</summary>
    /// <param name="request">The bound document, options, report and packing decisions.</param>
    /// <param name="cancellationToken">Cancellation checked throughout the traversal.</param>
    /// <returns>The manifest a write of this request would embed.</returns>
    /// <exception cref="ArgumentNullException">The request is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     The document is structurally invalid or a packing decision does not fit its
    ///     image.
    /// </exception>
    /// <exception cref="NotSupportedException">A source material still requires reader preparation.</exception>
    /// <exception cref="InvalidOperationException">Retained hierarchy candidates have changed or are being refined.</exception>
    public static BlenderPackageManifest BuildManifest(BlenderPackageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return BlenderPackageManifestBuilder.Build(request, cancellationToken).Manifest;
    }

    /// <summary>Measures exact bounded transport bytes without creating a package or launching Blender.</summary>
    /// <param name="request">The exact admitted document, report and image packing used by package writing.</param>
    /// <param name="cancellationToken">Cancels every metadata traversal and original entry callback.</param>
    /// <returns>Exact lengths and index/chunk totals after all unchanged source-carrier limits pass.</returns>
    /// <exception cref="ArgumentNullException">The request is null.</exception>
    /// <exception cref="NotSupportedException">The exact transport cannot fit the unchanged carrier limits.</exception>
    /// <exception cref="InvalidDataException">An original entry has an invalid or reserved identity.</exception>
    public static async Task<BlenderPackageTransportMeasurement> MeasureAsync(BlenderPackageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var layout = BlenderPackageManifestBuilder.Build(request, cancellationToken);
        var transport = await BlenderPackageTransport.CreateAsync(layout, cancellationToken).ConfigureAwait(false);
        return transport.Measurement;
    }

    /// <summary>Measures the same plan and packing accepted by the package writer, without any output file.</summary>
    /// <param name="plan">The admitted plan and its retained exact-source preparation.</param>
    /// <param name="imagePacking">The admission's original per-image packing decisions.</param>
    /// <param name="cancellationToken">Cancels planning and count-only callbacks.</param>
    /// <returns>Exact bounded transport byte and identity measurements.</returns>
    public static Task<BlenderPackageTransportMeasurement> MeasureAsync(ModelWritePlan plan,
        IEnumerable<BlenderPackageImagePacking> imagePacking, CancellationToken cancellationToken = default)
    {
        return MeasureAsync(BlenderPackageRequest.FromPlan(plan, imagePacking), cancellationToken);
    }

    /// <summary>Writes the package for an admitted plan.</summary>
    /// <param name="plan">The plan holding the document, options and report.</param>
    /// <param name="imagePacking">The admission's per-image packing decisions, in image order.</param>
    /// <param name="zipPath">The fully qualified path of the package to create; it must not exist.</param>
    /// <param name="progress">An optional borrowed progress sink for the <c>package</c> phase.</param>
    /// <param name="cancellationToken">Cancels planning and writing; a canceled write leaves no file.</param>
    /// <returns>The embedded manifest and the file's exact size.</returns>
    public static Task<BlenderPackageWriteResult> WriteAsync(ModelWritePlan plan,
        IEnumerable<BlenderPackageImagePacking> imagePacking,
        string zipPath, IProgress<ModelWriteProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        return WriteAsync(BlenderPackageRequest.FromPlan(plan, imagePacking), zipPath, progress, cancellationToken);
    }

    /// <summary>Plans the package, then writes it as a new file in the fixed entry order.</summary>
    /// <param name="request">The bound document, options, report and packing decisions.</param>
    /// <param name="zipPath">The fully qualified path of the package to create; it must not exist.</param>
    /// <param name="progress">An optional borrowed progress sink for the <c>package</c> phase.</param>
    /// <param name="cancellationToken">Cancels planning and writing; a canceled write leaves no file.</param>
    /// <returns>The embedded manifest and the file's exact size.</returns>
    /// <exception cref="ArgumentNullException">The request or path is null.</exception>
    /// <exception cref="ArgumentException">The path is not fully qualified.</exception>
    /// <exception cref="InvalidDataException">
    ///     The document is structurally invalid or a packing decision does not fit its
    ///     image.
    /// </exception>
    /// <exception cref="IOException">
    ///     The file already exists (it is left untouched) or the file system fails after the file
    ///     was created (the partial file is removed).
    /// </exception>
    /// <exception cref="InvalidOperationException">Retained hierarchy candidates change before package publication.</exception>
    public static async Task<BlenderPackageWriteResult> WriteAsync(BlenderPackageRequest request, string zipPath,
        IProgress<ModelWriteProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(zipPath);
        if (!Path.IsPathFullyQualified(zipPath))
        {
            throw new ArgumentException("The package path must be fully qualified.", nameof(zipPath));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var layout = BlenderPackageManifestBuilder.Build(request, cancellationToken);
        var transport = await BlenderPackageTransport.RequiredAsync(layout, cancellationToken, progress)
            .ConfigureAwait(false);
        var budget = new BlenderPackageSourceSnapshot.Budget(transport is null
            ? new[] { ManifestEntryName }.Concat(layout.Streams.Select(static entry => entry.Path))
                .Concat(layout.Images.Select(static entry => entry.Path))
            : transport.Entries.Select(static entry => entry.Path), cancellationToken);
        var fullPath = Path.GetFullPath(zipPath);
        var entryCount = transport?.Entries.Count ?? 1 + layout.Streams.Count + layout.Images.Count;
        var hierarchy = request.NativeHierarchyResult;
        if (hierarchy is not null && File.Exists(fullPath))
        {
            throw new IOException("The package destination already exists.");
        }

        var writePath = hierarchy is null ? fullPath : BlendOutputCommit.CreateStagedPath(fullPath);

        // CreateNew throws when the path already exists; that file is not ours, so it is never deleted. Only once this
        // call has created the file does a later failure remove the partial package. Completed hierarchy requests stage
        // beside the destination so the candidate owner's revision check and final publication are one guarded action.
        var file = new FileStream(writePath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 16, true);
        ZipArchive? archive = null;
        try
        {
            archive = new ZipArchive(file, ZipArchiveMode.Create, true);
            if (transport is null)
            {
                await WriteEntryAsync(archive, ManifestEntryName,
                    (stream, token) => new ValueTask(JsonSerializer.SerializeAsync(stream, layout.Manifest,
                        BlenderPackageJsonContext.Default.BlenderPackageManifest, token)), budget, cancellationToken,
                    BlenderPackageSourceSnapshot.MaximumJsonBytes).ConfigureAwait(false);

                var primitivesDone = 0;
                foreach (var entry in layout.Streams)
                {
                    await WriteEntryAsync(archive, entry.Path, entry.Write, budget, cancellationToken)
                        .ConfigureAwait(false);
                    var completed = entry.SourceDocument is not null ? layout.SnapshotPrimitiveCount :
                        entry.EndsPrimitive ? 1 : 0;
                    if (completed == 0)
                    {
                        continue;
                    }

                    primitivesDone += completed;
                    progress?.Report(new ModelWriteProgress("package", "primitives", primitivesDone,
                        layout.PrimitiveCount));
                }

                var imagesDone = 0;
                foreach (var entry in layout.Images)
                {
                    await WriteEntryAsync(archive, entry.Path, entry.Write, budget, cancellationToken)
                        .ConfigureAwait(false);
                    imagesDone++;
                    progress?.Report(new ModelWriteProgress("package", "images", imagesDone, layout.Images.Count));
                }
            }
            else
            {
                var imagesDone = 0;
                for (var index = 0; index < transport.Entries.Count; index++)
                {
                    var entry = transport.Entries[index];
                    var isJson = entry.Path == ManifestEntryName || entry.Path == BlenderPackageTransport.RangePath ||
                                 entry.Path.StartsWith("metadata/", StringComparison.Ordinal);
                    await WriteEntryAsync(archive, entry.Path, entry.Write, budget, cancellationToken,
                        isJson
                            ? BlenderPackageSourceSnapshot.MaximumJsonBytes
                            : BlenderPackageSourceSnapshot.MaximumBytes,
                        transport.EntryLengths[index]).ConfigureAwait(false);
                    if (entry.Path.StartsWith("images/", StringComparison.Ordinal))
                    {
                        progress?.Report(new ModelWriteProgress("package", "images", ++imagesDone,
                            layout.Images.Count));
                    }
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            archive.Dispose();
            archive = null;
            var bytesWritten = file.Length;
            var resultManifest = transport is null
                ? layout.Manifest
                : layout.Manifest with
                {
                    SourceSnapshotSchemaVersion = transport.Measurement.SourceSnapshotSchemaVersion
                };
            var result = new BlenderPackageWriteResult(resultManifest, fullPath, bytesWritten, entryCount);
            progress?.Report(new ModelWriteProgress("package", "bytes", bytesWritten, bytesWritten));
            cancellationToken.ThrowIfCancellationRequested();
            await file.DisposeAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (hierarchy is not null)
            {
                hierarchy.ExecuteWithCurrentPreparation(request.GrannySrtPreparation, () =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    File.Move(writePath, fullPath);
                });
            }

            return result;
        }
        catch
        {
            try
            {
                archive?.Dispose();
            }
            catch
            {
                /* Preserve the primary failure while retiring every owned resource. */
            }

            try
            {
                await file.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                /* A failed flush must not prevent deletion or replace cancellation. */
            }

            TryDelete(writePath);
            throw;
        }
    }

    /// <summary>Creates one stored entry with the fixed timestamp and writes its bytes.</summary>
    /// <param name="archive">The open archive in create mode.</param>
    /// <param name="path">The entry path.</param>
    /// <param name="write">The deferred write of the entry's bytes.</param>
    /// <param name="budget">The shared aggregate source-carrier allowance.</param>
    /// <param name="cancellationToken">Cancellation checked before the entry is created.</param>
    /// <param name="maximumEntryBytes">The independent manifest or member byte allowance.</param>
    /// <param name="expectedBytes">For bounded transport, the exact preflight length that must be emitted.</param>
    /// <returns>Completion of the entry.</returns>
    private static async Task WriteEntryAsync(ZipArchive archive, string path,
        Func<Stream, CancellationToken, ValueTask> write,
        BlenderPackageSourceSnapshot.Budget budget, CancellationToken cancellationToken,
        long maximumEntryBytes = BlenderPackageSourceSnapshot.MaximumBytes, long? expectedBytes = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entry = archive.CreateEntry(path, CompressionLevel.NoCompression);
        entry.LastWriteTime = EntryTimestamp;
        var stream = entry.Open();
        try
        {
            using var bounded = budget.Borrow(stream, cancellationToken, maximumEntryBytes);
            if (expectedBytes is { } expected)
            {
                using var measured = new BlenderPackageMeasuredWriteStream(bounded, expected, cancellationToken);
                await write(measured, cancellationToken).ConfigureAwait(false);
                measured.VerifyComplete();
            }
            else
            {
                await write(bounded, cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            try
            {
                await stream.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                /* Retain the entry write's failure if its final flush also fails. */
            }

            throw;
        }

        await stream.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Removes a partial package without masking the failure that caused it.</summary>
    /// <param name="path">The package path.</param>
    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // The original failure is more important than the cleanup failure.
        }
        catch (UnauthorizedAccessException)
        {
            // The original failure is more important than the cleanup failure.
        }
    }
}
