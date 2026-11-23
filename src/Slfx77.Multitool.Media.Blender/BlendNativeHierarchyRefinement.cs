// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Restarts one original phase after native resampling while retaining the complete-scene budget.</summary>
/// <remarks>
///     Only complete covering windows enter the result. Point probes decide whether to add source
///     samples; they never replace between-key evidence. Sibling failures share a bounded batch, and charged
///     work limits how long useful keys wait behind further traversal. The callback owns independent geometry obligations.
/// </remarks>
internal static class BlendNativeHierarchyRefinement
{
    private const int MaximumPendingWindows = 192;

    private const int MaximumRefinementBatchKeys = 64;

    // A scheduling slice within the existing persistent allowance, not an additional work budget.
    private const int MaximumDeferredWork = SceneSourcePoseBounds.MaximumWorkItems / 64;

    /// <summary>Publishes maxima for one complete phase only after every final candidate window is accepted.</summary>
    /// <param name="owner">Existing source, preparation and persistent budget owner.</param>
    /// <param name="index">Original clip index, or independent true rest.</param>
    /// <param name="acceptWindow">Complete window obligations, also queried provisionally at diagnostic points.</param>
    /// <param name="beginPhase">Resets caller-owned provisional phase evidence before every attempt.</param>
    /// <param name="errors">Receives the successful phase's maxima, preserving earlier complete phases.</param>
    /// <param name="accepted">Receives only final covering-window counts.</param>
    /// <param name="token">Cancels all attempts and publication.</param>
    internal static long VisitPhase(BlendNativeHierarchyPreparation owner, int? index,
        Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow,
        Action<int?> beginPhase, double[] errors, ref int accepted, CancellationToken token)
    {
        var work = new BlendNativeRefinementWorkContext(owner, index);
        // This one entry lives only for this original phase. Destination candidates and all accepted
        // hierarchy/geometry aggregates are still rebuilt after every native-key revision.
        SceneSourcePoseEnclosure? wholePhaseSource = null;
        try
        {
            while (true)
            {
                work.BeginAttempt();
                token.ThrowIfCancellationRequested();
                var revision = owner.NativeRevision;
                beginPhase(index);
                token.ThrowIfCancellationRequested();
                owner.RequireNativeRevision(revision);
                var phase = owner.PreparePhase(index, wholePhaseSource, token);
                owner.RequireNativeRevision(revision);
                work.Enter(BlendNativeRefinementWorkContext.Stage.AggregationOther);
                var maxima = new double[errors.Length];
                var attempt = VisitAttempt(owner, phase, revision, acceptWindow, maxima, work, token);
                wholePhaseSource = phase.WholePhaseSource;
                if (attempt is null)
                {
                    continue;
                }

                work.Enter(BlendNativeRefinementWorkContext.Stage.AggregationOther);
                owner.ChargeWork(errors.Length);
                token.ThrowIfCancellationRequested();
                owner.RequireNativeRevision(revision);
                for (var node = 0; node < errors.Length; node++)
                {
                    errors[node] = Math.Max(errors[node], maxima[node]);
                }

                accepted = checked(accepted + attempt.Value);
                return revision;
            }
        }
        catch (Exception failure) when (work.RecordFailure(failure))
        {
            // The diagnostic filter always declines; its own failure also leaves the original exception untouched.
            throw;
        }
    }

    /// <summary>Returns the accepted covering count, or null after new native keys invalidate this whole attempt.</summary>
    private static int? VisitAttempt(BlendNativeHierarchyPreparation owner, BlendNativeHierarchyPhase phase,
        long revision, Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow,
        double[] maxima, BlendNativeRefinementWorkContext work, CancellationToken token)
    {
        var pending = new Stack<(float First, float Last)>(MaximumPendingWindows);
        pending.Push((0, phase.PlaybackDurationSeconds));
        var accepted = 0;
        var requested = new List<float>();
        var firstRequestedAtWork = 0L;
        work.SetQueueCounts(pending.Count, requested.Count);
        while (pending.TryPop(out var interval))
        {
            work.SetInterval(interval.First, interval.Last, pending.Count, requested.Count);
            token.ThrowIfCancellationRequested();
            if (requested.Count != 0 && (requested.Count >= MaximumRefinementBatchKeys ||
                                         owner.WorkItems - firstRequestedAtWork >= MaximumDeferredWork))
            {
                owner.RequireNativeRevision(revision);
                work.Enter(BlendNativeRefinementWorkContext.Stage.NativeRefinement);
                phase.ReleaseOptionalClockCells();
                owner.RefineNative(phase.AnimationIndex, requested, phase.RetainedBytes, token);
                return null;
            }

            owner.ChargeWork(1);
            work.Enter(BlendNativeRefinementWorkContext.Stage.IntervalEnclosure);
            var window = BlendNativeHierarchyPreparation.TryEnclose(phase, interval.First, interval.Last,
                out var enclosureFailure, token);
            if (enclosureFailure is not null && interval.First < interval.Last)
            {
                work.SetEnclosureFailure(enclosureFailure);
            }

            work.Enter(BlendNativeRefinementWorkContext.Stage.GeometryCallback);
            if (window is not null && Accept(owner, phase, revision, acceptWindow, window, token))
            {
                work.Enter(BlendNativeRefinementWorkContext.Stage.AggregationOther);
                Include(owner, window, maxima, token);
                accepted++;
                continue;
            }

            var adjacent = MathF.BitIncrement(interval.First) >= interval.Last;
            // Prefer an already emitted native key after parent rejection. Arbitrary dyadic splits can
            // repeatedly straddle the same stored chord boundary and keep the paired motion proof unavailable.
            // The original singleton check still detects an irreducible failure at an existing source key.
            work.Enter(BlendNativeRefinementWorkContext.Stage.AggregationOther);
            var point = adjacent
                ? interval.First
                : phase.FindNativeKeySplit(interval.First, interval.Last, token) ??
                  (float)(((double)interval.First + interval.Last) * .5);
            // Singleton execution failures propagate; subdividing time cannot repair undefined source execution.
            work.SetPoint(point);
            var probe = phase.Enclose(point, point, token);
            work.Enter(BlendNativeRefinementWorkContext.Stage.GeometryCallback);
            if (!Accept(owner, phase, revision, acceptWindow, probe, token))
            {
                work.Enter(BlendNativeRefinementWorkContext.Stage.AggregationOther);
                Request(owner, requested, point, ref firstRequestedAtWork, token);
                work.SetQueueCounts(pending.Count, requested.Count);
                continue;
            }

            work.Enter(BlendNativeRefinementWorkContext.Stage.AggregationOther);
            if (adjacent)
            {
                Include(owner, probe, maxima, token);
                accepted++;
#pragma warning disable S1244 // Only identical stored endpoints form one singleton; adjacent Float32 values remain distinct.
                if (interval.First.Equals(interval.Last))
                {
                    continue;
                }
#pragma warning restore S1244
                work.SetPoint(interval.Last);
                var last = phase.Enclose(interval.Last, interval.Last, token);
                work.Enter(BlendNativeRefinementWorkContext.Stage.GeometryCallback);
                if (!Accept(owner, phase, revision, acceptWindow, last, token))
                {
                    work.Enter(BlendNativeRefinementWorkContext.Stage.AggregationOther);
                    Request(owner, requested, interval.Last, ref firstRequestedAtWork, token);
                    work.SetQueueCounts(pending.Count, requested.Count);
                    continue;
                }

                // These two singleton windows cover every representable source output time in the interval.
                work.Enter(BlendNativeRefinementWorkContext.Stage.AggregationOther);
                Include(owner, last, maxima, token);
                accepted++;
                continue;
            }

            if (point <= interval.First || point >= interval.Last || pending.Count > MaximumPendingWindows - 2)
            {
                throw SceneBoundResourceFailure.Create(
                    "Native Blender key refinement exceeds its pending-window allowance.");
            }

            pending.Push((point, interval.Last));
            pending.Push((interval.First, point));
            work.SetQueueCounts(pending.Count, requested.Count);
        }

        owner.RequireNativeRevision(revision);
        if (requested.Count != 0)
        {
            work.Enter(BlendNativeRefinementWorkContext.Stage.NativeRefinement);
            phase.ReleaseOptionalClockCells();
            owner.RefineNative(phase.AnimationIndex, requested, phase.RetainedBytes, token);
            return null;
        }

        return accepted;
    }

    /// <summary>Collects sibling failures and starts their bounded wait for the next native resampling batch.</summary>
    private static void Request(BlendNativeHierarchyPreparation owner, List<float> requested, float seconds,
        ref long firstRequestedAtWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        owner.ChargeWork(1);
        if (requested.Count >= SceneGranny2AnimationSampling.MaximumKeys)
        {
            throw SceneBoundResourceFailure.Create(
                "Native Blender refinement exceeds its failed-point batch allowance.");
        }

        if (requested.Count == 0)
        {
            firstRequestedAtWork = owner.WorkItems;
        }

        requested.Add(seconds);
    }

    /// <summary>Keeps callback failures, cancellation and candidate replacement outside subdivision handling.</summary>
    private static bool Accept(BlendNativeHierarchyPreparation owner, BlendNativeHierarchyPhase phase, long revision,
        Func<int?, float, float, BlendNativeHierarchyWindow, bool> acceptWindow,
        BlendNativeHierarchyWindow window, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var result = acceptWindow(phase.AnimationIndex, window.SourcePose.StartSeconds,
            window.SourcePose.StopSeconds, window);
        token.ThrowIfCancellationRequested();
        owner.RequireNativeRevision(revision);
        return result;
    }

    /// <summary>Merges only an accepted covering window into this attempt's private complete-node aggregate.</summary>
    private static void Include(BlendNativeHierarchyPreparation owner, BlendNativeHierarchyWindow window,
        double[] maxima, CancellationToken token)
    {
        owner.ChargeWork(maxima.Length);
        for (var node = 0; node < maxima.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            maxima[node] = Math.Max(maxima[node], window.Hierarchy[node].MaximumAbsoluteComponentError);
        }
    }
}
