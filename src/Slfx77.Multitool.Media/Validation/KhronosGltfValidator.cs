using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Validation;

/// <summary>Locates and runs the pinned Khronos glTF Validator and parses its reports strictly.</summary>
/// <remarks>
///     The validator is an optional external tool: nothing here restores it, and no export path requires it. Restore it
///     per user with <see cref="RestoreCommand" />; the payload stays outside every work tree, package and distribution
///     because its embedded notices are incomplete (see tools/vendor/gltf-validator/README.md). Callers own their policy:
///     a report says what the validator found and <see cref="GltfValidationReport.Passes" /> applies the caller's rule.
/// </remarks>
public static class KhronosGltfValidator
{
    /// <summary>The environment variable that names a validator executable and overrides the per-user payload.</summary>
    public const string DefaultEnvironmentVariable = "MULTITOOL_GLTF_VALIDATOR";

    /// <summary>The manifest resource name of the embedded pin.</summary>
    internal const string PinResourceName = "Slfx77.Multitool.Media.Validation.gltf-validator.json";

    /// <summary>The largest report the validator may print; larger output is an error, never a truncated report.</summary>
    internal const int MaximumReportBytes = MediaProcessOptions.MaximumCapturedOutputBytes;

    private static readonly Lazy<GltfValidatorPin> EmbeddedPin = new(() => GltfValidatorPin.Parse(ReadEmbeddedPin()));

    private static readonly MediaProcessOptions ReportOptions =
        new(MaximumReportBytes, diagnosticName: "glTF Validator");

    /// <summary>The pinned release, parsed once from the manifest resource embedded in this assembly.</summary>
    /// <exception cref="InvalidDataException">The embedded pin is malformed.</exception>
    public static GltfValidatorPin Pin => EmbeddedPin.Value;

    /// <summary>The command, run from the Multitool.Shared root, that restores the pinned validator for this user.</summary>
    /// <remarks>In an application checkout, prefix the script path with the Shared submodule path.</remarks>
    public static string RestoreCommand { get; } = "python tools/vendor/gltf-validator/gltf_validator_tool.py restore";

    /// <summary>
    ///     Finds a validator: the explicit path or first nonblank environment override, the per-user payload,
    ///     legacy candidates, then PATH. An invalid override or payload ends the search instead of falling through.
    /// </summary>
    /// <param name="options">The search settings, or null for the defaults.</param>
    /// <param name="cancellationToken">Cancels version probes and hashing with the caller's token.</param>
    /// <returns>The lookup, including every probed location and, unless found, a user-facing problem.</returns>
    /// <exception cref="ArgumentException">An environment variable name or the cache root override is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The version probe timeout is not positive or is too large.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels.</exception>
    public static Task<GltfValidatorLookup> LocateAsync(GltfValidatorSearchOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        return GltfValidatorLocator.LocateAsync(options ?? new GltfValidatorSearchOptions(), Pin,
            GltfValidatorRuntime.CurrentRuntimeIdentifier, cancellationToken);
    }

    /// <summary>Validates one .glb or .gltf file by running <c>&lt;validator&gt; -o &lt;full path&gt;</c>.</summary>
    /// <param name="validator">A located validator.</param>
    /// <param name="assetPath">The asset to validate; a relative path is resolved against the current directory.</param>
    /// <param name="cancellationToken">The only deadline: cancellation ends the validator's process tree.</param>
    /// <returns>The strictly parsed report, including a nonzero exit code when errors were found.</returns>
    /// <exception cref="ArgumentException">The validator path is not fully qualified or the asset is not .glb or .gltf.</exception>
    /// <exception cref="FileNotFoundException">The asset does not exist.</exception>
    /// <exception cref="InvalidDataException">
    ///     The validator printed no report, an oversized report, or a malformed
    ///     or inconsistent one.
    /// </exception>
    /// <exception cref="System.ComponentModel.Win32Exception">The validator could not be started.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels.</exception>
    public static async Task<GltfValidationReport> ValidateFileAsync(GltfValidatorLocation validator, string assetPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RequireExecutable(validator);
        ArgumentException.ThrowIfNullOrWhiteSpace(assetPath);
        var fullPath = Path.GetFullPath(assetPath);
        var extension = Path.GetExtension(fullPath);
        if (!extension.Equals(".glb", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The glTF Validator accepts only .glb and .gltf files.", nameof(assetPath));
        }

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("The glTF asset to validate does not exist.", fullPath);
        }

        return await RunAsync(validator, fullPath, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Validates encoded GLB bytes by staging them as a private temporary .glb that is always removed.</summary>
    /// <param name="validator">A located validator.</param>
    /// <param name="glb">The encoded GLB; the caller keeps the memory stable until this completes.</param>
    /// <param name="cancellationToken">The only deadline: cancellation ends the validator's process tree.</param>
    /// <returns>The strictly parsed report, including a nonzero exit code when errors were found.</returns>
    /// <exception cref="ArgumentException">The validator path is not fully qualified.</exception>
    /// <exception cref="IOException">Staging fails, or removing the staged file fails after a completed validation.</exception>
    /// <exception cref="UnauthorizedAccessException">Removing the staged file is denied after a completed validation.</exception>
    /// <exception cref="InvalidDataException">
    ///     The validator printed no report, an oversized report, or a malformed
    ///     or inconsistent one.
    /// </exception>
    /// <exception cref="System.ComponentModel.Win32Exception">The validator could not be started.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels.</exception>
    /// <remarks>
    ///     MediaProcessInputFile is not used because it stages every input as input.bin, and the validator
    ///     refuses any file without a .glb or .gltf extension ("unknown file extension", exit 1, no report). The private
    ///     directory is created with user-only permissions on Unix. A cleanup failure after another failure is attached
    ///     to that failure's Data under KhronosGltfValidator.CleanupFailure instead of replacing it.
    /// </remarks>
    public static async Task<GltfValidationReport> ValidateBytesAsync(GltfValidatorLocation validator,
        ReadOnlyMemory<byte> glb, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RequireExecutable(validator);
        // On Unix the runtime uses mkdtemp, creating the directory with user-only permissions.
        var directory = Directory.CreateTempSubdirectory("multitool-gltf-validation-").FullName;
        var path = Path.Combine(directory, "asset.glb");
        Exception? failure = null;
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                Options = FileOptions.Asynchronous
            };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            var stream = new FileStream(path, options);
            await using (stream.ConfigureAwait(false))
            {
                await stream.WriteAsync(glb, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            return await RunAsync(validator, path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            failure = error;
            throw;
        }
        finally
        {
            RemoveStaged(path, directory, failure);
        }
    }

    /// <summary>Parses a validator report strictly and checks it against the exit code.</summary>
    /// <param name="utf8Json">The validator's complete stdout from a -o run.</param>
    /// <param name="exitCode">The validator's exit code.</param>
    /// <param name="standardError">The validator's stderr, retained on the report.</param>
    /// <returns>The parsed report.</returns>
    /// <exception cref="InvalidDataException">
    ///     The output is empty, not valid UTF-8 or malformed; a counter, the
    ///     messages array or the truncated flag is missing or mistyped; a counter disagrees with the messages; or the
    ///     exit code disagrees with the error count (exit 0 with errors, or nonzero with none).
    /// </exception>
    public static GltfValidationReport ParseReport(ReadOnlySpan<byte> utf8Json, int exitCode, string standardError)
    {
        return GltfValidationReportParser.Parse(utf8Json, exitCode, standardError);
    }

    /// <summary>Returns the embedded pin's exact bytes.</summary>
    /// <returns>The manifest resource content.</returns>
    /// <exception cref="InvalidOperationException">The resource is missing from this assembly.</exception>
    internal static byte[] ReadEmbeddedPin()
    {
        using var stream = typeof(KhronosGltfValidator).Assembly.GetManifestResourceStream(PinResourceName)
                           ?? throw new InvalidOperationException(
                               $"The embedded glTF Validator pin {PinResourceName} is missing.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>Runs the validator on an existing full path with a literal argument list and bounded output.</summary>
    /// <param name="validator">A validated location.</param>
    /// <param name="assetPath">The path passed verbatim as the argument after -o.</param>
    /// <param name="cancellationToken">The caller's cancellation; there is no other deadline.</param>
    /// <returns>The strictly parsed report.</returns>
    internal static async Task<GltfValidationReport> RunAsync(GltfValidatorLocation validator, string assetPath,
        CancellationToken cancellationToken)
    {
        RequireExecutable(validator);
        var start = new ProcessStartInfo(validator.ExecutablePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        start.ArgumentList.Add("-o");
        start.ArgumentList.Add(assetPath);
        var result = await MediaProcessRunner.RunAsync(start, ReportOptions, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return ParseReport(result.StandardOutput.Span, result.ExitCode, result.StandardError);
    }

    /// <summary>Requires a location whose executable path is fully qualified.</summary>
    /// <param name="validator">The caller's location.</param>
    /// <exception cref="ArgumentException">The executable path is blank or relative.</exception>
    private static void RequireExecutable(GltfValidatorLocation validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        if (string.IsNullOrWhiteSpace(validator.ExecutablePath) || !Path.IsPathFullyQualified(validator.ExecutablePath))
        {
            throw new ArgumentException("The validator executable path must be fully qualified.", nameof(validator));
        }
    }

    /// <summary>Attempts both cleanup steps, then reports the first cleanup error without replacing a failure.</summary>
    /// <param name="path">The staged file, which may not exist when staging failed early.</param>
    /// <param name="directory">The private staging directory, removed only when empty.</param>
    /// <param name="failure">The operation's failure, which a cleanup error must not replace.</param>
    /// <exception cref="IOException">Cleanup fails after a successful validation.</exception>
    /// <exception cref="UnauthorizedAccessException">Cleanup is denied after a successful validation.</exception>
    private static void RemoveStaged(string path, string directory, Exception? failure)
    {
        Exception? cleanup = null;
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            cleanup = error;
        }

        try
        {
            Directory.Delete(directory, false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            cleanup ??= error;
        }

        if (cleanup is null)
        {
            return;
        }

        if (failure is not null)
        {
            failure.Data["KhronosGltfValidator.CleanupFailure"] = cleanup;
            return;
        }

        ExceptionDispatchInfo.Capture(cleanup).Throw();
    }
}
