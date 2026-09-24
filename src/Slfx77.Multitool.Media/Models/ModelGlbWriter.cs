// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Plans and publishes GLB directly from the shared source document through portable preparation.</summary>
/// <remarks>Register this instance with ModelWriterRegistry for the shared GUI/CLI operation.
/// Unsupported features remain explicit in Plan and prevent conversion rather than becoming placeholder output.
/// This writer does not change application commands or register itself as a renderer capability.</remarks>
public sealed class ModelGlbWriter : IModelWriter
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
        if (options.Count != 0) throw new ArgumentException("The GLB writer does not accept writer-specific options.", nameof(options));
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
    public ModelWritePlan Plan(ModelDocument document, ModelWriterEnvironment environment, ModelConvertOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);
        if (environment is not ModelGlbEnvironment glb || !ReferenceEquals(glb.Owner, this) ||
            options.Format != Format || options.WriterOptions.Count != 0)
            throw new ArgumentException("The GLB plan requires this writer's preflight environment and options.", nameof(environment));
        return ModelGltfAdmission.Plan(document, glb, options, cancellationToken);
    }

    /// <summary>Prepares admitted content once and atomically publishes to the exact planned destination.</summary>
    /// <param name="request">The retained plan, absolute destination and optional progress observer.</param>
    /// <param name="cancellationToken">Cancels preparation and staging before the atomic rename.</param>
    /// <returns>A committed result with resolved rows, or an explicit skip without decoding.</returns>
    /// <exception cref="ArgumentException">The request contains another writer's plan.</exception>
    /// <exception cref="NotSupportedException">Required source behavior has not been implemented.</exception>
    /// <exception cref="InvalidDataException">Preparation fails fidelity, source or memory admission.</exception>
    /// <remarks>The caller retains its document and source leases until completion. Synchronous SharpGLTF work
    /// cannot be canceled between its internal stream callbacks. A progress observer is not called after commit,
    /// so its exception cannot turn an already published output into a reported failure.</remarks>
    public Task<ModelWriteResult> WriteAsync(ModelWriteRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Plan is not ModelGlbPlan plan || plan.Environment is not ModelGlbEnvironment environment ||
            !ReferenceEquals(environment.Owner, this))
            throw new ArgumentException("The request does not contain this GLB writer's plan.", nameof(request));
        cancellationToken.ThrowIfCancellationRequested();
        if (!plan.Options.Overwrite && File.Exists(request.OutputPath))
            return Task.FromResult(new ModelWriteResult(ModelItemOutcome.Skipped, request.OutputPath, 0,
                plan.Fidelity, "The planned output already exists."));
        if (!plan.Draw.HasDrawableGeometry)
            return Task.FromResult(new ModelWriteResult(ModelItemOutcome.Skipped, request.OutputPath, 0,
                plan.Fidelity, "No drawable geometry is selected."));
        if (!plan.IsSupported) throw new NotSupportedException(string.Join(" ", plan.Limitations));
        request.Progress?.Report(new("lower", "models", 0, 1));
        var prepared = ModelGltfLowering.Apply(plan, environment.MaximumImageWorkingBytes, cancellationToken);
        var graph = SceneGltfBuilder.BuildForModelWriter(prepared.Document, GltfExportIntent.Interchange, cancellationToken);
        ModelGltfCarriers.Apply(graph.Model, plan.Document, prepared.Fidelity.Rows, plan.Layers, cancellationToken);
        request.Progress?.Report(new("stage", "models", 0, 1));
        var published = GltfExporter.SaveToPathWithLength(graph, request.OutputPath, plan.Options.Overwrite, cancellationToken);
        var result = new ModelWriteResult(ModelItemOutcome.Converted, request.OutputPath,
            published.BytesWritten, prepared.Fidelity);
        return Task.FromResult(result);
    }
}
