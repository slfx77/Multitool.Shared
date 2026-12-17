// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The Blender writer's plan: the shared document-bound report plus the typed recipe admission produced.</summary>
/// <remarks>
///     A native layout is an intended representation, not completed fidelity evidence. Native geometry and
///     measured armature rows remain pending until the write prepares a separate, complete recipe.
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
        : this(document, environment, options, fidelity, recipe, null, cancellationToken)
    {
    }

    /// <summary>Retains an explicit native representation separately from the plan's incomplete recipe.</summary>
    /// <param name="document">The exact original document.</param>
    /// <param name="environment">The unchanged preflight result.</param>
    /// <param name="options">The immutable conversion options.</param>
    /// <param name="fidelity">Original feature identities, including pending preparation requirements.</param>
    /// <param name="recipe">The ordinary decisions and shared candidate cache.</param>
    /// <param name="nativeLayout">The source-bound proposed representation, or null for ordinary planning.</param>
    /// <param name="cancellationToken">Cancels target and layer validation.</param>
    internal BlendWritePlan(ModelDocument document, BlendWriterEnvironment environment, ModelConvertOptions options,
        ModelFidelityReport fidelity, BlendRecipe recipe, BlendNativeHierarchyLayout? nativeLayout,
        CancellationToken cancellationToken)
        : base(document, environment, options, fidelity, cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        nativeLayout?.RequireSource(document);
        Recipe = recipe;
        BlendEnvironment = environment;
        NativeLayout = nativeLayout;
        Route = BlendExportRouteSelection.Select(document, nativeLayout, cancellationToken);
    }

    /// <summary>The typed admission decisions the package and the script consume.</summary>
    public BlendRecipe Recipe { get; }

    /// <summary>The proposed source-associated representation; completion lives in the write's local recipe.</summary>
    internal BlendNativeHierarchyLayout? NativeLayout { get; }

    /// <summary>The route chosen at planning; the write follows it and never substitutes another.</summary>
    internal BlendExportRoute Route { get; }

    /// <summary>
    ///     The ordinary route's saved-file sampling decided at planning: the request the write samples or the reason
    ///     it samples nothing; null for a native route or a document without clips.
    /// </summary>
    internal BlendOrdinarySampling? OrdinarySampling { get; init; }

    /// <summary>The exact preflight environment with its job limits.</summary>
    public BlendWriterEnvironment BlendEnvironment { get; }
}
