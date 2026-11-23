// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Globalization;
using System.Text;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Test seam, diagnostic only: publishes a write whose native geometry proof refused as a labelled UNVERIFIED
///     .blend file.
/// </summary>
/// <remarks>
///     Reached only through <see cref="ModelBlendWriter.UnverifiedDiagnostic" />, which product code never sets. Every
///     pending native row becomes a Degraded <see cref="ReasonCode" /> row that quotes the refusal word for word and
///     establishes no bound: the position and normal rows keep their fixed limits with no observed error, and every other
///     relabelled row carries no bound. Every other row keeps its outcome, reason and bounds and gains a suffix quoting
///     the
///     same refusal. No row is made Approximated, no observed error is invented, and no tolerance or resource limit
///     changes. The package carries <see cref="BlenderPackageRequest.UnverifiedRefusal" />, and Blender runs the seam's
///     importer wrapper (or the writer's test stub) with the unchanged importer arguments; the shipped import script is
///     not modified.
/// </remarks>
internal static class BlendUnverifiedDiagnosticWriter
{
    /// <summary>The reason code of every relabelled native row; the importer wrapper accepts no other native evidence.</summary>
    internal const string ReasonCode = "native-diagnostic-unverified";

    /// <summary>The label every relabelled description and the result reason start with, and every suffix carries.</summary>
    internal const string Label = "UNVERIFIED DIAGNOSTIC OUTPUT";

    private const string PositionFeature = "geometry/native-position";
    private const string NormalFeature = "geometry/native-normal";
    private const string TemporaryDirectoryPrefix = "multitool-blender-";
    private const string PackageFileName = "package.zip";
    private const string PackagePhase = "package";
    private const string BlenderPhase = "blender";
    private const string BytesUnit = "bytes";
    private const string DiagnosticName = "Blender unverified diagnostic";

    // Mirrors the shared ModelFidelityRow description limit, so a label that cannot fit refuses before anything is staged.
    private const int MaximumDescriptionLength = 8192;

    /// <summary>Packages the refused write with relabelled rows, runs the importer wrapper and commits the labelled .blend.</summary>
    /// <param name="plan">The unchanged native plan whose complete geometry proof refused.</param>
    /// <param name="request">The write request for exactly that plan.</param>
    /// <param name="attempt">The diagnostic preparation carrying the refusal, the plan's layout and any measured bindings.</param>
    /// <param name="diagnostic">The seam data naming the importer wrapper.</param>
    /// <param name="runOverride">The writer's test stub replacing the Blender process, or null to launch the wrapper.</param>
    /// <param name="token">Cancels packaging, the Blender process and the final commit; a canceled write publishes nothing.</param>
    /// <returns>
    ///     The committed result, whose reason starts with <see cref="Label" /> and quotes the refusal; a destination that
    ///     appeared during the run is a skip with the same labelled reason.
    /// </returns>
    /// <exception cref="ArgumentException">
    ///     The request belongs to another plan, or the preparation does not carry a refusal for the plan's exact layout.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     A pending row is not a native preparation row, a label cannot fit the shared row text limit, or Blender was not
    ///     located.
    /// </exception>
    /// <exception cref="InvalidDataException">Blender exited with a nonzero code or produced no usable .blend file.</exception>
    internal static async Task<ModelWriteResult> WriteAsync(BlendWritePlan plan, ModelWriteRequest request,
        BlendNativeWriterPreparation.DiagnosticPreparation attempt, BlendUnverifiedDiagnostic diagnostic,
        Func<BlendWriterEnvironment, string, string, CancellationToken, Task<BlenderRunResult>>? runOverride,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(diagnostic);
        if (!ReferenceEquals(request.Plan, plan))
        {
            throw new ArgumentException("The diagnostic request belongs to another plan.", nameof(request));
        }

        if (attempt.Refusal is not { } failure || plan.NativeLayout is not { } layout ||
            !ReferenceEquals(attempt.Layout, layout))
        {
            throw new ArgumentException(
                "The diagnostic preparation must carry a refusal for the plan's exact native layout.",
                nameof(attempt));
        }

        token.ThrowIfCancellationRequested();
        var refusal = failure.Message;
        if (string.IsNullOrWhiteSpace(refusal))
        {
            throw new ArgumentException("An unverified diagnostic requires the refusal's text.", nameof(attempt));
        }

        // Everything that can refuse runs before any file exists.
        var report = Relabel(plan, refusal, token);
        BlendBindProjectionReceipt.RequireResolvedIdentities(plan.Fidelity, report, token);
        var recipe = plan.Recipe;
        var packageRequest = new BlenderPackageRequest(plan.Document, plan.Options, report, recipe.ImagePacking,
            recipe.BindProjections, recipe.Materials.Select(static material => material?.Display),
            recipe.GrannySrtPreparation, layout, attempt.Bindings)
        {
            UnverifiedRefusal = refusal
        };
        var outputDirectory = Path.GetDirectoryName(request.OutputPath)
                              ?? throw new ArgumentException("The output path has no directory.", nameof(request));

        string? temporaryDirectory = null;
        string? stagedPath = null;
        try
        {
            temporaryDirectory = Directory.CreateTempSubdirectory(TemporaryDirectoryPrefix).FullName;
            var packagePath = Path.Combine(temporaryDirectory, PackageFileName);
            var package = await BlenderPackageWriter.WriteAsync(packageRequest, packagePath,
                cancellationToken: token).ConfigureAwait(false);
            request.Progress?.Report(new ModelWriteProgress(PackagePhase, BytesUnit, package.BytesWritten,
                package.BytesWritten));
            token.ThrowIfCancellationRequested();

            Directory.CreateDirectory(outputDirectory);
            stagedPath = BlendOutputCommit.CreateStagedPath(request.OutputPath);
            var environment = plan.BlendEnvironment;
            var run = runOverride is { } stub
                ? await stub(environment, packagePath, stagedPath, token).ConfigureAwait(false)
                : await RunWrapperAsync(environment, diagnostic.ImporterWrapperPath, packagePath, stagedPath, token)
                    .ConfigureAwait(false);
            ReportMemory(request.Progress, run);
            var memory = run.MemoryUsage is { } observed
                ? new ModelWriterMemoryUsage(observed.PeakPrivateMemoryBytes, observed.PeakWorkingSetBytes,
                    observed.MinimumAvailablePhysicalMemoryBytes, observed.PeakJobMemoryBytes)
                : null;
            var committed = BlendOutputCommit.Commit(stagedPath, request.OutputPath, plan.Options.Overwrite, report,
                run.StandardError, memory, token);
            return Labelled(committed, refusal);
        }
        finally
        {
            if (stagedPath is not null)
            {
                BlendOutputCommit.DeleteStaged(stagedPath);
            }

            if (temporaryDirectory is not null)
            {
                DeleteTemporaryDirectory(temporaryDirectory);
            }
        }
    }

    /// <summary>
    ///     Relabels the plan's report: pending native rows become unverified Degraded rows, and every other row keeps its
    ///     classification and gains the labelled suffix.
    /// </summary>
    /// <param name="plan">The unchanged native plan.</param>
    /// <param name="refusal">The refusal text, quoted word for word in every row.</param>
    /// <param name="token">Cancels row traversal and report construction.</param>
    /// <returns>
    ///     A report with the plan's identities in plan order and no pending row. Relabelled rows are Degraded, carry no
    ///     observed error, and so are never within a limit.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///     A pending row is not a native preparation row, or a labelled description exceeds the shared row text limit.
    /// </exception>
    internal static ModelFidelityReport Relabel(BlendWritePlan plan, string refusal, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentException.ThrowIfNullOrWhiteSpace(refusal);
        var unverified = UnverifiedDescription(refusal);
        var suffix = Suffix(refusal);
        if (unverified.Length > MaximumDescriptionLength)
        {
            throw new InvalidOperationException(
                "The refusal is too long to label an unverified row within the shared description limit; nothing is published.");
        }

        var rows = new ModelFidelityRow[plan.Fidelity.Rows.Count];
        for (var index = 0; index < rows.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = plan.Fidelity.Rows[index];
            if (row.IsPending)
            {
                if (row.ReasonCode != BlendNativeFidelity.PendingReason)
                {
                    throw new InvalidOperationException(
                        "The unverified diagnostic cannot relabel an unrelated pending fidelity row.");
                }

                rows[index] = new ModelFidelityRow(row.Target, row.FeatureId, ModelFidelityOutcome.Degraded, ReasonCode,
                    unverified, UnestablishedBounds(row.FeatureId, plan.Options.Scale));
                continue;
            }

            if (row.Description.Length > MaximumDescriptionLength - suffix.Length)
            {
                throw new InvalidOperationException(
                    "A fidelity row cannot carry the unverified label within the shared description limit; nothing is published.");
            }

            rows[index] = new ModelFidelityRow(row.Target, row.FeatureId, row.Outcome, row.ReasonCode,
                row.Description + suffix, row.Bounds);
        }

        return new ModelFidelityReport(rows, token);
    }

    /// <summary>The description of every relabelled row: the label, the refusal word for word, and no bound.</summary>
    /// <param name="refusal">The exact refusal text.</param>
    /// <returns>The complete row description.</returns>
    internal static string UnverifiedDescription(string refusal)
    {
        return Label + " (internal test seam; not a product conversion). The native Blender proof refused: " + refusal +
               " No bound was established for this feature.";
    }

    /// <summary>The suffix every other row's unchanged description gains: the label and the refusal word for word.</summary>
    /// <param name="refusal">The exact refusal text.</param>
    /// <returns>The suffix, starting with a space.</returns>
    internal static string Suffix(string refusal)
    {
        return " [" + Label + ": native Blender proof refused: " + refusal + "]";
    }

    /// <summary>The result reason: the label, the refusal word for word, and the absence of any bound.</summary>
    /// <param name="refusal">The exact refusal text.</param>
    /// <returns>The reason carried by the diagnostic write result.</returns>
    internal static string ResultReason(string refusal)
    {
        return Label + ": native Blender proof refused: " + refusal +
               " No geometry or hierarchy bound was established.";
    }

    /// <summary>The fixed limit a relabelled position or normal row keeps, without an observed error; other rows have none.</summary>
    /// <param name="feature">The relabelled row's feature identity.</param>
    /// <param name="scale">The unchanged output scale defining the position limit.</param>
    /// <returns>The unchanged limit with no observation, or null.</returns>
    private static ModelFidelityBounds? UnestablishedBounds(string feature, double scale)
    {
        return feature switch
        {
            PositionFeature => BlendFidelityBounds.Position(scale),
            NormalFeature => BlendFidelityBounds.Angle(),
            _ => null
        };
    }

    /// <summary>Returns the committed or skipped result with the labelled reason; nothing here can fail after publication.</summary>
    /// <param name="committed">The commit's result with the relabelled report.</param>
    /// <param name="refusal">The exact refusal text.</param>
    /// <returns>The same outcome, path, size, report and memory with the labelled reason.</returns>
    private static ModelWriteResult Labelled(ModelWriteResult committed, string refusal)
    {
        var reason = ResultReason(refusal);
        return committed.Outcome == ModelItemOutcome.Converted
            ? new ModelWriteResult(ModelItemOutcome.Converted, committed.OutputPath, committed.BytesWritten,
                committed.Fidelity, reason, committed.WriterMemory)
            : new ModelWriteResult(committed.Outcome, committed.OutputPath, committed.BytesWritten, committed.Fidelity,
                reason + " The output was skipped: " + committed.Reason, committed.WriterMemory);
    }

    /// <summary>Runs Blender over the importer wrapper with the shipped importer's exact arguments and process limits.</summary>
    /// <param name="environment">The preflight result with a located executable and its limits.</param>
    /// <param name="wrapperPath">The seam's importer wrapper.</param>
    /// <param name="packagePath">The package zip.</param>
    /// <param name="stagedOutputPath">The staged .blend path the importer writes.</param>
    /// <param name="token">The caller's cancellation, retained by the runner on failure.</param>
    /// <returns>The retained stderr, stdout and memory observations.</returns>
    /// <remarks>A local copy of <see cref="BlenderRun.RunAsync" /> with only the script path replaced.</remarks>
    /// <exception cref="InvalidOperationException">Blender was not located.</exception>
    /// <exception cref="FileNotFoundException">The importer wrapper is missing.</exception>
    /// <exception cref="InvalidDataException">Blender exited with a nonzero code.</exception>
    private static async Task<BlenderRunResult> RunWrapperAsync(BlendWriterEnvironment environment, string wrapperPath,
        string packagePath, string stagedOutputPath, CancellationToken token)
    {
        if (environment.ExecutablePath is not { } executable)
        {
            throw new InvalidOperationException(ModelBlendWriter.NotLocatedMessage);
        }

        token.ThrowIfCancellationRequested();
        if (!File.Exists(wrapperPath))
        {
            throw new FileNotFoundException("The unverified diagnostic importer wrapper is missing.", wrapperPath);
        }

        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        foreach (var argument in BlenderRun.BuildArguments(wrapperPath, packagePath, stagedOutputPath))
        {
            startInfo.ArgumentList.Add(argument);
        }

        var options = new MediaProcessOptions(BlenderRun.MaximumStandardOutputBytes, diagnosticName: DiagnosticName)
        {
            ExecutionLimits = environment.ExecutionLimits
        };
        var result = await MediaProcessRunner.RunAsync(startInfo, options, token).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture,
                $"Blender exited with code {result.ExitCode} running the unverified diagnostic importer wrapper. {BlenderRun.Tail(result.StandardError)}"));
        }

        return new BlenderRunResult(result.StandardError, Encoding.UTF8.GetString(result.StandardOutput.Span),
            result.MemoryUsage);
    }

    /// <summary>Reports the runner's available peak through progress before publication, as the product writer does.</summary>
    /// <param name="progress">The optional borrowed sink.</param>
    /// <param name="run">The completed run.</param>
    private static void ReportMemory(IProgress<ModelWriteProgress>? progress, BlenderRunResult run)
    {
        if (progress is null || run.MemoryUsage is not { } memory)
        {
            return;
        }

        var peak = memory.PeakJobMemoryBytes ?? memory.PeakPrivateMemoryBytes ?? memory.PeakWorkingSetBytes;
        if (peak is { } bytes && bytes >= 0)
        {
            progress.Report(new ModelWriteProgress(BlenderPhase, BytesUnit, bytes));
        }
    }

    /// <summary>Removes the package's temporary directory without masking the operation's own failure.</summary>
    /// <param name="directory">The owned temporary directory.</param>
    private static void DeleteTemporaryDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Cleanup never replaces the write's result.
        }
    }
}
