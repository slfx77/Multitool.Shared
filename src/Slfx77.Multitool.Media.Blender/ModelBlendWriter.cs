// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models.Catalog;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processing.Tools;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The Blender model writer: locates Blender at preflight, plans purely, then packages, runs and commits.</summary>
/// <remarks>
///     <para>
///         Preflight never launches Blender and never saves a discovered path. A document plans without Blender
///         (<see cref="ModelWriterEnvironment.ExecutablePath" /> null) so information commands can report fidelity; a
///         write then fails before any staging file or temporary directory exists. The configured deadline covers
///         managed preparation, packaging and native work together. Caller cancellation retains the caller's token.
///     </para>
///     <para>
///         A write on the direct editable-action route samples its own staged .blend in a further Blender process
///         (<see cref="BlendSavedPoseAcceptance" />) before committing it, comparing every vertex with its source at
///         every key time and at 32 equal steps between adjacent key times. A clip with a vertex farther than 0.5 mm
///         times the option scale is published as degraded: its position row becomes Degraded with the worst vertex,
///         time and distance, and the result's reason states the miss. A failure to measure (a refused structure, a
///         failed sampling run, no correspondence, nothing compared or a non-finite position) commits nothing,
///         removes the staged file and leaves any previous output untouched. The older matrix-controller route keeps
///         its own certification and is not sampled.
///     </para>
/// </remarks>
public sealed class ModelBlendWriter : IModelWriter, IModelFidelityResolver, IModelWriterFormatMetadataProvider
{
    /// <summary>The message thrown by a write attempt without a located Blender.</summary>
    public const string NotLocatedMessage =
        "Blender was not located; run with --blender or save its path in the shared external-tools settings.";

    private const string PackagePhase = "package";
    private const string BlenderPhase = "blender";
    private const string BytesUnit = "bytes";
    private const string TemporaryDirectoryPrefix = "multitool-blender-";
    private const string PackageFileName = "package.zip";

    private readonly ExternalToolSettings _settings;
    private readonly ExternalToolVersionProbe _versionProbe;

    /// <summary>Creates the writer over the shared external-tool settings and a bounded metadata cache.</summary>
    /// <param name="settings">
    ///     The shared store; composition roots pass their instance and tests an isolated file. Null uses
    ///     the default per-user store.
    /// </param>
    /// <param name="versionProbe">An optional shared metadata cache; null creates one for this writer.</param>
    public ModelBlendWriter(ExternalToolSettings? settings = null, ExternalToolVersionProbe? versionProbe = null)
    {
        _settings = settings ?? new ExternalToolSettings();
        _versionProbe = versionProbe ?? new ExternalToolVersionProbe();
    }

    /// <summary>Test seam: replacement search options; the explicit path from the option bag is applied on top.</summary>
    internal ExternalToolSearchOptions? SearchOptions { get; init; }

    /// <summary>Test seam: replaces the measured executable table used to qualify a narrower inverse schedule.</summary>
    internal IReadOnlyList<BlendRuntimeQualification.Entry>? QualificationTable { get; init; }

    /// <summary>Test seam: replaces the Blender process with a stub taking the environment, package path and staged path.</summary>
    internal Func<BlendWriterEnvironment, string, string, CancellationToken, Task<BlenderRunResult>>? RunOverride
    {
        get;
        init;
    }

    /// <summary>
    ///     Test seam: diagnostic only, never set by product code. When the native geometry proof refuses, writes a
    ///     labelled UNVERIFIED package and runs the given importer wrapper.
    /// </summary>
    /// <remarks>
    ///     Unset, every write takes the product path unchanged. Set, a native plan whose proof passes still publishes the
    ///     product output; only a refused complete geometry analysis is published through
    ///     <see cref="BlendUnverifiedDiagnosticWriter" />, with every row and the result reason stating the refusal.
    /// </remarks>
    internal BlendUnverifiedDiagnostic? UnverifiedDiagnostic { get; init; }

    /// <inheritdoc />
    /// <summary>Returns blend, the invariant Blender output format and extension.</summary>
    public string Format => BlendWriterEnvironment.BlendFormat;

    /// <summary>The static admission conditions; dependency availability and model fidelity require their separate checks.</summary>
    public ModelWriterFormatMetadata FormatMetadata => ModelBlendFormatMetadata.Description;

    /// <summary>Resolves the registered Blender plan without staging a package or starting Blender.</summary>
    /// <param name="plan">The exact document, options and environment retained by Blender admission.</param>
    /// <param name="cancellationToken">Cancels validation before returning the complete feature report.</param>
    /// <returns>The resolved admission report; actual Blender import and rendered output remain separate validation.</returns>
    /// <exception cref="ArgumentException">The plan or its environment belongs to another output format.</exception>
    /// <exception cref="InvalidOperationException">The current Blender implementation cannot resolve a pending row.</exception>
    public ModelFidelityReport ResolveFidelity(ModelWritePlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return ResolvePlan(plan, plan.Environment, cancellationToken);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException">The option bag has an unknown key or an invalid value.</exception>
    /// <exception cref="InvalidDataException">
    ///     An explicit or saved selection is stale, unreadable, not executable, of unknown
    ///     version or too old.
    /// </exception>
    /// <summary>
    ///     Validates writer options and locates Blender through filesystem metadata without starting it or saving a
    ///     discovered path.
    /// </summary>
    /// <param name="options">The Blender option bag, including any explicit executable path.</param>
    /// <param name="cancellationToken">Checked before option processing and after synchronous executable discovery.</param>
    /// <returns>A retained Blender environment, with no executable when discovery found none; invalid selections fail instead.</returns>
    public ValueTask<ModelWriterEnvironment> PreflightAsync(IReadOnlyDictionary<string, string> options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        var parsed = BlendWriterOptions.Parse(options);
        var search = (SearchOptions ?? new ExternalToolSearchOptions()) with
        {
            ExplicitPath = parsed.ExplicitBlenderPath
        };
        var lookup = new ExternalToolLocator(_settings, _versionProbe).Locate(BlenderToolDescriptor.Create(), search);
        cancellationToken.ThrowIfCancellationRequested();
        ModelWriterEnvironment environment = lookup.Status switch
        {
            ExternalToolLookupStatus.Found => new BlendWriterEnvironment(parsed, lookup.Location),
            ExternalToolLookupStatus.NotFound => new BlendWriterEnvironment(parsed, null),
            _ => throw new InvalidDataException(lookup.Problem + "\n" + string.Join("\n", lookup.Probed))
        };
        return ValueTask.FromResult(environment);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException">The environment was not produced by this writer's preflight.</exception>
    /// <exception cref="InvalidDataException">The document is structurally invalid or needs more rows than the report accepts.</exception>
    /// <exception cref="NotSupportedException">A source material still requires reader preparation.</exception>
    /// <summary>
    ///     Validates source structure and creates the Blender admission recipe and fidelity report without starting tools
    ///     or staging files.
    /// </summary>
    /// <param name="document">The source document retained unchanged by the resulting plan.</param>
    /// <param name="environment">The Blender preflight environment; a missing executable still permits planning.</param>
    /// <param name="options">The common conversion options retained by the plan.</param>
    /// <param name="cancellationToken">Cancels structural validation and feature admission.</param>
    /// <returns>A document-bound Blender plan whose pending fidelity rows require later resolution.</returns>
    public ModelWritePlan Plan(ModelDocument document, ModelWriterEnvironment environment, ModelConvertOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);
        if (environment is not BlendWriterEnvironment blendEnvironment)
        {
            throw new ArgumentException("The environment was not produced by the Blender writer's preflight.",
                nameof(environment));
        }

        cancellationToken.ThrowIfCancellationRequested();
        SceneValidation.ValidateStructure(document, cancellationToken);
        return BlendAdmission.Plan(document, blendEnvironment, options, cancellationToken);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException">The request's plan was not produced by this writer.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Blender was not located, and nothing is staged; or a direct-route saved file could not be measured by its
    ///     dense sampling (a refused structure, nothing compared or a non-finite position), and nothing is committed.
    /// </exception>
    /// <exception cref="InvalidDataException">
    ///     Blender exited with a nonzero code or produced no usable .blend file, or a saved mesh object could not be
    ///     paired with its source.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     A material requires reader preparation or combines ordinary transmission with
    ///     an unsupported closure, or a node declares native parent arithmetic without a bounded conversion.
    /// </exception>
    /// <remarks>
    ///     Unresolved source-material requirements are rejected first. For prepared documents, an existing
    ///     no-overwrite destination skips before executable checks or output preparation. No progress observer is
    ///     invoked after publication, so its failure cannot change a committed output's outcome.
    /// </remarks>
    /// <summary>
    ///     Prepares the admitted Blender recipe, writes its package, runs the importer and commits the validated staged
    ///     output.
    /// </summary>
    /// <param name="request">The Blender plan, destination and optional progress observer; the caller retains source leases.</param>
    /// <param name="cancellationToken">
    ///     Cancels preparation, package writing and process work, and is checked before
    ///     publication.
    /// </param>
    /// <returns>The published or collision-skipped result with fidelity and available writer-memory observations.</returns>
    public async Task<ModelWriteResult> WriteAsync(ModelWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Plan is not BlendWritePlan plan)
        {
            throw new ArgumentException("The request's plan was not produced by the Blender writer.", nameof(request));
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(plan.BlendEnvironment.JobTimeout);
        try
        {
            return await WriteCoreAsync(request, plan, deadline.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException error) when (error.CancellationToken == deadline.Token &&
                                                       deadline.IsCancellationRequested)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw CarryFailureData(error, new OperationCanceledException(error.Message, error, cancellationToken));
            }

            throw CarryFailureData(error, new TimeoutException(
                $"Blender export exceeded its {plan.BlendEnvironment.JobTimeout} deadline.", error));
        }
    }

    /// <summary>Preserves access to pending process and file cleanup when reporting a deadline or caller cancellation.</summary>
    private static T CarryFailureData<T>(Exception source, T destination) where T : Exception
    {
        foreach (System.Collections.DictionaryEntry entry in source.Data)
        {
            destination.Data[entry.Key] = entry.Value;
        }

        return destination;
    }

    /// <summary>Runs every export phase under the same write deadline and checks cancellation before publication.</summary>
    private async Task<ModelWriteResult> WriteCoreAsync(ModelWriteRequest request, BlendWritePlan plan,
        CancellationToken cancellationToken)
    {
        var environment = plan.BlendEnvironment;
        SceneValidation.RequirePreparedMaterials(plan.Document, cancellationToken);
        if (!plan.Options.Overwrite && File.Exists(request.OutputPath))
        {
            return new ModelWriteResult(ModelItemOutcome.Skipped, request.OutputPath, 0,
                plan.Fidelity, "The planned output already exists.");
        }

        if (environment.ExecutablePath is not { } executable)
        {
            throw new InvalidOperationException(NotLocatedMessage);
        }

        BlendGrannyRuntimeAdmission.RequireCandidate(plan.Document, environment.ExecutableVersion,
            plan.NativeLayout ?? plan.Recipe.NativeHierarchyLayout, cancellationToken);
        BlendTransmission.RequireSupported(plan.Document, cancellationToken);
        BlendClearcoat.RequireSupported(plan.Document, cancellationToken);
        // A measured inverse schedule applies only while its exact executable stays pinned for both native processes.
        using var lease = await AcquireInverseLeaseAsync(plan, executable, cancellationToken).ConfigureAwait(false);
        BlendRecipe recipe;
        var direct = UnverifiedDiagnostic is null
            ? await BlendDirectRigPreparation.TryPrepareAsync(plan, lease, cancellationToken).ConfigureAwait(false)
            : null;
        if (direct is not null)
        {
            recipe = direct.Recipe(cancellationToken);
        }
        else if (UnverifiedDiagnostic is { } diagnostic && plan.NativeLayout is not null)
        {
            // Diagnostic seam only: the lease stays held because the diagnostic write returns inside its scope.
            var attempt = await BlendNativeWriterPreparation.PrepareForDiagnosticAsync(plan,
                lease?.Profile ?? BlendInverseProfile.Admitted, cancellationToken).ConfigureAwait(false);
            if (attempt.Refusal is not null)
            {
                return await BlendUnverifiedDiagnosticWriter.WriteAsync(plan, request, attempt, diagnostic, RunOverride,
                    cancellationToken).ConfigureAwait(false);
            }

            recipe = attempt.Recipe!;
        }
        else
        {
            recipe = await BlendNativeWriterPreparation.PrepareAsync(plan,
                lease?.Profile ?? BlendInverseProfile.Admitted,
                cancellationToken).ConfigureAwait(false);
        }

        ModelFidelityReport resolved;
        if (direct is not null)
        {
            resolved = direct.ResolveFidelity(cancellationToken);
        }
        else
        {
            resolved = plan.NativeLayout is null
                ? BlendAdmission.Resolve(plan, environment, cancellationToken)
                : BlendAdmission.Resolve(plan, recipe, cancellationToken);
        }
        if (plan.NativeLayout is null)
        {
            BlendWorldComposition.RequireSupported(plan.Document, plan.Options.Scale, cancellationToken);
        }

        // The direct route accepts its saved file by dense sampling; scheduling and the receipt bound are checked
        // here, before Blender builds the scene. The matrix route keeps its own certification and is not sampled.
        var savedPoseCheck = direct is null ? null : BlendSavedPoseAcceptance.Create(direct.Set, cancellationToken);

        var outputDirectory = Path.GetDirectoryName(request.OutputPath)
                              ?? throw new ArgumentException("The output path has no directory.", nameof(request));

        string? temporaryDirectory = null;
        string? stagedPath = null;
        try
        {
            temporaryDirectory = Directory.CreateTempSubdirectory(TemporaryDirectoryPrefix).FullName;
            var packagePath = Path.Combine(temporaryDirectory, PackageFileName);
            var packageRequest = BlenderPackageRequest.FromPreparedPlan(plan, recipe, resolved,
                useWorkerDocument: true, cancellationToken);
            var package = await BlenderPackageWriter.WriteAsync(packageRequest, packagePath,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            var packageLength = package.BytesWritten;
            request.Progress?.Report(new ModelWriteProgress(PackagePhase, BytesUnit, packageLength, packageLength));
            cancellationToken.ThrowIfCancellationRequested();

            Directory.CreateDirectory(outputDirectory);
            stagedPath = BlendOutputCommit.CreateStagedPath(request.OutputPath);
            var run = RunOverride is { } stub
                ? await stub(environment, packagePath, stagedPath, cancellationToken).ConfigureAwait(false)
                : await BlenderRun.RunAsync(environment, packagePath, stagedPath, cancellationToken)
                    .ConfigureAwait(false);
            resolved = BlendBindProjectionReceipt.Resolve(plan, run, resolved, cancellationToken);
            // The staged file is sampled before anything is published; a failure to measure propagates, the finally
            // below removes the staged file, and the previous output is never touched. A miss is published: each clip
            // beyond the limit has its planned position row replaced by a Degraded row with the same identity, so the
            // registry's feature census holds, and the reason states the worst miss.
            string? degradation = null;
            if (savedPoseCheck is not null)
            {
                var savedPose = await savedPoseCheck.MeasureAsync(environment, lease, stagedPath, temporaryDirectory,
                    cancellationToken).ConfigureAwait(false);
                resolved = savedPose.Degrade(resolved, cancellationToken);
                degradation = savedPose.Degradation;
            }

            ReportMemory(request.Progress, run);
            var memory = run.MemoryUsage is { } observed
                ? new ModelWriterMemoryUsage(observed.PeakPrivateMemoryBytes, observed.PeakWorkingSetBytes,
                    observed.MinimumAvailablePhysicalMemoryBytes, observed.PeakJobMemoryBytes)
                {
                    LastCapacity = observed.LastCapacity,
                    AdmissionCapacity = observed.AdmissionCapacity,
                    MinimumAvailableCommitBytes = observed.MinimumAvailableCommitBytes,
                    RequiredAvailableCapacityBytes = observed.RequiredAvailableCapacityBytes
                }
                : null;

            // Publication is the last observable action; observers cannot turn a committed file into a failure.
            if (recipe.NativeHierarchyResult is { } hierarchy)
            {
                ModelWriteResult? committed = null;
                hierarchy.ExecuteWithCurrentPreparation(recipe.GrannySrtPreparation, () =>
                    committed = BlendOutputCommit.Commit(stagedPath, request.OutputPath, plan.Options.Overwrite,
                        resolved, run.StandardError, memory, cancellationToken, degradation));
                return committed!;
            }

            return BlendOutputCommit.Commit(stagedPath, request.OutputPath, plan.Options.Overwrite, resolved,
                run.StandardError, memory, cancellationToken, degradation);
        }
        catch (Exception failure) when (failure.Data[StreamingMediaProcess.RetirementDataKey] is IAsyncDisposable)
        {
            // A live writer retains its exact package and output stage. The caller's existing failure owner
            // retries process retirement before these prerequisites; the original failure remains observable.
            var process = (IAsyncDisposable)failure.Data[StreamingMediaProcess.RetirementDataKey]!;
            failure.Data[StreamingMediaProcess.RetirementDataKey] = new MediaInputOwner(process,
                new BlendWriteRetirement(stagedPath, temporaryDirectory));
            stagedPath = null;
            temporaryDirectory = null;
            throw;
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

    /// <summary>Pins the located executable when a skinned native write could use its measured inverse schedule.</summary>
    /// <param name="plan">The write plan; only native layouts with skins evaluate Blender matrix inverses.</param>
    /// <param name="executable">The located executable both native processes will launch.</param>
    /// <param name="token">Cancels hashing.</param>
    /// <returns>The lease to hold until the write returns, or null for the admitted profile.</returns>
    internal Task<BlendExecutableLease?> AcquireInverseLeaseAsync(BlendWritePlan plan, string executable,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return plan.NativeLayout is not null && plan.Document.Skins.Count != 0
            ? BlendExecutableLease.AcquireAsync(executable, QualificationTable ?? BlendRuntimeQualification.Measured,
                token)
            : Task.FromResult<BlendExecutableLease?>(null);
    }

    /// <summary>Validates options for package inspection without consulting the host's Blender installation or settings.</summary>
    /// <param name="options">The borrowed writer option bag; all keys and values receive the normal syntactic validation.</param>
    /// <param name="cancellationToken">Cancels before or after option validation.</param>
    /// <returns>An environment for <see cref="Plan" /> and <see cref="WritePackageAsync" />, with no resolved executable.</returns>
    /// <remarks>
    ///     This method performs no filesystem discovery, settings access, version probing or process execution.
    ///     An explicit Blender path is validated as a path but is not resolved. The environment still declares that
    ///     writing a .blend file requires an executable; <see cref="WriteAsync" /> cannot use it to launch Blender.
    ///     Use <see cref="PreflightAsync" /> when actual .blend conversion is requested.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The option bag is null.</exception>
    /// <exception cref="ArgumentException">A key or value is invalid.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    public static ModelWriterEnvironment PreflightPackage(IReadOnlyDictionary<string, string> options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        var parsed = BlendWriterOptions.Parse(options);
        cancellationToken.ThrowIfCancellationRequested();
        return new BlendWriterEnvironment(parsed, null);
    }

    /// <summary>Returns the write-time report for a plan without staging or running anything, for fidelity commands.</summary>
    /// <param name="plan">A plan produced by this writer.</param>
    /// <param name="environment">The exact environment the plan was made with.</param>
    /// <param name="cancellationToken">Cancels before resolution.</param>
    /// <returns>The report whose rows keep their planned identities.</returns>
    /// <exception cref="ArgumentException">The plan or environment was not produced by this writer, or they disagree.</exception>
    /// <exception cref="NotSupportedException">A source material still requires reader preparation.</exception>
    public static ModelFidelityReport ResolvePlan(ModelWritePlan plan, ModelWriterEnvironment environment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(environment);
        if (plan is not BlendWritePlan blendPlan)
        {
            throw new ArgumentException("The plan was not produced by the Blender writer.", nameof(plan));
        }

        if (environment is not BlendWriterEnvironment blendEnvironment)
        {
            throw new ArgumentException("The environment was not produced by the Blender writer's preflight.",
                nameof(environment));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return BlendAdmission.Resolve(blendPlan, blendEnvironment, cancellationToken);
    }

    /// <summary>Measures exact bounded package transport using the package writer's native preparation, with no output.</summary>
    /// <param name="plan">A plan produced by this writer, including one using <see cref="PreflightPackage" />.</param>
    /// <param name="cancellationToken">Cancels preparation, semantic serialization and original-byte counting.</param>
    /// <returns>Exact byte/count admission under the unchanged source-carrier limits.</returns>
    /// <exception cref="ArgumentNullException">The plan is null.</exception>
    /// <exception cref="ArgumentException">The plan was not produced by this writer.</exception>
    /// <exception cref="NotSupportedException">Preparation or the bounded transport cannot preserve the admitted source.</exception>
    public static Task<BlenderPackageTransportMeasurement> MeasurePackageAsync(ModelWritePlan plan,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan is not BlendWritePlan blendPlan)
        {
            throw new ArgumentException("The plan was not produced by the Blender writer.", nameof(plan));
        }

        cancellationToken.ThrowIfCancellationRequested();
        SceneValidation.RequirePreparedMaterials(blendPlan.Document, cancellationToken);
        var recipe = BlendNativeWriterPreparation.PrepareWithoutNativeProcess(blendPlan, cancellationToken);
        var report = blendPlan.NativeLayout is null
            ? blendPlan.Fidelity
            : BlendAdmission.Resolve(blendPlan, recipe, cancellationToken);
        var packageRequest = BlenderPackageRequest.FromPreparedPlan(blendPlan, recipe, report, cancellationToken);
        return BlenderPackageWriter.MeasureAsync(packageRequest, cancellationToken);
    }

    /// <summary>Writes only the package for a plan, for inspection commands, without locating or running Blender.</summary>
    /// <param name="plan">A plan produced by this writer, including one using <see cref="PreflightPackage" />.</param>
    /// <param name="packagePath">The fully qualified destination zip path.</param>
    /// <param name="cancellationToken">Cancels packaging.</param>
    /// <returns>Completion of the package write.</returns>
    /// <exception cref="ArgumentException">The plan was not produced by this writer or the path is not fully qualified.</exception>
    /// <exception cref="NotSupportedException">
    ///     A source material still requires preparation, or a node declares native parent arithmetic without a bounded
    ///     conversion. No independently runnable package is written for that unsupported hierarchy.
    /// </exception>
    public static Task WritePackageAsync(ModelWritePlan plan, string packagePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentException.ThrowIfNullOrWhiteSpace(packagePath);
        if (plan is not BlendWritePlan blendPlan)
        {
            throw new ArgumentException("The plan was not produced by the Blender writer.", nameof(plan));
        }

        if (!Path.IsPathFullyQualified(packagePath))
        {
            throw new ArgumentException("The package path must be fully qualified.", nameof(packagePath));
        }

        cancellationToken.ThrowIfCancellationRequested();
        SceneValidation.RequirePreparedMaterials(blendPlan.Document, cancellationToken);
        var recipe = BlendNativeWriterPreparation.PrepareWithoutNativeProcess(blendPlan, cancellationToken);
        var report = blendPlan.NativeLayout is null
            ? blendPlan.Fidelity
            : BlendAdmission.Resolve(blendPlan, recipe, cancellationToken);
        var packageRequest = BlenderPackageRequest.FromPreparedPlan(blendPlan, recipe, report, cancellationToken);
        return BlenderPackageWriter.WriteAsync(packageRequest, Path.GetFullPath(packagePath),
            cancellationToken: cancellationToken);
    }

    /// <summary>Reports the runner's available peak through progress before publication.</summary>
    /// <param name="progress">The optional borrowed sink.</param>
    /// <param name="run">The completed run.</param>
    /// <remarks>The returned result separately retains all observed counters and explicit unknown values.</remarks>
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
