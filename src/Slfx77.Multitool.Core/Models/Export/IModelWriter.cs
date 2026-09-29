namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Independently plans and writes a model format directly from the shared source document.</summary>
public interface IModelWriter
{
    /// <summary>The lowercase invariant format/extension, such as glb or blend.</summary>
    string Format { get; }

    /// <summary>Validates opaque options and locates dependencies without starting tools or decoding images.</summary>
    /// <param name="options">The borrowed immutable writer option bag.</param>
    /// <param name="cancellationToken">Cancels metadata and executable discovery.</param>
    /// <returns>A retained environment; missing or invalid dependencies fail before conversion begins.</returns>
    ValueTask<ModelWriterEnvironment> PreflightAsync(IReadOnlyDictionary<string, string> options,
        CancellationToken cancellationToken = default);

    /// <summary>Purely classifies every feature instance without decoding pixels, writing files or starting tools.</summary>
    /// <param name="document">The read-once owned source document, never modified by admission.</param>
    /// <param name="environment">The exact preflight result for this writer.</param>
    /// <param name="options">Immutable common options, including meters-relative scale and layer selection.</param>
    /// <param name="cancellationToken">Cancels structural traversal and feature classification.</param>
    /// <returns>A document-bound plan, with unknown fidelity explicitly pending.</returns>
    ModelWritePlan Plan(ModelDocument document, ModelWriterEnvironment environment, ModelConvertOptions options,
        CancellationToken cancellationToken = default);

    /// <summary>Resolves pending rows, stages a complete output and commits with the planned overwrite policy.</summary>
    /// <param name="request">The exact plan, destination and optional progress sink; the caller retains input leases.</param>
    /// <param name="cancellationToken">Cancels conversion, subprocesses and staging before publication.</param>
    /// <returns>A committed or skipped result with resolved fidelity; failures propagate to the shared operation.</returns>
    /// <remarks>
    ///     Retire all writer work before returning. Cancellation preserves committed outputs and removes
    ///     owned staging files. A writer consumes the document directly, never another writer's output.
    /// </remarks>
    Task<ModelWriteResult> WriteAsync(ModelWriteRequest request, CancellationToken cancellationToken = default);
}
