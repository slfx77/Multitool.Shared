// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Completes the planned native representation with actual bindings and every original geometry phase.</summary>
/// <remarks>
///     The writer's matrix-controller route uses <see cref="PrepareSampledAsync" />, which keeps the static armature
///     measurement and drops the geometry proof; its saved file is sampled instead. The proof-completing methods
///     (<see cref="PrepareAsync(BlendWritePlan, BlendInverseProfile, CancellationToken)" /> for a native layout,
///     <see cref="PrepareWithoutNativeProcess" /> for a native layout and <see cref="PrepareForDiagnosticAsync" />)
///     are no longer reached by the product writer; they remain until the proof types are removed. For an ordinary
///     plan they still return the plan's own recipe.
/// </remarks>
internal static class BlendNativeWriterPreparation
{
    /// <summary>Prepares a write-local immutable recipe, retaining the plan's original source and candidate owner.</summary>
    /// <param name="plan">The unchanged planned source, options, layout and ordinary presentation decisions.</param>
    /// <param name="token">Cancels native measurement, geometry refinement and recipe publication.</param>
    /// <returns>The existing ordinary recipe, or a complete native recipe associated with its exact measured evidence.</returns>
    /// <exception cref="NotSupportedException">A source domain, fixed fidelity limit or resource allowance is unsupported.</exception>
    /// <exception cref="InvalidDataException">Native static preparation does not return valid complete bindings.</exception>
    internal static Task<BlendRecipe> PrepareAsync(BlendWritePlan plan, CancellationToken token)
    {
        return PrepareAsync(plan, BlendInverseProfile.Admitted, token);
    }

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
        if (plan.NativeLayout is not { } layout)
        {
            return ExistingRecipe(plan, token);
        }

        return await BlendNativePreparationBatches.RunAsync(batches =>
        {
            var owner = CreateOwner(plan, layout, inverseProfile, batches.Token, batches);
            var bindings = PrepareBindings(plan, layout, owner, batches.Token);
            return Complete(plan, owner, bindings, batches.Token);
        }, token).ConfigureAwait(false);
    }

    /// <summary>
    ///     Prepares a matrix-controller write that is sampled after saving: measures the static armature receipts and
    ///     keeps the plan's candidate keys, without the hierarchy or geometry interval analysis.
    /// </summary>
    /// <param name="plan">A plan on the matrix-controller route.</param>
    /// <param name="inverseProfile">The admitted profile, or a qualified profile whose lease is held.</param>
    /// <param name="token">Cancels native measurement and preparation.</param>
    /// <returns>The layout and receipts the writer packages, with their candidate revision.</returns>
    /// <exception cref="ArgumentException">The plan is not on the matrix-controller route.</exception>
    /// <exception cref="InvalidDataException">Native static preparation returns invalid bindings.</exception>
    /// <remarks>
    ///     The owner is created exactly as for the former proof, so the static measurement, its work ledger and its
    ///     binding checks are unchanged; only <c>AnalyzeGeometry</c> is no longer called.
    /// </remarks>
    internal static async Task<BlendNativeSampledPreparation> PrepareSampledAsync(BlendWritePlan plan,
        BlendInverseProfile inverseProfile, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(inverseProfile);
        token.ThrowIfCancellationRequested();
        var layout = RequireMatrixRoute(plan);
        return await BlendNativePreparationBatches.RunAsync(batches =>
        {
            var owner = CreateOwner(plan, layout, inverseProfile, batches.Token, batches);
            var bindings = PrepareBindings(plan, layout, owner, batches.Token);
            batches.Token.ThrowIfCancellationRequested();
            return new BlendNativeSampledPreparation(plan, layout, bindings);
        }, token).ConfigureAwait(false);
    }

    /// <summary>
    ///     Prepares an unskinned matrix-controller package for inspection without launching a process, in the same
    ///     pre-sampling form the writer packages.
    /// </summary>
    /// <param name="plan">A plan on the matrix-controller route.</param>
    /// <param name="token">Cancels preparation.</param>
    /// <returns>The layout without receipts.</returns>
    /// <exception cref="ArgumentException">The plan is not on the matrix-controller route.</exception>
    /// <exception cref="NotSupportedException">A skin requires actual Blender static measurement.</exception>
    internal static BlendNativeSampledPreparation PrepareSampledWithoutNativeProcess(BlendWritePlan plan,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        token.ThrowIfCancellationRequested();
        var layout = RequireMatrixRoute(plan);
        if (plan.Document.Skins.Count != 0)
        {
            throw new NotSupportedException(
                "This native skin requires measured Blender armature preparation. Package-only inspection cannot " +
                "launch Blender or substitute unmeasured bindings.");
        }

        _ = CreateOwner(plan, layout, BlendInverseProfile.Admitted, token);
        token.ThrowIfCancellationRequested();
        return new BlendNativeSampledPreparation(plan, layout, null);
    }

    /// <summary>Returns the layout of a plan on the matrix-controller route.</summary>
    /// <exception cref="ArgumentException">The plan is on another route.</exception>
    private static BlendNativeHierarchyLayout RequireMatrixRoute(BlendWritePlan plan)
    {
        if (plan.Route != BlendExportRoute.MatrixControllers || plan.NativeLayout is not { } layout)
        {
            throw new ArgumentException("The plan was not planned on the matrix-controller route.", nameof(plan));
        }

        return layout;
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
        if (plan.NativeLayout is not { } layout)
        {
            return ExistingRecipe(plan, token);
        }

        if (plan.Document.Skins.Count != 0)
        {
            throw new NotSupportedException(
                "This native skin requires measured Blender armature preparation. Package-only inspection cannot launch Blender or substitute unmeasured bindings.");
        }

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
        BlendNativeHierarchyLayout layout, BlendInverseProfile inverseProfile, CancellationToken token,
        BlendNativePreparationBatches? batches = null)
    {
        layout.RequireSource(plan.Document);
        if (plan.Recipe.BindProjections.Any(static binding => binding is not null))
        {
            throw new NotSupportedException("Native geometry preparation cannot reuse a rest-only bind projection.");
        }

        var source = ScenePoseEvaluator.CreateSourceSpace(plan.Document, token);
        return BlendNativeHierarchyPreparation.Create(source, layout, plan.Recipe.GrannySrtPreparation,
            plan.Options.Scale, token, inverseProfile: inverseProfile, batches: batches);
    }

    /// <summary>Keeps measured native preparation and its exact work owner on the one write-local worker.</summary>
    private static IReadOnlyList<BlendArmatureStaticBounds>? PrepareBindings(BlendWritePlan plan,
        BlendNativeHierarchyLayout layout, BlendNativeHierarchyPreparation owner, CancellationToken token)
    {
        if (plan.Document.Skins.Count == 0)
        {
            return null;
        }

        // This dedicated worker has no synchronization context. Await native retirement before its
        // exact continuation and ledger proceed; no extra worker is started for a geometry vertex.
        var bindings = BlendArmatureNativePreparation.PrepareAsync(layout, plan.Options.Scale,
            plan.BlendEnvironment, token, owner.ChargeWork).GetAwaiter().GetResult();
        owner.PrepareArmatures(bindings, token);
        return bindings;
    }

    /// <summary>Publishes a recipe only after complete phase coverage and a final cancellation/freshness check.</summary>
    private static BlendRecipe Complete(BlendWritePlan plan, BlendNativeHierarchyPreparation owner,
        IReadOnlyList<BlendArmatureStaticBounds>? bindings, CancellationToken token)
    {
        var geometry = owner.AnalyzeGeometry(token);
        return Publish(plan, owner, bindings, geometry, token);
    }

    /// <summary>Publishes the completed recipe for complete geometry after a final cancellation/freshness check.</summary>
    /// <param name="plan">The unchanged planned source, options, layout and ordinary presentation decisions.</param>
    /// <param name="owner">The complete-export owner that produced the geometry.</param>
    /// <param name="bindings">The measured static receipts in original skin order, or null without skins.</param>
    /// <param name="geometry">The complete geometry evidence returned by the owner's analysis.</param>
    /// <param name="token">Cancels before the recipe is published.</param>
    /// <returns>The complete native recipe associated with its exact measured evidence.</returns>
    private static BlendRecipe Publish(BlendWritePlan plan, BlendNativeHierarchyPreparation owner,
        IReadOnlyList<BlendArmatureStaticBounds>? bindings, BlendNativeSceneGeometryResult geometry,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var original = plan.Recipe;
        var completed = new BlendRecipe(original.RootMatrix, original.RootScale, original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials, original.BindProjections,
            original.GrannySrtPreparation, owner.Layout, bindings, geometry.Hierarchy, geometry);
        completed.RequireNativeSource(plan.Document, plan.Options.Scale, token);
        return completed;
    }

    /// <summary>
    ///     Test seam, diagnostic only: prepares exactly as
    ///     <see cref="PrepareAsync(BlendWritePlan, BlendInverseProfile, CancellationToken)" /> but returns a refusal of
    ///     complete geometry analysis instead of throwing it.
    /// </summary>
    /// <param name="plan">The unchanged plan, which must carry an explicit native layout.</param>
    /// <param name="inverseProfile">The admitted profile, or a qualified profile whose executable lease is held.</param>
    /// <param name="token">Cancels native measurement, geometry analysis and recipe publication.</param>
    /// <returns>
    ///     The completed recipe when the proof passes; otherwise the layout, the measured static bindings and the
    ///     refusal exactly as thrown.
    /// </returns>
    /// <remarks>
    ///     Only a <see cref="NotSupportedException" /> thrown by complete geometry analysis is captured. Owner creation,
    ///     the measured armature step and recipe publication fail exactly as in the product path, and cancellation and
    ///     invalid native data always propagate. No bound is derived from a refusal.
    /// </remarks>
    /// <exception cref="ArgumentException">The plan has no explicit native layout.</exception>
    /// <exception cref="InvalidDataException">Native static preparation does not return valid complete bindings.</exception>
    internal static async Task<DiagnosticPreparation> PrepareForDiagnosticAsync(BlendWritePlan plan,
        BlendInverseProfile inverseProfile, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(inverseProfile);
        token.ThrowIfCancellationRequested();
        if (plan.NativeLayout is not { } layout)
        {
            throw new ArgumentException(
                "The unverified diagnostic applies only to a plan with an explicit native layout.",
                nameof(plan));
        }

        return await BlendNativePreparationBatches.RunAsync(batches =>
        {
            var owner = CreateOwner(plan, layout, inverseProfile, batches.Token, batches);
            var bindings = PrepareBindings(plan, layout, owner, batches.Token);
            BlendNativeSceneGeometryResult geometry;
            try
            {
                geometry = owner.AnalyzeGeometry(batches.Token);
            }
            catch (NotSupportedException refusal)
            {
                batches.Token.ThrowIfCancellationRequested();
                return new DiagnosticPreparation(null, layout, bindings, refusal);
            }

            return new DiagnosticPreparation(Publish(plan, owner, bindings, geometry, batches.Token), layout,
                bindings, null);
        }, token).ConfigureAwait(false);
    }

    /// <summary>
    ///     Test seam result: either the completed native recipe of a passing proof, or the refusal of complete geometry
    ///     analysis together with the layout and measured static bindings that preceded it.
    /// </summary>
    internal sealed record DiagnosticPreparation
    {
        /// <summary>Retains exactly one of a completed recipe and a refusal.</summary>
        /// <param name="recipe">The completed recipe of a passing proof, or null after a refusal.</param>
        /// <param name="layout">The plan's exact explicit native layout.</param>
        /// <param name="bindings">The measured static receipts in original skin order, or null without skins.</param>
        /// <param name="refusal">The refusal of complete geometry analysis exactly as thrown, or null when it passed.</param>
        /// <exception cref="ArgumentNullException">The layout is null.</exception>
        /// <exception cref="ArgumentException">
        ///     Both or neither of the recipe and the refusal are supplied, or the recipe belongs to another layout.
        /// </exception>
        internal DiagnosticPreparation(BlendRecipe? recipe, BlendNativeHierarchyLayout layout,
            IReadOnlyList<BlendArmatureStaticBounds>? bindings, NotSupportedException? refusal)
        {
            ArgumentNullException.ThrowIfNull(layout);
            if (recipe is null == refusal is null)
            {
                throw new ArgumentException(
                    "A diagnostic preparation carries exactly one of a completed recipe and a refusal.",
                    nameof(refusal));
            }

            if (recipe is not null && !ReferenceEquals(recipe.NativeHierarchyLayout, layout))
            {
                throw new ArgumentException("A completed diagnostic recipe must retain the plan's exact layout.",
                    nameof(recipe));
            }

            Recipe = recipe;
            Layout = layout;
            Bindings = bindings;
            Refusal = refusal;
        }

        /// <summary>The completed recipe of a passing proof, or null after a refusal.</summary>
        internal BlendRecipe? Recipe { get; }

        /// <summary>The plan's exact explicit native layout.</summary>
        internal BlendNativeHierarchyLayout Layout { get; }

        /// <summary>The measured static receipts in original skin order, or null without skins.</summary>
        internal IReadOnlyList<BlendArmatureStaticBounds>? Bindings { get; }

        /// <summary>The refusal of complete geometry analysis exactly as thrown, or null when the proof passed.</summary>
        internal NotSupportedException? Refusal { get; }
    }
}
