namespace Slfx77.Multitool.Media.Models;

/// <summary>Encodes complete application-assembled glTF graphs and commits GLB files atomically.</summary>
/// <remarks>
/// Application adapters retain responsibility for material fallback and native rendering policy.
/// Encoding does not flatten hierarchy, smooth normals, bake animations, or replace extras.
/// Cancellation is checked before and after encoding and at stream operations; SharpGLTF's CPU work
/// between writes is synchronous and cannot be interrupted by this boundary.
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
        Write(document, buffer, leaveOpen: true, cancellationToken);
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
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ValidateStem(stem);
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.GetFullPath(outputDirectory);
        var output = Path.Combine(directory, stem + ".glb");
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, "." + stem + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                Write(document, stream, leaveOpen: true, cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, output, overwrite);
            return output;
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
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
        if (first.Equals("CON", StringComparison.OrdinalIgnoreCase) || first.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
            first.Equals("AUX", StringComparison.OrdinalIgnoreCase) || first.Equals("NUL", StringComparison.OrdinalIgnoreCase) ||
            (first.Length == 4 && first[3] is >= '1' and <= '9' &&
             (first.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || first.StartsWith("LPT", StringComparison.OrdinalIgnoreCase))))
        {
            throw new ArgumentException("The GLB stem is reserved by a supported host platform.", nameof(stem));
        }
    }
}
