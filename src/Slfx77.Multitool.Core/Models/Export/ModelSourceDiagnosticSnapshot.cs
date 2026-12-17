namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns a bounded presentation snapshot without retaining a model or deferred application callbacks.</summary>
internal sealed class ModelSourceDiagnosticSnapshot
{
    internal const int MaximumRows = 16;
    internal const int MaximumCodeCharacters = 256;
    internal const int MaximumMessageCharacters = 2048;
    internal const int MaximumTextNodes = 64;

    /// <summary>Wraps an exclusively owned array of immutable diagnostics and its exact excluded-row count.</summary>
    private ModelSourceDiagnosticSnapshot(SceneDiagnostic[] rows, int omittedCount)
    {
        Rows = Array.AsReadOnly(rows);
        OmittedCount = omittedCount;
    }

    /// <summary>The shared empty snapshot for items whose read did not complete.</summary>
    internal static ModelSourceDiagnosticSnapshot Empty { get; } = new([], 0);

    /// <summary>Bounded immutable rows whose document-text expressions retain deferred localization.</summary>
    internal IReadOnlyList<SceneDiagnostic> Rows { get; }

    /// <summary>Every source row excluded by the prefix, character or expression-node limits.</summary>
    internal int OmittedCount { get; }

    /// <summary>Examines only a fixed prefix, using immutable precomputed text sizes instead of traversing expressions.</summary>
    /// <param name="source">The original array-backed document diagnostic list.</param>
    /// <param name="cancellationToken">Cancels before inspection, per row and before completed publication.</param>
    /// <returns>A snapshot owning only accepted immutable diagnostic expressions and an exact omitted count.</returns>
    /// <remarks>
    ///     Oversized rows are omitted explicitly, not truncated into a different resource expression.
    ///     The original list and its document are never retained. At most sixteen rows are inspected.
    /// </remarks>
    internal static ModelSourceDiagnosticSnapshot Capture(IReadOnlyList<SceneDiagnostic> source,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        var count = source.Count;
        if (count == 0)
        {
            return Empty;
        }

        var retained = new List<SceneDiagnostic>(Math.Min(count, MaximumRows));
        for (var index = 0; index < Math.Min(count, MaximumRows); index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = source[index];
            if (row.Code.Length <= MaximumCodeCharacters &&
                row.Message.RetainedCharacterCount <= MaximumMessageCharacters &&
                row.Message.TextNodeCount <= MaximumTextNodes)
            {
                retained.Add(row);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelSourceDiagnosticSnapshot(retained.ToArray(), count - retained.Count);
    }
}
