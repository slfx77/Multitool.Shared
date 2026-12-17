// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Globalization;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Runs one background Blender process over the import script through the shared bounded process runner.</summary>
/// <remarks>
///     The runner owns admission, the whole-run deadline, the Windows job and the memory watchdog;
///     <see cref="TimeoutException" />, <see cref="ProcessMemoryLimitException" /> and
///     <see cref="OperationCanceledException" />
///     propagate unchanged. Only a nonzero exit code becomes an <see cref="InvalidDataException" /> carrying the stderr
///     tail.
///     One process per file, serially.
/// </remarks>
internal static class BlenderRun
{
    /// <summary>The import script's path relative to the application base directory.</summary>
    public const string ScriptRelativePath = "blender/import_model.py";

    /// <summary>The inclusive stdout capture limit; the script prints one summary line.</summary>
    public const int MaximumStandardOutputBytes = 1 << 20;

    /// <summary>The number of trailing stderr characters surfaced in a failure message.</summary>
    public const int DiagnosticTailCharacters = 4096;

    /// <summary>The runner's diagnostic label for Blender processes.</summary>
    public const string DiagnosticName = "Blender";

    /// <summary>Resolves the import script copied beside the assembly by the project file.</summary>
    /// <returns>The fully qualified script path.</returns>
    /// <exception cref="FileNotFoundException">The script is not beside the application.</exception>
    public static string ResolveScriptPath()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "blender", "import_model.py");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The Blender import script was not found beside the application.", path);
        }

        return path;
    }

    /// <summary>Builds the exact argument list: background, factory startup, python exit code 1, the script and its two paths.</summary>
    /// <param name="scriptPath">The import script.</param>
    /// <param name="packagePath">The package zip passed by path.</param>
    /// <param name="stagedOutputPath">The staged .blend the script saves.</param>
    /// <returns>The literal arguments in order.</returns>
    public static IReadOnlyList<string> BuildArguments(string scriptPath, string packagePath, string stagedOutputPath)
    {
        return
        [
            "--background", "--factory-startup", "--python-exit-code", "1", "--python", scriptPath,
            "--", "--package", packagePath, "--output", stagedOutputPath
        ];
    }

    /// <summary>Runs Blender under the environment's execution limits and returns its diagnostics on a zero exit.</summary>
    /// <param name="environment">The preflight result with a located executable and its limits.</param>
    /// <param name="packagePath">The package zip.</param>
    /// <param name="stagedOutputPath">The staged .blend path the script writes.</param>
    /// <param name="cancellationToken">The caller's cancellation, retained by the runner on failure.</param>
    /// <returns>The retained stderr, stdout and memory observations.</returns>
    /// <exception cref="InvalidOperationException">Blender was not located.</exception>
    /// <exception cref="FileNotFoundException">The import script is missing.</exception>
    /// <exception cref="InvalidDataException">Blender exited with a nonzero code.</exception>
    /// <exception cref="TimeoutException">The whole-run deadline or completion grace expired.</exception>
    /// <exception cref="ProcessMemoryLimitException">Admission or the watchdog rejected the run.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled.</exception>
    public static async Task<BlenderRunResult> RunAsync(BlendWriterEnvironment environment, string packagePath,
        string stagedOutputPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentException.ThrowIfNullOrWhiteSpace(packagePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(stagedOutputPath);
        if (environment.ExecutablePath is not { } executable)
        {
            throw new InvalidOperationException(
                "Blender was not located; run with --blender or save its path in the shared external-tools settings.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var script = ResolveScriptPath();
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        foreach (var argument in BuildArguments(script, packagePath, stagedOutputPath))
        {
            startInfo.ArgumentList.Add(argument);
        }

        var result = await MediaProcessRunner.RunOwnedDiagnosticsAsync(startInfo,
            executionLimits: environment.ExecutionLimits, diagnosticName: DiagnosticName,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture,
                $"Blender exited with code {result.ExitCode}. {Tail(result.StandardError)}"));
        }

        return new BlenderRunResult(result.StandardError, result.StandardOutputText,
            result.MemoryUsage);
    }

    /// <summary>Returns the trailing characters of retained diagnostics.</summary>
    /// <param name="diagnostics">The runner's bounded stderr text.</param>
    /// <returns>At most the configured tail.</returns>
    public static string Tail(string diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        return diagnostics.Length <= DiagnosticTailCharacters ? diagnostics : diagnostics[^DiagnosticTailCharacters..];
    }
}
