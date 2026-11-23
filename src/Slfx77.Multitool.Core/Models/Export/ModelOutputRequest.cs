namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Snapshots metadata-expanded inputs and output policy without opening any source payload.</summary>
public sealed class ModelOutputRequest
{
    /// <summary>The maximum retained item count in one serial batch.</summary>
    public const int MaximumItems = 1_000_000;

    /// <summary>The maximum retained path text across the input snapshot, in UTF-16 characters.</summary>
    public const int MaximumPathCharacters = 64 * 1024 * 1024;

    /// <summary>The maximum retained per-input reader-option text in one batch, in UTF-16 characters.</summary>
    public const int MaximumReaderOptionCharacters = 64 * 1024 * 1024;

    /// <summary>Copies one bounded input snapshot and normalizes caller output/report paths once.</summary>
    /// <param name="inputs">Adapter-expanded metadata; existing source leases remain owned by the caller.</param>
    /// <param name="outputPath">Single-file target or output directory, interpreted by the shared planner.</param>
    /// <param name="options">Exact common policy and writer options; null uses defaults.</param>
    /// <param name="reportPath">Optional JSON report path, never governed by the model overwrite option.</param>
    /// <param name="cancellationToken">Cancels between metadata entries.</param>
    /// <exception cref="ArgumentException">The input snapshot is empty, contains null, or exceeds its limits.</exception>
    public ModelOutputRequest(IEnumerable<ModelInputItem> inputs, string outputPath,
        ModelConvertOptions? options = null,
        string? reportPath = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        cancellationToken.ThrowIfCancellationRequested();
        OutputPath = ModelPathPolicy.NormalizeAbsolute(outputPath);
        OutputIsDirectoryHint = Path.EndsInDirectorySeparator(outputPath);
        ReportPath = reportPath is null ? null : ModelPathPolicy.NormalizeAbsolute(reportPath);
        ReportIsDirectoryHint = reportPath is not null && Path.EndsInDirectorySeparator(reportPath);
        Options = options ?? new ModelConvertOptions();
        var copy = new List<ModelInputItem>();
        long pathCharacters = 0;
        long readerOptionCharacters = 0;
        foreach (var input in inputs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (input is null || copy.Count == MaximumItems)
            {
                throw new ArgumentException("The model input snapshot is null or exceeds its item budget.",
                    nameof(inputs));
            }

            pathCharacters += input.PhysicalInputPath.Length + input.RelativePath.Length +
                              (input.InputDirectory?.Length ?? 0) + (input.OutputRelativePath?.Length ?? 0);
            if (pathCharacters > MaximumPathCharacters)
            {
                throw new ArgumentException("The model input snapshot exceeds its path-text budget.", nameof(inputs));
            }

            readerOptionCharacters += input.ReaderOptionCharacters;
            if (readerOptionCharacters > MaximumReaderOptionCharacters)
            {
                throw new ArgumentException("The model input snapshot exceeds its reader-option text budget.",
                    nameof(inputs));
            }

            copy.Add(input);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (copy.Count == 0)
        {
            throw new ArgumentException("At least one model input is required.", nameof(inputs));
        }

        Inputs = copy.AsReadOnly();
    }

    /// <summary>The immutable input order before deterministic shared planning.</summary>
    public IReadOnlyList<ModelInputItem> Inputs { get; }

    /// <summary>The normalized caller output path.</summary>
    public string OutputPath { get; }

    /// <summary>Whether the caller supplied a trailing separator, explicitly identifying a directory target.</summary>
    public bool OutputIsDirectoryHint { get; }

    /// <summary>The exact immutable conversion options passed to writer preflight and admission.</summary>
    public ModelConvertOptions Options { get; }

    /// <summary>The normalized requested JSON report path, or null.</summary>
    public string? ReportPath { get; }

    /// <summary>Whether the caller supplied a report directory rather than the required named JSON file.</summary>
    public bool ReportIsDirectoryHint { get; }
}
