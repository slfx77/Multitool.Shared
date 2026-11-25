// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Builds the location and quaternion channels of one Granny 1 track as exact Bezier keys at its source knots.</summary>
/// <remarks>
///     <para>
///         The qualified Granny 1.2b local matrix of a track is, in row-vector order, S R(q) Ms + T: S the source
///         scale/shear, q the mapping quaternion m times the curve quaternion b(t) (the runtime's fast normalization steps
///         only rescale it, and Blender normalizes the pose quaternion as well), Ms the mapping's scale (identity up to
///         Float32 rounding for the default bind-against-itself mapping) and T the mapping applied to the curve position,
///         which is affine in it. On a knot span b(t) and the position are polynomials of degree at most two, given by
///         their Bernstein controls (<see cref="SceneGranny1CurveSpans" />).
///     </para>
///     <para>
///         The left quaternion product m q and the affine position map are fixed and linear in the controls, and so are
///         the constant maps of <see cref="BlendDirectRigBoneMap" />, so their composition maps each span's Bernstein
///         controls exactly. Each mapped quadratic span is then elevated to one cubic Bezier segment: keys at the span's
///         ends and handles (P0 + 2 P1) / 3 and (P2 + 2 P1) / 3 at one third and two thirds of its time, which is the
///         same polynomial. A degree-one span is LINEAR. This is the construction of
///         <see cref="BlendDirectRigChannelCurves.Create" /> with the Granny 1 mapping folded into the bone map.
///     </para>
///     <para>
///         The bone map is built from the runtime's own frame at clip time zero, mapping included, so the first pose is
///         exact; the mapping's Float32 scale residual Ms is held in that first-pose basis and reported by the projection
///         residual. A held scale/shear is the constant pose scale of that frame.
///     </para>
///     <para>
///         The spans of one curve must meet: lane by lane, each span's start is within 1e-6 of max(1, |end|) of the
///         previous span's end, in source controls (the GLB writer's seam rule). The stored key of the previous span is
///         kept. The pure candidate check applies the same rule (<see cref="BlendDirectRigGranny1Source" />), so a planned
///         direct write does not refuse for a seam.
///     </para>
/// </remarks>
internal static class BlendDirectRigGranny1Channels
{
    /// <summary>The largest per-lane difference, relative to max(1, |end|), between a span's start and the previous end.</summary>
    internal const double SeamTolerance = 1e-6;

    /// <summary>Builds the bone map of a track at clip time zero and its animated location and rotation channels.</summary>
    /// <param name="joint">The palette joint the track drives.</param>
    /// <param name="source">The Granny 1 track.</param>
    /// <param name="duration">The clip duration in seconds.</param>
    /// <param name="leftRow">The joint's constant left operand, row-major.</param>
    /// <param name="helperRow">The joint's constant bind helper, row-major.</param>
    /// <param name="token">Cancels span enumeration.</param>
    /// <returns>
    ///     The bone map, whose pose supplies every constant channel, and the location and rotation channels of curves
    ///     with more than one control (null otherwise).
    /// </returns>
    /// <exception cref="BlendDirectRigRefusalException">The track cannot be written as editable Bezier channels.</exception>
    internal static (BlendDirectRigBoneMap Map, BlendDirectRigChannel? Location, BlendDirectRigChannel? Rotation)
        Create(int joint, SceneGranny1SrtCurve source, float duration, double[] leftRow, double[] helperRow,
            CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (BlendDirectRigGranny1Source.TrackRefusal(source, duration, token) is { } refusal)
        {
            throw new BlendDirectRigRefusalException(refusal);
        }

        var position = PositionMap(source);
        var rotation = RotationMap(source);
        var first = source.SampleFrame(0, token);
        double[] rawRotation = source.Rotation is { } quaternion ? AtZero(quaternion, duration, token) : [0, 0, 0, 1];
        double[] rawPosition = source.Translation is { } path ? AtZero(path, duration, token) : [0, 0, 0];
        var map = new BlendDirectRigBoneMap(leftRow, helperRow, first, SceneGrannySrtMath.ToLocalMatrix(first),
            rotation(rawRotation), position(rawPosition), 1);
        var location = source.Translation is { ControlPointCount: > 1 } translation
            ? Curve(joint, "location", translation, duration, values => map.MapPosition(position(values)), token)
            : null;
        var orientation = source.Rotation is { ControlPointCount: > 1 } curve
            ? Curve(joint, "rotation_quaternion", curve, duration, values => map.MapRotation(rotation(values)), token)
            : null;
        return (map, location, orientation);
    }

    /// <summary>Names the first knot at which consecutive spans do not meet, or returns null.</summary>
    /// <param name="spans">The spans of one curve in time order, Bernstein controls laid out control-major.</param>
    /// <param name="width">The curve's component count.</param>
    /// <param name="token">Cancels the traversal.</param>
    /// <returns>The refusal, or null when every seam is within the rule.</returns>
    internal static string? SeamRefusal(IReadOnlyList<(float StartSeconds, float EndSeconds, double[] Controls)> spans,
        int width, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(spans);
        for (var span = 1; span < spans.Count; span++)
        {
            token.ThrowIfCancellationRequested();
            var previous = spans[span - 1].Controls;
            var current = spans[span].Controls;
            for (var lane = 0; lane < width; lane++)
            {
                var end = previous[2 * width + lane];
                var difference = Math.Abs(current[lane] - end);
                if (!(difference <= SeamTolerance * Math.Max(1, Math.Abs(end))))
                {
                    return string.Format(CultureInfo.InvariantCulture,
                        "The knot spans do not meet at {0:R} s: lane {1} differs by {2:R}, beyond 1e-6 of " +
                        "max(1, {3:R}).", spans[span].StartSeconds, lane, difference, Math.Abs(end));
                }
            }
        }

        return null;
    }

    /// <summary>The runtime's mapped position as an affine map of curve controls, read from its own composition.</summary>
    /// <param name="source">The Granny 1 track.</param>
    /// <returns>T(p) = T(0) + p.x (T(x) - T(0)) + p.y (T(y) - T(0)) + p.z (T(z) - T(0)).</returns>
    internal static Func<IReadOnlyList<double>, double[]> PositionMap(SceneGranny1SrtCurve source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var origin = Composed(source.Mapping, Vector3.Zero);
        double[][] axes =
        [
            Composed(source.Mapping, Vector3.UnitX), Composed(source.Mapping, Vector3.UnitY),
            Composed(source.Mapping, Vector3.UnitZ)
        ];
        return controls =>
        {
            var result = new double[3];
            for (var lane = 0; lane < 3; lane++)
            {
                var value = origin[lane];
                for (var axis = 0; axis < 3; axis++)
                {
                    value += controls[axis] * (axes[axis][lane] - origin[lane]);
                }

                result[lane] = value;
            }

            return result;
        };
    }

    /// <summary>The left product with the mapping quaternion on raw XYZW controls: q becomes m q.</summary>
    /// <param name="source">The Granny 1 track.</param>
    /// <returns>The linear XYZW map.</returns>
    internal static Func<IReadOnlyList<double>, double[]> RotationMap(SceneGranny1SrtCurve source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var m = source.Mapping.Rotation;
        double mx = m.X, my = m.Y, mz = m.Z, mw = m.W;
        return controls =>
        {
            double x = controls[0], y = controls[1], z = controls[2], w = controls[3];
            return
            [
                mw * x + mx * w + my * z - mz * y,
                mw * y - mx * z + my * w + mz * x,
                mw * z + mx * y - my * x + mz * w,
                mw * w - mx * x - my * y - mz * z
            ];
        };
    }

    /// <summary>Converts every knot span of one curve to one editable segment keyed at the source knots.</summary>
    private static BlendDirectRigChannel Curve(int joint, string property, SceneGrannyCurve curve, float duration,
        Func<IReadOnlyList<double>, double[]> transform, CancellationToken token)
    {
        var spans = SceneGranny1CurveSpans.Enumerate(curve, 0, duration, token);
        if (SeamRefusal(spans, curve.ComponentCount, token) is { } seam)
        {
            throw new BlendDirectRigRefusalException(seam);
        }

        var width = curve.ComponentCount;
        var times = new List<float>();
        var values = new List<float>();
        var leftTimes = new List<float>();
        var rightTimes = new List<float>();
        var leftValues = new List<float>();
        var rightValues = new List<float>();
        var policies = new List<string>();
        foreach (var (start, end, controls) in spans)
        {
            token.ThrowIfCancellationRequested();
            var p0 = transform(controls.AsSpan(0, width).ToArray());
            var p1 = transform(controls.AsSpan(width, width).ToArray());
            var p2 = transform(controls.AsSpan(2 * width, width).ToArray());
            if (times.Count == 0)
            {
                AddKey(start, p0);
            }

            if (times.Count >= BlendDirectRigChannelCurves.MaximumKeys)
            {
                throw new BlendDirectRigRefusalException("Direct bone channels exceed the existing native key budget.");
            }

            // The previous span's stored end is kept as this span's start; the seam rule bounds the difference.
            var previous = times.Count - 1;
            AddKey(end, p2);
            policies.Add(curve.Degree == 1 ? "LINEAR" : "BEZIER");
            var step = ((double)end - start) / 3;
            rightTimes[previous] = Store(start + step);
            leftTimes[^1] = Store(end - step);
            for (var lane = 0; lane < p0.Length; lane++)
            {
                rightValues[previous * p0.Length + lane] = Store((p0[lane] + 2 * p1[lane]) / 3);
                leftValues[(times.Count - 1) * p0.Length + lane] = Store((p2[lane] + 2 * p1[lane]) / 3);
            }
        }

        token.ThrowIfCancellationRequested();
        var channelWidth = values.Count / times.Count;
        return new BlendDirectRigChannel(joint, property, channelWidth, times.AsReadOnly(), values.AsReadOnly(),
            policies.AsReadOnly(), leftTimes.AsReadOnly(), rightTimes.AsReadOnly(), leftValues.AsReadOnly(),
            rightValues.AsReadOnly());

        void AddKey(float time, double[] value)
        {
            times.Add(time);
            leftTimes.Add(time);
            rightTimes.Add(time);
            foreach (var component in value)
            {
                var stored = Store(component);
                values.Add(stored);
                leftValues.Add(stored);
                rightValues.Add(stored);
            }
        }
    }

    /// <summary>The raw curve value at clip time zero: a single control, or the first span's start.</summary>
    private static double[] AtZero(SceneGrannyCurve curve, float duration, CancellationToken token)
    {
        var width = curve.ComponentCount;
        if (curve.ControlPointCount == 1)
        {
            var single = new double[width];
            for (var lane = 0; lane < width; lane++)
            {
                single[lane] = curve.ControlPoints[lane];
            }

            return single;
        }

        return SceneGranny1CurveSpans.Enumerate(curve, 0, duration, token)[0].Controls.AsSpan(0, width).ToArray();
    }

    /// <summary>The runtime's mapped position of one curve position, read through its own composition.</summary>
    private static double[] Composed(SceneGrannySrt mapping, Vector3 position)
    {
        var composed = SceneGrannySrtMath.Compose(new SceneGrannySrt(position, Quaternion.Identity,
            Matrix4x4.Identity), mapping).Translation;
        return [composed.X, composed.Y, composed.Z];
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
