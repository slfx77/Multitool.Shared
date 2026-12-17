// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Lowers one sampled Granny 1 track exactly onto its helper node: each knot span of its translation and rotation
///     curves becomes one glTF CUBICSPLINE segment whose keys are the source knots.
/// </summary>
/// <remarks>
///     <para>
///         The qualified Granny 1.2b local matrix is, in row-vector order, S R(q) Ms + T, where S is the source
///         scale/shear, q the mapping quaternion times the blended curve quaternion b(t) (the runtime's three fast
///         normalization steps only rescale it), Ms the mapping's scale (identity up to Float32 rounding for the default
///         bind-against-itself mapping) and T the mapping applied to the curve position, which is affine in it. On a knot
///         span b(t) and the curve position are polynomials of degree at most two
///         (<see cref="SceneGranny1CurveSpans" />), so the translation span is its own cubic Hermite segment, and the
///         rotation span m b(u) m' keeps its direction under the linear rescale of
///         <see cref="ModelGltfGranny2SpanMath.RotationHermite" />. This is the construction of
///         <see cref="ModelGltfGranny2SpanLowering" /> with the Granny 1 mapping multiplied on the left.
///     </para>
///     <para>
///         A constant S stays exact through one constant right factor: the first sampled key's factors give the helper
///         rotation h0, the helper scale D and the child rotation c with S R(q0) = R(c) D R(h0), and then
///         S R(q) = R(c) D R(q m') with m' = conj(q0) h0. S counts as constant when every control of every scale row
///         equals the first within the stored-factor allowance (1e-6 of max(1, |component|)); the corpus's degree-one
///         scale rows differ by about 2e-7. A sampled self-check against the qualified runtime guards the arithmetic of
///         the conversion; it is not the fidelity statement, which remains the saved-pose row.
///     </para>
///     <para>
///         The track keeps its sampled LINEAR factor keys, and the clip's row says why, when it has a clock, animated
///         scale or shear, a curve of degree zero, repeated knots, a curve that does not cover the clip, a rotation span
///         whose blend comes near zero, spans that do not meet, or a failed self-check.
///     </para>
/// </remarks>
internal static class ModelGltfGranny1SpanLowering
{
    /// <summary>The largest difference per lane between a stored key and the next span's own start value.</summary>
    private const double SeamTolerance = 1e-6;

    /// <summary>The self-check allowance in units of the stored-factor allowance times the track magnitude.</summary>
    private const double SelfCheckFactor = 4;

    /// <summary>Converts the track's knot spans when it can be lowered exactly.</summary>
    /// <param name="clip">The original clip that holds the track.</param>
    /// <param name="track">The Granny 1 matrix track.</param>
    /// <param name="seeds">The track's sampled factors, whose first key fixes the constant factors.</param>
    /// <param name="duration">The complete output window in seconds, the last sampled key.</param>
    /// <param name="chargeWork">Optional persistent work accounting: one unit per span and per checked time.</param>
    /// <param name="token">Cancels the conversion.</param>
    /// <param name="refusal">Null when the track is converted or is constant; otherwise why it keeps its factor keys.</param>
    /// <returns>The exact helper channels, or null when the sampled factor keys are kept.</returns>
    /// <exception cref="ArgumentNullException">The clip, track or seeds are null.</exception>
    /// <exception cref="ArgumentException">The track is not Granny 1, or the seeds are another track's.</exception>
    internal static ModelGltfGranny2SpanChannels? TryLower(SceneAnimation clip, SceneMatrixTrack track,
        ModelGltfAnimatedAffineResult seeds, float duration, Action<int>? chargeWork, CancellationToken token,
        out string? refusal)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(seeds);
        var source = track.GrannySrt ??
                     throw new ArgumentException("Span lowering requires a Granny 1 track.", nameof(track));
        if (!ReferenceEquals(seeds.Input.CandidateSource, track))
        {
            throw new ArgumentException("The sampled factors must belong to the lowered track.", nameof(seeds));
        }

        refusal = null;
        if (!(duration > 0) || IsConstant(source))
        {
            return null;
        }

        refusal = Refusal(clip, track, duration, token);
        if (refusal is not null)
        {
            return null;
        }

        if (seeds.Times.Count < 2 || !seeds.Times[0].Equals(0f) || !seeds.Times[^1].Equals(duration))
        {
            refusal = "The sampled factors do not start at zero and end at the clip duration.";
            return null;
        }

        try
        {
            return Lower(source, seeds, duration, chargeWork, token, out refusal);
        }
        catch (ArithmeticException error)
        {
            refusal = "The span conversion is not finite: " + error.Message;
            return null;
        }
    }

    /// <summary>
    ///     Names the first property of a track that the exact conversion cannot take, before any factor exists, so a
    ///     plan can factor only the knots of a track the spans will replace.
    /// </summary>
    /// <param name="clip">The original clip that holds the track.</param>
    /// <param name="track">The Granny 1 matrix track.</param>
    /// <param name="duration">The complete output window in seconds.</param>
    /// <param name="token">Cancels the checks.</param>
    /// <returns>The reason, or null when the track is constant or its spans may be converted.</returns>
    /// <exception cref="ArgumentException">The track is not Granny 1.</exception>
    internal static string? Refusal(SceneAnimation clip, SceneMatrixTrack track, float duration,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(track);
        var source = track.GrannySrt ??
                     throw new ArgumentException("Span lowering requires a Granny 1 track.", nameof(track));
        if (!(duration > 0) || IsConstant(source))
        {
            return null;
        }

        if (clip.Clock is not null || track.Clock is not null)
        {
            return "The track maps clip time through a clip or track clock.";
        }

        foreach (var row in source.ScaleRows)
        {
            if (!IsHeld(row, token))
            {
                return "The track has animated scale or shear, which has no exact TRS form.";
            }
        }

        foreach (var (name, curve) in new[] { ("translation", source.Translation), ("rotation", source.Rotation) })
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

    /// <summary>Whether every present curve of the track holds one control, so its sampled keys are already exact.</summary>
    /// <param name="source">The Granny 1 source.</param>
    /// <returns>True for a constant track.</returns>
    internal static bool IsConstant(SceneGranny1SrtCurve source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Translation is not { ControlPointCount: > 1 } &&
               source.Rotation is not { ControlPointCount: > 1 } &&
               source.ScaleRows.All(static row => row.ControlPointCount <= 1);
    }

    /// <summary>Whether every control of a scale row equals its first within the stored-factor allowance.</summary>
    private static bool IsHeld(SceneGrannyCurve row, CancellationToken token)
    {
        var width = row.ComponentCount;
        for (var control = 1; control < row.ControlPointCount; control++)
        {
            token.ThrowIfCancellationRequested();
            for (var lane = 0; lane < width; lane++)
            {
                double first = row.ControlPoints[lane];
                double value = row.ControlPoints[control * width + lane];
                var allowance = ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError *
                                Math.Max(1, Math.Abs(first));
                if (!(Math.Abs(value - first) <= allowance))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Builds the four channels and checks them against the qualified runtime.</summary>
    private static ModelGltfGranny2SpanChannels? Lower(SceneGranny1SrtCurve source,
        ModelGltfAnimatedAffineResult seeds, float duration, Action<int>? chargeWork, CancellationToken token,
        out string? refusal)
    {
        refusal = null;
        var (multiplier, scale, child) = Constants(source, seeds, token);
        var mapping = source.Mapping.Rotation;
        ReadOnlySpan<double> left = [mapping.X, mapping.Y, mapping.Z, mapping.W];
        var first = seeds.Parents[0];
        var last = seeds.Parents[^1];
        ModelGltfGranny2SpanChannel? rotation;
        if (source.Rotation is { ControlPointCount: > 1 } rotationCurve)
        {
            rotation = RotationSpans(rotationCurve, duration, left, multiplier, first.Rotation, chargeWork, token,
                out refusal);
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
        if (source.Translation is { ControlPointCount: > 1 } translationCurve)
        {
            translation = TranslationSpans(translationCurve, source.Mapping, duration, chargeWork, token,
                out refusal);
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
        refusal = SelfCheck(source, seeds.Input.Magnitude, channels, chargeWork, token);
        return refusal is null ? channels : null;
    }

    /// <summary>Finds the constant right factor of the composed rotation, the helper scale and the child.</summary>
    /// <remarks>The composed rotation at time zero is the runtime frame's, mapping included, before its last fast step.</remarks>
    private static (double[] Multiplier, Vector3 Scale, Quaternion Child) Constants(SceneGranny1SrtCurve source,
        ModelGltfAnimatedAffineResult seeds, CancellationToken token)
    {
        var composed = source.SampleFrame(0, token).Rotation;
        var multiplier = new double[] { -composed.X, -composed.Y, -composed.Z, composed.W };
        var helper = seeds.Parents[0].Rotation;
        ReadOnlySpan<double> rotation = [helper.X, helper.Y, helper.Z, helper.W];
        if (!ModelGltfGranny2SpanMath.Normalize(multiplier))
        {
            throw new ArithmeticException("The composed rotation at time zero has no direction.");
        }

        ModelGltfGranny2SpanMath.MultiplyRight(multiplier, rotation);
        if (!ModelGltfGranny2SpanMath.Normalize(multiplier))
        {
            throw new ArithmeticException("The constant rotation factor has no direction.");
        }

        return (multiplier, seeds.Parents[0].Scale, seeds.Children[0].Rotation);
    }

    /// <summary>Converts every rotation knot span to a CUBICSPLINE segment of m b(u) m'.</summary>
    /// <param name="curve">A linear or quadratic rotation curve with strictly increasing knots covering the clip.</param>
    /// <param name="duration">The clip duration.</param>
    /// <param name="left">The mapping quaternion, which multiplies each blend on the left.</param>
    /// <param name="multiplier">The constant right factor.</param>
    /// <param name="firstKey">The first sampled helper rotation, which chooses the sign of the first key.</param>
    /// <param name="chargeWork">Optional work accounting, one unit per span.</param>
    /// <param name="token">Cancels the enumeration.</param>
    /// <param name="refusal">The reason a span cannot be converted, or null.</param>
    /// <returns>The channel, or null with a refusal.</returns>
    private static ModelGltfGranny2SpanChannel? RotationSpans(SceneGrannyCurve curve, float duration,
        ReadOnlySpan<double> left, ReadOnlySpan<double> multiplier, Quaternion firstKey, Action<int>? chargeWork,
        CancellationToken token, out string? refusal)
    {
        refusal = null;
        var times = new List<float>();
        var values = new List<float>();
        Span<double> start = stackalloc double[4];
        Span<double> outgoing = stackalloc double[4];
        Span<double> incoming = stackalloc double[4];
        Span<double> end = stackalloc double[4];
        Span<double> zero = stackalloc double[4];
        Span<double> previous = stackalloc double[] { firstKey.X, firstKey.Y, firstKey.Z, firstKey.W };
        zero.Clear();
        foreach (var (spanStart, spanEnd, controls) in SceneGranny1CurveSpans.Enumerate(curve, 0, duration, token))
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            var bernstein = controls.AsSpan();
            MultiplyLeft(bernstein, left);
            ModelGltfGranny2SpanMath.MultiplyRight(bernstein, multiplier);
            if (Dot(bernstein[..4], previous) < 0)
            {
                for (var lane = 0; lane < bernstein.Length; lane++)
                {
                    bernstein[lane] = -bernstein[lane];
                }
            }

            if (!ModelGltfGranny2SpanMath.RotationHermite(bernstein[..4], bernstein.Slice(4, 4), bernstein.Slice(8, 4),
                    (double)spanEnd - spanStart, start, outgoing, incoming, end))
            {
                refusal = string.Format(CultureInfo.InvariantCulture,
                    "The blended rotation of the knot span ending at {0:R} s comes closer to zero than {1:R}.",
                    spanEnd, ModelGltfGranny2SpanMath.MinimumRotationNorm);
                return null;
            }

            if (!Continue(times, values, spanStart, spanEnd, start, outgoing, incoming, end, zero, previous, true))
            {
                refusal = string.Format(CultureInfo.InvariantCulture,
                    "The rotation spans do not meet at the knot {0:R} s.", spanStart);
                return null;
            }
        }

        return new ModelGltfGranny2SpanChannel(times.ToArray(), values.ToArray(), 4, SceneInterpolation.CubicSpline);
    }

    /// <summary>Converts every translation knot span, mapped through the runtime's affine mapping, to a segment.</summary>
    /// <param name="curve">A linear or quadratic position curve with strictly increasing knots covering the clip.</param>
    /// <param name="mapping">The prepared rest mapping whose rotation and scale move every curve position.</param>
    /// <param name="duration">The clip duration.</param>
    /// <param name="chargeWork">Optional work accounting, one unit per span.</param>
    /// <param name="token">Cancels the enumeration.</param>
    /// <param name="refusal">The reason a span cannot be converted, or null.</param>
    /// <returns>The channel, or null with a refusal.</returns>
    private static ModelGltfGranny2SpanChannel? TranslationSpans(SceneGrannyCurve curve, SceneGrannySrt mapping,
        float duration, Action<int>? chargeWork, CancellationToken token, out string? refusal)
    {
        refusal = null;
        // The mapped position is T0 + p.x A0 + p.y A1 + p.z A2, read from the runtime's own composition.
        var origin = Map(mapping, Vector3.Zero);
        var axes = new[] { Map(mapping, Vector3.UnitX), Map(mapping, Vector3.UnitY), Map(mapping, Vector3.UnitZ) };
        var times = new List<float>();
        var values = new List<float>();
        Span<double> mapped = stackalloc double[9];
        Span<double> start = stackalloc double[3];
        Span<double> outgoing = stackalloc double[3];
        Span<double> incoming = stackalloc double[3];
        Span<double> end = stackalloc double[3];
        Span<double> zero = stackalloc double[3];
        Span<double> previous = stackalloc double[3];
        zero.Clear();
        foreach (var (spanStart, spanEnd, controls) in SceneGranny1CurveSpans.Enumerate(curve, 0, duration, token))
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            for (var control = 0; control < 3; control++)
            {
                for (var lane = 0; lane < 3; lane++)
                {
                    var value = origin[lane];
                    for (var axis = 0; axis < 3; axis++)
                    {
                        value += controls[control * 3 + axis] * (axes[axis][lane] - origin[lane]);
                    }

                    mapped[control * 3 + lane] = value;
                }
            }

            ModelGltfGranny2SpanMath.NumericHermite(mapped[..3], mapped.Slice(3, 3), mapped.Slice(6, 3),
                (double)spanEnd - spanStart, start, outgoing, incoming, end);
            if (!Continue(times, values, spanStart, spanEnd, start, outgoing, incoming, end, zero, previous, false))
            {
                refusal = string.Format(CultureInfo.InvariantCulture,
                    "The translation spans do not meet at the knot {0:R} s.", spanStart);
                return null;
            }
        }

        return new ModelGltfGranny2SpanChannel(times.ToArray(), values.ToArray(), 3, SceneInterpolation.CubicSpline);
    }

    /// <summary>Appends one segment's keys after checking that it starts where the previous one ended.</summary>
    /// <returns>False when the segment does not meet the previous stored key.</returns>
    private static bool Continue(List<float> times, List<float> values, float spanStart, float spanEnd,
        ReadOnlySpan<double> start, ReadOnlySpan<double> outgoing, ReadOnlySpan<double> incoming,
        ReadOnlySpan<double> end, ReadOnlySpan<double> zero, Span<double> previous, bool quaternion)
    {
        var width = start.Length;
        if (times.Count == 0)
        {
            Append(times, values, spanStart, zero, start);
        }
        else if (!Meets(start, previous, quaternion))
        {
            return false;
        }

        for (var lane = 0; lane < width; lane++)
        {
            values[values.Count - width + lane] = Store(outgoing[lane]);
        }

        Append(times, values, spanEnd, incoming, end);
        for (var lane = 0; lane < width; lane++)
        {
            previous[lane] = values[values.Count - 2 * width + lane];
        }

        return true;
    }

    /// <summary>The runtime's mapped position of one curve position, read through its own composition.</summary>
    private static double[] Map(SceneGrannySrt mapping, Vector3 position)
    {
        var composed = SceneGrannySrtMath.Compose(new SceneGrannySrt(position, Quaternion.Identity,
            Matrix4x4.Identity), mapping).Translation;
        return [composed.X, composed.Y, composed.Z];
    }

    /// <summary>Multiplies each XYZW control on the left by a constant quaternion, in place: q becomes m q.</summary>
    private static void MultiplyLeft(Span<double> controls, ReadOnlySpan<double> constant)
    {
        double mx = constant[0], my = constant[1], mz = constant[2], mw = constant[3];
        for (var offset = 0; offset < controls.Length; offset += 4)
        {
            double x = controls[offset], y = controls[offset + 1], z = controls[offset + 2], w = controls[offset + 3];
            controls[offset] = mw * x + mx * w + my * z - mz * y;
            controls[offset + 1] = mw * y - mx * z + my * w + mz * x;
            controls[offset + 2] = mw * z + mx * y - my * x + mz * w;
            controls[offset + 3] = mw * w - mx * x - my * y - mz * z;
        }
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
    ///     Compares the lowered channels with the qualified runtime at every key and every segment midpoint of the
    ///     rotation and translation channels.
    /// </summary>
    /// <returns>Null when every affine lane is within the allowance, otherwise the first difference found.</returns>
    private static string? SelfCheck(SceneGranny1SrtCurve source, double magnitude,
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
            var expected = source.Sample(seconds, token);
            for (var row = 0; row < 4; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    var difference = Math.Abs((double)written[row, column] - expected[row, column]);
                    if (!(difference <= allowance))
                    {
                        return string.Format(CultureInfo.InvariantCulture,
                            "The lowered channels differ from the runtime matrix by {0:R} in row {1}, column {2} " +
                            "at {3:R} s; the allowance is {4:R}.", difference, row, column, seconds, allowance);
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Lists the key times and segment midpoints of the rotation and translation channels, as Float32.</summary>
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
