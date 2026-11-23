namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains one writer's preflight result; subclasses may add validated writer-specific state.</summary>
/// <remarks>
///     Preflight may locate files and read version metadata, but must not start the writer or decode images.
///     Executable writers independently confirm runtime version and limits when writing.
/// </remarks>
public abstract class ModelWriterEnvironment
{
    /// <summary>Retains a validated option snapshot and optional resolved executable metadata.</summary>
    /// <param name="format">The registered writer format.</param>
    /// <param name="validatedOptions">Exact validated settings, including defaults resolved by the writer.</param>
    /// <param name="executablePath">Optional fully qualified tool path, never an implicit working-directory lookup.</param>
    /// <param name="executableVersion">A version read from metadata, or null when absent or unknown.</param>
    /// <param name="requiresExecutable">
    ///     Whether writing requires a resolved external executable; pure planning remains
    ///     available without it.
    /// </param>
    /// <exception cref="ArgumentException">The format, option bag or executable path is invalid.</exception>
    protected ModelWriterEnvironment(string format, IReadOnlyDictionary<string, string>? validatedOptions = null,
        string? executablePath = null, Version? executableVersion = null, bool requiresExecutable = false)
    {
        ModelWriterRegistry.ValidateFormat(format);
        if (executablePath is not null && !Path.IsPathFullyQualified(executablePath))
        {
            throw new ArgumentException("A resolved writer executable must have an absolute path.",
                nameof(executablePath));
        }

        Format = format;
        Options = ModelOptionBag.Copy(validatedOptions);
        ExecutablePath = executablePath is null ? null : Path.GetFullPath(executablePath);
        ExecutableVersion = executableVersion;
        RequiresExecutable = requiresExecutable;
    }

    /// <summary>The exact registered writer format.</summary>
    public string Format { get; }

    /// <summary>The owned validated writer settings; this is not the application's parser option bag.</summary>
    public IReadOnlyDictionary<string, string> Options { get; }

    /// <summary>The resolved optional executable, which preflight has not launched.</summary>
    public string? ExecutablePath { get; }

    /// <summary>Metadata-derived version evidence, not proof of the version a future process will execute.</summary>
    public Version? ExecutableVersion { get; }

    /// <summary>Whether writing requires an external executable; a null path means it has not been located.</summary>
    public bool RequiresExecutable { get; }
}
