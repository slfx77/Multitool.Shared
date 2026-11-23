namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Binds a pure writer plan to the exact owned document, environment and immutable options it analyzed.</summary>
/// <remarks>
///     Writer subclasses may retain typed recipes, but no decoded pixels, process or live parser handles.
///     The document and any external input leases remain owned by the operation through completion.
/// </remarks>
public abstract class ModelWritePlan
{
    /// <summary>Retains the analyzed objects and feature report without copying or lowering the document.</summary>
    /// <param name="document">The exact read-once document.</param>
    /// <param name="environment">The selected writer's preflight result.</param>
    /// <param name="options">The immutable common options used by admission.</param>
    /// <param name="fidelity">Every planned feature-instance result, including explicit pending rows.</param>
    /// <param name="cancellationToken">Cancels target and explicit-layer validation.</param>
    /// <exception cref="ArgumentException">The environment and options select different writers.</exception>
    /// <exception cref="InvalidDataException">An explicit layer or feature target does not exist in the document.</exception>
    protected ModelWritePlan(ModelDocument document, ModelWriterEnvironment environment,
        ModelConvertOptions options, ModelFidelityReport fidelity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(fidelity);
        if (!StringComparer.Ordinal.Equals(environment.Format, options.Format))
        {
            throw new ArgumentException("Writer environment and conversion format do not agree.", nameof(environment));
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var row in fidelity.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SceneDocumentMetadataValidation.ValidateTarget(document, row.Target);
        }

        if (options.Layers.Mode == ModelLayerSelectionMode.Explicit)
        {
            var available = new HashSet<string>(StringComparer.Ordinal);
            foreach (var layer in document.LayerSets)
            {
                cancellationToken.ThrowIfCancellationRequested();
                available.Add(layer.Id);
            }

            foreach (var id in options.Layers.Ids)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!available.Contains(id))
                {
                    throw new InvalidDataException($"The selected layer '{id}' is not in this model.");
                }
            }
        }

        Document = document;
        Environment = environment;
        Options = options;
        Fidelity = fidelity;
    }

    /// <summary>The exact source document retained without mutation.</summary>
    public ModelDocument Document { get; }

    /// <summary>The exact preflight environment consumed by this plan.</summary>
    public ModelWriterEnvironment Environment { get; }

    /// <summary>The immutable options against which fidelity was assessed.</summary>
    public ModelConvertOptions Options { get; }

    /// <summary>The feature report prior to write-time resolution of pending work.</summary>
    public ModelFidelityReport Fidelity { get; }
}
