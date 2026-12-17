// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Lowers one animated Granny 2 track exactly onto its helper node: each knot span of each curve becomes one glTF
///     CUBICSPLINE segment whose keys are the source knots.
/// </summary>
/// <remarks>
///     <para>
///         A track is constant when every present curve has one control or the clip has no duration. Its native-key
///         factors are already exact, so it gets no span channels. A track is converted when the clip and the track
///         have no clock, its scale/shear is absent or constant, each curve with more than one control is linear or
///         quadratic with strictly increasing knots that cover the clip, each rotation span keeps a blended length of
///         at least one half, adjacent spans meet, and a sampled self-check against the native matrices passes. Any
///         other track keeps its native-key factors, and the saved-pose check reports what it measures.
///     </para>
///     <para>
///         A constant scale/shear S stays exact through one constant quaternion. The first native-key factor gives
///         the helper rotation h0, the helper scale D and the child rotation c, with S R(q0) = R(c) D R(h0) in
///         row-vector order. Then S R(q) = R(c) D R(q m) for every q, where m = conj(q0) h0 in Hamilton order, so each
///         rotation control is multiplied on the right by m. The self-check guards the arithmetic of this conversion.
///         It is not the fidelity statement, which remains the saved-pose row.
///     </para>
/// </remarks>
internal static class ModelGltfGranny2SpanLowering
{
    /// <summary>The largest difference per lane between a stored key and the next span's own start value.</summary>
    private const double SeamTolerance = 1e-6;

    /// <summary>The self-check allowance in units of the stored-factor allowance times the track magnitude.</summary>
    private const double SelfCheckFactor = 4;

    /// <summary>Converts the track's knot spans when it can be lowered exactly.</summary>
    /// <param name="clip">The original clip that holds the track.</param>
    /// <param name="track">The raw Granny 2 matrix track.</param>
    /// <param name="seeds">The track's native-key factors, whose first key fixes the constant factors.</param>
    /// <param name="duration">The complete output window in seconds, the last native key.</param>
    /// <param name="chargeWork">Optional persistent work accounting: one unit per span and per checked time.</param>
    /// <param name="token">Cancels the conversion.</param>
    /// <param name="refusal">
    ///     Null when the track is converted or is constant; otherwise the reason it keeps its native-key factors.
    /// </param>
    /// <returns>The exact helper channels, or null when the native-key factors are kept.</returns>
    /// <exception cref="ArgumentNullException">The clip, track or seeds are null.</exception>
    /// <exception cref="ArgumentException">The track is not raw Granny 2, or the seeds are another track's.</exception>
    internal static ModelGltfGranny2SpanChannels? TryLower(SceneAnimation clip, SceneMatrixTrack track,
        ModelGltfAnimatedAffineResult seeds, float duration, Action<int>? chargeWork, CancellationToken token,
        out string? refusal)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(seeds);
        var native = track.Granny2Srt ??
                     throw new ArgumentException("Span lowering requires a raw Granny 2 track.", nameof(track));
        if (!ReferenceEquals(seeds.Input.CandidateSource, track))
        {
            throw new ArgumentException("The native-key factors must belong to the lowered track.", nameof(seeds));
        }

        refusal = null;
        if (!(duration > 0) || IsConstant(native))
        {
            return null;
        }

        refusal = Refusal(clip, track, native, seeds, duration, token);
        if (refusal is not null)
        {
            return null;
        }

        try
        {
            return Lower(native, seeds, duration, chargeWork, token, out refusal);
        }
        catch (ArithmeticException error)
        {
            refusal = "The span conversion is not finite: " + error.Message;
            return null;
        }
    }

    /// <summary>Whether every present curve of the track holds one control.</summary>
    private static bool IsConstant(SceneGranny2SrtCurve native)
    {
        return native.Translation is not { ControlPointCount: > 1 } &&
               native.Rotation is not { ControlPointCount: > 1 } &&
               native.ScaleRows.All(static row => row.ControlPointCount <= 1);
    }

    /// <summary>Names the first property of an animated track that the exact conversion cannot take.</summary>
    /// <returns>The reason, or null when the spans may be converted.</returns>
    private static string? Refusal(SceneAnimation clip, SceneMatrixTrack track, SceneGranny2SrtCurve native,
        ModelGltfAnimatedAffineResult seeds, float duration, CancellationToken token)
    {
        if (clip.Clock is not null || track.Clock is not null)
        {
            return "The track maps clip time through a clip or track clock.";
        }

        if (native.ScaleRows.Any(static row => row.ControlPointCount > 1))
        {
            return "The track has animated scale or shear, which has no exact TRS form.";
        }

        if (seeds.Times.Count < 2 || !seeds.Times[0].Equals(0f) || !seeds.Times[^1].Equals(duration))
        {
            return "The native-key factors do not start at zero and end at the clip duration.";
        }

        foreach (var (name, curve) in new[] { ("translation", native.Translation), ("rotation", native.Rotation) })
        {
            if (curve is not { ControlPointCount: > 1 })
            {
                continue;
            }

            if (curve.Degree is not (1 or 2))
            {
                return "The " + name + " curve holds each control until the next knot (degree 0).";
            }

            for (var index = 1; index < curve.ControlPointCount; index++)
            {
                token.ThrowIfCancellationRequested();
                if (curve.Times[index] <= curve.Times[index - 1])
                {
                    return "The " + name + " curve has repeated knots.";
                }
            }

            if (curve.Times[0] > 0 || curve.Times[^1] < duration)
            {
                return "The " + name + " curve does not cover the clip.";
            }
        }

        return null;
    }

    /// <summary>Builds the four channels and checks them against the native matrices.</summary>
    private static ModelGltfGranny2SpanChannels? Lower(SceneGranny2SrtCurve native,
        ModelGltfAnimatedAffineResult seeds, float duration, Action<int>? chargeWork, CancellationToken token,
        out string? refusal)
    {
        refusal = null;
        var (multiplier, scale, child) = Constants(native, seeds, token);
        var first = seeds.Parents[0];
        var last = seeds.Parents[^1];
        ModelGltfGranny2SpanChannel? rotation;
        if (native.Rotation is { ControlPointCount: > 1 } rotationCurve)
        {
            rotation = Spans(rotationCurve, native.SamplingPrecision, duration, multiplier, first.Rotation, true,
                chargeWork, token, out refusal);
            if (rotation is null)
            {
                return null;
            }
        }
        else
        {
            rotation = Held(duration, Components(first.Rotation), Components(last.Rotation));
        }

        ModelGltfGranny2SpanChannel? translation;
        if (native.Translation is { ControlPointCount: > 1 } translationCurve)
        {
            translation = Spans(translationCurve, native.SamplingPrecision, duration, multiplier, first.Rotation,
                false, chargeWork, token, out refusal);
            if (translation is null)
            {
                return null;
            }
        }
        else
        {
            translation = Held(duration, Components(first.Translation), Components(last.Translation));
        }

        var channels = new ModelGltfGranny2SpanChannels(translation, rotation,
            Held(duration, Components(scale), Components(scale)), child);
        refusal = SelfCheck(native, seeds.Input.Magnitude, channels, chargeWork, token);
        return refusal is null ? channels : null;
    }

    /// <summary>Finds the constant right factor of the rotation controls, the helper scale and the child.</summary>
    /// <remarks>Without scale/shear rows the factor is identity, the scale is one and the child is identity.</remarks>
    private static (double[] Multiplier, Vector3 Scale, Quaternion Child) Constants(SceneGranny2SrtCurve native,
        ModelGltfAnimatedAffineResult seeds, CancellationToken token)
    {
        if (native.ScaleRows.Count == 0)
        {
            return (new double[] { 0, 0, 0, 1 }, Vector3.One, Quaternion.Identity);
        }

        var source = native.SampleFrame(0, token).Transform.Rotation;
        var multiplier = new double[] { -source.X, -source.Y, -source.Z, source.W };
        var helper = seeds.Parents[0].Rotation;
        ReadOnlySpan<double> rotation = stackalloc double[] { helper.X, helper.Y, helper.Z, helper.W };
        if (!ModelGltfGranny2SpanMath.Normalize(multiplier))
        {
            throw new ArithmeticException("The native rotation at time zero has no direction.");
        }

        ModelGltfGranny2SpanMath.MultiplyRight(multiplier, rotation);
        if (!ModelGltfGranny2SpanMath.Normalize(multiplier))
        {
            throw new ArithmeticException("The constant rotation factor has no direction.");
        }

        return (multiplier, seeds.Parents[0].Scale, seeds.Children[0].Rotation);
    }

    /// <summary>Converts every knot span of one curve to a CUBICSPLINE segment.</summary>
    /// <param name="curve">A linear or quadratic curve with strictly increasing knots covering the clip.</param>
    /// <param name="precision">The track's sampling precision, used for the native boundary sign alignment.</param>
    /// <param name="duration">The clip duration.</param>
    /// <param name="multiplier">The constant right factor of rotation controls.</param>
    /// <param name="firstKey">The first native-key helper rotation, which chooses the sign of the first key.</param>
    /// <param name="quaternion">Whether the curve is the rotation.</param>
    /// <param name="chargeWork">Optional work accounting, one unit per span.</param>
    /// <param name="token">Cancels the enumeration.</param>
    /// <param name="refusal">The reason a span cannot be converted, or null.</param>
    /// <returns>The channel, or null with a refusal.</returns>
    /// <exception cref="ArithmeticException">A stored value is not finite in Float32.</exception>
    private static ModelGltfGranny2SpanChannel? Spans(SceneGrannyCurve curve, SceneGranny2Precision precision,
        float duration, ReadOnlySpan<double> multiplier, Quaternion firstKey, bool quaternion,
        Action<int>? chargeWork, CancellationToken token, out string? refusal)
    {
        refusal = null;
        var width = quaternion ? 4 : 3;
        var times = new List<float>();
        var values = new List<float>();
        Span<double> controls = stackalloc double[12];
        Span<double> start = stackalloc double[4];
        Span<double> outgoing = stackalloc double[4];
        Span<double> incoming = stackalloc double[4];
        Span<double> end = stackalloc double[4];
        Span<double> previous = stackalloc double[4];
        Span<double> zero = stackalloc double[4];
        zero.Clear();
        previous[0] = firstKey.X;
        previous[1] = firstKey.Y;
        previous[2] = firstKey.Z;
        previous[3] = firstKey.W;
        foreach (var segment in SceneGranny2CurveSegments.Enumerate(curve, 0, duration, precision, quaternion, token))
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            if (segment.IsInstant)
            {
                continue;
            }

            var bernstein = controls[..(3 * width)];
            segment.CopyQuadraticBezierControls(bernstein, token);
            var seconds = (double)segment.EndSeconds - segment.StartSeconds;
            if (quaternion)
            {
                ModelGltfGranny2SpanMath.MultiplyRight(bernstein, multiplier);
                if (Dot(bernstein[..4], previous) < 0)
                {
                    for (var lane = 0; lane < bernstein.Length; lane++)
                    {
                        bernstein[lane] = -bernstein[lane];
                    }
                }

                if (!ModelGltfGranny2SpanMath.RotationHermite(bernstein[..4], bernstein.Slice(4, 4),
                        bernstein.Slice(8, 4), seconds, start, outgoing, incoming, end))
                {
                    refusal = string.Format(CultureInfo.InvariantCulture,
                        "The blended rotation of the knot span ending at {0:R} s comes closer to zero than {1:R}.",
                        segment.EndSeconds, ModelGltfGranny2SpanMath.MinimumRotationNorm);
                    return null;
                }
            }
            else
            {
                ModelGltfGranny2SpanMath.NumericHermite(bernstein[..3], bernstein.Slice(3, 3), bernstein.Slice(6, 3),
                    seconds, start[..3], outgoing[..3], incoming[..3], end[..3]);
            }

            if (times.Count == 0)
            {
                Append(times, values, segment.StartSeconds, zero[..width], start[..width]);
            }
            else if (!Meets(start[..width], previous[..width], quaternion))
            {
                refusal = string.Format(CultureInfo.InvariantCulture, "The {0} spans do not meet at the knot {1:R} s.",
                    quaternion ? "rotation" : "translation", segment.StartSeconds);
                return null;
            }

            for (var lane = 0; lane < width; lane++)
            {
                values[values.Count - width + lane] = Store(outgoing[lane]);
            }

            Append(times, values, segment.EndSeconds, incoming[..width], end[..width]);
            for (var lane = 0; lane < width; lane++)
            {
                previous[lane] = values[values.Count - 2 * width + lane];
            }
        }

        return new ModelGltfGranny2SpanChannel(times.ToArray(), values.ToArray(), width,
            SceneInterpolation.CubicSpline);
    }

    /// <summary>Appends one CUBICSPLINE key with a zero outgoing tangent, which the next span may replace.</summary>
    private static void Append(List<float> times, List<float> values, float seconds, ReadOnlySpan<double> incoming,
        ReadOnlySpan<double> value)
    {
        times.Add(seconds);
        foreach (var component in incoming)
        {
            values.Add(Store(component));
        }

        foreach (var component in value)
        {
            values.Add(Store(component));
        }

        for (var lane = 0; lane < value.Length; lane++)
        {
            values.Add(0);
        }
    }

    /// <summary>Whether a span starts where the previous stored key ends.</summary>
    /// <remarks>Rotation lanes are unit sized; a translation lane is compared relative to its own size.</remarks>
    private static bool Meets(ReadOnlySpan<double> start, ReadOnlySpan<double> stored, bool quaternion)
    {
        for (var lane = 0; lane < start.Length; lane++)
        {
            var tolerance = quaternion ? SeamTolerance : SeamTolerance * Math.Max(1, Math.Abs(stored[lane]));
            if (!(Math.Abs(start[lane] - stored[lane]) <= tolerance))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Writes two LINEAR keys at zero and at the clip duration.</summary>
    private static ModelGltfGranny2SpanChannel Held(float duration, float[] first, float[] last)
    {
        var values = new float[first.Length + last.Length];
        first.CopyTo(values, 0);
        last.CopyTo(values, first.Length);
        return new ModelGltfGranny2SpanChannel(new[] { 0f, duration }, values, first.Length,
            SceneInterpolation.Linear);
    }

    /// <summary>
    ///     Compares the lowered channels with the native matrices at every key and every segment midpoint of the
    ///     rotation and translation channels.
    /// </summary>
    /// <returns>Null when every affine lane is within the allowance, otherwise the first difference found.</returns>
    private static string? SelfCheck(SceneGranny2SrtCurve native, double magnitude,
        ModelGltfGranny2SpanChannels channels, Action<int>? chargeWork, CancellationToken token)
    {
        var allowance = SelfCheckFactor * ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * magnitude;
        var child = new SceneTrs(Vector3.Zero, channels.ChildRotation, Vector3.One).ToMatrix();
        Span<double> translation = stackalloc double[3];
        Span<double> rotation = stackalloc double[4];
        Span<double> scale = stackalloc double[3];
        foreach (var seconds in Probes(channels, token))
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            if (!channels.Translation.Sample(seconds, translation) || !channels.Rotation.Sample(seconds, rotation) ||
                !channels.Scale.Sample(seconds, scale))
            {
                return string.Create(CultureInfo.InvariantCulture,
                    $"The lowered channels are not finite at {seconds:R} s.");
            }

            var helper = new SceneTrs(
                new Vector3((float)translation[0], (float)translation[1], (float)translation[2]),
                new Quaternion((float)rotation[0], (float)rotation[1], (float)rotation[2], (float)rotation[3]),
                new Vector3((float)scale[0], (float)scale[1], (float)scale[2]));
            var written = child * helper.ToMatrix();
            var expected = native.SampleFrame(seconds, token).ComposeWorld(Matrix4x4.Identity, token);
            for (var row = 0; row < 4; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    var difference = Math.Abs((double)written[row, column] - expected[row, column]);
                    if (!(difference <= allowance))
                    {
                        return string.Format(CultureInfo.InvariantCulture,
                            "The lowered channels differ from the native matrix by {0:R} in row {1}, column {2} " +
                            "at {3:R} s; the allowance is {4:R}.", difference, row, column, seconds, allowance);
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Lists the key times and segment midpoints of the rotation and translation channels.</summary>
    private static SortedSet<float> Probes(ModelGltfGranny2SpanChannels channels, CancellationToken token)
    {
        var probes = new SortedSet<float>();
        foreach (var times in new[] { channels.Rotation.Times, channels.Translation.Times })
        {
            for (var key = 0; key < times.Count; key++)
            {
                token.ThrowIfCancellationRequested();
                probes.Add(times[key]);
                if (key > 0)
                {
                    probes.Add((float)(((double)times[key - 1] + times[key]) / 2));
                }
            }
        }

        return probes;
    }

    /// <summary>Rounds one value to Float32 storage.</summary>
    /// <exception cref="ArithmeticException">The value is not finite in Float32.</exception>
    private static float Store(double value)
    {
        var stored = (float)value;
        if (!float.IsFinite(stored))
        {
            throw new ArithmeticException("A lowered key value or tangent is not finite in Float32.");
        }

        return stored;
    }

    /// <summary>The four-lane dot product.</summary>
    private static double Dot(ReadOnlySpan<double> first, ReadOnlySpan<double> second)
    {
        double sum = 0;
        for (var lane = 0; lane < 4; lane++)
        {
            sum += first[lane] * second[lane];
        }

        return sum;
    }

    /// <summary>The components of a rotation, XYZW.</summary>
    private static float[] Components(Quaternion value)
    {
        return [value.X, value.Y, value.Z, value.W];
    }

    /// <summary>The components of a vector, XYZ.</summary>
    private static float[] Components(Vector3 value)
    {
        return [value.X, value.Y, value.Z];
    }
}
