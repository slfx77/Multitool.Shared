// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Turns original-knot polynomial spans into editable scalar handles, preserving raw quaternion amplitudes.</summary>
internal static class BlendDirectRigChannelCurves
{
    internal const int MaximumKeys = 1_048_576;
    private static readonly IReadOnlyList<float> ZeroTime = Array.AsReadOnly(new[] { 0f });
    /// <summary>Writes one held property; handles remain finite and coincide with the only key.</summary>
    internal static BlendDirectRigChannel Constant(int joint, string property, IReadOnlyList<float> value) =>
        new(joint, property, value.Count, ZeroTime, value, [], ZeroTime, ZeroTime, value, value);

    /// <summary>Transforms raw polynomial controls using only the supplied constant affine or linear change of basis.</summary>
    internal static BlendDirectRigChannel Create(int joint, string property, SceneGrannyCurve curve, float duration,
        SceneGranny2Precision precision, bool quaternion, Func<IReadOnlyList<double>, double[]> transform,
        CancellationToken token)
        => Create(joint, property, curve, duration, precision, quaternion, transform, false, token);

    /// <summary>Optionally replaces quadratic spans with bounded source-knot chords before native evaluation.</summary>
    internal static BlendDirectRigChannel Create(int joint, string property, SceneGrannyCurve curve, float duration,
        SceneGranny2Precision precision, bool quaternion, Func<IReadOnlyList<double>, double[]> transform,
        bool linearChords, CancellationToken token)
    {
        if (curve.ControlPointCount > 1 && (curve.Times[0] > 0 || curve.Times[^1] < duration))
        {
            throw new BlendDirectRigRefusalException("A direct bone channel must cover the entire original clip without extrapolation.");
        }
        for (var index = 1; index < curve.ControlPointCount; index++)
        {
            token.ThrowIfCancellationRequested();
            if (curve.Times[index] <= curve.Times[index - 1])
            {
                throw new BlendDirectRigRefusalException("Repeated source knots require the existing native matrix route.");
            }
        }
        if (linearChords && curve.Degree == 2)
        {
            return BlendDirectRigLinearChords.Create(joint, property, curve, duration, precision, quaternion, transform,
                MaximumKeys / curve.ComponentCount, token);
        }
        var times = new List<float>();
        var values = new List<float>();
        var leftTimes = new List<float>();
        var rightTimes = new List<float>();
        var leftValues = new List<float>();
        var rightValues = new List<float>();
        var policies = new List<string>();
        var width = curve.ComponentCount;
        Span<double> controls = stackalloc double[12];
        foreach (var span in SceneGranny2CurveSegments.Enumerate(curve, 0, duration, precision, quaternion, token))
        {
            span.CopyQuadraticBezierControls(controls, token);
            var firstMapped = transform(controls[..width].ToArray());
            var first = Store(firstMapped);
            var middle = transform(controls.Slice(width, width).ToArray());
            var lastMapped = transform(controls.Slice(2 * width, width).ToArray());
            var last = Store(lastMapped);
            if (times.Count == 0)
            {
                AddKey(span.StartSeconds, first);
            }
            else
            {
                for (var lane = 0; lane < width; lane++)
                {
                    if (!first[lane].Equals(values[values.Count - width + lane]))
                    {
                        throw new BlendDirectRigRefusalException(
                            "A source knot has different owned and right-hand values; continuous editable bone curves cannot represent it.");
                    }
                }
            }
            if (span.IsInstant)
            {
                continue;
            }
            if (times.Count >= MaximumKeys)
            {
                throw new BlendDirectRigRefusalException("Direct bone channels exceed the existing native key budget.");
            }
            var previous = times.Count - 1;
            AddKey(span.EndSeconds, last);
            policies.Add(curve.Degree switch { 0 => "CONSTANT", 1 => "LINEAR", _ => "BEZIER" });
            var step = ((double)span.EndSeconds - span.StartSeconds) / 3;
            rightTimes[previous] = Store(span.StartSeconds + step);
            leftTimes[^1] = Store(span.EndSeconds - step);
            for (var lane = 0; lane < width; lane++)
            {
                rightValues[previous * width + lane] = Store((firstMapped[lane] + 2 * middle[lane]) / 3);
                leftValues[(times.Count - 1) * width + lane] = Store((lastMapped[lane] + 2 * middle[lane]) / 3);
            }
        }
        token.ThrowIfCancellationRequested();
        return new BlendDirectRigChannel(joint, property, width, times.AsReadOnly(), values.AsReadOnly(),
            policies.AsReadOnly(), leftTimes.AsReadOnly(), rightTimes.AsReadOnly(), leftValues.AsReadOnly(), rightValues.AsReadOnly());

        void AddKey(float time, float[] value)
        {
            times.Add(time);
            leftTimes.Add(time);
            rightTimes.Add(time);
            values.AddRange(value);
            leftValues.AddRange(value);
            rightValues.AddRange(value);
        }
    }

    /// <summary>Rounds mapped scalar values once, refusing nonfinite destination storage.</summary>
    internal static float[] Store(IReadOnlyList<double> source)
    {
        var result = new float[source.Count];
        for (var index = 0; index < result.Length; index++)
        {
            result[index] = Store(source[index]);
        }
        return result;
    }

    /// <summary>Stores one finite destination scalar without saturating it.</summary>
    private static float Store(double value)
    {
        var result = (float)value;
        if (!float.IsFinite(result))
        {
            throw new ArithmeticException("Direct bone action storage is nonfinite.");
        }
        return result;
    }
}
