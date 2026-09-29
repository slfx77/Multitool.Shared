// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The Blender writer's plan: the shared document-bound report plus the typed recipe admission produced.</summary>
/// <remarks>
///     No row of a cut-1a plan is pending: no feature class depends on decoded pixels or on the located
///     Blender version, so <see cref="BlendAdmission.Resolve" /> returns the planned report unchanged.
/// </remarks>
internal sealed class BlendWritePlan : ModelWritePlan
{
    /// <summary>Retains the analyzed objects, the report and the recipe after the shared target and layer checks.</summary>
    /// <param name="document">The exact read-once document.</param>
    /// <param name="environment">The Blender preflight result.</param>
    /// <param name="options">The immutable common options used by admission.</param>
    /// <param name="fidelity">Every planned feature-instance row.</param>
    /// <param name="recipe">The typed admission decisions.</param>
    /// <param name="cancellationToken">Cancels target and explicit-layer validation.</param>
    /// <exception cref="ArgumentNullException">The recipe is null.</exception>
    public BlendWritePlan(ModelDocument document, BlendWriterEnvironment environment, ModelConvertOptions options,
        ModelFidelityReport fidelity, BlendRecipe recipe, CancellationToken cancellationToken = default)
        : base(document, environment, options, fidelity, cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        Recipe = recipe;
        BlendEnvironment = environment;
    }

    /// <summary>The typed admission decisions the package and the script consume.</summary>
    public BlendRecipe Recipe { get; }

    /// <summary>The exact preflight environment with its job limits.</summary>
    public BlendWriterEnvironment BlendEnvironment { get; }
}
