// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Completes the planned native representation with actual bindings and every original geometry phase.</summary>
internal static class BlendNativeWriterPreparation
{
    /// <summary>Prepares a write-local immutable recipe, retaining the plan's original source and candidate owner.</summary>
    /// <param name="plan">The unchanged planned source, options, layout and ordinary presentation decisions.</param>
    /// <param name="token">Cancels native measurement, geometry refinement and recipe publication.</param>
    /// <returns>The existing ordinary recipe, or a complete native recipe associated with its exact measured evidence.</returns>
    /// <exception cref="NotSupportedException">A source domain, fixed fidelity limit or resource allowance is unsupported.</exception>
    /// <exception cref="InvalidDataException">Native static preparation does not return valid complete bindings.</exception>
    internal static Task<BlendRecipe> PrepareAsync(BlendWritePlan plan, CancellationToken token) =>
        PrepareAsync(plan, BlendInverseProfile.Admitted, token);

    /// <summary>Prepares a write-local recipe whose armature inverses use the pinned executable's schedule.</summary>
    /// <param name="plan">The unchanged planned source, options, layout and ordinary presentation decisions.</param>
    /// <param name="inverseProfile">The admitted profile, or a qualified profile whose executable lease is held.</param>
    /// <param name="token">Cancels native measurement, geometry refinement and recipe publication.</param>
    /// <returns>The existing ordinary recipe, or a complete native recipe associated with its exact measured evidence.</returns>
    internal static async Task<BlendRecipe> PrepareAsync(BlendWritePlan plan, BlendInverseProfile inverseProfile,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(inverseProfile);
        token.ThrowIfCancellationRequested();
        if (plan.NativeLayout is not { } layout) return ExistingRecipe(plan, token);
        var owner = CreateOwner(plan, layout, inverseProfile, token);
        IReadOnlyList<BlendArmatureStaticBounds>? bindings = null;
        if (plan.Document.Skins.Count != 0)
        {
            bindings = await BlendArmatureNativePreparation.PrepareAsync(layout, plan.Options.Scale,
                plan.BlendEnvironment, token, owner.ChargeWork).ConfigureAwait(false);
            owner.PrepareArmatures(bindings, token);
        }
        return Complete(plan, owner, bindings, token);
    }

    /// <summary>Completes package-only geometry without launching a process or manufacturing static bone receipts.</summary>
    /// <param name="plan">The unchanged package inspection plan.</param>
    /// <param name="token">Cancels pure source evaluation, geometry preparation and final publication.</param>
    /// <returns>The existing ordinary recipe or completed unskinned native geometry.</returns>
    /// <exception cref="NotSupportedException">A native skin requires actual Blender static measurement.</exception>
    internal static BlendRecipe PrepareWithoutNativeProcess(BlendWritePlan plan, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        token.ThrowIfCancellationRequested();
        if (plan.NativeLayout is not { } layout) return ExistingRecipe(plan, token);
        if (plan.Document.Skins.Count != 0)
            throw new NotSupportedException(
                "This native skin requires measured Blender armature preparation. Package-only inspection cannot launch Blender or substitute unmeasured bindings.");
        return Complete(plan, CreateOwner(plan, layout, BlendInverseProfile.Admitted, token), null, token);
    }

    /// <summary>Preserves the historical path while still rejecting stale source-bound completed recipes.</summary>
    private static BlendRecipe ExistingRecipe(BlendWritePlan plan, CancellationToken token)
    {
        plan.Recipe.RequireNativeSource(plan.Document, plan.Options.Scale, token);
        return plan.Recipe;
    }

    /// <summary>Creates one complete-export owner over the original source and the plan's exact bounded key cache.</summary>
    private static BlendNativeHierarchyPreparation CreateOwner(BlendWritePlan plan,
        BlendNativeHierarchyLayout layout, BlendInverseProfile inverseProfile, CancellationToken token)
    {
        layout.RequireSource(plan.Document);
        if (plan.Recipe.BindProjections.Any(static binding => binding is not null))
            throw new NotSupportedException("Native geometry preparation cannot reuse a rest-only bind projection.");
        var source = ScenePoseEvaluator.CreateSourceSpace(plan.Document, token);
        return BlendNativeHierarchyPreparation.Create(source, layout, plan.Recipe.GrannySrtPreparation,
            plan.Options.Scale, token, inverseProfile: inverseProfile);
    }

    /// <summary>Publishes a recipe only after complete phase coverage and a final cancellation/freshness check.</summary>
    private static BlendRecipe Complete(BlendWritePlan plan, BlendNativeHierarchyPreparation owner,
        IReadOnlyList<BlendArmatureStaticBounds>? bindings, CancellationToken token)
    {
        var geometry = owner.AnalyzeGeometry(token);
        token.ThrowIfCancellationRequested();
        var original = plan.Recipe;
        var completed = new BlendRecipe(original.RootMatrix, original.RootScale, original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials, original.BindProjections,
            original.GrannySrtPreparation, owner.Layout, bindings, geometry.Hierarchy, geometry);
        completed.RequireNativeSource(plan.Document, plan.Options.Scale, token);
        return completed;
    }
}
