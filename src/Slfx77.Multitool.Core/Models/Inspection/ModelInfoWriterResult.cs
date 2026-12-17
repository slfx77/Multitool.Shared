using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Retains one writer's metadata-only admission result without retaining its source-bound plan or environment.</summary>
public sealed class ModelInfoWriterResult
{
    /// <summary>Copies the small public environment values and the bounded immutable feature accounting.</summary>
    internal ModelInfoWriterResult(string format, ModelFidelityReport? fidelity, ModelWriterEnvironment? environment,
        string? failure)
    {
        Format = format;
        Fidelity = fidelity;
        ExecutablePath = environment?.ExecutablePath;
        ExecutableVersion = environment?.ExecutableVersion;
        RequiresExecutable = environment?.RequiresExecutable;
        ExecutableLocated = environment is null ? null : environment.ExecutablePath is not null;
        Failure = ModelInfoResult.Bound(failure);
    }

    /// <summary>The invariant registered or explicitly requested writer ID.</summary>
    public string Format { get; }

    /// <summary>The admission rows, including every explicit pending row; null when planning failed.</summary>
    public ModelFidelityReport? Fidelity { get; }

    /// <summary>The resolved optional tool path, obtained without starting it.</summary>
    public string? ExecutablePath { get; }

    /// <summary>The tool version from metadata, not a runtime version check.</summary>
    public Version? ExecutableVersion { get; }

    /// <summary>
    ///     Whether writing requires an external executable, or null when preflight failed before returning an
    ///     environment.
    /// </summary>
    public bool? RequiresExecutable { get; }

    /// <summary>
    ///     Whether preflight resolved an executable path, or null when no environment was returned; this is not runtime
    ///     verification.
    /// </summary>
    public bool? ExecutableLocated { get; }

    /// <summary>A bounded discovery/admission failure; null on successful planning.</summary>
    public string? Failure { get; }
}
