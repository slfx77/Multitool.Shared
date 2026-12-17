// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Lowers a Granny 1 local SRT graph to LINEAR row-major matrix keys by measured chord deviation, for windows the
///     analytic certificate cannot afford.
/// </summary>
/// <remarks>
///     <para>
///         Keys are the window ends and every distinct knot of the present curves inside the window. Where a curve's own
///         value jumps at a knot (degree 0, or a repeated knot), the knot's Float32 successor is a key as well: the
///         jump becomes two keys one Float32 step apart, which a LINEAR glTF or Blender channel follows exactly at every
///         Float32 time. Key values are the qualified runtime's own local matrices at those Float32 times (the default
///         caller stores time as Float32 before sampling), so a key carries no storage or runtime error of its own.
///     </para>
///     <para>
///         Each interval between keys wider than one Float32 step is probed at a quarter, a half and three quarters of
///         its length. The deviation of a probe is the largest component distance between the LINEAR chord and the
///         runtime matrix there, divided by max(1, |component|): the normalization of the unchanged 1e-6 component
///         budget, now measured instead of proved. An interval above 1e-6 is cut at the lattice time nearest its middle;
///         the lattice is the window cut into 4,096 equal Float32 steps, the same for every track of a window, so the
///         keys of all the tracks of an unclocked clip lie on the clip's knots and one shared set of 4,097 times. The
///         1e-6 is the target that places keys, not an acceptance. An interval with no lattice time strictly inside is
///         kept and counted as a stated measurement; one met when the 65,536-key bound is full is kept and counted as
///         the bounded fallback, where the lowering gave up. Only the writer's saved-pose check, which measures the
///         written file at 0.5 mm, decides whether the file is degraded.
///     </para>
///     <para>
///         Refusals are kept only for malformed or out-of-domain input: a nonfinite window, a source the qualified
///         runtime cannot sample (a zero knot divisor or a nonfinite stored result), or more than 65,536 knots in the
///         window. Work is O(K log N) for K keys and N source controls; K is at most the knots plus 4,097.
///     </para>
/// </remarks>
public static class SceneGranny1SrtSampledLowering
{
    /// <summary>The number of equal steps of the source window on which new keys are placed.</summary>
    public const int LatticeSteps = 4_096;

    /// <summary>The normalized chord deviation an interval must meet at its probes: the unchanged component budget.</summary>
    public const double MaximumNormalizedDeviation = SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError;

    private const int Lanes = 16;

    private static readonly double[] Probes = [.25, .5, .75];

    /// <summary>Lowers one closed source window by measured deviation; it never refuses a window it cannot certify.</summary>
    /// <param name="source">The retained full local SRT expression and source policies.</param>
    /// <param name="startSeconds">Finite inclusive Float32 source start.</param>
    /// <param name="stopSeconds">Finite inclusive Float32 source stop, at least the start.</param>
    /// <param name="certificateRefusal">Why the analytic certificate was not used, quoted in the evidence.</param>
    /// <param name="cancellationToken">Cancels sampling before any result is published.</param>
    /// <returns>An uncertified result with LINEAR keys and its measured evidence.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">The refusal text is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The window is nonfinite or reversed.</exception>
    /// <exception cref="NotSupportedException">
    ///     The runtime cannot sample the source in the window, or the window holds more than 65,536 knots.
    /// </exception>
    /// <exception cref="OperationCanceledException">The lowering was canceled.</exception>
    public static SceneGranny1SrtComponentConversionResult Lower(SceneGranny1SrtCurve source, float startSeconds,
        float stopSeconds, string certificateRefusal, CancellationToken cancellationToken = default)
    {
        return Lower(source, startSeconds, stopSeconds, certificateRefusal, LatticeSteps, cancellationToken);
    }

    /// <summary>
    ///     Lowers one window on a lattice of the given number of steps; with zero steps no interval is cut, so the keys
    ///     are the knots and jump successors alone and every probe above the allowance is counted.
    /// </summary>
    /// <param name="source">The retained full local SRT expression and source policies.</param>
    /// <param name="startSeconds">Finite inclusive Float32 source start.</param>
    /// <param name="stopSeconds">Finite inclusive Float32 source stop, at least the start.</param>
    /// <param name="certificateRefusal">Why the analytic certificate was not used, quoted in the evidence.</param>
    /// <param name="latticeSteps">Zero, or the number of lattice steps, at most <see cref="LatticeSteps" />.</param>
    /// <param name="cancellationToken">Cancels sampling before any result is published.</param>
    /// <returns>An uncertified result with LINEAR keys and its measured evidence.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The lattice is negative or finer than the bound.</exception>
    public static SceneGranny1SrtComponentConversionResult Lower(SceneGranny1SrtCurve source, float startSeconds,
        float stopSeconds, string certificateRefusal, int latticeSteps, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(certificateRefusal);
        ArgumentOutOfRangeException.ThrowIfNegative(latticeSteps);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(latticeSteps, LatticeSteps);
        if (!float.IsFinite(startSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds));
        }

        if (!float.IsFinite(stopSeconds) || stopSeconds < startSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(stopSeconds));
        }

        var boundaries = Boundaries(source, startSeconds, stopSeconds, cancellationToken);
        var times = new List<float>(boundaries.Length);
        var values = new List<float>(boundaries.Length * Lanes);
        var segments = new List<SceneGranny1SrtComponentSegment>(Math.Max(0, boundaries.Length - 1));
        var previous = Sample(source, startSeconds, cancellationToken);
        Append(times, values, startSeconds, previous);
        var work = new Stack<(float Start, float[] StartValues, float Stop, float[] StopValues)>();
        var worst = 0d;
        var worstSeconds = startSeconds;
        var resolution = 0;
        var budget = 0;
        var probes = 0;
        for (var boundary = 1; boundary < boundaries.Length; boundary++)
        {
            var stop = boundaries[boundary];
            work.Push((times[^1], previous, stop, Sample(source, stop, cancellationToken)));
            while (work.TryPop(out var interval))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var deviation = 0d;
                var at = interval.Start;
                if (MathF.BitIncrement(interval.Start) < interval.Stop)
                {
                    deviation = Measure(source, interval.Start, interval.StartValues, interval.Stop,
                        interval.StopValues, ref probes, out at, cancellationToken);
                }

                if (deviation > MaximumNormalizedDeviation)
                {
                    var middle = Split(startSeconds, stopSeconds, latticeSteps, interval.Start, interval.Stop);
                    if (middle is null)
                    {
                        // The lattice is as fine as the rule goes: a stated measurement, not a refusal or a miss.
                        resolution++;
                    }
                    else if (times.Count + work.Count + 2 >= SceneGranny1SrtComponentConversion.MaximumKeys)
                    {
                        // The key bound stopped the rule: the lowering gives up here with fewer keys than it asked.
                        budget++;
                    }
                    else
                    {
                        var middleValues = Sample(source, middle.Value, cancellationToken);
                        work.Push((middle.Value, middleValues, interval.Stop, interval.StopValues));
                        work.Push((interval.Start, interval.StartValues, middle.Value, middleValues));
                        continue;
                    }
                }

                if (deviation > worst)
                {
                    worst = deviation;
                    worstSeconds = at;
                }

                segments.Add(Segment(interval.Start, interval.StartValues, interval.Stop, interval.StopValues));
                Append(times, values, interval.Stop, interval.StopValues);
                previous = interval.StopValues;
            }
        }

        var magnitude = 1d;
        foreach (var value in values)
        {
            magnitude = Math.Max(magnitude, Math.Abs((double)value));
        }

        var evidence = new SceneGranny1SrtSampledEvidence(MaximumNormalizedDeviation, worst, worstSeconds, resolution,
            budget, probes, latticeSteps, certificateRefusal);
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneGranny1SrtComponentConversionResult(source, times.ToArray(), values.ToArray(),
            segments.ToArray(), magnitude, evidence);
    }

    /// <summary>Returns the same sampled keys and measurement with the reason the certificate was not used.</summary>
    /// <param name="sampled">A sampled result.</param>
    /// <param name="certificateRefusal">The certificate's refusal, or why it was not attempted.</param>
    /// <returns>A result owning copies of the keys, with the new evidence text.</returns>
    /// <exception cref="ArgumentException">The result is certified, or the text is empty.</exception>
    internal static SceneGranny1SrtComponentConversionResult Relabel(SceneGranny1SrtComponentConversionResult sampled,
        string certificateRefusal)
    {
        ArgumentNullException.ThrowIfNull(sampled);
        ArgumentException.ThrowIfNullOrWhiteSpace(certificateRefusal);
        var evidence = sampled.Sampled ??
                       throw new ArgumentException("Only a sampled result carries evidence to relabel.",
                           nameof(sampled));
        return new SceneGranny1SrtComponentConversionResult(sampled.Source, sampled.Times.ToArray(),
            sampled.Values.ToArray(), sampled.Segments.ToArray(), sampled.Magnitude,
            new SceneGranny1SrtSampledEvidence(evidence.Allowance, evidence.MaximumDeviation, evidence.WorstSeconds,
                evidence.ResolutionIntervals, evidence.BudgetIntervals, evidence.ProbeCount, evidence.LatticeSteps,
                certificateRefusal));
    }

    /// <summary>Collects the window ends, every distinct in-window knot, and the successor of each knot that jumps.</summary>
    /// <param name="source">The source whose present curves are read; the three scale rows share their knots.</param>
    /// <param name="start">The inclusive window start.</param>
    /// <param name="stop">The inclusive window stop.</param>
    /// <param name="token">Cancels the traversal.</param>
    /// <returns>Sorted distinct key times.</returns>
    /// <exception cref="NotSupportedException">The window holds more than 65,536 key times.</exception>
    private static float[] Boundaries(SceneGranny1SrtCurve source, float start, float stop, CancellationToken token)
    {
        var keys = new SortedSet<float> { start, stop };
        Include(source.Translation, keys, start, stop, token);
        Include(source.Rotation, keys, start, stop, token);
        if (source.ScaleRows.Count != 0)
        {
            Include(source.ScaleRows[0], keys, start, stop, token);
        }

        return keys.ToArray();
    }

    /// <summary>Adds one present curve's in-window knots and the successors of its jumps.</summary>
    private static void Include(SceneGrannyCurve? curve, SortedSet<float> keys, float start, float stop,
        CancellationToken token)
    {
        if (curve is null)
        {
            return;
        }

        var times = curve.Times;
        var index = FirstAtOrAfter(times, start);
        while (index < times.Count && times[index] <= stop)
        {
            token.ThrowIfCancellationRequested();
            var knot = times[index];
            var after = FirstAfter(times, knot);
            Add(keys, knot);
            // Degree 0 holds each control until its knot; a repeated knot switches controls at one instant. Both
            // change the value between the knot and its Float32 successor, so both times are keys.
            if ((curve.Degree == 0 || after - index > 1) && knot < stop)
            {
                Add(keys, MathF.BitIncrement(knot));
            }

            index = after;
        }
    }

    /// <summary>Adds one key time, refusing a window with more knots than the key domain holds.</summary>
    private static void Add(SortedSet<float> keys, float value)
    {
        if (keys.Contains(value))
        {
            return;
        }

        if (keys.Count >= SceneGranny1SrtComponentConversion.MaximumKeys)
        {
            throw new NotSupportedException(
                "The Granny SRT knots inside the window exceed the 65,536-key domain of the sampled lowering.");
        }

        keys.Add(value);
    }

    /// <summary>Probes one interval and returns its largest normalized chord deviation.</summary>
    /// <param name="source">The qualified runtime source.</param>
    /// <param name="start">The interval start key time.</param>
    /// <param name="startValues">The sixteen runtime components at the start.</param>
    /// <param name="stop">The interval stop key time.</param>
    /// <param name="stopValues">The sixteen runtime components at the stop.</param>
    /// <param name="probes">Counts every probe sample.</param>
    /// <param name="at">Receives the probe time of the largest deviation.</param>
    /// <param name="token">Cancels sampling.</param>
    /// <returns>The largest deviation over the probes strictly inside the interval, or zero.</returns>
    private static double Measure(SceneGranny1SrtCurve source, float start, float[] startValues, float stop,
        float[] stopValues, ref int probes, out float at, CancellationToken token)
    {
        var largest = 0d;
        at = start;
        var width = (double)stop - start;
        foreach (var amount in Probes)
        {
            var seconds = (float)(start + width * amount);
            if (!(seconds > start && seconds < stop))
            {
                continue;
            }

            probes++;
            var runtime = Sample(source, seconds, token);
            var u = ((double)seconds - start) / width;
            for (var lane = 0; lane < Lanes; lane++)
            {
                var chord = startValues[lane] + (stopValues[lane] - (double)startValues[lane]) * u;
                var deviation = Math.Abs(chord - runtime[lane]) / Math.Max(1, Math.Abs((double)runtime[lane]));
                if (deviation > largest)
                {
                    largest = deviation;
                    at = seconds;
                }
            }
        }

        return largest;
    }

    /// <summary>Chooses the lattice time strictly inside an interval that lies nearest its middle.</summary>
    /// <param name="windowStart">The source window start, lattice step zero.</param>
    /// <param name="windowStop">The source window stop, the last lattice step.</param>
    /// <param name="steps">The lattice steps of the window; zero has no interior time.</param>
    /// <param name="start">The interval start.</param>
    /// <param name="stop">The interval stop.</param>
    /// <returns>The cut time, or null when no lattice time lies strictly inside.</returns>
    private static float? Split(float windowStart, float windowStop, int steps, float start, float stop)
    {
        var width = (double)windowStop - windowStart;
        if (steps == 0 || !(width > 0))
        {
            return null;
        }

        var low = (int)Math.Clamp(Math.Floor((start - (double)windowStart) / width * steps), 0, steps);
        while (low <= steps && Lattice(windowStart, width, steps, low) <= start)
        {
            low++;
        }

        var high = (int)Math.Clamp(Math.Ceiling((stop - (double)windowStart) / width * steps), 0, steps);
        while (high >= 0 && Lattice(windowStart, width, steps, high) >= stop)
        {
            high--;
        }

        if (low > high)
        {
            return null;
        }

        var middle = (((double)start + stop) * .5 - windowStart) / width * steps;
        var chosen = (int)Math.Clamp(Math.Round(middle, MidpointRounding.ToEven), low, high);
        return Lattice(windowStart, width, steps, chosen);
    }

    /// <summary>One lattice time, stored as Float32 from its exact binary64 position.</summary>
    private static float Lattice(float windowStart, double width, int steps, int step)
    {
        return (float)(windowStart + width * step / steps);
    }

    /// <summary>Samples the qualified runtime at one Float32 time and returns its sixteen row-major components.</summary>
    /// <exception cref="NotSupportedException">The runtime cannot evaluate the source at this time.</exception>
    private static float[] Sample(SceneGranny1SrtCurve source, float seconds, CancellationToken token)
    {
        System.Numerics.Matrix4x4 matrix;
        try
        {
            matrix = source.Sample(seconds, token);
        }
        catch (ArithmeticException error)
        {
            throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                $"The Granny SRT source cannot be sampled at {seconds:R} s: {error.Message}"), error);
        }

        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
    }

    /// <summary>Makes one LINEAR policy without error fields, carrying the larger key magnitude.</summary>
    private static SceneGranny1SrtComponentSegment Segment(float start, float[] startValues, float stop,
        float[] stopValues)
    {
        var magnitude = 1d;
        for (var lane = 0; lane < Lanes; lane++)
        {
            magnitude = Math.Max(magnitude,
                Math.Max(Math.Abs((double)startValues[lane]), Math.Abs((double)stopValues[lane])));
        }

        return new SceneGranny1SrtComponentSegment(start, stop, 0, 0, 0, 0, 0, 0, 0, 0,
            referenceMagnitude: magnitude);
    }

    /// <summary>Appends one key.</summary>
    private static void Append(List<float> times, List<float> values, float seconds, float[] components)
    {
        times.Add(seconds);
        values.AddRange(components);
    }

    /// <summary>The first index whose knot is at or after a time.</summary>
    private static int FirstAtOrAfter(IReadOnlyList<float> times, float seconds)
    {
        var lower = 0;
        var upper = times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] < seconds)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower;
    }

    /// <summary>The first index whose knot is strictly after a time, so a repeated run costs one visit.</summary>
    private static int FirstAfter(IReadOnlyList<float> times, float seconds)
    {
        var lower = 0;
        var upper = times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] <= seconds)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower;
    }
}
