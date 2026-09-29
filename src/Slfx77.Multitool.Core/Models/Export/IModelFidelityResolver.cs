// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Resolves a writer's complete planned fidelity without creating an output or launching a process.</summary>
/// <remarks>
///     Writers opt in separately from pure planning. Resolution may decode images and prepare conversions,
///     but must leave the source document unchanged, create no files, and retire every worker and temporary
///     resource before returning. The caller retains the plan's input ownership throughout the call.
/// </remarks>
public interface IModelFidelityResolver
{
    /// <summary>Finishes every planned feature assessment through the writer's own conversion implementation.</summary>
    /// <param name="plan">The source-bound plan produced for this registered writer and its exact options.</param>
    /// <param name="cancellationToken">Cancels preparation and assessment before a completed report is returned.</param>
    /// <returns>A bounded report with the same element/feature identities and no pending rows.</returns>
    /// <remarks>
    ///     This method never writes a model, invokes another writer, starts an external tool or
    ///     retains asynchronous work. Unsupported features remain explicit classifications, not missing rows.
    /// </remarks>
    ModelFidelityReport ResolveFidelity(ModelWritePlan plan, CancellationToken cancellationToken = default);
}
