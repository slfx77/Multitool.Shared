using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Encodes complete application-assembled glTF graphs and commits GLB files atomically.</summary>
/// <remarks>
///     Application adapters retain responsibility for material fallback and native rendering policy.
///     Encoding does not flatten hierarchy, smooth normals, bake animations, or replace extras.
///     Cancellation is checked before and after encoding and at stream operations; SharpGLTF's CPU work
///     between writes is synchronous and cannot be interrupted by this boundary.
/// </remarks>
public static class GltfExporter
{
    /// <summary>Encodes a document into an owned byte array without disposing its model.</summary>
    /// <param name="document">A complete, stable glTF intermediate.</param>
    /// <param name="cancellationToken">Cancels before returning encoded bytes.</param>
    /// <returns>The encoded GLB bytes.</returns>
    public static byte[] Encode(GltfDocument document, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        Write(document, buffer, true, cancellationToken);
        return buffer.ToArray();
    }

    /// <summary>Writes GLB data to a caller-selected stream with explicit stream ownership.</summary>
    /// <param name="document">A complete, stable glTF intermediate.</param>
    /// <param name="destination">A writable stream. Failure may leave a partial stream payload.</param>
    /// <param name="leaveOpen">Whether the caller retains the destination after completion or failure.</param>
    /// <param name="cancellationToken">Cancels before and between stream operations.</param>
    public static void Write(GltfDocument document, Stream destination, bool leaveOpen = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
        {
            throw new ArgumentException("The GLB destination must be writable.", nameof(destination));
        }

        using var guarded = new CancellationWriteStream(destination, leaveOpen, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        document.Model.WriteGLB(guarded);
        guarded.Flush();
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Writes beside the destination and renames only after encoding and cancellation checks succeed.</summary>
    /// <param name="document">A complete, stable glTF intermediate.</param>
    /// <param name="outputDirectory">The explicit directory in which the final file belongs.</param>
    /// <param name="stem">A single portable filename stem without directory components.</param>
    /// <param name="overwrite">Whether an existing completed GLB may be replaced at the commit point.</param>
    /// <param name="cancellationToken">Cancels before the atomic file commit.</param>
    /// <returns>The absolute path of the completed GLB.</returns>
    public static string Save(GltfDocument document, string outputDirectory, string stem, bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Publish(outputDirectory, stem, overwrite,
            (stream, token) => Write(document, stream, true, token), cancellationToken);
    }

    /// <summary>
    ///     Publishes to the exact preplanned filename, preserving its extension spelling and shared model staging
    ///     convention.
    /// </summary>
    /// <param name="document">The complete stable glTF graph, borrowed through encoding.</param>
    /// <param name="outputPath">
    ///     An absolute final filename whose extension is .glb, compared without case folding the path
    ///     itself.
    /// </param>
    /// <param name="overwrite">Whether replacement is authorized at the final move.</param>
    /// <param name="cancellationToken">Cancels before publication; a completed move remains successful.</param>
    /// <returns>The exact normalized destination after its sibling stage is closed and moved.</returns>
    /// <exception cref="ArgumentException">
    ///     The destination is relative, has a different extension or contains a nonportable
    ///     stem.
    /// </exception>
    /// <exception cref="IOException">
    ///     Encoding or publication fails, including an existing destination when replacement is
    ///     disabled.
    /// </exception>
    /// <exception cref="AggregateException">Both publication and cleanup of the owned stage fail.</exception>
    /// <remarks>
    ///     The model operation owns skip classification. This method shares encoding and atomic publication
    ///     with legacy Save callers; it does not create an additional exporter or a second complete encoded byte array.
    /// </remarks>
    public static string SaveToPath(GltfDocument document, string outputPath, bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        return SaveToPathWithLength(document, outputPath, overwrite, cancellationToken).Path;
    }

    /// <summary>Records the encoded stage length before publication so successful output needs no later filesystem lookup.</summary>
    /// <param name="document">The complete borrowed graph.</param>
    /// <param name="outputPath">The absolute preplanned GLB filename.</param>
    /// <param name="overwrite">Whether the final atomic move may replace existing output.</param>
    /// <param name="cancellationToken">Cancels encoding and the move, with successful commit taking precedence.</param>
    /// <returns>The committed path and actual byte length recorded from the owned stage.</returns>
    /// <exception cref="IOException">Encoding, publication or owned-stage cleanup fails.</exception>
    internal static (string Path, long BytesWritten) SaveToPathWithLength(GltfDocument document, string outputPath,
        bool overwrite, CancellationToken cancellationToken)
    {
        return SaveToPathWithLength(document, outputPath, overwrite, null, cancellationToken);
    }

    /// <summary>
    ///     Records the encoded stage length and lets the caller accept or refuse the closed staged file before it is
    ///     moved into place.
    /// </summary>
    /// <param name="document">The complete borrowed graph.</param>
    /// <param name="outputPath">The absolute preplanned GLB filename.</param>
    /// <param name="overwrite">Whether the final atomic move may replace existing output.</param>
    /// <param name="acceptStaged">
    ///     Optional check of the complete staged file, called with its path after the stage is flushed and closed and
    ///     before the move. An exception from it deletes the stage and leaves any existing output unchanged.
    /// </param>
    /// <param name="cancellationToken">Cancels encoding, the check and the move; a commit stays final.</param>
    /// <returns>The committed path and actual byte length recorded from the owned stage.</returns>
    /// <exception cref="IOException">Encoding, publication or owned-stage cleanup fails.</exception>
    internal static (string Path, long BytesWritten) SaveToPathWithLength(GltfDocument document, string outputPath,
        bool overwrite, Action<string, CancellationToken>? acceptStaged, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (!Path.IsPathFullyQualified(outputPath) ||
            !StringComparer.OrdinalIgnoreCase.Equals(Path.GetExtension(outputPath), ".glb"))
        {
            throw new ArgumentException("A planned GLB destination must be an absolute .glb filename.",
                nameof(outputPath));
        }

        ValidateStem(Path.GetFileNameWithoutExtension(outputPath));
        var output = Path.GetFullPath(outputPath);
        long bytes = 0;
        var published = PublishFile(output, Path.GetFileName(output), overwrite,
            (stream, token) =>
            {
                Write(document, stream, true, token);
                bytes = stream.Length;
            }, acceptStaged, cancellationToken);
        return (published, bytes);
    }

    /// <summary>Atomically publishes already encoded GLB bytes without parsing, rewriting, or changing their export intent.</summary>
    /// <param name="encoded">The validated GLB payload; the caller retains stable memory until publication completes.</param>
    /// <param name="outputDirectory">The explicit directory in which the final file belongs.</param>
    /// <param name="stem">A single portable filename stem without directory components.</param>
    /// <param name="overwrite">Whether an existing completed GLB may be replaced at the commit point.</param>
    /// <param name="cancellationToken">Cancels between bounded writes and before the atomic file commit.</param>
    /// <returns>The absolute path of the completed, byte-identical GLB.</returns>
    /// <remarks>
    ///     The producer owns GLB validation. This boundary applies the same filename and publication rules as document
    ///     export.
    /// </remarks>
    public static string SaveEncoded(ReadOnlyMemory<byte> encoded, string outputDirectory, string stem,
        bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        return Publish(outputDirectory, stem, overwrite, (stream, token) =>
        {
            const int chunkBytes = 64 * 1024;
            for (var offset = 0; offset < encoded.Length;)
            {
                token.ThrowIfCancellationRequested();
                var length = Math.Min(chunkBytes, encoded.Length - offset);
                stream.Write(encoded.Span.Slice(offset, length));
                offset += length;
            }

            token.ThrowIfCancellationRequested();
        }, cancellationToken);
    }

    /// <summary>Publishes an exact encoded GLB stream through bounded staging without parsing or rewriting its bytes.</summary>
    /// <param name="encoded">Readable borrowed input starting at its current cursor; it is never rewound or disposed.</param>
    /// <param name="expectedLength">The exact nonnegative number of bytes remaining before EOF.</param>
    /// <param name="outputDirectory">The explicit directory in which the final file belongs.</param>
    /// <param name="stem">A single portable filename stem without directory components.</param>
    /// <param name="overwrite">Whether a complete staged GLB may replace an existing destination.</param>
    /// <param name="cancellationToken">Cancels reads, writes and the final prepublication boundary.</param>
    /// <returns>The absolute path of the completed, byte-identical GLB.</returns>
    /// <exception cref="ArgumentException">The source is unreadable, the directory is empty or the stem is not portable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The expected length is negative.</exception>
    /// <exception cref="EndOfStreamException">The source ends before its expected length.</exception>
    /// <exception cref="InvalidDataException">The source exceeds its expected length or returns an invalid read count.</exception>
    /// <exception cref="IOException">Reading, staging or publication fails.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before publication.</exception>
    /// <exception cref="AggregateException">The operation and cleanup of its owned temporary both fail.</exception>
    /// <remarks>
    ///     The producer owns GLB validation and keeps the source alive and stable until this task completes.
    ///     Seeking is unnecessary. Failure may advance the input cursor but preserves any existing output; successful
    ///     publication is final even if cancellation is requested afterward.
    /// </remarks>
    public static async Task<string> SaveEncodedAsync(Stream encoded, long expectedLength, string outputDirectory,
        string stem, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        ArgumentOutOfRangeException.ThrowIfNegative(expectedLength);
        if (!encoded.CanRead)
        {
            throw new ArgumentException("The encoded GLB source must be readable.", nameof(encoded));
        }

        var output = PlanOutputPath(outputDirectory, stem);
        cancellationToken.ThrowIfCancellationRequested();
        await StagedStreamExport.WriteAsync(encoded, output, expectedLength, overwrite,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return output;
    }

    /// <summary>Plans the exact portable GLB destination without creating directories or opening output files.</summary>
    /// <param name="outputDirectory">The caller's selected relative or absolute directory.</param>
    /// <param name="stem">One portable filename stem, preserved without sanitizing or changing case.</param>
    /// <returns>The absolute destination used by encoded and graph publication.</returns>
    /// <exception cref="ArgumentException">The directory is empty or the stem is not a portable filename component.</exception>
    /// <remarks>Path normalization is lexical; it does not resolve links or establish physical file identity.</remarks>
    public static string PlanOutputPath(string outputDirectory, string stem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ValidateStem(stem);
        return Path.Combine(Path.GetFullPath(outputDirectory), stem + ".glb");
    }

    /// <summary>Shares output validation, temporary-file ownership and the atomic commit for all GLB producers.</summary>
    /// <param name="outputDirectory">The caller's selected output root.</param>
    /// <param name="stem">The portable filename component, validated before creating any directory.</param>
    /// <param name="overwrite">Whether final-file replacement is authorized.</param>
    /// <param name="write">Writes a complete payload to the borrowed temporary stream or throws.</param>
    /// <param name="cancellationToken">Cancellation checked before output creation and before commit.</param>
    /// <returns>The absolute committed destination; earlier failures leave an existing destination intact.</returns>
    private static string Publish(string outputDirectory, string stem, bool overwrite,
        Action<Stream, CancellationToken> write,
        CancellationToken cancellationToken)
    {
        var output = PlanOutputPath(outputDirectory, stem);
        cancellationToken.ThrowIfCancellationRequested();
        return PublishFile(output, stem, overwrite, write, null, cancellationToken);
    }

    /// <summary>Owns one sibling staging file from successful creation through move or failure cleanup.</summary>
    /// <param name="output">The validated absolute destination, preserved exactly.</param>
    /// <param name="stageStem">The legacy stem or the new model planner's complete filename.</param>
    /// <param name="overwrite">Whether the final move can replace a complete output.</param>
    /// <param name="write">The common encoding or byte-copy implementation borrowing the stage.</param>
    /// <param name="acceptStaged">
    ///     Optional check of the closed stage by its path, run before the move; its failure is handled like a write
    ///     failure, so the stage is deleted and nothing is published.
    /// </param>
    /// <param name="cancellationToken">Cancels IO and prevents publication before the final move.</param>
    /// <returns>The committed absolute destination; later cancellation cannot relabel a successful move.</returns>
    /// <exception cref="AggregateException">The operation and its owned stage cleanup both fail.</exception>
    private static string PublishFile(string output, string stageStem, bool overwrite,
        Action<Stream, CancellationToken> write, Action<string, CancellationToken>? acceptStaged,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.GetDirectoryName(output)!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, "." + stageStem + "." + Guid.NewGuid().ToString("N") + ".tmp");
        var owned = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                owned = true;
                write(stream, cancellationToken);
                stream.Flush(true);
            }

            // The stage is complete and closed, so the check reads exactly the bytes the move would publish.
            acceptStaged?.Invoke(temporary, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, output, overwrite);
            owned = false;
            return output;
        }
        catch (Exception failure)
        {
            if (owned)
            {
                try
                {
                    File.Delete(temporary);
                }
                catch (Exception cleanup) when (cleanup is not
                                                    (OutOfMemoryException or StackOverflowException
                                                    or AccessViolationException))
                {
                    // Preserve an original fatal failure instead of disguising it as a recoverable aggregate.
                    if (failure is not (OutOfMemoryException or StackOverflowException or AccessViolationException))
                    {
                        throw new AggregateException("GLB publication and owned staging cleanup both failed.", failure,
                            cleanup);
                    }
                }
            }

            throw;
        }
    }

    /// <summary>Rejects directory traversal and filename forms that differ between supported host platforms.</summary>
    private static void ValidateStem(string stem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stem);
        if (stem is "." or ".." || stem.EndsWith('.') || stem.EndsWith(' ') ||
            stem.Any(character => character < ' ' || "<>:\"/\\|?*".Contains(character, StringComparison.Ordinal)))
        {
            throw new ArgumentException("The GLB stem must be one portable filename component.", nameof(stem));
        }

        var first = stem.Split('.')[0];
        if (first.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
            first.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
            first.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
            first.Equals("NUL", StringComparison.OrdinalIgnoreCase) ||
            (first.Length == 4 && first[3] is >= '1' and <= '9' &&
             (first.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
              first.StartsWith("LPT", StringComparison.OrdinalIgnoreCase))))
        {
            throw new ArgumentException("The GLB stem is reserved by a supported host platform.", nameof(stem));
        }
    }
}
