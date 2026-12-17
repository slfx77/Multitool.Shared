// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Prepares the matrix-controller route of a planned native layout with its measured bindings.</summary>
/// <remarks>
///     The writer's matrix-controller route uses <see cref="PrepareSampledAsync" />, which keeps the static armature
///     measurement and runs no geometry proof; its saved file is sampled instead. Package inspection uses
///     <see cref="PrepareSampledWithoutNativeProcess" /> for an unskinned layout.
/// </remarks>
internal static class BlendNativeWriterPreparation
{
    /// <summary>
    ///     Prepares a matrix-controller write that is sampled after saving: measures the static armature receipts and
    ///     keeps the plan's candidate keys, without any hierarchy or geometry interval analysis.
    /// </summary>
    /// <param name="plan">A plan on the matrix-controller route.</param>
    /// <param name="inverseProfile">The admitted profile, or a qualified profile whose lease is held.</param>
    /// <param name="token">Cancels native measurement and preparation.</param>
    /// <returns>The layout and receipts the writer packages, with their candidate revision.</returns>
    /// <exception cref="ArgumentException">The plan is not on the matrix-controller route.</exception>
    /// <exception cref="InvalidDataException">Native static preparation returns invalid bindings.</exception>
    /// <remarks>
    ///     The owner keeps the static measurement, its work ledger and its binding checks.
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
}
