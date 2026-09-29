// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Composition;

/// <summary>Composes owned models into an indexed scene while sharing template geometry and retaining source scope.</summary>
/// <remarks>
///     This performs no decoding, feature lowering, material simplification or renderer admission. The adapter
///     supplies placement transforms and output coordinates explicitly. Geometry and encoded payloads remain shared;
///     nodes, skins and animation targets are independent per placement. All alternative source scenes survive.
/// </remarks>
public static class ModelSceneComposer
{
    /// <summary>The maximum number of independently identified placements in one composition.</summary>
    public const int MaximumPlacements = 4096;

    /// <summary>The aggregate ceiling on newly retained indexed rows, including helper nodes and resource rows.</summary>
    public const int MaximumRows = 65536;

    /// <summary>The aggregate ceiling on copied graph, skin, layer, channel, event and weight references.</summary>
    public const int MaximumReferences = 16 * 1024 * 1024;

    /// <summary>Validates, composes and publishes one complete source-independent scene.</summary>
    /// <param name="name">The composed display label.</param>
    /// <param name="placements">A bounded sequence of unique placement identities and immutable models.</param>
    /// <param name="units">The output unit declaration; placement transforms must already account for source-unit differences.</param>
    /// <param name="sourceBasis">The output basis declaration; no basis is guessed from model names or source metadata.</param>
    /// <param name="sourceIdentity">The composition's exact source/session identity, independent of its label.</param>
    /// <param name="cancellationToken">Cancels enumeration, validation, remapping and publication.</param>
    /// <returns>An owned model and exact per-placement source mappings.</returns>
    /// <exception cref="ArgumentException">An input is null, identities repeat or a source graph is invalid.</exception>
    /// <exception cref="InvalidDataException">A source fails structural validation.</exception>
    /// <exception cref="NotSupportedException">The composition exceeds its bounded row, reference or metadata budget.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication; inputs remain unchanged.</exception>
    public static ModelCompositionResult Compose(string name, IEnumerable<ModelScenePlacement> placements,
        SceneUnits units, SceneSourceBasis? sourceBasis = null, string? sourceIdentity = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentNullException.ThrowIfNull(units);
        cancellationToken.ThrowIfCancellationRequested();
        var admission = new ModelCompositionAdmission(placements, cancellationToken);
        return new ModelCompositionBuilder(admission, cancellationToken).Build(name, units, sourceBasis,
            sourceIdentity);
    }
}
