// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Covers true rest and every original clip using complete, caller-qualified geometry windows.</summary>
/// <remarks>
/// A non-null query result must already meet the writer's scaled position and normal policies for every original
/// placement and vertex. This coordinator verifies correspondence and finite fields, not the geometry proof itself.
/// Null requests subdivision; exceptions are never converted into refinable results. Closed children overlap at
/// their exact Float32 midpoint. Only accepted windows contribute maxima, and no source or candidate keys change.
/// </remarks>
internal static class BlendDirectRigCoverage
{
    /// <summary>Aggregate query attempts across rest, all clips and all rejected windows.</summary>
    internal const int MaximumQueries = SceneSourcePoseBounds.MaximumWorkItems;

    /// <summary>The existing native hierarchy's bounded pending-window allowance.</summary>
    private const int MaximumPendingWindows = 192;

    /// <summary>Maximum original clips admitted by the direct action representation.</summary>
    private const int MaximumClips = 65_536;

    /// <summary>Structured context added only to refusals created by this coordinator.</summary>
    internal const string RefusalDataPrefix = "Slfx77.Multitool.BlenderDirectCoverage.";

    /// <summary>Returns complete ordered rest/clip bounds, or throws without publishing partial coverage.</summary>
    /// <param name="document">The immutable source whose original clip order and extents are retained.</param>
    /// <param name="measure">Complete source-bound geometry query; null means this whole window is not yet admitted.</param>
    /// <param name="token">Cancels before and after every query and before final publication.</param>
    /// <returns>True rest followed by each original clip, with maxima over its complete accepted cover.</returns>
    internal static IReadOnlyList<BlendNativeSceneGeometryPhase> Analyze(ModelDocument document,
        Func<int?, float, float, CancellationToken, BlendNativeSceneGeometryPhase?> measure, CancellationToken token)
    {
        return Analyze(document, measure, MaximumQueries, null, token);
    }

    /// <summary>Runs the same traversal on the existing single-worker bounded-grant scheduler.</summary>
    /// <remarks>The query must separately charge or bound its own geometry work; one coverage charge counts one query.</remarks>
    /// <param name="document">The immutable original document.</param>
    /// <param name="measure">The complete source-bound query, executed on one retained worker.</param>
    /// <param name="token">The unchanged complete-write cancellation/deadline.</param>
    /// <param name="maximumQueries">An optional lower aggregate query allowance, never above the production maximum.</param>
    /// <param name="sliceWork">The existing scheduler's finite grant size.</param>
    /// <returns>Complete ordered phase bounds after the worker retires.</returns>
    internal static Task<IReadOnlyList<BlendNativeSceneGeometryPhase>> AnalyzeAsync(ModelDocument document,
        Func<int?, float, float, CancellationToken, BlendNativeSceneGeometryPhase?> measure, CancellationToken token,
        int maximumQueries = MaximumQueries, int sliceWork = BlendNativePreparationBatches.DefaultSliceWork)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(measure);
        return BlendNativePreparationBatches.RunAsync(batches =>
            Analyze(document, measure, maximumQueries, batches.Charge, batches.Token), token, sliceWork);
    }

    /// <summary>Allows an existing work owner to charge coverage visits and lower the whole-run allowance.</summary>
    /// <param name="document">The immutable original document.</param>
    /// <param name="measure">The complete source-bound geometry query.</param>
    /// <param name="maximumQueries">A positive whole-run allowance no greater than MaximumQueries.</param>
    /// <param name="chargeWork">Existing batch/ledger charge, or null; invoked before each query.</param>
    /// <param name="token">Cancels work and publication.</param>
    /// <returns>Complete original phases, never a partial prefix.</returns>
    internal static IReadOnlyList<BlendNativeSceneGeometryPhase> Analyze(ModelDocument document,
        Func<int?, float, float, CancellationToken, BlendNativeSceneGeometryPhase?> measure,
        int maximumQueries, Action<int>? chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(measure);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumQueries, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumQueries, MaximumQueries);
        token.ThrowIfCancellationRequested();
        if (document.Animations.Count > MaximumClips)
        {
            throw SceneBoundResourceFailure.Create("Direct coverage exceeds the bounded original clip domain.");
        }

        var durations = new float[document.Animations.Count];
        for (var clip = 0; clip < durations.Length; clip++)
        {
            token.ThrowIfCancellationRequested();
            var duration = BlendAnimationAdmission.Duration(document.Animations[clip], token);
            if (!float.IsFinite(duration) || duration < 0 || duration > BlendAnimationAdmission.MaximumDurationSeconds)
            {
                throw new NotSupportedException("Direct coverage requires a finite admitted original clip extent.");
            }
            durations[clip] = duration;
        }

        var queries = 0;
        var rest = Query(null, 0, 0, measure, ref queries, maximumQueries, chargeWork, token);
        if (rest is null)
        {
            throw Refusal("rest", null, 0, 0, queries, false);
        }
        RequirePhase(rest, null, null);
        var phases = new BlendNativeSceneGeometryPhase[durations.Length + 1];
        phases[0] = rest;
        var pending = new Stack<(float First, float Last)>(MaximumPendingWindows);
        for (var clip = 0; clip < durations.Length; clip++)
        {
            token.ThrowIfCancellationRequested();
            var maximum = new Accumulator();
            pending.Push((0, durations[clip]));
            while (pending.TryPop(out var interval))
            {
                var phase = Query(clip, interval.First, interval.Last, measure, ref queries, maximumQueries,
                    chargeWork, token);
                if (phase is not null)
                {
                    RequirePhase(phase, clip, rest.VertexCount);
                    maximum.Include(phase);
                    continue;
                }

                if (interval.First == interval.Last)
                {
                    throw Refusal("point", clip, interval.First, interval.Last, queries, false);
                }
                if (MathF.BitIncrement(interval.First) >= interval.Last)
                {
                    // Endpoint samples cannot replace a refused closed interval, even at adjacent stored times.
                    throw Refusal("adjacent-window", clip, interval.First, interval.Last, queries, false);
                }
                var middle = (float)(((double)interval.First + interval.Last) * .5);
                if (middle <= interval.First || middle >= interval.Last || pending.Count > MaximumPendingWindows - 2)
                {
                    throw Refusal("pending-windows", clip, interval.First, interval.Last, queries, true);
                }
                pending.Push((middle, interval.Last));
                pending.Push((interval.First, middle));
            }
            phases[clip + 1] = maximum.Complete(clip, rest.VertexCount);
        }
        token.ThrowIfCancellationRequested();
        return Array.AsReadOnly(phases);
    }

    /// <summary>Charges every attempted window once, retaining failures and cancellation without retry.</summary>
    private static BlendNativeSceneGeometryPhase? Query(int? clip, float first, float last,
        Func<int?, float, float, CancellationToken, BlendNativeSceneGeometryPhase?> measure, ref int queries,
        int maximumQueries, Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (queries == maximumQueries)
        {
            throw Refusal("query-budget", clip, first, last, queries, true);
        }
        chargeWork?.Invoke(1);
        token.ThrowIfCancellationRequested();
        queries++;
        var result = measure(clip, first, last, token);
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Refuses substituted or incomplete phase rows; geometry policy remains the query's obligation.</summary>
    private static void RequirePhase(BlendNativeSceneGeometryPhase phase, int? clip, int? vertices)
    {
        if (phase.AnimationIndex != clip || phase.VertexCount < 0 ||
            (vertices is { } count && phase.VertexCount != count) ||
            !double.IsFinite(phase.MaximumPositionError) || phase.MaximumPositionError < 0 ||
            !double.IsFinite(phase.MaximumNormalErrorDegrees) || phase.MaximumNormalErrorDegrees is < 0 or > 180 ||
            !double.IsFinite(phase.MaximumRawNormalLengthChange) || phase.MaximumRawNormalLengthChange < 0 ||
            phase.UndefinedZeroNormalCount < 0 || phase.UndefinedZeroNormalCount > phase.VertexCount)
        {
            throw new InvalidDataException("Direct coverage received a foreign, incomplete or nonfinite geometry phase.");
        }
    }

    /// <summary>Preserves machine-readable refusal context without manufacturing a partial phase result.</summary>
    private static NotSupportedException Refusal(string reason, int? clip, float first, float last, int queries,
        bool resource)
    {
        var phase = clip?.ToString(CultureInfo.InvariantCulture) ?? "rest";
        var message = string.Create(CultureInfo.InvariantCulture,
            $"Direct geometry coverage refused {reason} in phase {phase}, window [{first:R}, {last:R}] seconds after {queries} queries.");
        var failure = resource ? SceneBoundResourceFailure.Create(message) : new NotSupportedException(message);
        failure.Data[RefusalDataPrefix + "Reason"] = reason;
        failure.Data[RefusalDataPrefix + "Phase"] = clip ?? -1;
        failure.Data[RefusalDataPrefix + "StartSeconds"] = first;
        failure.Data[RefusalDataPrefix + "StopSeconds"] = last;
        failure.Data[RefusalDataPrefix + "Queries"] = queries;
        return failure;
    }

    /// <summary>Scalar maxima from accepted complete windows only; no window evidence or key arrays are retained.</summary>
    private struct Accumulator
    {
        private bool _seen;
        private double _position;
        private double _angle;
        private double _length;
        private int _zeros;

        /// <summary>Merges one complete accepted window without summing repeated vertices at shared endpoints.</summary>
        internal void Include(BlendNativeSceneGeometryPhase phase)
        {
            _seen = true;
            _position = Math.Max(_position, phase.MaximumPositionError);
            _angle = Math.Max(_angle, phase.MaximumNormalErrorDegrees);
            _length = Math.Max(_length, phase.MaximumRawNormalLengthChange);
            _zeros = Math.Max(_zeros, phase.UndefinedZeroNormalCount);
        }

        /// <summary>Publishes one phase only after its pending-window stack was completely drained.</summary>
        internal readonly BlendNativeSceneGeometryPhase Complete(int clip, int vertices)
        {
            if (!_seen)
            {
                throw new InvalidOperationException("Direct coverage omitted an original clip.");
            }
            return new BlendNativeSceneGeometryPhase(clip, vertices, _position, _angle, _length, _zeros);
        }
    }
}
