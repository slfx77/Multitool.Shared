// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns complete direct surface and actual-node observations for one unchanged public writer plan.</summary>
internal sealed class BlendDirectRigPreparation
{
    private readonly BlendWritePlan _plan;

    private BlendDirectRigPreparation(BlendWritePlan plan, BlendDirectRigSet set,
        IReadOnlyList<BlendNativeSceneGeometryPhase> phases, IReadOnlyList<double> worldErrors,
        BlendInverseProfile profile)
    {
        _plan = plan;
        Set = set;
        Phases = phases;
        WorldErrors = worldErrors;
        InverseProfile = profile;
    }

    internal BlendDirectRigSet Set { get; }
    internal IReadOnlyList<BlendNativeSceneGeometryPhase> Phases { get; }
    internal IReadOnlyList<double> WorldErrors { get; }
    internal BlendInverseProfile InverseProfile { get; }

    internal ModelFidelityReport ResolveFidelity(CancellationToken token) => BlendDirectRigFidelity.Resolve(_plan, this, token);

    /// <summary>Attempts the editable route before legacy preparation under the same caller's aggregate deadline.</summary>
    /// <remarks>Ordinary representation/geometric refusal retains the existing writer fallback. Resource failures,
    /// cancellation, invalid native output and outstanding process retirement always propagate unchanged.</remarks>
    internal static async Task<BlendDirectRigPreparation?> TryPrepareAsync(BlendWritePlan plan,
        BlendExecutableLease? executable, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        token.ThrowIfCancellationRequested();
        if (plan.NativeLayout is null || !BlendDirectRigSet.SupportsSource(plan.Document, token))
        {
            return null;
        }
        try
        {
            var set = await BlendDirectRigSet.TryPrepareAsync(plan.Document, plan.Options.Scale,
                plan.BlendEnvironment, token).ConfigureAwait(false);
            if (set is null)
            {
                return null;
            }
            var remainingQueries = BlendDirectRigCoverage.MaximumQueries;
            void ChargeQuery(int count)
            {
                if (count > remainingQueries)
                {
                    throw SceneBoundResourceFailure.Create("Direct candidate proofs exceed the aggregate query allowance.");
                }
                remainingQueries -= count;
            }
            return await PrepareCandidatesAsync(set, executable?.Runtime.Version == BlendRuntimeQualification.MeasuredVersion,
                (candidate, cancellation) => CompleteAsync(plan, candidate, executable, ChargeQuery, cancellation), token)
                .ConfigureAwait(false);
        }
        catch (NotSupportedException error) when (CanFallback(error))
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    /// <summary>Classifies only ordinary unsupported representation; no failed proof becomes successful evidence.</summary>
    internal static bool CanFallback(NotSupportedException error) =>
        !SceneBoundResourceFailure.IsResourceFailure(error) &&
        error.Data[StreamingMediaProcess.RetirementDataKey] is not IAsyncDisposable;

    /// <summary>Tries an affordable representation before proof, preserving the existing route on ordinary refusal.</summary>
    internal static async Task<TResult> PrepareCandidatesAsync<TResult>(BlendDirectRigSet original,
        bool affineRuntime, Func<BlendDirectRigSet, CancellationToken, Task<TResult>> complete, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!affineRuntime || BlendDirectRigClockBounds.HasAffordableClocks(original, token))
        {
            return await complete(original, token).ConfigureAwait(false);
        }

        // Preserve the source key count whenever the native affine clock can retain it.
        // Subdivision can add thousands of keys, so construct that candidate only if needed.
        var compact = original.WithAffordableClocks(token);
        var hasCompact = !ReferenceEquals(compact, original);
        var first = hasCompact ? compact : original.WithLinearChords(token);
        try
        {
            return await complete(first, token).ConfigureAwait(false);
        }
        catch (NotSupportedException error) when (!ReferenceEquals(first, original) && CanFallback(error))
        {
            token.ThrowIfCancellationRequested();
            var next = hasCompact ? original.WithLinearChords(token) : original;
            if (hasCompact && ReferenceEquals(next, original))
            {
                throw;
            }
            return await complete(next, token).ConfigureAwait(false);
        }
    }

    private static async Task<BlendDirectRigPreparation> CompleteAsync(BlendWritePlan plan, BlendDirectRigSet set,
        BlendExecutableLease? executable, Action<int> chargeQueries, CancellationToken token)
    {
        var worlds = new BlendDirectRigWorldBounds(set, token);
        var phases = await BlendDirectRigSurface.AnalyzeAsync(set, executable, worlds, chargeQueries, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var result = new BlendDirectRigPreparation(plan, set, phases, worlds.Complete(token),
            executable?.Profile ?? BlendInverseProfile.Admitted);
        result.Require(plan, token);
        return result;
    }

    internal BlendRecipe Recipe(CancellationToken token)
    {
        Require(_plan, token);
        var original = _plan.Recipe;
        return new BlendRecipe(original.RootMatrix, original.RootScale, original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials, original.BindProjections,
            original.GrannySrtPreparation, directRigs: Set, directPreparation: this);
    }

    /// <summary>Retains the exact source, option scale, all original phases and fixed geometry allowances.</summary>
    internal void Require(BlendWritePlan plan, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(plan, _plan))
        {
            throw new ArgumentException("Direct preparation belongs to another writer plan.", nameof(plan));
        }
        RequireSource(plan.Document, plan.Options.Scale, Set, token);
    }

    internal void RequireSource(ModelDocument document, double scale, BlendDirectRigSet? set, CancellationToken token)
    {
        Set.RequireSource(document, scale, token);
        if (!ReferenceEquals(set, Set) || Phases.Count != document.Animations.Count + 1 ||
            WorldErrors.Count != document.Nodes.Count)
        {
            throw new ArgumentException("Direct preparation requires its exact complete candidate.", nameof(set));
        }
        for (var index = 0; index < Phases.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var phase = Phases[index];
            if (phase.AnimationIndex != (index == 0 ? null : (int?)(index - 1)) || phase.VertexCount <= 0 ||
                phase.VertexCount != Phases[0].VertexCount || phase.UndefinedZeroNormalCount != 0 ||
                !double.IsFinite(phase.MaximumPositionError) || phase.MaximumPositionError < 0 ||
                phase.MaximumPositionError > scale * BlendFidelityBounds.PositionMaximumMeters ||
                !double.IsFinite(phase.MaximumNormalErrorDegrees) || phase.MaximumNormalErrorDegrees < 0 ||
                phase.MaximumNormalErrorDegrees > BlendFidelityBounds.AngleMaximumDegrees ||
                !double.IsFinite(phase.MaximumRawNormalLengthChange) || phase.MaximumRawNormalLengthChange < 0)
            {
                throw new InvalidOperationException("Direct preparation has incomplete or out-of-policy geometry.");
            }
        }
        if (WorldErrors.Any(static value => !double.IsFinite(value) || value < 0))
        {
            throw new InvalidOperationException("Direct preparation has incomplete native world observations.");
        }
    }
}
