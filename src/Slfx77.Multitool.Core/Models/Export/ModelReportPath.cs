using System.Globalization;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Plans a collision-free JSON report name and publishes its bytes without replacing another file.</summary>
/// <remarks>Path protection uses normalized lexical identities, not symbolic-link or hard-link resolution.</remarks>
public sealed class ModelReportPath
{
    /// <summary>The maximum number of distinct input and model-output paths retained by one report plan.</summary>
    public const int MaximumReservedPathCount = 2 * ModelOutputRequest.MaximumItems;

    /// <summary>The maximum UTF-16 character count of each retained normalized path.</summary>
    public const int MaximumPathCharacters = 32_768;

    /// <summary>The maximum combined UTF-16 character count of distinct normalized reserved paths.</summary>
    public const int MaximumReservedPathCharacters = 2 * ModelOutputRequest.MaximumPathCharacters;

    /// <summary>The maximum number of requested, timestamped, and numbered report names examined.</summary>
    public const int MaximumCandidates = 10_000;

    private readonly string _directory;
    private readonly string[] _orderedReservedPaths;
    private readonly int _plannedCandidate;

    private readonly HashSet<string> _reservedPaths;
    private readonly string _stem;
    private readonly string _timestamp;

    /// <summary>Retains the bounded normalized paths and the already selected report destination.</summary>
    private ModelReportPath(string requestedPath, HashSet<string> reservedPaths, string[] orderedReservedPaths,
        string timestamp,
        CancellationToken cancellationToken)
    {
        RequestedPath = requestedPath;
        _reservedPaths = reservedPaths;
        _orderedReservedPaths = orderedReservedPaths;
        _directory = Path.GetDirectoryName(requestedPath)!;
        _stem = Path.GetFileNameWithoutExtension(requestedPath);
        _timestamp = timestamp;
        (_plannedCandidate, PlannedPath) = FindAvailablePath(0, cancellationToken);
    }

    /// <summary>The normalized absolute path originally requested by the caller.</summary>
    public string RequestedPath { get; }

    /// <summary>The unoccupied destination selected during planning; publication can select a later collision suffix.</summary>
    public string PlannedPath { get; }

    /// <summary>Chooses an available report name without creating files or directories.</summary>
    /// <param name="requestedPath">An absolute or relative JSON report path, normalized once at planning time.</param>
    /// <param name="reservedPaths">Physical input paths and planned model outputs that the report cannot occupy.</param>
    /// <param name="timeProvider">The clock used once to choose a stable UTC suffix; defaults to the system clock.</param>
    /// <param name="cancellationToken">Cancels path enumeration and candidate selection.</param>
    /// <returns>An immutable plan retaining its chosen path and protected destinations.</returns>
    /// <exception cref="ArgumentException">
    ///     The report name is invalid or conflicts with a reserved file or its required parent
    ///     directory.
    /// </exception>
    /// <exception cref="IOException">The requested path is a directory or the bounded collision search is exhausted.</exception>
    public static ModelReportPath Create(string requestedPath, IEnumerable<string>? reservedPaths = null,
        TimeProvider? timeProvider = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedPath = NormalizeBoundedPath(requestedPath);
        if (Path.EndsInDirectorySeparator(requestedPath) ||
            !StringComparer.OrdinalIgnoreCase.Equals(Path.GetExtension(normalizedPath), ".json") ||
            string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(normalizedPath)))
        {
            throw new ArgumentException("A model report requires a named .json file.", nameof(requestedPath));
        }

        _ = ModelPathPolicy.RequireSafeRelative(normalizedPath[Path.GetPathRoot(normalizedPath)!.Length..]);

        var reserved = new HashSet<string>(ModelPathPolicy.Comparer);
        var characters = 0;
        if (reservedPaths is not null)
        {
            foreach (var path in reservedPaths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var normalizedReserved = NormalizeBoundedPath(path);
                if (!reserved.Add(normalizedReserved))
                {
                    continue;
                }

                if (reserved.Count > MaximumReservedPathCount)
                {
                    throw new ArgumentException("Too many distinct reserved model-report paths.",
                        nameof(reservedPaths));
                }

                characters += normalizedReserved.Length;
                if (characters > MaximumReservedPathCharacters)
                {
                    throw new ArgumentException("Reserved model-report paths exceed the character budget.",
                        nameof(reservedPaths));
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (reserved.Contains(normalizedPath))
        {
            throw new ArgumentException("The report path aliases an input or a planned model output.",
                nameof(requestedPath));
        }

        RejectReservedParent(normalizedPath, reserved, cancellationToken);
        var orderedReserved = reserved.ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        Array.Sort(orderedReserved, ModelPathPolicy.Comparer);
        cancellationToken.ThrowIfCancellationRequested();
        if (ModelPathPolicy.HasSortedDescendant(normalizedPath, orderedReserved))
        {
            throw new ArgumentException(
                "The report path is a required parent directory of an input or planned model output.",
                nameof(requestedPath));
        }

        if (Directory.Exists(normalizedPath))
        {
            throw new IOException("The requested model-report path is an existing directory: " + normalizedPath);
        }

        var timestamp = (timeProvider ?? TimeProvider.System).GetUtcNow().ToUniversalTime()
            .ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        cancellationToken.ThrowIfCancellationRequested();
        return new ModelReportPath(normalizedPath, reserved, orderedReserved, timestamp, cancellationToken);
    }

    /// <summary>Serializes once into an owned staging file and atomically publishes it at an unoccupied report path.</summary>
    /// <param name="write">A borrowed serializer that writes into the supplied stream without disposing it.</param>
    /// <param name="cancellationToken">Cancels preparation before commit; a completed commit wins later cancellation.</param>
    /// <returns>The actual absolute report path, including any suffix required by concurrent publication.</returns>
    /// <remarks>
    ///     A missing parent directory is created here. Existing reports and unrelated staging files are never removed.
    ///     Serialization is not repeated after a destination collision. Only exact platform file-exists errors are retried.
    /// </remarks>
    public async Task<string> PublishAsync(Func<Stream, CancellationToken, Task> write,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(write);
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(_directory);
        cancellationToken.ThrowIfCancellationRequested();
        string? ownedStage = null;
        try
        {
            await using (var stream = CreateStage(out var stagePath, cancellationToken))
            {
                ownedStage = stagePath;
                await write(stream, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            var candidateIndex = _plannedCandidate;
            var candidatePath = PlannedPath;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    File.Move(ownedStage!, candidatePath, false);
                    ownedStage = null;
                    return candidatePath;
                }
                catch (IOException error) when (ModelCommitClassifier.IsAppearedDuringCommit(error, false))
                {
                    (candidateIndex, candidatePath) = FindAvailablePath(candidateIndex + 1, cancellationToken);
                }
            }
        }
        finally
        {
            if (ownedStage is not null)
            {
                DeleteOwnedStage(ownedStage);
            }
        }
    }

    /// <summary>Searches at most the fixed candidate budget, excluding protected paths and existing filesystem entries.</summary>
    private (int Index, string Path) FindAvailablePath(int startingCandidate, CancellationToken cancellationToken)
    {
        for (var index = startingCandidate; index < MaximumCandidates; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = CandidatePath(index);
            if (!_reservedPaths.Contains(path) && !ModelPathPolicy.HasSortedDescendant(path, _orderedReservedPaths) &&
                !File.Exists(path) && !Directory.Exists(path))
            {
                return (index, path);
            }
        }

        throw new IOException("The bounded model-report collision search has no available destination.");
    }

    /// <summary>Rejects any protected file in the shared parent chain used by every report-name fallback.</summary>
    private static void RejectReservedParent(string requestedPath, HashSet<string> reservedPaths,
        CancellationToken cancellationToken)
    {
        var parent = Path.GetDirectoryName(requestedPath);
        while (parent is not null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reservedPaths.Contains(parent))
            {
                throw new ArgumentException("A parent of the report path is an input or a planned model output file.",
                    nameof(requestedPath));
            }

            parent = Path.GetDirectoryName(parent);
        }
    }

    /// <summary>Produces the original name, its timestamp fallback, or a deterministic same-second numbered suffix.</summary>
    private string CandidatePath(int index)
    {
        if (index == 0)
        {
            return RequestedPath;
        }

        var suffix = index == 1 ? string.Empty : "." + (index - 1).ToString(CultureInfo.InvariantCulture);
        return NormalizeBoundedPath(Path.Combine(_directory, _stem + "." + _timestamp + suffix + ".json"));
    }

    /// <summary>Opens one unique same-directory staging file with exclusive ownership and bounded collision retries.</summary>
    private FileStream CreateStage(out string stagePath, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var candidate = NormalizeBoundedPath(Path.Combine(_directory,
                "." + Path.GetFileName(RequestedPath) + "." + Guid.NewGuid().ToString("N") + ".tmp"));
            try
            {
                var stream = new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    65_536, FileOptions.Asynchronous | FileOptions.SequentialScan);
                stagePath = candidate;
                return stream;
            }
            catch (IOException error) when (ModelCommitClassifier.IsAppearedDuringCommit(error, false))
            {
                // A failed CreateNew did not acquire this file; leave it owned by its original creator.
            }
        }

        throw new IOException("Unable to allocate a unique model-report staging file.");
    }

    /// <summary>Deletes only this publication's successfully created stage after verifying its exact parent and naming prefix.</summary>
    private void DeleteOwnedStage(string stagePath)
    {
        var normalized = NormalizeBoundedPath(stagePath);
        var prefix = "." + Path.GetFileName(RequestedPath) + ".";
        var filename = Path.GetFileName(normalized);
        if (!ModelPathPolicy.Comparer.Equals(Path.GetDirectoryName(normalized), _directory) ||
            filename.Length != prefix.Length + 32 + 4 ||
            !filename.StartsWith(prefix, StringComparison.Ordinal) ||
            !filename.EndsWith(".tmp", StringComparison.Ordinal) ||
            !Guid.TryParseExact(filename.AsSpan(prefix.Length, filename.Length - prefix.Length - 4), "N", out _))
        {
            throw new InvalidOperationException(
                "The owned model-report stage is outside its original destination directory.");
        }

        File.Delete(normalized);
    }

    /// <summary>Bounds each supplied path before and after the shared full-path normalization.</summary>
    private static string NormalizeBoundedPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (path.Length > MaximumPathCharacters)
        {
            throw new ArgumentException("The model-report path exceeds the character limit.", nameof(path));
        }

        var normalized = ModelPathPolicy.NormalizeAbsolute(path);
        if (normalized.Length > MaximumPathCharacters)
        {
            throw new ArgumentException("The normalized model-report path exceeds the character limit.", nameof(path));
        }

        return normalized;
    }
}
