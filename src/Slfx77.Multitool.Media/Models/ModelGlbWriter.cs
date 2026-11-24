// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Catalog;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Plans and publishes GLB directly from the shared source document through portable preparation.</summary>
/// <remarks>
///     Register this instance with ModelWriterRegistry for the shared GUI/CLI operation.
///     Unsupported features remain explicit in Plan and prevent conversion rather than becoming placeholder output.
///     This writer does not change application commands or register itself as a renderer capability.
/// </remarks>
public sealed class ModelGlbWriter : IModelWriter, IModelFidelityResolver, IModelWriterFormatMetadataProvider
{
    private readonly long _maximumImageWorkingBytes;

    /// <summary>Creates a managed writer without opening sources, launching tools or acquiring input ownership.</summary>
    /// <param name="maximumImageWorkingBytes">Aggregate retained/prepared image budget, 512 MiB by default.</param>
    /// <exception cref="ArgumentOutOfRangeException">The image budget is not positive.</exception>
    public ModelGlbWriter(long maximumImageWorkingBytes = 512L * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumImageWorkingBytes);
        _maximumImageWorkingBytes = maximumImageWorkingBytes;
    }

    /// <summary>The invariant registry and output-extension identity.</summary>
    public string Format => "glb";

    /// <summary>The static admission conditions; individual model fidelity still requires an actual plan.</summary>
    public ModelWriterFormatMetadata FormatMetadata => ModelGlbFormatMetadata.Description;

    /// <summary>Resolves this registered writer's exact plan through the same bounded preparation used for GLB output.</summary>
    /// <param name="plan">The source-bound plan issued under this writer instance's preflight environment.</param>
    /// <param name="cancellationToken">Cancels preparation before a complete report is returned.</param>
    /// <returns>The resolved feature report without retaining prepared pixels or creating an output file.</returns>
    /// <exception cref="ArgumentException">The plan belongs to another writer instance or format.</exception>
    /// <remarks>
    ///     The caller retains the source document and leases until resolution finishes. Resolution is
    ///     admission evidence; it does not validate an encoded file or a rendered image.
    /// </remarks>
    public ModelFidelityReport ResolveFidelity(ModelWritePlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Environment is not ModelGlbEnvironment environment || !ReferenceEquals(environment.Owner, this))
        {
            throw new ArgumentException("The plan does not belong to this GLB writer.", nameof(plan));
        }

        return ResolvePlan(plan, environment, cancellationToken);
    }

    /// <summary>Validates the empty writer option bag without decoding pixels or invoking an external tool.</summary>
    /// <param name="options">Writer-specific options; unknown settings are rejected.</param>
    /// <param name="cancellationToken">Cancels before returning an environment.</param>
    /// <returns>The exact immutable environment required by this writer's plans.</returns>
    /// <exception cref="ArgumentException">An unsupported writer option is supplied.</exception>
    public ValueTask<ModelWriterEnvironment> PreflightAsync(IReadOnlyDictionary<string, string> options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        if (options.Count != 0)
        {
            throw new ArgumentException("The GLB writer does not accept writer-specific options.", nameof(options));
        }

        return ValueTask.FromResult<ModelWriterEnvironment>(new ModelGlbEnvironment(this, _maximumImageWorkingBytes));
    }

    /// <summary>Classifies source features and selects drawn resources without pixel decoding or output allocation.</summary>
    /// <param name="document">The retained immutable source document.</param>
    /// <param name="environment">The exact environment issued by this instance.</param>
    /// <param name="options">Common format, scale, layer and overwrite settings.</param>
    /// <param name="cancellationToken">Cancels structural and feature traversal.</param>
    /// <returns>A complete source-bound plan, retaining pixel-dependent rows as pending.</returns>
    /// <exception cref="ArgumentException">The environment or options belong to another writer.</exception>
    /// <exception cref="InvalidDataException">The source document is structurally invalid.</exception>
    /// <exception cref="NotSupportedException">A source material still requires reader preparation.</exception>
    public ModelWritePlan Plan(ModelDocument document, ModelWriterEnvironment environment, ModelConvertOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);
        if (environment is not ModelGlbEnvironment glb || !ReferenceEquals(glb.Owner, this) ||
            options.Format != Format || options.WriterOptions.Count != 0)
        {
            throw new ArgumentException("The GLB plan requires this writer's preflight environment and options.",
                nameof(environment));
        }

        return ModelGltfAdmission.Plan(document, glb, options, cancellationToken);
    }

    /// <summary>Prepares admitted content once and atomically publishes to the exact planned destination.</summary>
    /// <param name="request">The retained plan, absolute destination and optional progress observer.</param>
    /// <param name="cancellationToken">Cancels preparation and staging before the atomic rename.</param>
    /// <returns>A committed result with resolved rows, or an explicit skip without decoding.</returns>
    /// <exception cref="ArgumentException">The request contains another writer's plan.</exception>
    /// <exception cref="NotSupportedException">Required source behavior has not been implemented.</exception>
    /// <exception cref="InvalidDataException">
    ///     Preparation fails fidelity, source or memory admission; or the staged file of a skinned or native Granny 2
    ///     animated model cannot be read back or its draws do not correspond to the source, and nothing is published.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     The staged file was read back but compared no vertex, or a sampled position is not finite in the source or
    ///     in the saved file; nothing is published.
    /// </exception>
    /// <remarks>
    ///     The caller retains its document and source leases until completion. Synchronous SharpGLTF work
    ///     cannot be canceled between its internal stream callbacks. A progress observer is not called after commit,
    ///     so its exception cannot turn an already published output into a reported failure. When the saved file is
    ///     sampled, the result's saved-pose row holds the measured worst case, while the file's own fidelity carrier
    ///     holds the planned row. A file with a vertex farther than 0.5 mm times the export scale from its source is
    ///     published as Converted with that row Degraded, and the result's reason states the worst vertex, clip, time
    ///     and distance.
    /// </remarks>
    public Task<ModelWriteResult> WriteAsync(ModelWriteRequest request, CancellationToken cancellationToken = default)
    {
        return WriteCoreAsync(request, null, cancellationToken);
    }

    /// <summary>Publishes a source-bound simultaneous playback policy with its independently checked clips.</summary>
    /// <param name="request">This writer's retained plan and exact destination.</param>
    /// <param name="timeline">Selections over the plan's exact original document, retained until writing completes.</param>
    /// <param name="cancellationToken">Cancels qualification, preparation and atomic publication.</param>
    /// <returns>The completed output and fidelity report, or the unchanged existing-output skip.</returns>
    /// <exception cref="ArgumentException">The timeline belongs to another document or writer.</exception>
    /// <exception cref="NotSupportedException">Combined playback cannot reduce to qualified independent clip poses.</exception>
    /// <remarks>
    ///     Compatible consumers read the explicit policy; ordinary glTF viewers still receive individual clips.
    ///     This overload does not add a timeline option to writers that cannot implement it.
    /// </remarks>
    public Task<ModelWriteResult> WriteAsync(ModelWriteRequest request, SceneAnimationTimeline timeline,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        return WriteCoreAsync(request, timeline, cancellationToken);
    }

    /// <summary>Prepares one graph and qualifies optional combined playback before any output is staged.</summary>
    /// <param name="request">The retained source-bound output request.</param>
    /// <param name="timeline">Optional explicit playback selection over the identical source.</param>
    /// <param name="cancellationToken">Cancels preparation and publication.</param>
    /// <returns>The existing per-file result with completed fidelity rows.</returns>
    private Task<ModelWriteResult> WriteCoreAsync(ModelWriteRequest request, SceneAnimationTimeline? timeline,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Plan is not ModelGlbPlan plan || plan.Environment is not ModelGlbEnvironment environment ||
            !ReferenceEquals(environment.Owner, this))
        {
            throw new ArgumentException("The request does not contain this GLB writer's plan.", nameof(request));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (timeline is not null && !ReferenceEquals(timeline.Document, plan.Document))
        {
            throw new ArgumentException("The timeline must belong to the plan's exact source document.",
                nameof(timeline));
        }

        SceneValidation.RequirePreparedMaterials(plan.Document, cancellationToken);
        if (plan.Granny2StaticDestination is null)
        {
            ModelGltfGranny2Admission.RequireSupported(plan.Document, cancellationToken);
        }

        if (!plan.Options.Overwrite && File.Exists(request.OutputPath))
        {
            return Task.FromResult(new ModelWriteResult(ModelItemOutcome.Skipped, request.OutputPath, 0,
                plan.Fidelity, "The planned output already exists."));
        }

        if (!plan.Draw.HasDrawableGeometry && plan.Document.Cameras.Count == 0)
        {
            return Task.FromResult(new ModelWriteResult(ModelItemOutcome.Skipped, request.OutputPath, 0,
                plan.Fidelity, "No drawable geometry is selected."));
        }

        if (!plan.IsSupported)
        {
            throw new NotSupportedException(string.Join(" ", plan.Limitations));
        }

        request.Progress?.Report(new ModelWriteProgress("lower", "models", 0, 1));
        var prepared = ModelGltfLowering.Apply(plan, environment.MaximumImageWorkingBytes, cancellationToken);
        if (timeline is not null)
        {
            ModelGltfTimelineAdmission.Validate(plan.Document, prepared.Document, timeline,
                prepared.AnimationMap, cancellationToken);
        }

        var inactiveEmission = ModelGltfInactiveEmission.Find(plan, prepared, cancellationToken);
        var fidelity = ModelGltfInactiveEmission.ResolveFidelity(prepared.Fidelity, inactiveEmission,
            cancellationToken);
        if (timeline is not null)
        {
            fidelity = ModelGltfTimelineMetadata.AddFidelity(fidelity, cancellationToken);
        }

        // Null exactly when admission sampled no clip, so a static model costs nothing: then the plan holds no
        // saved-pose row, or an unmeasured row that names the written clips and why, which the result keeps as is.
        var acceptance = ModelGlbSavedPoseAcceptance.Create(plan, prepared.AnimationMap, cancellationToken);
        var pointers = prepared.PropertyChannels.Count != 0 || prepared.VisibilityChannels.Count != 0;
        var instances = ModelGltfLayerInstances.Create(plan.Layers, prepared, cancellationToken);
        var graph = SceneGltfBuilder.BuildForModelWriter(instances?.Document ?? prepared.Document,
            GltfExportIntent.Interchange, cancellationToken,
            !pointers && instances is null);
        if (pointers)
        {
            ModelGltfPropertyAnimationBuilder.Apply(graph.Model, plan.Document, prepared,
                cancellationToken, instances);
        }
        else if (instances is not null)
        {
            using var inputs = new SceneGltfAnimationInputs(graph.Model, cancellationToken);
            SceneGltfAnimationBuilder.AddAnimations(graph.Model, prepared.Document, cancellationToken, instances);
        }

        ModelGltfInactiveEmission.Apply(graph.Model, inactiveEmission, cancellationToken);
        prepared.AnimationMap.RequireCounts(plan.Document.Animations.Count, prepared.Document.Animations.Count,
            graph.Model.LogicalAnimations.Count);
        ModelGltfCarriers.Apply(graph.Model, plan.Document, fidelity.Rows, plan.Layers, plan.AffineNodes,
            prepared.AnimationMap, cancellationToken);
        ModelGltfGrannySrtMetadata.Apply(graph.Model, plan.Document, prepared.GrannySrt ?? plan.GrannySrt, plan.Layers,
            cancellationToken,
            prepared.AnimationMap);
        if (plan.Granny2StaticDestination is not null)
        {
            ModelGltfGranny2StaticMetadata.Apply(graph.Model, plan.Document, plan.Draw, plan.AffineNodes,
                cancellationToken, prepared.AnimationMap);
        }

        if (plan.HierarchyProof is not null)
        {
            ModelGltfHierarchyMetadata.Apply(graph.Model, plan.Document, plan.GrannySrt, cancellationToken);
        }

        if (timeline is not null)
        {
            ModelGltfTimelineMetadata.Apply(graph.Model, timeline, prepared.AnimationMap, cancellationToken);
        }

        instances?.ApplyMetadata(graph.Model, cancellationToken);
        request.Progress?.Report(new ModelWriteProgress("stage", "models", 0, 1));
        // The saved file is read back and densely sampled after it is staged and before the atomic move, so a refusal
        // to measure deletes the stage and leaves any existing output untouched. A miss is published: the measured
        // row, Degraded beyond the limit, replaces the planned saved-pose row with the same identity, so the feature
        // census that ModelWriterRegistry.WriteAsync enforces holds. The report and reason are composed inside the
        // check, before the move, so nothing after the commit can fail.
        var planned = fidelity;
        var reported = fidelity;
        string? degradation = null;
        Action<string, CancellationToken>? accept = null;
        if (acceptance is { } check)
        {
            accept = (staged, token) =>
            {
                var measured = check.Report(staged, planned, token);
                reported = measured.Fidelity;
                degradation = measured.Degradation;
            };
        }

        var published = GltfExporter.SaveToPathWithLength(graph, request.OutputPath, plan.Options.Overwrite, accept,
            cancellationToken);
        var result = new ModelWriteResult(ModelItemOutcome.Converted, request.OutputPath,
            published.BytesWritten, reported, degradation);
        return Task.FromResult(result);
    }

    /// <summary>Resolves preparation-dependent fidelity without encoding a graph, staging files or publishing output.</summary>
    /// <param name="plan">The exact source-bound plan produced by this writer implementation.</param>
    /// <param name="environment">The same preflight environment retained by the plan, including its image budget.</param>
    /// <param name="cancellationToken">Cancels geometry, image preparation and fidelity resolution.</param>
    /// <returns>The fully resolved report with the plan's original feature identities.</returns>
    /// <exception cref="ArgumentNullException">The plan or environment is null.</exception>
    /// <exception cref="ArgumentException">The plan is not a GLB plan or its exact environment differs.</exception>
    /// <exception cref="NotSupportedException">Required source behavior has not been implemented.</exception>
    /// <exception cref="InvalidDataException">Preparation fails source, fidelity or memory admission.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before resolution completes.</exception>
    /// <remarks>
    ///     This uses the same lowering implementation as WriteAsync, including pixel decoding when required.
    ///     The caller retains the original document and source leases through completion. The derived document is not
    ///     retained by the returned report. Resolution does not establish encoded-file or rendered-output validation.
    ///     A planned saved-pose row is returned as planned, since only a write measures the saved file.
    /// </remarks>
    public static ModelFidelityReport ResolvePlan(ModelWritePlan plan, ModelWriterEnvironment environment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(environment);
        if (plan is not ModelGlbPlan glbPlan)
        {
            throw new ArgumentException("The plan was not produced by the GLB writer.", nameof(plan));
        }

        if (environment is not ModelGlbEnvironment glbEnvironment || !ReferenceEquals(plan.Environment, environment))
        {
            throw new ArgumentException("The environment is not the exact GLB preflight used by this plan.",
                nameof(environment));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var prepared = ModelGltfLowering.Apply(glbPlan, glbEnvironment.MaximumImageWorkingBytes, cancellationToken);
        _ = ModelGltfLayerInstances.Create(glbPlan.Layers, prepared, cancellationToken);
        var inactiveEmission = ModelGltfInactiveEmission.Find(glbPlan, prepared, cancellationToken);
        return ModelGltfInactiveEmission.ResolveFidelity(prepared.Fidelity, inactiveEmission, cancellationToken);
    }
}
