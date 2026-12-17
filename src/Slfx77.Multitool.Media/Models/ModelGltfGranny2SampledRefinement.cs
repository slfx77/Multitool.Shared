// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Refines the LINEAR factor keys of the Granny 2 tracks of one clip that have no exact TRS form, by sampled
///     error against their native matrices, and reports the clip in one row.
/// </summary>
/// <remarks>
///     <para>
///         A track the exact span conversion cannot take (animated scale or shear, a clock, a held or repeated curve,
///         a blend near zero, a failed self-check) keeps LINEAR factor keys. Each pass measures the clip's such
///         tracks (<see cref="ModelGltfGranny2SampledMeasurement" />). An interval whose largest deviation e exceeds
///         the allowance a is cut into min(64, ceil(sqrt(e / (0.8 a)))) equal Float32 pieces, since the sag of a
///         smooth curve falls with the square of the piece count. The new times go into every such track of the clip,
///         so the clip has one refined time set; each track is sampled natively there and factored again exactly as
///         at its native keys.
///     </para>
///     <para>
///         At most eight passes run, and a clip holds at most 8,000 distinct key instants, its source key times
///         included, so that its saved-pose schedule stays within 2^18 times. When the new times do not fit, the
///         intervals with the largest deviation are kept, the clip is exhausted and that pass is the last. A pass
///         that a resource bound or a non-finite sample stops is undone. Work refused by the caller's accounting
///         propagates. The row (<see cref="ModelGltfGranny2SampledRow" />) is a measured, sampled statement.
///     </para>
/// </remarks>
internal static class ModelGltfGranny2SampledRefinement
{
    /// <summary>The most refinement passes per clip.</summary>
    internal const int MaximumPasses = 8;

    /// <summary>The most pieces one interval is cut into in one pass.</summary>
    internal const int MaximumPieces = 64;

    /// <summary>The most distinct key instants of one clip, its source key times included.</summary>
    /// <remarks>The saved-pose schedule holds 2^18 times, 8,192 spans of 32 steps.</remarks>
    internal const int MaximumInstants = 8_000;

    /// <summary>The fraction of the allowance that the chosen piece count aims below.</summary>
    private const double TargetFraction = .8;

    /// <summary>Refines the sampled tracks of one planned clip in place and adds the clip's row.</summary>
    /// <param name="source">The planned document; its hierarchy gives the number of such tracks on one path.</param>
    /// <param name="clipIndex">The original clip ordinal.</param>
    /// <param name="sampled">The positions in <paramref name="tracks" /> of such tracks, and their reasons.</param>
    /// <param name="tracks">The plan's tracks; each sampled entry is replaced by its refined factors.</param>
    /// <param name="rows">Receives the clip's row.</param>
    /// <param name="limit">The limit in source units and the rest reach.</param>
    /// <param name="retainedBytes">The plan's retained bytes, these tracks' native-key factors included.</param>
    /// <param name="chargeWork">Optional persistent work accounting; its refusals propagate.</param>
    /// <param name="token">Cancels the refinement.</param>
    /// <returns>The plan's retained bytes with the refined factors in place of the native-key factors.</returns>
    /// <exception cref="ArgumentException">The limit has no value in source units.</exception>
    internal static long Apply(ModelDocument source, int clipIndex,
        IReadOnlyList<(int Position, string Reason)> sampled, List<ModelGltfGrannySrtTrack> tracks,
        ICollection<ModelFidelityRow> rows, ModelGltfGranny2SampledLimit limit, long retainedBytes,
        Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sampled);
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(limit);
        var sourceUnits = limit.SourceUnits ??
                          throw new ArgumentException("The limit has no value in source units.", nameof(limit));
        var seeds = new ModelGltfAnimatedAffineResult[sampled.Count];
        var reasons = new string[sampled.Count];
        var nodes = new int[sampled.Count];
        var reach = new double?[sampled.Count];
        var others = retainedBytes;
        for (var index = 0; index < sampled.Count; index++)
        {
            var planned = tracks[sampled[index].Position];
            seeds[index] = planned.Factors;
            reasons[index] = sampled[index].Reason;
            nodes[index] = planned.Source.NodeIndex;
            reach[index] = limit.Reach(nodes[index], token);
            others -= ModelGltfGrannySrtAnimation.FactorBytes(planned.Factors);
        }

        var allowance = sourceUnits / (2d * Chain(source, nodes, token));
        var (factors, row) = Refine(clipIndex, seeds, reasons, reach, allowance, others, chargeWork, token);
        for (var index = 0; index < sampled.Count; index++)
        {
            var planned = tracks[sampled[index].Position];
            if (!ReferenceEquals(planned.Factors, factors[index]))
            {
                tracks[sampled[index].Position] = new ModelGltfGrannySrtTrack(planned.AnimationIndex,
                    planned.TrackIndex, planned.Source, factors[index]);
            }

            others = checked(others + ModelGltfGrannySrtAnimation.FactorBytes(factors[index]));
        }

        rows.Add(row);
        return others;
    }

    /// <summary>Refines the native-key factors of one clip's such tracks under the 8,000-instant bound.</summary>
    /// <param name="clipIndex">The original clip ordinal, the row's target.</param>
    /// <param name="seeds">Each track's native-key factors, all of one clip, with their native samples.</param>
    /// <param name="reasons">Why each track has no exact form.</param>
    /// <param name="reach">Each node's rest reach in source units, or null when one source unit is used.</param>
    /// <param name="allowance">The largest accepted sampled deviation, in source units.</param>
    /// <param name="retainedBytes">Other live plan buffers, these tracks' factors excluded.</param>
    /// <param name="chargeWork">Optional persistent work accounting; its refusals propagate.</param>
    /// <param name="token">Cancels the refinement.</param>
    /// <returns>The refined factors in the order of the seeds, and the clip's row.</returns>
    internal static (IReadOnlyList<ModelGltfAnimatedAffineResult> Factors, ModelFidelityRow Row) Refine(
        int clipIndex, IReadOnlyList<ModelGltfAnimatedAffineResult> seeds, IReadOnlyList<string> reasons,
        IReadOnlyList<double?> reach, double allowance, long retainedBytes, Action<int>? chargeWork,
        CancellationToken token)
    {
        return Refine(clipIndex, seeds, reasons, reach, allowance, retainedBytes, chargeWork, MaximumInstants, token);
    }

    /// <summary>Refines under a given instant bound; the writer uses 8,000 and tests a low bound to reach it.</summary>
    /// <param name="clipIndex">The original clip ordinal, the row's target.</param>
    /// <param name="seeds">Each track's native-key factors, all of one clip, with their native samples.</param>
    /// <param name="reasons">Why each track has no exact form.</param>
    /// <param name="reach">Each node's rest reach in source units, or null when one source unit is used.</param>
    /// <param name="allowance">The largest accepted sampled deviation, in source units.</param>
    /// <param name="retainedBytes">Other live plan buffers, these tracks' factors excluded.</param>
    /// <param name="chargeWork">Optional persistent work accounting; its refusals propagate.</param>
    /// <param name="maximumInstants">The most distinct key instants of the clip.</param>
    /// <param name="token">Cancels the refinement.</param>
    /// <returns>The refined factors in the order of the seeds, and the clip's row.</returns>
    /// <exception cref="ArgumentException">The inputs do not describe native-sampled tracks of one clip.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The allowance, bytes or instant bound is out of range.</exception>
    internal static (IReadOnlyList<ModelGltfAnimatedAffineResult> Factors, ModelFidelityRow Row) Refine(
        int clipIndex, IReadOnlyList<ModelGltfAnimatedAffineResult> seeds, IReadOnlyList<string> reasons,
        IReadOnlyList<double?> reach, double allowance, long retainedBytes, Action<int>? chargeWork,
        int maximumInstants, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(seeds);
        ArgumentNullException.ThrowIfNull(reasons);
        ArgumentNullException.ThrowIfNull(reach);
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBytes);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumInstants, 1);
        if (!double.IsFinite(allowance) || allowance <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(allowance), "The allowance must be finite and positive.");
        }

        if (seeds.Count == 0 || reasons.Count != seeds.Count || reach.Count != seeds.Count)
        {
            throw new ArgumentException("Every refined track needs its factors, its reason and its reach.",
                nameof(seeds));
        }

        var samples = new SceneGranny2AnimationSamples[seeds.Count];
        for (var index = 0; index < samples.Length; index++)
        {
            samples[index] = seeds[index].Input.NativeSamples ??
                             throw new ArgumentException("Refinement needs native Granny 2 samples.", nameof(seeds));
            if (!ReferenceEquals(samples[index].Clip, samples[0].Clip))
            {
                throw new ArgumentException("The refined tracks must belong to one clip.", nameof(seeds));
            }
        }

        var rejected = false;
        Action<int>? charge = chargeWork is null
            ? null
            : count =>
            {
                try
                {
                    chargeWork(count);
                }
                catch (NotSupportedException)
                {
                    rejected = true;
                    throw;
                }
            };
        var factors = seeds.ToArray();
        var levers = reach.Select(static value => value ?? 1).ToArray();
        var instants = Instants(samples, token);
        var measured = ModelGltfGranny2SampledMeasurement.Take(factors, samples, levers, allowance, charge, token);
        var passes = 0;
        string? stop = null;
        while (!measured.IsWithin)
        {
            if (passes == MaximumPasses)
            {
                stop = string.Create(CultureInfo.InvariantCulture, $"the bound of {MaximumPasses} passes was reached");
                break;
            }

            var times = NewTimes(measured.Pending, instants, allowance, maximumInstants, out var exhausted, token);
            if (times.Count == 0)
            {
                stop = exhausted
                    ? ModelGltfGranny2SampledRow.InstantBound(maximumInstants)
                    : "no Float32 time lies strictly inside the intervals that remain";
                break;
            }

            var keptFactors = factors.ToArray();
            var keptSamples = samples.ToArray();
            try
            {
                for (var index = 0; index < samples.Length; index++)
                {
                    token.ThrowIfCancellationRequested();
                    var live = checked(retainedBytes + Bytes(factors));
                    samples[index] = SceneGranny2AnimationSampling.Refine(samples[index], times, live, charge, token);
                    var input = new ModelGltfAnimatedAffineInput(samples[index], token);
                    factors[index] = ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input, live, charge, token);
                }
            }
            catch (NotSupportedException error) when (!rejected)
            {
                factors = keptFactors;
                samples = keptSamples;
                stop = Undone(error);
                break;
            }
            catch (ArithmeticException error)
            {
                factors = keptFactors;
                samples = keptSamples;
                stop = Undone(error);
                break;
            }

            instants.UnionWith(times);
            passes++;
            measured = ModelGltfGranny2SampledMeasurement.Take(factors, samples, levers, allowance, charge, token);
            if (exhausted)
            {
                stop = ModelGltfGranny2SampledRow.InstantBound(maximumInstants);
                break;
            }
        }

        var row = ModelGltfGranny2SampledRow.Create(clipIndex, samples, reasons, reach, allowance, measured, passes,
            instants.Count, stop);
        return (factors, row);
    }

    /// <summary>Counts the largest number of such tracks on one root-to-leaf path of the document.</summary>
    /// <param name="source">The planned document.</param>
    /// <param name="nodes">The node of each such track; a node may appear more than once.</param>
    /// <param name="token">Cancels the walk.</param>
    /// <returns>At least one.</returns>
    private static int Chain(ModelDocument source, IReadOnlyList<int> nodes, CancellationToken token)
    {
        var parents = new int[source.Nodes.Count];
        Array.Fill(parents, -1);
        for (var node = 0; node < parents.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in source.Nodes[node].Children)
            {
                if ((uint)child < (uint)parents.Length)
                {
                    parents[child] = node;
                }
            }
        }

        var counts = new Dictionary<int, int>();
        foreach (var node in nodes)
        {
            counts[node] = counts.GetValueOrDefault(node) + 1;
        }

        var chain = 1;
        foreach (var node in counts.Keys)
        {
            var total = 0;
            var current = node;
            for (var step = 0; current >= 0 && step <= parents.Length; step++)
            {
                token.ThrowIfCancellationRequested();
                total += counts.GetValueOrDefault(current);
                current = (uint)current < (uint)parents.Length ? parents[current] : -1;
            }

            chain = Math.Max(chain, total);
        }

        return chain;
    }

    /// <summary>The clip's distinct key instants: 0, its window end, its source key times and every sample.</summary>
    private static SortedSet<float> Instants(IReadOnlyList<SceneGranny2AnimationSamples> samples,
        CancellationToken token)
    {
        var end = samples[0].PlaybackDurationSeconds;
        var instants = new SortedSet<float> { 0, end };
        foreach (var keys in ModelGlbSavedPoseSelection.KeyTimes(samples[0].Clip))
        {
            foreach (var seconds in keys)
            {
                token.ThrowIfCancellationRequested();
                if (seconds >= 0 && seconds <= end)
                {
                    instants.Add(seconds);
                }
            }
        }

        foreach (var owner in samples)
        {
            token.ThrowIfCancellationRequested();
            instants.UnionWith(owner.Times);
        }

        return instants;
    }

    /// <summary>Chooses the new times of one pass, the intervals with the largest deviation first.</summary>
    /// <param name="pending">The intervals beyond the allowance.</param>
    /// <param name="instants">The clip's distinct key instants so far.</param>
    /// <param name="allowance">The allowance the pieces aim below.</param>
    /// <param name="maximumInstants">The clip's instant bound.</param>
    /// <param name="exhausted">Whether the bound kept some of the times out.</param>
    /// <param name="token">Cancels the choice.</param>
    /// <returns>The new times, ascending and absent from the instants.</returns>
    /// <remarks>
    ///     The first interval that does not fit gets as many equal pieces as the remaining room allows, and no later
    ///     interval is cut.
    /// </remarks>
    private static List<float> NewTimes(IReadOnlyList<(float Start, float Stop, double Error)> pending,
        SortedSet<float> instants, double allowance, int maximumInstants, out bool exhausted, CancellationToken token)
    {
        exhausted = false;
        var added = new SortedSet<float>();
        foreach (var (start, stop, error) in pending.OrderByDescending(static interval => interval.Error)
                     .ThenBy(static interval => interval.Start))
        {
            token.ThrowIfCancellationRequested();
            var pieces = Pieces(error, allowance);
            var room = maximumInstants - instants.Count - added.Count;
            var steps = Steps(start, stop, pieces, instants, added);
            if (steps.Count > room)
            {
                exhausted = true;
                if (room > 0)
                {
                    added.UnionWith(Steps(start, stop, Math.Min(pieces, room + 1), instants, added).Take(room));
                }

                break;
            }

            added.UnionWith(steps);
        }

        return added.ToList();
    }

    /// <summary>The piece count that brings a quadratic sag of e below 0.8 of the allowance, from 2 to 64.</summary>
    private static int Pieces(double error, double allowance)
    {
        var ratio = error / (TargetFraction * allowance);
        if (!(ratio < (double)MaximumPieces * MaximumPieces))
        {
            return MaximumPieces;
        }

        return Math.Max(2, (int)Math.Ceiling(Math.Sqrt(ratio)));
    }

    /// <summary>The equal Float32 steps strictly inside one interval that are not instants yet.</summary>
    /// <remarks>When every step rounds onto an end or an instant, the Float32 time after the start is used.</remarks>
    private static List<float> Steps(float start, float stop, int pieces, SortedSet<float> instants,
        SortedSet<float> added)
    {
        var steps = new List<float>();
        for (var piece = 1; piece < pieces; piece++)
        {
            var seconds = (float)(start + ((double)stop - start) * piece / pieces);
            if (seconds > start && seconds < stop && !instants.Contains(seconds) && !added.Contains(seconds) &&
                (steps.Count == 0 || seconds > steps[^1]))
            {
                steps.Add(seconds);
            }
        }

        var next = MathF.BitIncrement(start);
        if (steps.Count == 0 && next < stop && !instants.Contains(next) && !added.Contains(next))
        {
            steps.Add(next);
        }

        return steps;
    }

    /// <summary>Names a pass that was undone, quoting what stopped it.</summary>
    private static string Undone(Exception error)
    {
        return "a refinement pass could not be completed and was undone (" +
               ModelGltfGranny2SampledRow.Quote(error.Message) + ")";
    }

    /// <summary>The retained bytes of the current factors of every track.</summary>
    private static long Bytes(IReadOnlyList<ModelGltfAnimatedAffineResult> factors)
    {
        long bytes = 0;
        foreach (var result in factors)
        {
            bytes = checked(bytes + ModelGltfGrannySrtAnimation.FactorBytes(result));
        }

        return bytes;
    }
}
