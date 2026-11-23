// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Completes native animation geometry evidence before a writer can publish any retained clip.</summary>
/// <remarks>
///     Source and destination use the same stored-Float32 output time. Narrowing a proof window does
///     not change keys. Only a failed singleton comparison requests new native samples; accepted evidence is
///     discarded for a clip whose factors change. Source work and geometry visits never reset on retries.
/// </remarks>
internal static class ModelGltfGranny2AnimationConversion
{
    private const int MaximumRefinementBatchKeys = ModelGltfGranny2RefinementDiscovery.MaximumRequests;

    /// <summary>Certifies rest and every actual geometry clip, refining native keys only when required.</summary>
    /// <param name="plan">Original source, immutable draw maps and initial candidate factors.</param>
    /// <param name="derived">Actual destination geometry, helper topology and initial emitted channels.</param>
    /// <param name="map">Exact original-to-prepared clip correspondence.</param>
    /// <param name="token">Cancels every attempt, native resample and completed result.</param>
    /// <returns>Final destination, its matching factor owners and complete rest/clip fidelity rows.</returns>
    /// <exception cref="NotSupportedException">A complete clip or its bounded refinement cannot be certified.</exception>
    /// <remarks>
    ///     Only the issuing writer's internal <see cref="ModelGlbWriter.UnverifiedGranny2Diagnostic" /> test seam
    ///     turns a refused clip measurement into Degraded unverified rows instead; product writers never set it.
    /// </remarks>
    internal static (ModelDocument Document, ModelGltfGrannySrtPlan Factors, IReadOnlyList<ModelFidelityRow> Rows)
        Apply(ModelGlbPlan plan, ModelDocument derived, ModelGltfAnimationMap map, CancellationToken token)
    {
        var context = new ModelGltfGranny2StaticEvidence(plan, derived, token);
        try
        {
            return ApplyCore(plan, derived, map, context, token);
        }
        catch (Exception failure) when (failure is OperationCanceledException or NotSupportedException)
        {
            if (!failure.Data.Contains(ModelGltfHierarchyProgress.DataKey))
            {
                context.Progress.Attach(failure);
            }

            throw;
        }
    }

    /// <summary>Completes the original rest and clip traversal inside one cancellation-context boundary.</summary>
    private static (ModelDocument Document, ModelGltfGrannySrtPlan Factors, IReadOnlyList<ModelFidelityRow> Rows)
        ApplyCore(ModelGlbPlan plan, ModelDocument derived, ModelGltfAnimationMap map,
            ModelGltfGranny2StaticEvidence context, CancellationToken token)
    {
        var normals = new ModelGltfGranny2NormalCorrection(plan, context.ChargeRefinementWork, token);
        derived = normals.Prepare(derived, map, token);
        context.NormalCorrection = normals;
        var rows = new List<ModelFidelityRow>(context.MeasureRest(derived, token));
        var factors = plan.GrannySrt;
        for (var clip = 0; clip < plan.Document.Animations.Count; clip++)
        {
            context.Progress.Begin(clip, null, 0);
            token.ThrowIfCancellationRequested();
            if (map.PreparedIndex(clip) is not { } prepared)
            {
                if (ModelGltfTransformChannels.HasStandardPlayback(plan.Document.Animations[clip], token))
                {
                    throw new NotSupportedException(
                        "An original geometry clip has no destination animation; partial clip publication is refused.");
                }

                continue;
            }

            float[]? representedRequests = null;
            while (true)
            {
                context.Progress.Begin(clip, null, 0);
                token.ThrowIfCancellationRequested();
                var keys = new SortedSet<float>();
                var nativeTracks = factors.Tracks.Where(track => track.AnimationIndex == clip &&
                                                                 track.Source.Granny2Srt is not null &&
                                                                 ModelGltfGrannySrtAnimation.CanRefineNativeTrack(
                                                                     track, context.ChargeRefinementWork, token))
                    .ToArray();
                ModelGltfGranny2GeometryWindow bounds;
                try
                {
                    bounds = MeasureClip(plan, derived, map, context, normals, clip, prepared, nativeTracks, keys,
                        representedRequests, token);
                }
                catch (NotSupportedException failure) when (plan.Environment is ModelGlbEnvironment
                                                            {
                                                                Owner.UnverifiedGranny2Diagnostic: true
                                                            })
                {
                    // Internal test seam only: this clip keeps its consistent destination and factors, and later
                    // clips are measured normally.
                    rows.AddRange(UnverifiedRows(context, clip, failure, plan.Options.Scale));
                    break;
                }

                if (keys.Count == 0)
                {
                    rows.AddRange(Rows(clip, bounds, plan.Options.Scale));
                    break;
                }

                context.Progress.Begin(clip, null, 0);
                context.Progress.SetStage("refinement");
                var requestedTimes = keys.ToArray();
                factors = ModelGltfGrannySrtAnimation.Refine(factors, plan.Document, clip,
                    requestedTimes, token, context.ChargeRefinementWork, plan.GrannySrt, normals.RetainedBytes);
                context.Progress.SetStage("destination");
                derived = ModelGltfLowering.WithAnimation(plan, derived, factors, map, clip, token);
                normals.UpdateFactors(factors, token);
                derived = normals.WithClip(derived, map, clip, requestedTimes, token);
                representedRequests = requestedTimes;
                context.Progress.RefinementCompleted();
            }
        }

        context.Progress.SetStage("completion");
        context.Progress.LocateNode(null);
        token.ThrowIfCancellationRequested();
        return (derived, factors, rows.AsReadOnly());
    }

    /// <summary>Test seam only: snapshots a refused clip and resolves its planned rows as labelled unverified rows.</summary>
    /// <param name="context">The persistent evidence owner whose progress describes the refusal.</param>
    /// <param name="clip">The original clip whose measurement was refused.</param>
    /// <param name="failure">The original refusal, rethrown unchanged when it cannot be quoted within the row text limit.</param>
    /// <param name="scale">The output scale of the fixed position allowance.</param>
    /// <returns>Three Degraded rows quoting the refusal; none records an observed value within its limit.</returns>
    private static IReadOnlyList<ModelFidelityRow> UnverifiedRows(ModelGltfGranny2StaticEvidence context, int clip,
        NotSupportedException failure, double scale)
    {
        // Attached before the next Begin clears the declined values that the rows quote.
        context.Progress.Attach(failure);
        var rows = ModelGltfUnverifiedDiagnostic.ClipRows(clip, failure, scale);
        if (rows is null)
        {
            ExceptionDispatchInfo.Throw(failure);
        }

        return rows;
    }

    /// <summary>
    ///     Visits gap-free clip windows until completion or a bounded batch of failed native sample positions needs
    ///     repair.
    /// </summary>
    /// <param name="plan">Source-bound output allowances.</param>
    /// <param name="derived">Current actual destination.</param>
    /// <param name="map">Original and prepared identities.</param>
    /// <param name="context">Persistent evidence/work owner.</param>
    /// <param name="normals">Exact destination-only normal correction and independent refinement knots.</param>
    /// <param name="clip">Original clip index.</param>
    /// <param name="prepared">Matching destination clip index.</param>
    /// <param name="nativeTracks">
    ///     Repairable candidate factors with their actual native sampling times; invariant owners are
    ///     excluded.
    /// </param>
    /// <param name="keys">Receives only native refinement requests; any request invalidates this pass's aggregate.</param>
    /// <param name="representedRequests">Previous regenerated request batch, or null before the first clip attempt.</param>
    /// <param name="token">Cancels window traversal.</param>
    /// <returns>Maxima of accepted windows, publishable only when no keys were requested.</returns>
    /// <remarks>
    ///     A full request batch abandons pending windows and provisional maxima. The caller repairs the
    ///     candidate and retries the complete original clip under the same cumulative work budget.
    /// </remarks>
    [SuppressMessage("Sonar", "S107", Justification =
        "The coordinator passes original identity, actual destination and persistent evidence separately to prevent source/candidate substitution.")]
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact Float32 extent representability prevents an unproved omitted or extended playback interval.")]
    private static ModelGltfGranny2GeometryWindow MeasureClip(ModelGlbPlan plan, ModelDocument derived,
        ModelGltfAnimationMap map, ModelGltfGranny2StaticEvidence context,
        ModelGltfGranny2NormalCorrection normals, int clip, int prepared,
        IReadOnlyList<ModelGltfGrannySrtTrack> nativeTracks, SortedSet<float> keys,
        IReadOnlyList<float>? representedRequests, CancellationToken token)
    {
        context.Progress.SetStage("partition");
        var extent = ModelGltfGrannySrtInput.Window(plan.Document.Animations[clip], token).Seconds;
        var stop = (float)extent;
        if (!double.IsFinite(extent) || !((double)stop).Equals(extent))
        {
            throw new NotSupportedException(
                "Native geometry conversion requires an exact stored-Float32 complete output extent.");
        }

        var total = new ModelGltfGranny2GeometryWindow(clip, prepared, 0, stop, 0, 0, 0);
        var partition = ModelGltfGranny2AnimationPartition.Prepare(derived.Animations[prepared], stop,
            context.ChargeRefinementWork, token);
        var measurements = new ModelGltfGranny2ClipMeasurements(context, derived, map, clip);
        Func<float, bool> requestIfFailed = point =>
        {
            context.Progress.Begin(clip, (point, point), 0);
            var singleton = measurements.MeasureDiscoveryPoint(point, token);
            if (singleton is not null && Admitted(singleton, plan.Options.Scale))
            {
                return false;
            }

            if (!RequestKey(nativeTracks, point, keys, normals.CanRefine(prepared, point, token), token))
            {
                return false;
            }

            context.Progress.RequestedKey();
            return true;
        };
        // Preflight checks whether existing candidate keys can pass before requesting more nearby samples.
        // These isolated probes produce no accepted windows; all geometry still requires the full proof below.
        if (ModelGltfGranny2RefinementDiscovery.Preflight(stop, representedRequests, requestIfFailed,
                context.ChargeRefinementWork, token))
        {
            return total;
        }

        var discovered = ModelGltfGranny2RefinementDiscovery.Collect(partition.Windows(token), requestIfFailed,
            context.ChargeRefinementWork, token);
        if (discovered != 0)
        {
            return total;
        }

        foreach (var initial in partition.Windows(token))
        {
            var pending = new Stack<(float First, float Last)>();
            pending.Push(initial);
            while (pending.TryPop(out var window))
            {
                context.Progress.Begin(clip, window, pending.Count);
                token.ThrowIfCancellationRequested();
                ModelGltfGranny2GeometryWindow? measured = null;
                NotSupportedException? failure = null;
                try
                {
                    measured = measurements.Measure(window.First, window.Last, pending.Count, token);
                }
                catch (NotSupportedException error)
                {
                    failure = error;
                }

                if (measured is not null && Admitted(measured, plan.Options.Scale))
                {
                    total = Accumulate(total, measured);
                    context.Progress.Accepted();
                    continue;
                }

                if (failure is null)
                {
                    context.Progress.Refined("Native geometry window exceeds its fixed allowance.");
                }
                else
                {
                    context.Progress.Refined(failure);
                }

                if (!ModelGltfHierarchyWindows.TryRefine(window, out var left, out var right))
                {
                    if (failure is not null)
                    {
                        throw failure;
                    }

                    if (RequestKey(nativeTracks, window.First, keys, normals.CanRefine(prepared, window.First, token),
                            token))
                    {
                        context.Progress.RequestedKey();
                    }

                    if (keys.Count >= MaximumRefinementBatchKeys)
                    {
                        return total;
                    }

                    continue;
                }

                // An interior point distinguishes independent interval slack from actual candidate error.
                // Only an adjacent-Float32 left child is identical to this complete singleton proof.
                // A finite early decline supplies no evidence and requests the same absent native key.
                var point = left.Last;
                var singleton = measurements.Measure(point, point, pending.Count, token);
                if (singleton is null || !Admitted(singleton, plan.Options.Scale))
                {
                    if (RequestKey(nativeTracks, point, keys, normals.CanRefine(prepared, point, token), token))
                    {
                        context.Progress.RequestedKey();
                    }

                    if (keys.Count >= MaximumRefinementBatchKeys)
                    {
                        return total;
                    }

                    continue;
                }

                pending.Push(right);
                if (left.First.Equals(left.Last))
                {
                    total = Accumulate(total, singleton);
                    context.Progress.Accepted();
                }
                else
                {
                    pending.Push(left);
                }
            }

            context.Progress.Begin(clip, null, 0);
            context.Progress.SetStage("partition");
        }

        return total;
    }

    /// <summary>Retains only complete admitted evidence; the caller discards all maxima when any native key is requested.</summary>
    private static ModelGltfGranny2GeometryWindow Accumulate(ModelGltfGranny2GeometryWindow total,
        ModelGltfGranny2GeometryWindow measured)
    {
        return total with
        {
            MaximumPositionError = Math.Max(total.MaximumPositionError, measured.MaximumPositionError),
            MaximumNormalErrorDegrees = Math.Max(total.MaximumNormalErrorDegrees, measured.MaximumNormalErrorDegrees),
            MaximumRawNormalLengthChange =
            Math.Max(total.MaximumRawNormalLengthChange, measured.MaximumRawNormalLengthChange)
        };
    }

    /// <summary>Checks fixed published position/direction allowances and requires finite separately reported amplitude loss.</summary>
    private static bool Admitted(ModelGltfGranny2GeometryWindow value, double scale)
    {
        return double.IsFinite(value.MaximumPositionError) && value.MaximumPositionError <= .0005 * scale &&
               double.IsFinite(value.MaximumNormalErrorDegrees) &&
               value.MaximumNormalErrorDegrees <= ModelGltfHierarchyDirections.MaximumDegrees &&
               double.IsFinite(value.MaximumRawNormalLengthChange);
    }

    /// <summary>Requests an absent native key on a repairable track or refuses a point with no eligible resampling target.</summary>
    /// <param name="tracks">Repairable factors retaining original native sampling times separately from factor-inserted keys.</param>
    /// <param name="seconds">Failed singleton output time.</param>
    /// <param name="keys">Bounded shared refinement batch.</param>
    /// <param name="normalSampleAbsent">Whether the exact correction owner can repair this point with a new normal sample.</param>
    /// <param name="token">Cancels target/channel scans.</param>
    /// <returns>Whether this pass added a distinct request, rather than revisiting an already requested point.</returns>
    private static bool RequestKey(IReadOnlyList<ModelGltfGrannySrtTrack> tracks, float seconds,
        SortedSet<float> keys, bool normalSampleAbsent, CancellationToken token)
    {
        var absent = normalSampleAbsent;
        foreach (var track in tracks)
        {
            token.ThrowIfCancellationRequested();
            if (!Contains(track.Factors.Input.Times, seconds))
            {
                absent = true;
            }
        }

        if (!absent)
        {
            throw new NotSupportedException(
                "Native animation geometry exceeds its allowance with no absent native sample on a noninvariant candidate; further native resampling is unavailable.");
        }

        if (keys.Count >= ModelGltfAnimatedAffineConversion.MaximumKeys)
        {
            throw new NotSupportedException("Native animation refinement exceeds 65,536 requested keys.");
        }

        token.ThrowIfCancellationRequested();
        return keys.Add(seconds);
    }

    /// <summary>Finds an exact stored native sample in ordered candidate input keys without scanning factor-inserted keys.</summary>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only identical stored output keys establish that native resampling cannot repair this singleton comparison.")]
    private static bool Contains(IReadOnlyList<float> times, float seconds)
    {
        var first = 0;
        var last = times.Count - 1;
        while (first <= last)
        {
            var middle = first + (last - first) / 2;
            if (times[middle].Equals(seconds))
            {
                return true;
            }

            if (times[middle] < seconds)
            {
                first = middle + 1;
            }
            else
            {
                last = middle - 1;
            }
        }

        return false;
    }

    /// <summary>Reserves or completes the same original-clip feature IDs, with amplitude loss distinct from directional error.</summary>
    /// <param name="clip">Original animation index, never a display name or output ordinal.</param>
    /// <param name="bounds">Complete accepted window maxima, or null during admission.</param>
    /// <param name="scale">Output scale used only for completed position allowance.</param>
    /// <returns>Three immutable planned or completed rows; no rendered-pixel or lighting claim.</returns>
    internal static IEnumerable<ModelFidelityRow> Rows(int clip, ModelGltfGranny2GeometryWindow? bounds, double scale)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, clip);
        yield return new ModelFidelityRow(target, "transform/granny2-animated-position",
            bounds is null ? null : ModelFidelityOutcome.Approximated, "granny2.animated-position",
            "Every retained placement over the complete stored-Float32 playback interval compares original native worlds, palettes and skin stores with actual emitted helper channels and destination point arithmetic. Generated normal-only morphs have zero position deltas. No clip, selector interval or failed window is omitted; authored morphs and rendered pixels require separate evidence.",
            bounds is null
                ? null
                : new ModelFidelityBounds("complete clip output-position displacement", "output-coordinate units",
                    .0005 * scale, bounds.MaximumPositionError));
        yield return new ModelFidelityRow(target, "transform/granny2-animated-normal",
            bounds is null ? null : ModelFidelityOutcome.Approximated, "granny2.animated-normal",
            "Every retained authored direction over the complete stored-Float32 playback interval compares original forward native normal stores with actual destination generated-normal morphs, inverse-transpose and normalization under the declared binary32 profile. Undefined and singular domains are refused; lighting and pixels remain unverified.",
            bounds is null
                ? null
                : new ModelFidelityBounds("complete clip normal direction", "degrees",
                    ModelGltfHierarchyDirections.MaximumDegrees, bounds.MaximumNormalErrorDegrees));
        ModelFidelityOutcome? amplitude = null;
        if (bounds is not null)
        {
            amplitude = bounds.MaximumRawNormalLengthChange > 0
                ? ModelFidelityOutcome.Degraded
                : ModelFidelityOutcome.Converted;
        }

        yield return new ModelFidelityRow(target, "transform/granny2-animated-normal-length", amplitude,
            "granny2.animated-normal-length",
            "Standard direction normalization loses original raw forward normal amplitude. This separately bounded document-space length-to-unit difference includes enclosure slack and does not establish equivalent native lighting.",
            bounds is null
                ? null
                : new ModelFidelityBounds("raw source document-space normal length versus unit length", "length", 0,
                    bounds.MaximumRawNormalLengthChange));
    }
}
