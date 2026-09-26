// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Bound = Slfx77.Multitool.Media.Models.ModelGltfQuaternionInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Converts analytic quaternion reference curves into bounded glTF rotation keys.</summary>
/// <remarks>Continuous spans use analytic Bézier subdivision, not an FPS grid. Each accepted span has a
/// continuous angular certificate covering reference-control uncertainty, Float32 output quaternions,
/// shortest-path slerp and Float32 key-time displacement, plus any separately declared runtime rounding allowance.
/// The B-spline adapter retains its existing reference-curve scope. Admission retains only depth-bounded scratch.
/// The bound is conservative: near-zero curves or an inconclusive certificate are refused, never sampled
/// optimistically. The maximum angular error is one tenth of a degree.</remarks>
internal static class ModelGltfQuaternionSpline
{
    internal const int MaximumKeys = 1_048_576;
    private const int MaximumDepth = 32;
    private const int MaximumCertificateNodes = 4_194_304;
    private const double RelativeNormFloor = 1e-12;
    private static readonly double AllowedRadians = Math.BitDecrement(
        Math.BitDecrement(Math.BitDecrement(Math.PI) / 180) * Math.BitDecrement(0.1));

    /// <summary>Proves conversion admission and counts keys without allocating output-sized buffers.</summary>
    /// <param name="curve">The immutable four-component source spline.</param>
    /// <param name="token">Cancels extraction, subdivision and key counting.</param>
    /// <returns>A conservative continuous error bound, or an explicit representation failure.</returns>
    internal static ModelGltfQuaternionSplineAnalysis Analyze(SceneBSplineCurve curve, CancellationToken token)
    {
        try
        {
            var output = Traverse(curve, null, null, token);
            return new(true, output.Count, output.MaximumErrorRadians, null);
        }
        catch (NotSupportedException exception) { return new(false, 0, 0, exception.Message); }
        catch (ArithmeticException exception) { return new(false, 0, 0, exception.Message); }
    }

    /// <summary>Counts continuously certified keys without allocating output-sized buffers.</summary>
    /// <param name="curve">The immutable continuous reference and its independent source-rounding allowances.</param>
    /// <param name="token">Cancels reference extraction, proof and key counting.</param>
    /// <returns>A conservative angular bound including the declared source arithmetic, or an explicit refusal.</returns>
    internal static ModelGltfQuaternionSplineAnalysis Analyze(IModelGltfQuaternionCurve curve, CancellationToken token)
    {
        try
        {
            var output = Traverse(curve, null, null, token);
            return new(true, output.Count, output.MaximumErrorRadians, null);
        }
        catch (NotSupportedException exception) { return new(false, 0, 0, exception.Message); }
        catch (ArithmeticException exception) { return new(false, 0, 0, exception.Message); }
    }

    /// <summary>Allocates exactly the admitted keys and repeats the identical deterministic traversal.</summary>
    /// <param name="curve">The unchanged source spline.</param>
    /// <param name="token">Cancels before or during publication; incomplete arrays never escape.</param>
    /// <returns>STEP for degree zero, otherwise LINEAR quaternion keys interpreted using glTF slerp.</returns>
    /// <exception cref="NotSupportedException">The source cannot meet the angular, timeline or key-count bound.</exception>
    internal static (SceneInterpolation Interpolation, float[] Times, float[] Values) Emit(
        SceneBSplineCurve curve, CancellationToken token)
    {
        var analysis = Analyze(curve, token);
        if (!analysis.IsSupported) throw new NotSupportedException(analysis.Reason);
        token.ThrowIfCancellationRequested();
        var times = new float[analysis.KeyCount];
        var values = new float[checked(analysis.KeyCount * 4)];
        var output = Traverse(curve, times, values, token);
        if (output.Count != analysis.KeyCount)
            throw new InvalidDataException("Quaternion spline admission and emission produced different key counts.");
        return (curve.Degree == 0 ? SceneInterpolation.Step : SceneInterpolation.Linear, times, values);
    }

    /// <summary>Allocates exactly the admitted continuous keys and repeats the deterministic proof traversal.</summary>
    /// <param name="curve">The unchanged reference spans and source-arithmetic allowances.</param>
    /// <param name="token">Cancels before allocation or during unpublished output construction.</param>
    /// <returns>LINEAR quaternion keys interpreted using glTF shortest-path slerp.</returns>
    /// <exception cref="NotSupportedException">The angular, conditioning, timeline or work bound cannot be established.</exception>
    internal static (SceneInterpolation Interpolation, float[] Times, float[] Values) Emit(
        IModelGltfQuaternionCurve curve, CancellationToken token)
    {
        var analysis = Analyze(curve, token);
        if (!analysis.IsSupported) throw new NotSupportedException(analysis.Reason);
        token.ThrowIfCancellationRequested();
        var times = new float[analysis.KeyCount];
        var values = new float[checked(analysis.KeyCount * 4)];
        var output = Traverse(curve, times, values, token);
        if (output.Count != analysis.KeyCount)
            throw new InvalidDataException("Quaternion curve admission and emission produced different key counts.");
        return (SceneInterpolation.Linear, times, values);
    }

    /// <summary>Walks immutable source spans with one common admission/publication implementation.</summary>
    private static ModelGltfQuaternionSplineOutput Traverse(SceneBSplineCurve curve, float[]? times,
        float[]? values, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        ModelGltfSplineTimeline.RequireDomain(curve);
        if (curve.ComponentCount != 4)
            throw new NotSupportedException("Quaternion spline conversion requires four source components.");
        if (curve.Degree != 0) return Traverse(new ModelGltfBSplineQuaternionCurve(curve), times, values, token);
        var output = new ModelGltfQuaternionSplineOutput(times, values);
        Step(curve, output, token);
        return output;
    }

    /// <summary>Proves global reference speed and conditioning before counting or emitting adaptive keys.</summary>
    /// <param name="curve">Continuous reference spans with a global runtime-rounding allowance.</param>
    /// <param name="times">Optional exactly sized publication storage; null performs admission only.</param>
    /// <param name="values">Optional exactly sized XYZW publication storage.</param>
    /// <param name="token">Cancels both proof passes and publication.</param>
    /// <returns>The counted or emitted keys and their maximum outward-rounded angular certificate.</returns>
    private static ModelGltfQuaternionSplineOutput Traverse(IModelGltfQuaternionCurve curve, float[]? times,
        float[]? values, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (curve.SpanCount <= 0 || curve.SpanCount >= MaximumKeys)
            throw new NotSupportedException("Quaternion reference spans exceed the supported key-count domain.");
        // Signed source timelines are allowed: only clocked channels present them, and the clock stage retimes the
        // emitted keys into nonnegative GLB time.
        if (!float.IsFinite(curve.StartSeconds) || !float.IsFinite(curve.StopSeconds) || !(curve.StopSeconds > curve.StartSeconds))
            throw new NotSupportedException("Quaternion conversion requires a finite increasing timeline.");
        if (!double.IsFinite(curve.SourceRoundingRadius) || curve.SourceRoundingRadius < 0 ||
            !double.IsFinite(curve.NormalizedRoundingErrorRadians) || curve.NormalizedRoundingErrorRadians < 0)
            throw new NotSupportedException("Quaternion source-rounding allowances must be finite and nonnegative.");
        var output = new ModelGltfQuaternionSplineOutput(times, values);
        var spanCount = curve.SpanCount;
        Span<Bound> controls = stackalloc Bound[16];
        var maximumSpeed = 0d;
        var minimumNorm = double.PositiveInfinity;
        var certificateNodes = 0;
        for (var span = 0; span < spanCount; span++)
        {
            token.ThrowIfCancellationRequested();
            curve.ReadControls(span, controls, token);
            var floor = NormFloor(controls);
            maximumSpeed = Math.Max(maximumSpeed, Speed(controls, curve.Boundary(span),
                curve.Boundary(span + 1), floor, 0, ref minimumNorm, ref certificateNodes, token));
        }
        var sourceError = SourceError(curve.SourceRoundingRadius, curve.NormalizedRoundingErrorRadians, minimumNorm);
        for (var span = 0; span < spanCount; span++)
        {
            token.ThrowIfCancellationRequested();
            curve.ReadControls(span, controls, token);
            if (span == 0) output.Add(curve.StartSeconds, RoundQuaternion(controls[..4]));
            EmitSpan(controls, curve.Boundary(span), curve.Boundary(span + 1),
                maximumSpeed, sourceError, NormFloor(controls), 0, output, ref certificateNodes, token);
        }
        return output;
    }

    /// <summary>Bounds runtime direction error independently from the continuous reference and its angular speed.</summary>
    /// <param name="radius">Global raw-component Euclidean rounding radius, retained unchanged under subdivision.</param>
    /// <param name="normalizationError">Global additional normalization direction error in SO(3) radians.</param>
    /// <param name="minimumNorm">The smallest proved reference norm over all covering proof leaves.</param>
    /// <returns>An outward-rounded allowance valid even when rounded key times enter neighboring source spans.</returns>
    /// <exception cref="NotSupportedException">Rounding reaches a possible zero quaternion or exhausts the angular budget.</exception>
    private static double SourceError(double radius, double normalizationError, double minimumNorm)
    {
        if (radius == 0 && normalizationError == 0) return 0;
        if (!(minimumNorm > radius))
            throw new NotSupportedException("Quaternion source rounding reaches an unproved or zero norm.");
        var error = Bound.Exact(normalizationError);
        if (radius != 0)
            error += Bound.Exact(2) * Bound.Exact(radius) / (Bound.Exact(minimumNorm) - Bound.Exact(radius));
        RequireError(error.High);
        return error.High;
    }

    /// <summary>Preserves every degree-zero discontinuity at an exactly representable source time.</summary>
    private static void Step(SceneBSplineCurve curve, ModelGltfQuaternionSplineOutput output, CancellationToken token)
    {
        Span<Bound> controls = stackalloc Bound[16];
        Span<Bound> rounded = stackalloc Bound[4];
        Span<Bound> normalized = stackalloc Bound[4];
        Span<Bound> reference = stackalloc Bound[4];
        var count = curve.ControlPointCount;
        for (var span = 0; span < count; span++)
        {
            ModelGltfBSplineQuaternionCurve.ReadControls(curve, span, controls, token);
            var time = ModelGltfSplineTimeline.Time(curve, span, count);
            if (!ModelGltfSplineTimeline.IsExact(curve, time, span, count))
                throw new NotSupportedException("A degree-zero quaternion discontinuity is not an exact Float32 key time.");
            var quaternion = RoundQuaternion(controls[..4]);
            QuaternionIntervals(quaternion, rounded);
            Normalize(controls[..4], normalized);
            CenterReference(controls, reference);
            var minimum = Math.Min(ProjectionMinimum(normalized, reference), ProjectionMinimum(rounded, reference));
            if (!(minimum > 0)) throw new NotSupportedException("A degree-zero quaternion normalization is unprovable.");
            var error = (Bound.Exact(2) * DifferenceNorm(normalized, rounded) / Bound.Exact(minimum)).High;
            RequireError(error);
            output.MaximumErrorRadians = Math.Max(output.MaximumErrorRadians, error);
            output.Add(time, quaternion);
        }
        output.Add(curve.StopSeconds, output.LastValue);
    }

    /// <summary>Sets a scale-relative lower-norm admission floor that remains fixed while subdividing a source span.</summary>
    private static double NormFloor(ReadOnlySpan<Bound> controls)
    {
        var scale = 0d;
        for (var i = 0; i < 4; i++) scale = Math.Max(scale, Norm(controls.Slice(i * 4, 4)).High);
        if (!(scale > 0) || !double.IsFinite(scale))
            throw new NotSupportedException("A quaternion spline has no finite nonzero source-control scale.");
        return (Bound.Exact(scale) * Bound.Exact(RelativeNormFloor)).High;
    }

    /// <summary>Bounds reference angular speed and retains the minimum norm over covering proof leaves.</summary>
    /// <remarks>The exact reference is continuous; runtime rounding is a separate allowance, never a speed term.
    /// The maximum of these covering local bounds also bounds motion across source knots and into endpoint holds. This closes Float32 key-time
    /// displacement even when a rounded output interval extends into a neighboring source span.</remarks>
    /// <param name="controls">Sixteen exact-real component enclosures for the current reference span.</param>
    /// <param name="start">Enclosure of its exact starting time.</param>
    /// <param name="stop">Enclosure of its exact stopping time.</param>
    /// <param name="floor">Fixed scale-relative conditioning threshold for the original span.</param>
    /// <param name="depth">Current depth within the bounded subdivision tree.</param>
    /// <param name="minimumNorm">Accumulates the smallest proved norm over all covering leaves, including other source spans.</param>
    /// <param name="certificateNodes">Shared proof-work count across admission and key emission.</param>
    /// <param name="token">Cancels each proof node.</param>
    /// <returns>A conservative angular speed bound for the complete supplied reference span.</returns>
    private static double Speed(ReadOnlySpan<Bound> controls, Bound start, Bound stop, double floor,
        int depth, ref double minimumNorm, ref int certificateNodes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        AdmitNode(ref certificateNodes);
        RequireEndpoints(controls, floor);
        var duration = stop - start;
        if (!(duration.Low > 0)) throw new NotSupportedException("Quaternion source-time bounds overlap after subdivision.");
        Span<Bound> reference = stackalloc Bound[4];
        CenterReference(controls, reference);
        var minimum = ProjectionMinimum(controls, reference);
        if (minimum > floor)
        {
            minimumNorm = Math.Min(minimumNorm, minimum);
            Span<Bound> derivative = stackalloc Bound[4];
            var largest = 0d;
            for (var i = 0; i < 3; i++)
            {
                for (var c = 0; c < 4; c++) derivative[c] = Bound.Exact(3) * (controls[(i + 1) * 4 + c] - controls[i * 4 + c]);
                largest = Math.Max(largest, Norm(derivative).High);
            }
            var speed = (Bound.Exact(2) * Bound.Exact(largest) / (Bound.Exact(minimum) * duration)).High;
            if (!double.IsFinite(speed)) throw new NotSupportedException("Quaternion source angular speed has no finite bound.");
            return speed;
        }
        RequireDepth(depth);
        Span<Bound> left = stackalloc Bound[16]; Span<Bound> right = stackalloc Bound[16];
        Split(controls, left, right);
        var middle = (start + stop) / Bound.Exact(2);
        return Math.Max(Speed(left, start, middle, floor, depth + 1, ref minimumNorm, ref certificateNodes, token),
            Speed(right, middle, stop, floor, depth + 1, ref minimumNorm, ref certificateNodes, token));
    }

    /// <summary>Accepts one continuously certified interval or subdivides its exact-real polynomial enclosure.</summary>
    /// <param name="controls">The current reference span's sixteen component enclosures.</param>
    /// <param name="start">Its exact starting-time enclosure.</param>
    /// <param name="stop">Its exact stopping-time enclosure.</param>
    /// <param name="maximumSpeed">Global reference angular speed covering rounded boundary displacement.</param>
    /// <param name="sourceError">Global runtime rounding direction allowance, unchanged by subdivision.</param>
    /// <param name="floor">Fixed original-span conditioning threshold.</param>
    /// <param name="depth">Current depth within the bounded subdivision tree.</param>
    /// <param name="output">Common counting or unpublished emission sink.</param>
    /// <param name="certificateNodes">Shared total proof-work budget.</param>
    /// <param name="token">Cancels each proof node and output step.</param>
    private static void EmitSpan(ReadOnlySpan<Bound> controls, Bound start, Bound stop, double maximumSpeed, double sourceError,
        double floor, int depth, ModelGltfQuaternionSplineOutput output, ref int certificateNodes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        AdmitNode(ref certificateNodes);
        RequireEndpoints(controls, floor);
        var roundedStop = (float)stop.Center();
        if (!(roundedStop > output.LastTime))
            throw new NotSupportedException("Quaternion subdivision collapses distinct times to one Float32 key.");
        var endpoint = RoundQuaternion(controls.Slice(12, 4));
        var displacement = Math.Max((Bound.Exact(output.LastTime) - start).Magnitude(),
            (Bound.Exact(roundedStop) - stop).Magnitude());
        var temporalError = (Bound.Exact(maximumSpeed) * Bound.Exact(displacement)).High;
        var angularError = GeometryError(controls, output.LastValue, endpoint, floor);
        var total = (Bound.Exact(angularError) + Bound.Exact(temporalError)).High;
        if (sourceError != 0) total = (Bound.Exact(total) + Bound.Exact(sourceError)).High;
        if (double.IsFinite(total) && total <= AllowedRadians)
        {
            output.MaximumErrorRadians = Math.Max(output.MaximumErrorRadians, total);
            output.Add(roundedStop, endpoint);
            return;
        }
        RequireDepth(depth);
        Span<Bound> left = stackalloc Bound[16]; Span<Bound> right = stackalloc Bound[16];
        Split(controls, left, right);
        var middle = (start + stop) / Bound.Exact(2);
        EmitSpan(left, start, middle, maximumSpeed, sourceError, floor, depth + 1, output, ref certificateNodes, token);
        EmitSpan(right, middle, stop, maximumSpeed, sourceError, floor, depth + 1, output, ref certificateNodes, token);
    }

    /// <summary>Bounds source normalization against shortest-path slerp for every parameter in one interval.</summary>
    /// <remarks>The four terms cover Bézier-to-chord deviation, unequal endpoint magnitudes, Float32
    /// endpoint direction errors, and normalized-lerp versus slerp. All intermediate scalar bounds round
    /// outward. For hemisphere endpoints, with t = tan(phi/2), the last SO(3) angular term is at most 2t³:
    /// integrating the nlerp derivative bounds with equal endpoint errors gives a maximum no greater than
    /// max(phi-sin(phi), 2tan(phi/2)-phi), which is at most phi*t² and hence at most 2t³.</remarks>
    internal static double GeometryError(ReadOnlySpan<Bound> controls, Quaternion first, Quaternion last, double floor)
    {
        Span<Bound> centers = stackalloc Bound[8];
        for (var c = 0; c < 4; c++)
        {
            centers[c] = Bound.Exact(controls[c].Center());
            centers[4 + c] = Bound.Exact(controls[12 + c].Center());
        }
        Span<Bound> reference = stackalloc Bound[4];
        CenterReference(controls, reference);
        var minimum = Math.Min(ProjectionMinimum(controls, reference), ProjectionMinimum(centers, reference));
        if (!(minimum > floor)) return double.PositiveInfinity;
        Span<Bound> residual = stackalloc Bound[4];
        var deviation = 0d;
        for (var i = 0; i < 4; i++)
        {
            for (var c = 0; c < 4; c++)
                residual[c] = controls[i * 4 + c] - (centers[c] * Bound.Exact(3 - i) + centers[4 + c] * Bound.Exact(i)) / Bound.Exact(3);
            deviation = Math.Max(deviation, Norm(residual).High);
        }
        var curveToChord = Bound.Exact(2) * Bound.Exact(deviation) / Bound.Exact(minimum);
        var n0 = Norm(centers[..4]); var n1 = Norm(centers[4..]);
        Span<Bound> unit = stackalloc Bound[8];
        Normalize(centers[..4], unit[..4]); Normalize(centers[4..], unit[4..]);
        var tangent = HalfAngleTangent(unit[..4], unit[4..]);
        if (!double.IsFinite(tangent)) return double.PositiveInfinity;
        var magnitudeDifference = Bound.Exact((n1 - n0).Magnitude());
        var chordWeight = Bound.Exact(tangent) * magnitudeDifference / Bound.Exact(Math.Min(n0.Low, n1.Low));

        Span<Bound> rounded = stackalloc Bound[8];
        QuaternionIntervals(first, rounded[..4]); QuaternionIntervals(last, rounded[4..]);
        var directionError = Math.Max(DifferenceNorm(unit[..4], rounded[..4]).High, DifferenceNorm(unit[4..], rounded[4..]).High);
        var unitMinimum = Math.Min(ProjectionMinimum(unit, reference), ProjectionMinimum(rounded, reference));
        if (!(unitMinimum > 0)) return double.PositiveInfinity;
        var rounding = Bound.Exact(2) * Bound.Exact(directionError) / Bound.Exact(unitMinimum);
        var roundedTangent = HalfAngleTangent(rounded[..4], rounded[4..]);
        if (!double.IsFinite(roundedTangent)) return double.PositiveInfinity;
        var t = Bound.Exact(roundedTangent);
        var nlerpToSlerp = Bound.Exact(2) * t * t * t;
        return (curveToChord + chordWeight + rounding + nlerpToSlerp).High;
    }

    /// <summary>Bounds tan(phi/2) for two unit-vector enclosures, refusing an unproved common hemisphere.</summary>
    private static double HalfAngleTangent(ReadOnlySpan<Bound> a, ReadOnlySpan<Bound> b)
    {
        var dot = Bound.Exact(0);
        Span<Bound> sum = stackalloc Bound[4];
        for (var c = 0; c < 4; c++) { dot += a[c] * b[c]; sum[c] = a[c] + b[c]; }
        if (!(dot.Low > 0)) return double.PositiveInfinity;
        var denominator = Norm(sum);
        return denominator.Low > 0 ? (DifferenceNorm(a, b) / denominator).High : double.PositiveInfinity;
    }

    /// <summary>Rejects zero or ill-conditioned endpoint normalization before recursive work.</summary>
    private static void RequireEndpoints(ReadOnlySpan<Bound> controls, double floor)
    {
        if (!(Norm(controls[..4]).Low > floor) || !(Norm(controls.Slice(12, 4)).Low > floor))
            throw new NotSupportedException("Quaternion spline normalization is zero, near-zero or not provably nonzero.");
    }

    /// <summary>Refuses exhausted depth rather than replacing an unresolved continuous proof with samples.</summary>
    private static void RequireDepth(int depth)
    {
        if (depth >= MaximumDepth)
            throw new NotSupportedException("Quaternion spline conversion cannot prove the 0.1-degree bound within 32 subdivisions.");
    }

    /// <summary>Bounds total proof work independently of recursive depth and the eventual emitted-key count.</summary>
    private static void AdmitNode(ref int count)
    {
        if (++count > MaximumCertificateNodes)
            throw new NotSupportedException("Quaternion spline certification exceeds 4,194,304 analytic subdivision nodes.");
    }

    /// <summary>Requires a finite angular certificate no larger than the specified interchange tolerance.</summary>
    private static void RequireError(double error)
    {
        if (!double.IsFinite(error) || error > AllowedRadians)
            throw new NotSupportedException("Quaternion Float32 normalization exceeds the certified 0.1-degree bound.");
    }

    /// <summary>Splits cubic interval controls using the exact de Casteljau construction at one half.</summary>
    private static void Split(ReadOnlySpan<Bound> source, Span<Bound> left, Span<Bound> right)
    {
        var two = Bound.Exact(2);
        for (var c = 0; c < 4; c++)
        {
            var a = (source[c] + source[4 + c]) / two;
            var b = (source[4 + c] + source[8 + c]) / two;
            var d = (source[8 + c] + source[12 + c]) / two;
            var e = (a + b) / two; var f = (b + d) / two; var middle = (e + f) / two;
            left[c] = source[c]; left[4 + c] = a; left[8 + c] = e; left[12 + c] = middle;
            right[c] = middle; right[4 + c] = f; right[8 + c] = d; right[12 + c] = source[12 + c];
        }
    }

    /// <summary>Chooses an exact reference vector near both endpoints; its direction is itself enclosed later.</summary>
    private static void CenterReference(ReadOnlySpan<Bound> controls, Span<Bound> reference)
    {
        for (var c = 0; c < 4; c++) reference[c] = Bound.Exact(controls[c].Center() + controls[12 + c].Center());
    }

    /// <summary>Bounds the norm below for every convex combination of the supplied vectors.</summary>
    private static double ProjectionMinimum(ReadOnlySpan<Bound> vectors, ReadOnlySpan<Bound> reference)
    {
        var referenceNorm = Norm(reference);
        if (!(referenceNorm.Low > 0)) return double.NegativeInfinity;
        var minimum = double.PositiveInfinity;
        for (var offset = 0; offset < vectors.Length; offset += 4)
        {
            var dot = Bound.Exact(0);
            for (var c = 0; c < 4; c++) dot += vectors[offset + c] * reference[c];
            minimum = Math.Min(minimum, (dot / referenceNorm).Low);
        }
        return minimum;
    }

    /// <summary>Encloses a four-vector's Euclidean norm without assuming independent squared occurrences.</summary>
    private static Bound Norm(ReadOnlySpan<Bound> vector)
    {
        var sum = Bound.Exact(0);
        for (var c = 0; c < 4; c++) sum += vector[c].Square();
        return sum.Sqrt();
    }

    /// <summary>Encloses a vector distance, including both endpoint uncertainties.</summary>
    private static Bound DifferenceNorm(ReadOnlySpan<Bound> a, ReadOnlySpan<Bound> b)
    {
        Span<Bound> difference = stackalloc Bound[4];
        for (var c = 0; c < 4; c++) difference[c] = a[c] - b[c];
        return Norm(difference);
    }

    /// <summary>Encloses mathematical normalization after proving a positive norm.</summary>
    private static void Normalize(ReadOnlySpan<Bound> source, Span<Bound> destination)
    {
        var length = Norm(source);
        for (var c = 0; c < 4; c++) destination[c] = source[c] / length;
    }

    /// <summary>Chooses normalized Float32 components; their entire rounding error is checked independently.</summary>
    internal static Quaternion RoundQuaternion(ReadOnlySpan<Bound> source)
    {
        var x = source[0].Center(); var y = source[1].Center();
        var z = source[2].Center(); var w = source[3].Center();
        var length = Math.Sqrt(x * x + y * y + z * z + w * w);
        if (!(length > 0) || !double.IsFinite(length))
            throw new NotSupportedException("Quaternion spline endpoint normalization has no finite nonzero value.");
        return new((float)(x / length), (float)(y / length), (float)(z / length), (float)(w / length));
    }

    /// <summary>Encloses the mathematical unit direction of the exact emitted Float32 components.</summary>
    private static void QuaternionIntervals(Quaternion quaternion, Span<Bound> destination)
    {
        Span<Bound> raw = stackalloc Bound[4];
        raw[0] = Bound.Exact(quaternion.X); raw[1] = Bound.Exact(quaternion.Y);
        raw[2] = Bound.Exact(quaternion.Z); raw[3] = Bound.Exact(quaternion.W);
        Normalize(raw, destination);
    }
}
