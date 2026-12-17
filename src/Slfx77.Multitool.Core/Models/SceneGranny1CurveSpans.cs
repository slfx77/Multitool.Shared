// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     Gives the knot spans of a Granny 1.2b degree-one or degree-two curve inside a window as Bernstein controls of
///     the exact polynomial the qualified sampler evaluates on each span.
/// </summary>
/// <remarks>
///     <see cref="SceneGranny1CurveSampler" /> selects the first knot at or after the time, so the control window i
///     covers (k[i-1], k[i]]. On that span the weights of the three controls i-2, i-1 and i are polynomials in time of
///     the curve's degree: a degree-two weight is 1 - mix, mix - final and final, with u and v linear in time. The span
///     is therefore one polynomial, which three evaluations determine: P0 at the start, P2 at the end and
///     P1 = 2 B(middle) - (P0 + P2) / 2 (P1 is the midpoint for degree one). The evaluations here use binary64 and the
///     runtime's stored padding knots, without the runtime's Float32 stores of time, dt, u and mix, so the controls
///     describe the polynomial exactly up to binary64 rounding; the runtime's own Float32 stores move a sample by about
///     one part in 10^7 and its caller's Float32 time store by up to half a step of time. Controls are copied as
///     stored, raw quaternion amplitudes included. Work is O(S) for S spans plus one binary search.
/// </remarks>
public static class SceneGranny1CurveSpans
{
    /// <summary>Enumerates the spans of a curve that overlap a window, each clipped to the window.</summary>
    /// <param name="curve">A curve of degree one or two with strictly increasing knots.</param>
    /// <param name="startSeconds">The window start; the first knot must not be later.</param>
    /// <param name="stopSeconds">The window stop, after the start; the last knot must not be earlier.</param>
    /// <param name="cancellationToken">Cancels the enumeration.</param>
    /// <returns>
    ///     Each overlapping span in time order: its clipped start and end and three Bernstein controls of the curve's
    ///     width, laid out control-major (P0 lanes, then P1 lanes, then P2 lanes).
    /// </returns>
    /// <exception cref="ArgumentNullException">The curve is null.</exception>
    /// <exception cref="ArgumentException">
    ///     The degree is not one or two, a knot repeats, or the knots do not cover the window.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The window is not finite and increasing.</exception>
    public static IReadOnlyList<(float StartSeconds, float EndSeconds, double[] Controls)> Enumerate(
        SceneGrannyCurve curve, float startSeconds, float stopSeconds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (!float.IsFinite(startSeconds) || !float.IsFinite(stopSeconds) || !(stopSeconds > startSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(stopSeconds), "The window must be finite and increasing.");
        }

        if (curve.Degree is not (1 or 2))
        {
            throw new ArgumentException("Exact spans need a curve of degree one or two.", nameof(curve));
        }

        var times = curve.Times;
        if (times.Count < 2 || times[0] > startSeconds || times[^1] < stopSeconds)
        {
            throw new ArgumentException("The curve's knots must cover the window.", nameof(curve));
        }

        for (var index = 1; index < times.Count; index++)
        {
            if (!(times[index] > times[index - 1]))
            {
                throw new ArgumentException("Exact spans need strictly increasing knots.", nameof(curve));
            }
        }

        var width = curve.ComponentCount;
        var result = new List<(float, float, double[])>();
        var first = FirstAfter(times, startSeconds);
        for (var span = Math.Max(1, first); span < times.Count; span++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var start = Math.Max(times[span - 1], startSeconds);
            var end = Math.Min(times[span], stopSeconds);
            if (!(end > start))
            {
                if (times[span - 1] >= stopSeconds)
                {
                    break;
                }

                continue;
            }

            var controls = new double[3 * width];
            var startValue = controls.AsSpan(0, width);
            var middle = controls.AsSpan(width, width);
            var endValue = controls.AsSpan(2 * width, width);
            Evaluate(curve, span, start, startValue);
            Evaluate(curve, span, end, endValue);
            Evaluate(curve, span, ((double)start + end) * .5, middle);
            for (var lane = 0; lane < width; lane++)
            {
                middle[lane] = curve.Degree == 1
                    ? (startValue[lane] + endValue[lane]) * .5
                    : 2 * middle[lane] - (startValue[lane] + endValue[lane]) * .5;
            }

            result.Add((start, end, controls));
            if (times[span] >= stopSeconds)
            {
                break;
            }
        }

        return result.AsReadOnly();
    }

    /// <summary>Evaluates the polynomial of control window <paramref name="span" /> at a time, in binary64.</summary>
    /// <param name="curve">The validated source curve.</param>
    /// <param name="span">The selected control, at least one.</param>
    /// <param name="seconds">Any time; the polynomial is not clamped.</param>
    /// <param name="destination">Receives the curve's width of components.</param>
    private static void Evaluate(SceneGrannyCurve curve, int span, double seconds, Span<double> destination)
    {
        if (curve.Degree == 1)
        {
            double prior = Knot(curve.Times, span - 1);
            var amount = (seconds - prior) / ((double)Knot(curve.Times, span) - prior);
            for (var lane = 0; lane < destination.Length; lane++)
            {
                destination[lane] = (1 - amount) * Control(curve, span - 1, lane) +
                                    amount * Control(curve, span, lane);
            }

            return;
        }

        double earlier = Knot(curve.Times, span - 2);
        double previous = Knot(curve.Times, span - 1);
        double current = Knot(curve.Times, span);
        double next = Knot(curve.Times, span + 1);
        var delta = seconds - previous;
        var u = delta / (current - previous);
        var v = (seconds - earlier) / (current - earlier);
        var mix = u + v - v * u;
        var final = delta / (next - previous) * u;
        for (var lane = 0; lane < destination.Length; lane++)
        {
            destination[lane] = (1 - mix) * Control(curve, span - 2, lane) +
                                (mix - final) * Control(curve, span - 1, lane) +
                                final * Control(curve, span, lane);
        }
    }

    /// <summary>Reads a knot with the runtime's stored prefix padding and repeated last knot.</summary>
    /// <param name="times">The source knots.</param>
    /// <param name="index">A knot index, possibly in the virtual prefix.</param>
    /// <returns>The knot the qualified sampler uses, its padding stored as Float32 as the runtime stores it.</returns>
    private static float Knot(IReadOnlyList<float> times, int index)
    {
        if (index >= 0)
        {
            return times[Math.Min(index, times.Count - 1)];
        }

        double first = times[0];
        var minusOne = first - 1;
        var minusTwo = minusOne - 1;
        return (float)(index switch
        {
            -1 => minusOne,
            -2 => minusTwo,
            _ => minusTwo - 1
        });
    }

    /// <summary>Reads a stored control with the runtime's clamped first and last padding.</summary>
    private static double Control(SceneGrannyCurve curve, int index, int lane)
    {
        return curve.ControlPoints[Math.Clamp(index, 0, curve.ControlPointCount - 1) * curve.ComponentCount + lane];
    }

    /// <summary>The first knot index strictly after a time.</summary>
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
