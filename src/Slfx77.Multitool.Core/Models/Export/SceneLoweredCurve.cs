// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

#pragma warning disable S1244 // Key instants are compared exactly: a source time equal to an authored Float32 key time selects that key and its one-sided tangent.
/// <summary>
///     Evaluates an already lowered LINEAR, STEP or CUBICSPLINE channel with explicit spherical or component
///     interpolation.
/// </summary>
/// <remarks>
///     Values hold at the first and last keys outside the key range. LINEAR vectors interpolate componentwise,
///     LINEAR rotations use shortest-path spherical interpolation, CUBICSPLINE uses per-second Hermite tangents scaled by
///     the segment duration, and STEP holds a key's value from its time until the next key. Arithmetic is double; the
///     caller rounds once to Float32. Derivatives are per source second and one-sided at keys, where CUBICSPLINE in and
///     out tangents may differ.
/// </remarks>
public sealed class SceneLoweredCurve
{
    private readonly bool _cubic;
    private readonly bool _rotation;
    private readonly IReadOnlyList<SceneInterpolation>? _segments;
    private readonly IReadOnlyList<float> _times;
    private readonly IReadOnlyList<float> _values;

    /// <summary>Wraps a lowered channel without copying its keys.</summary>
    /// <param name="times">Strictly increasing key times.</param>
    /// <param name="values">Key-major values, or in/value/out triples for CUBICSPLINE.</param>
    /// <param name="width">Components per value: 3, 4 for rotations, or the morph target count.</param>
    /// <param name="interpolation">LINEAR, STEP or CUBICSPLINE.</param>
    /// <param name="sphericalRotation">Whether LINEAR values are quaternions interpolated spherically.</param>
    /// <param name="segmentInterpolations">Optional outgoing LINEAR/CUBICSPLINE overrides for a cubic payload.</param>
    /// <exception cref="NotSupportedException">
    ///     The interpolation is not a lowered numeric sampler mode or the payload is
    ///     inconsistent.
    /// </exception>
    public SceneLoweredCurve(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, bool sphericalRotation,
        IReadOnlyList<SceneInterpolation>? segmentInterpolations = null)
    {
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(values);
        if (sphericalRotation && width != 4)
        {
            throw new ArgumentException("Spherical rotation requires four components.", nameof(width));
        }

        if (interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step
            or SceneInterpolation.CubicSpline))
        {
            throw new NotSupportedException(
                "Clock lowering requires a channel already lowered to LINEAR, STEP or CUBICSPLINE.");
        }

        _cubic = interpolation == SceneInterpolation.CubicSpline;
        if (width <= 0 || times.Count == 0 || times.Count > int.MaxValue / (long)width / (_cubic ? 3 : 1) ||
            (long)times.Count * width * (_cubic ? 3 : 1) != values.Count)
        {
            throw new NotSupportedException("A lowered channel's key payload does not match its key count.");
        }

        if (segmentInterpolations is not null)
        {
            if (!_cubic || segmentInterpolations.Count != times.Count - 1)
            {
                throw new ArgumentException("Segment policies require a cubic payload and one policy per interval.",
                    nameof(segmentInterpolations));
            }

            foreach (var policy in segmentInterpolations)
            {
                if (policy is not (SceneInterpolation.Linear or SceneInterpolation.CubicSpline))
                {
                    throw new NotSupportedException(
                        "Mixed clock curves support only LINEAR and CUBICSPLINE intervals.");
                }
            }
        }

        _segments = segmentInterpolations;
        _times = times;
        _values = values;
        Width = width;
        Interpolation = interpolation;
        _rotation = sphericalRotation;
    }

    /// <summary>The number of components in one value.</summary>
    public int Width { get; }

    /// <summary>The lowered numeric interpolation.</summary>
    public SceneInterpolation Interpolation { get; }

    /// <summary>The number of keys.</summary>
    public int Count => _times.Count;

    /// <summary>Returns one interval's policy independently of the key-buffer layout.</summary>
    /// <param name="key">The first key in a source interval.</param>
    /// <returns>The explicit override or the uniform interpolation.</returns>
    public SceneInterpolation SegmentInterpolation(int key)
    {
        return _segments is null ? Interpolation : _segments[key];
    }

    /// <summary>Chooses the interval on one side of a source instant, preserving authored boundary ownership.</summary>
    /// <param name="seconds">The source instant.</param>
    /// <param name="fromBelow">Select the preceding interval when the instant equals an authored key.</param>
    /// <returns>The selected interval policy, or LINEAR for an ordinary endpoint hold.</returns>
    public SceneInterpolation InterpolationAt(double seconds, bool fromBelow)
    {
        if (Interpolation == SceneInterpolation.Step)
        {
            return SceneInterpolation.Step;
        }

        var key = UpperBound(seconds) - 1;
        if (fromBelow && key >= 0 && _times[key] == seconds)
        {
            key--;
        }

        return key < 0 || key >= Count - 1 ? SceneInterpolation.Linear : SegmentInterpolation(key);
    }

    /// <summary>The exact key time.</summary>
    /// <param name="key">A key ordinal.</param>
    /// <returns>The authored Float32 time widened to double.</returns>
    public double Time(int key)
    {
        return _times[key];
    }

    /// <summary>Reads one stored value component without allocating a width-sized scratch buffer.</summary>
    /// <param name="key">The key ordinal.</param>
    /// <param name="component">The component ordinal.</param>
    /// <returns>The exact stored Float32 value widened to double.</returns>
    public double Component(int key, int component)
    {
        return _values[(key * (_cubic ? 3 : 1) + (_cubic ? 1 : 0)) * Width + component];
    }

    /// <summary>Reads one cubic tangent component in source units per second.</summary>
    /// <param name="key">The key ordinal.</param>
    /// <param name="component">The component ordinal.</param>
    /// <param name="outgoing">Selects the outgoing rather than incoming tangent.</param>
    /// <returns>The stored tangent or zero for a non-cubic channel.</returns>
    public double TangentComponent(int key, int component, bool outgoing)
    {
        return _cubic
            ? _values[(key * 3 + (outgoing ? 2 : 0)) * Width + component]
            : 0;
    }

    /// <summary>Finds the first key strictly after a source time.</summary>
    /// <param name="seconds">The source time.</param>
    /// <returns>The index of the first key later than <paramref name="seconds" />, or <see cref="Count" />.</returns>
    public int UpperBound(double seconds)
    {
        int low = 0, high = _times.Count;
        while (low < high)
        {
            var middle = low + ((high - low) >> 1);
            if (_times[middle] > seconds)
            {
                high = middle;
            }
            else
            {
                low = middle + 1;
            }
        }

        return low;
    }

    /// <summary>Copies one authored key value.</summary>
    /// <param name="key">A key ordinal.</param>
    /// <param name="destination">Exactly <see cref="Width" /> slots.</param>
    public void KeyValue(int key, Span<double> destination)
    {
        Read(key, _cubic ? 1 : 0, destination);
    }

    /// <summary>Copies one authored CUBICSPLINE tangent in source units per second.</summary>
    /// <param name="key">A key ordinal.</param>
    /// <param name="outgoing">The outgoing tangent when true, the incoming tangent otherwise.</param>
    /// <param name="destination">Exactly <see cref="Width" /> slots; zeros for LINEAR and STEP.</param>
    public void KeyTangent(int key, bool outgoing, Span<double> destination)
    {
        if (!_cubic)
        {
            destination.Clear();
            return;
        }

        var segment = outgoing ? key : key - 1;
        if (segment >= 0 && segment < Count - 1 && SegmentInterpolation(segment) == SceneInterpolation.Linear)
        {
            LinearDerivative(segment, destination);
            return;
        }

        Read(key, outgoing ? 2 : 0, destination);
    }

    /// <summary>Evaluates the value approached from one side of a source time.</summary>
    /// <param name="seconds">The source time.</param>
    /// <param name="fromBelow">Whether the limit is taken from earlier times; only STEP distinguishes the sides.</param>
    /// <param name="destination">Exactly <see cref="Width" /> slots.</param>
    public void Value(double seconds, bool fromBelow, Span<double> destination)
    {
        var upper = UpperBound(seconds);
        if (Interpolation == SceneInterpolation.Step)
        {
            var key = upper - 1;
            if (fromBelow && key >= 0 && _times[key] == seconds)
            {
                key--;
            }

            KeyValue(Math.Max(0, key), destination);
            return;
        }

        if (upper == 0)
        {
            KeyValue(0, destination);
            return;
        }

        if (upper == _times.Count)
        {
            KeyValue(upper - 1, destination);
            return;
        }

        var lower = upper - 1;
        double start = _times[lower], duration = _times[upper] - start;
        var amount = (seconds - start) / duration;
        if (amount == 0)
        {
            KeyValue(lower, destination);
            return;
        }

        if (_cubic && SegmentInterpolation(lower) == SceneInterpolation.CubicSpline)
        {
            Hermite(lower, amount, duration, destination);
            return;
        }

        if (_rotation)
        {
            Slerp(lower, amount, destination);
            return;
        }

        for (var component = 0; component < Width; component++)
        {
            destination[component] = (1 - amount) * Component(lower, component) + amount * Component(upper, component);
        }
    }

    /// <summary>Evaluates the CUBICSPLINE derivative approached from one side, per source second.</summary>
    /// <param name="seconds">The source time.</param>
    /// <param name="fromBelow">Whether the derivative is taken from earlier times.</param>
    /// <param name="destination">Exactly <see cref="Width" /> slots; zeros for LINEAR, STEP and outside the key range.</param>
    public void Derivative(double seconds, bool fromBelow, Span<double> destination)
    {
        destination.Clear();
        if (!_cubic)
        {
            return;
        }

        var upper = UpperBound(seconds);
        if (upper > 0 && _times[upper - 1] == seconds)
        {
            var key = upper - 1;
            if (fromBelow ? key > 0 : key < _times.Count - 1)
            {
                KeyTangent(key, !fromBelow, destination);
            }

            return;
        }

        if (upper == 0 || upper == _times.Count)
        {
            return;
        }

        var lower = upper - 1;
        if (SegmentInterpolation(lower) == SceneInterpolation.Linear)
        {
            LinearDerivative(lower, destination);
            return;
        }

        double start = _times[lower], duration = _times[upper] - start;
        var amount = (seconds - start) / duration;
        var squared = amount * amount;
        double h00 = 6 * squared - 6 * amount,
            h10 = 3 * squared - 4 * amount + 1,
            h01 = -6 * squared + 6 * amount,
            h11 = 3 * squared - 2 * amount;
        var first = lower * 3 * Width;
        var second = upper * 3 * Width;
        for (var component = 0; component < Width; component++)
        {
            destination[component] =
                (h00 * _values[first + Width + component] + h10 * duration * _values[first + 2 * Width + component]
                                                          + h01 * _values[second + Width + component] +
                                                          h11 * duration * _values[second + component]) / duration;
        }
    }

    /// <summary>Derives a component LINEAR interval's one-sided slope from values rather than ignored cubic fields.</summary>
    /// <param name="key">The first source key of the interval.</param>
    /// <param name="destination">Receives one derivative per component.</param>
    private void LinearDerivative(int key, Span<double> destination)
    {
        var duration = (double)_times[key + 1] - _times[key];
        for (var component = 0; component < Width; component++)
        {
            destination[component] = (Component(key + 1, component) - Component(key, component)) / duration;
        }
    }

    /// <summary>Evaluates one CUBICSPLINE segment with per-second tangents.</summary>
    private void Hermite(int lower, double amount, double duration, Span<double> destination)
    {
        var squared = amount * amount;
        var cubed = squared * amount;
        double h00 = 2 * cubed - 3 * squared + 1,
            h10 = cubed - 2 * squared + amount,
            h01 = -2 * cubed + 3 * squared,
            h11 = cubed - squared;
        var first = lower * 3 * Width;
        var second = (lower + 1) * 3 * Width;
        for (var component = 0; component < Width; component++)
        {
            destination[component] =
                h00 * _values[first + Width + component] + h10 * duration * _values[first + 2 * Width + component]
                                                         + h01 * _values[second + Width + component] +
                                                         h11 * duration * _values[second + component];
        }
    }

    /// <summary>Evaluates shortest-path spherical interpolation between two rotation keys and normalizes the result.</summary>
    private void Slerp(int lower, double amount, Span<double> destination)
    {
        double dot = 0;
        for (var component = 0; component < 4; component++)
        {
            dot += Component(lower, component) * Component(lower + 1, component);
        }

        var sign = dot < 0 ? -1d : 1d;
        dot = Math.Abs(dot);
        double from, to;
        if (dot > 1 - 1e-12)
        {
            from = 1 - amount;
            to = sign * amount;
        }
        else
        {
            var angle = Math.Acos(Math.Min(1, dot));
            var sine = Math.Sin(angle);
            from = Math.Sin((1 - amount) * angle) / sine;
            to = sign * Math.Sin(amount * angle) / sine;
        }

        double squared = 0;
        for (var component = 0; component < 4; component++)
        {
            destination[component] = from * Component(lower, component) + to * Component(lower + 1, component);
            squared += destination[component] * destination[component];
        }

        var length = Math.Sqrt(squared);
        if (!double.IsFinite(length) || length == 0)
        {
            throw new ArithmeticException("Rotation interpolation produced an undefined quaternion.");
        }

        for (var component = 0; component < 4; component++)
        {
            destination[component] /= length;
        }
    }

    /// <summary>Copies one part of one key: the value for LINEAR/STEP, or in (0), value (1) or out (2) for CUBICSPLINE.</summary>
    private void Read(int key, int part, Span<double> destination)
    {
        var offset = (key * (_cubic ? 3 : 1) + part) * Width;
        for (var component = 0; component < Width; component++)
        {
            destination[component] = _values[offset + component];
        }
    }
}
#pragma warning restore S1244
