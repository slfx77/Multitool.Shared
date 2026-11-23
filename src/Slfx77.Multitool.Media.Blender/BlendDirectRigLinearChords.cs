// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using I = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Subdivides original mapped quadratic spans into bounded editable LINEAR channels.</summary>
/// <remarks>Controls are mapped once per authored span. The existing normalized chord allowance only
/// chooses candidate density; original runtime surface and world comparison still decides acceptance.
/// Original knot times and raw quaternion amplitude are retained. No native pose is sampled.</remarks>
internal static class BlendDirectRigLinearChords
{
    private const int MaximumPending = 192;

    internal static BlendDirectRigChannel Create(int joint, string property, SceneGrannyCurve curve,
        float duration, SceneGranny2Precision precision, bool quaternion,
        Func<IReadOnlyList<double>, double[]> transform, CancellationToken token) =>
        Create(joint, property, curve, duration, precision, quaternion, transform,
            BlendDirectRigChannelCurves.MaximumKeys, token);

    internal static BlendDirectRigChannel Create(int joint, string property, SceneGrannyCurve curve,
        float duration, SceneGranny2Precision precision, bool quaternion,
        Func<IReadOnlyList<double>, double[]> transform, int maximumKeys, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumKeys, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumKeys, BlendDirectRigChannelCurves.MaximumKeys);
        var width = curve.ComponentCount;
        var times = new List<float>();
        var values = new List<float>();
        var pending = new Stack<(float First, float Last)>(MaximumPending);
        double maximumDeviation = 0;
        Span<double> controls = stackalloc double[12];
        foreach (var span in SceneGranny2CurveSegments.Enumerate(curve, 0, duration, precision, quaternion, token))
        {
            token.ThrowIfCancellationRequested();
            span.CopyQuadraticBezierControls(controls, token);
            var first = transform(controls[..width].ToArray());
            var middle = transform(controls.Slice(width, width).ToArray());
            var last = transform(controls.Slice(2 * width, width).ToArray());
            var startValue = BlendDirectRigChannelCurves.Store(first);
            if (times.Count == 0)
            {
                Add(span.StartSeconds, startValue);
            }
            else if (!values.TakeLast(width).SequenceEqual(startValue))
            {
                throw new BlendDirectRigRefusalException("A source knot has discontinuous owned values; linear bone chords cannot replace it.");
            }
            if (span.IsInstant)
            {
                continue;
            }
            var magnitude = Math.Max(1, first.Concat(middle).Concat(last).Max(static value => Math.Abs(value)));
            pending.Push((span.StartSeconds, span.EndSeconds));
            while (pending.TryPop(out var window))
            {
                token.ThrowIfCancellationRequested();
                var start = Parameter(window.First, span.StartSeconds, span.EndSeconds);
                var stop = Parameter(window.Last, span.StartSeconds, span.EndSeconds);
                var leftValue = Evaluate(first, middle, last, start);
                var rightValue = Evaluate(first, middle, last, stop);
                var deviation = Deviation(first, middle, last, start, stop, leftValue, rightValue);
                if (deviation / magnitude <= BlendGrannySrtDestinationCertificate.MaximumNormalizedChordError)
                {
                    maximumDeviation = Math.Max(maximumDeviation, deviation);
                    Add(window.Last, rightValue);
                    continue;
                }
                var split = (float)(((double)window.First + window.Last) * .5);
                if (split <= window.First || split >= window.Last || pending.Count > MaximumPending - 2 ||
                    times.Count + pending.Count + 2 > maximumKeys)
                {
                    throw new BlendDirectRigRefusalException("Direct linear chords cannot fit the existing native key or time domain.");
                }
                pending.Push((split, window.Last));
                pending.Push((window.First, split));
            }
        }
        token.ThrowIfCancellationRequested();
        var storedTimes = times.AsReadOnly();
        var storedValues = values.AsReadOnly();
        return new BlendDirectRigChannel(joint, property, width, storedTimes, storedValues,
            Array.AsReadOnly(Enumerable.Repeat("LINEAR", times.Count - 1).ToArray()),
            storedTimes, storedTimes, storedValues, storedValues)
        {
            UsesLinearChords = true,
            MaximumLinearChordDeviation = maximumDeviation
        };

        void Add(float time, float[] value)
        {
            if (times.Count >= maximumKeys || (times.Count > 0 && time <= times[^1]))
            {
                throw new BlendDirectRigRefusalException("Direct linear chords exceed the existing native key domain.");
            }
            times.Add(time);
            values.AddRange(value);
        }
    }

    /// <summary>The exact-real parameter of an actual stored key, enclosed before polynomial evaluation.</summary>
    private static I Parameter(float time, float first, float last)
    {
        if (time.Equals(first))
        {
            return I.Exact(0);
        }
        if (time.Equals(last))
        {
            return I.Exact(1);
        }
        return (I.Exact(time) - I.Exact(first)) / (I.Exact(last) - I.Exact(first));
    }

    private static float[] Evaluate(double[] first, double[] middle, double[] last, I parameter)
    {
        if (parameter.Low.Equals(0d) && parameter.High.Equals(0d))
        {
            return BlendDirectRigChannelCurves.Store(first);
        }
        if (parameter.Low.Equals(1d) && parameter.High.Equals(1d))
        {
            return BlendDirectRigChannelCurves.Store(last);
        }
        var value = new float[first.Length];
        var u = parameter.Low + (parameter.High - parameter.Low) * .5;
        for (var lane = 0; lane < value.Length; lane++)
        {
            var a = first[lane] + (middle[lane] - first[lane]) * u;
            var b = middle[lane] + (last[lane] - middle[lane]) * u;
            value[lane] = (float)(a + (b - a) * u);
            if (!float.IsFinite(value[lane]))
            {
                throw new ArithmeticException("A direct linear chord control is nonfinite.");
            }
        }
        return value;
    }

    /// <summary>Bernstein differences bound the whole mapped polynomial against its actual stored endpoint chord.</summary>
    private static double Deviation(double[] first, double[] middle, double[] last, I start, I stop,
        float[] leftValue, float[] rightValue)
    {
        double maximum = 0;
        for (var lane = 0; lane < first.Length; lane++)
        {
            var a = I.Exact(first[lane]);
            var b = I.Exact(middle[lane]);
            var c = I.Exact(last[lane]);
            var writtenFirst = I.Exact(leftValue[lane]);
            var writtenLast = I.Exact(rightValue[lane]);
            maximum = Math.Max(maximum, (Blossom(a, b, c, start, start) - writtenFirst).Magnitude());
            maximum = Math.Max(maximum,
                (Blossom(a, b, c, start, stop) - (writtenFirst + writtenLast) * I.Exact(.5)).Magnitude());
            maximum = Math.Max(maximum, (Blossom(a, b, c, stop, stop) - writtenLast).Magnitude());
        }
        return maximum;
    }

    private static I Blossom(I first, I middle, I last, I a, I b) =>
        (I.Exact(1) - b) * ((I.Exact(1) - a) * first + a * middle) +
        b * ((I.Exact(1) - a) * middle + a * last);
}
