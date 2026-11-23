// SPDX-License-Identifier: 0BSD

using Interval = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds the change in a continuous lowered channel caused by a bounded change in source time.</summary>
/// <remarks>
///     Bounds use analytic Bezier derivative hulls, not sampled error estimates. Quaternion bounds include
///     normalization conditioning. An inconclusive norm enclosure returns infinity and cannot authorize approximation.
/// </remarks>
public sealed class SceneClockCurveBounds
{
    private readonly SceneLoweredCurve _curve;
    private readonly bool _rotation;
    private readonly bool _sphericalRotation;

    /// <summary>Borrows lowered keys, using spherical LINEAR interpolation and angular bounds together for rotations.</summary>
    /// <param name="times">Strictly increasing source key times.</param>
    /// <param name="values">Key-major values or cubic in/value/out triples.</param>
    /// <param name="width">Components per value.</param>
    /// <param name="interpolation">STEP, LINEAR or CUBICSPLINE.</param>
    /// <param name="rotation">Whether LINEAR samples are spherical rotations and errors are angular.</param>
    /// <param name="token">Cancels admission.</param>
    public SceneClockCurveBounds(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, bool rotation, CancellationToken token)
        : this(times, values, width, interpolation, rotation, rotation, token)
    {
    }

    /// <summary>Separates interpolation from the normalized angular error metric for raw component rotations.</summary>
    /// <param name="times">Strictly increasing source key times.</param>
    /// <param name="values">Key-major values or cubic in/value/out triples.</param>
    /// <param name="width">Components per value; four when either rotation mode is requested.</param>
    /// <param name="interpolation">STEP, LINEAR or CUBICSPLINE.</param>
    /// <param name="sphericalRotation">Use shortest-path spherical LINEAR evaluation; false retains component LINEAR curves.</param>
    /// <param name="angularRotation">Bound normalized quaternion orientation instead of ordinary components.</param>
    /// <param name="segmentInterpolations">Optional LINEAR/CUBICSPLINE interval overrides sharing the cubic payload.</param>
    /// <param name="token">Cancels admission.</param>
    /// <exception cref="ArgumentException">A rotation does not have four components.</exception>
    /// <exception cref="NotSupportedException">The lowered interpolation or payload dimensions are invalid.</exception>
    /// <exception cref="OperationCanceledException">Admission is canceled.</exception>
    public SceneClockCurveBounds(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, bool sphericalRotation, bool angularRotation, CancellationToken token,
        IReadOnlyList<SceneInterpolation>? segmentInterpolations = null)
    {
        token.ThrowIfCancellationRequested();
        if ((sphericalRotation || angularRotation) && width != 4)
        {
            throw new ArgumentException("A rotation requires four components.", nameof(width));
        }

        _curve = new SceneLoweredCurve(times, values, width, interpolation, sphericalRotation, segmentInterpolations);
        _rotation = angularRotation;
        _sphericalRotation = sphericalRotation;
    }

    /// <summary>Certifies a perturbation between any reached ideal time and a nearby actual time.</summary>
    /// <param name="sourceMinimum">The smallest ideal source time.</param>
    /// <param name="sourceMaximum">The largest ideal source time.</param>
    /// <param name="timeError">A nonnegative absolute bound on their source-time difference.</param>
    /// <param name="token">Cancels key and component traversal.</param>
    /// <returns>
    ///     Absolute component and angular-degree bounds, and a conservative lower bound on
    ///     max(1, reached Bezier-control magnitude). Division by that magnitude gives a conservative component ratio.
    /// </returns>
    /// <remarks>
    ///     Endpoint holds have zero speed. STEP discontinuities require exact handling by the caller.
    ///     The bound covers clock arithmetic only; other conversion and emitted-key errors keep their own budgets.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The interval or perturbation is nonfinite or invalid.</exception>
    /// <exception cref="OperationCanceledException">Traversal is canceled.</exception>
    public (double AbsoluteComponentError, double ControlMagnitude, double AngularErrorDegrees) Error(
        double sourceMinimum, double sourceMaximum, double timeError, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(sourceMinimum) || !double.IsFinite(sourceMaximum) || sourceMinimum > sourceMaximum ||
            !double.IsFinite(timeError) || timeError < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timeError),
                "The source interval and perturbation must be finite and ordered.");
        }

        if (timeError <= 0 || _curve.Count == 1)
        {
            return (0, 1, 0);
        }

        if (_curve.Interpolation == SceneInterpolation.Step)
        {
            return (double.PositiveInfinity, 1, _rotation ? double.PositiveInfinity : 0);
        }

        var minimum = Math.BitDecrement(sourceMinimum - timeError);
        var maximum = Math.BitIncrement(sourceMaximum + timeError);
        var speed = 0d;
        var angularSpeed = 0d;
        var magnitude = 1d;
        var first = Math.Max(0, _curve.UpperBound(minimum) - 1);
        Span<Interval> controls = stackalloc Interval[4];
        Span<Interval> restricted = stackalloc Interval[4];
        for (var key = first; key + 1 < _curve.Count && _curve.Time(key) < maximum; key++)
        {
            token.ThrowIfCancellationRequested();
            var low = Math.Max(minimum, _curve.Time(key));
            var high = Math.Min(maximum, _curve.Time(key + 1));
            if (!(high > low))
            {
                continue;
            }

            var duration = Interval.Exact(_curve.Time(key + 1)) - Interval.Exact(_curve.Time(key));
            if (_rotation && _sphericalRotation && _curve.SegmentInterpolation(key) == SceneInterpolation.Linear)
            {
                angularSpeed = Math.Max(angularSpeed, LinearRotationSpeed(key, duration));
                continue;
            }

            var derivativeNorm = Interval.Exact(0);
            var normSquared = Interval.Exact(0);
            for (var component = 0; component < _curve.Width; component++)
            {
                if ((component & 255) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                ReadControls(key, component, duration, controls);
                var componentSpeed = 0d;
                for (var control = 0; control < 3; control++)
                {
                    componentSpeed = Math.Max(componentSpeed,
                        ((controls[control + 1] - controls[control]) * Interval.Exact(3) / duration).Magnitude());
                }

                speed = Math.Max(speed, componentSpeed);
                derivativeNorm += Interval.Exact(componentSpeed).Square();
                Restrict(controls, key, duration, low, high, restricted);
                var hullLow = double.PositiveInfinity;
                var hullHigh = double.NegativeInfinity;
                foreach (var control in restricted)
                {
                    magnitude = Math.Max(magnitude, LowerMagnitude(control.Low, control.High));
                    hullLow = Math.Min(hullLow, control.Low);
                    hullHigh = Math.Max(hullHigh, control.High);
                }

                normSquared += Interval.Exact(LowerMagnitude(hullLow, hullHigh)).Square();
            }

            if (_rotation)
            {
                var lowerNorm = normSquared.Sqrt().Low;
                if (!(lowerNorm > 0))
                {
                    return (double.PositiveInfinity, magnitude, double.PositiveInfinity);
                }

                var rate = Interval.Exact(2) * derivativeNorm.Sqrt() / Interval.Exact(lowerNorm);
                angularSpeed = Math.Max(angularSpeed, rate.High);
            }
        }

        if (_rotation)
        {
            if (!(angularSpeed > 0))
            {
                return (0, magnitude, 0);
            }

            var degrees = Interval.Exact(angularSpeed) * Interval.Exact(timeError) * Interval.Exact(180) /
                          Interval.Exact(Math.BitDecrement(Math.PI));
            return (0, magnitude, Math.Min(180, degrees.High));
        }

        return (speed > 0 ? (Interval.Exact(speed) * Interval.Exact(timeError)).High : 0, magnitude, 0);
    }

    /// <summary>Bounds normalized shortest-path spherical speed, including slightly non-unit stored keys.</summary>
    /// <param name="key">The first key in the segment.</param>
    /// <param name="duration">The positive enclosed source interval.</param>
    /// <returns>A conservative angular speed in radians per source second.</returns>
    private double LinearRotationSpeed(int key, Interval duration)
    {
        Span<double> first = stackalloc double[4];
        Span<double> second = stackalloc double[4];
        _curve.KeyValue(key, first);
        _curve.KeyValue(key + 1, second);
        var firstSquared = Interval.Exact(0);
        var secondSquared = Interval.Exact(0);
        var dot = Interval.Exact(0);
        var sampledDot = 0d;
        for (var component = 0; component < 4; component++)
        {
            firstSquared += Interval.Exact(first[component]).Square();
            secondSquared += Interval.Exact(second[component]).Square();
            dot += Interval.Exact(first[component]) * Interval.Exact(second[component]);
            sampledDot += first[component] * second[component];
        }

        // Shortest-path alignment makes the cross term nonnegative. Spherical weights sum to at least one,
        // apart from enclosed dot-product rounding at zero.
        var alignedDotLow = sampledDot < 0 ? -dot.High : dot.Low;
        var squaredLower =
            Math.BitDecrement(Math.Min(firstSquared.Low, secondSquared.Low) / 2 + Math.Min(0, alignedDotLow));
        if (!(squaredLower > 0))
        {
            return double.PositiveInfinity;
        }

        // For q = f*a + g*b, the normalized speed is |a wedge b| * |f*g' - g*f'| / |q|^2.
        // Spherical weights have Wronskian theta/sin(theta) <= pi/2 on the shortest arc;
        // linear weights have Wronskian one. Computing the six minors avoids subtracting nearly
        // equal squared norms, and makes the certificate scale with actual motion between close keys.
        var wedgeSquared = Interval.Exact(0);
        for (var component = 0; component < 4; component++)
        for (var other = component + 1; other < 4; other++)
        {
            var minor = Interval.Exact(first[component]) * Interval.Exact(second[other]) -
                        Interval.Exact(first[other]) * Interval.Exact(second[component]);
            wedgeSquared += minor.Square();
        }

        return (Interval.Exact(Math.BitIncrement(Math.PI)) * wedgeSquared.Sqrt() /
                Interval.Exact(squaredLower) / duration).High;
    }

    /// <summary>Reads one component's analytic cubic controls, elevating LINEAR values without changing their curve.</summary>
    /// <param name="key">The segment's first key.</param>
    /// <param name="component">The component whose controls are needed.</param>
    /// <param name="duration">The positive enclosed source interval.</param>
    /// <param name="destination">Four slots receiving enclosed Bezier controls.</param>
    private void ReadControls(int key, int component, Interval duration, Span<Interval> destination)
    {
        destination[0] = Interval.Exact(_curve.Component(key, component));
        destination[3] = Interval.Exact(_curve.Component(key + 1, component));
        if (_curve.SegmentInterpolation(key) == SceneInterpolation.CubicSpline)
        {
            destination[1] = destination[0] + Interval.Exact(_curve.TangentComponent(key, component, true)) * duration /
                Interval.Exact(3);
            destination[2] = destination[3] - Interval.Exact(_curve.TangentComponent(key + 1, component, false)) *
                duration / Interval.Exact(3);
        }
        else
        {
            var third = (destination[3] - destination[0]) / Interval.Exact(3);
            destination[1] = destination[0] + third;
            destination[2] = destination[3] - third;
        }
    }

    /// <summary>Restricts a cubic to reached source times by enclosed de Casteljau splits.</summary>
    /// <param name="source">Four full-segment control enclosures.</param>
    /// <param name="key">The segment's first key.</param>
    /// <param name="duration">The positive enclosed source interval.</param>
    /// <param name="low">The first reached source time within the segment.</param>
    /// <param name="high">The last reached source time, strictly after low.</param>
    /// <param name="destination">Four controls whose hull encloses the restricted curve.</param>
    private void Restrict(ReadOnlySpan<Interval> source, int key, Interval duration, double low, double high,
        Span<Interval> destination)
    {
        var origin = Interval.Exact(_curve.Time(key));
        var last = high >= _curve.Time(key + 1) ? Interval.Exact(1) : (Interval.Exact(high) - origin) / duration;
        Span<Interval> left = stackalloc Interval[4];
        SplitLeft(source, last, left);
        if (low <= _curve.Time(key))
        {
            left.CopyTo(destination);
            return;
        }

        // Reverse the left curve and keep its prefix. Reversing the controls again is immaterial for hull bounds.
        Span<Interval> reversed = stackalloc Interval[4];
        for (var index = 0; index < 4; index++)
        {
            reversed[index] = left[3 - index];
        }

        var fraction = (Interval.Exact(high) - Interval.Exact(low)) / (Interval.Exact(high) - origin);
        SplitLeft(reversed, fraction, destination);
    }

    /// <summary>Encloses the prefix cubic produced by splitting at a parameter in [0,1].</summary>
    /// <param name="source">Four input control enclosures.</param>
    /// <param name="amount">The enclosed split parameter.</param>
    /// <param name="destination">Four slots receiving the prefix controls.</param>
    private static void SplitLeft(ReadOnlySpan<Interval> source, Interval amount, Span<Interval> destination)
    {
        var complement = Interval.Exact(1) - amount;
        var a = source[0] * complement + source[1] * amount;
        var b = source[1] * complement + source[2] * amount;
        var c = source[2] * complement + source[3] * amount;
        var d = a * complement + b * amount;
        var e = b * complement + c * amount;
        destination[0] = source[0];
        destination[1] = a;
        destination[2] = d;
        destination[3] = d * complement + e * amount;
    }

    /// <summary>Returns a lower absolute magnitude for any value in an enclosure.</summary>
    /// <param name="low">The enclosure's lower endpoint.</param>
    /// <param name="high">The enclosure's upper endpoint.</param>
    /// <returns>Zero when the enclosure crosses zero; otherwise its nearest endpoint magnitude.</returns>
    private static double LowerMagnitude(double low, double high)
    {
        return low > 0 ? low : high < 0 ? -high : 0;
    }
}
