// SPDX-License-Identifier: 0BSD AND MIT
// The Granny quadratic coefficient convention derives from the existing SceneGrannyQuadraticMatrixSampler,
// adapted from CarbonEngineJS format-gr2/src/core/curves.js at c88e9c63016b30cb021e7f204ba7af6f6f58b2d7.
// MIT License
// Copyright (c) 2026 cppctamber / CarbonEngineJS contributors
// Permission is hereby granted, free of charge, to any person obtaining a copy of this software
// and associated documentation files (the "Software"), to deal in the Software without
// restriction, including without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the
// Software is furnished to do so, subject to the following conditions:
// The above copyright notice and this permission notice shall be included in all copies or
// substantial portions of the Software.
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING
// BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM,
// DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Lowers matrix source-time windows into sixteen independent scalar curves without applying controller clocks.</summary>
/// <remarks>
///     Values retain row-major matrix components, including shear and singular scale, without TRS decomposition.
///     Lower supports an unclocked playback domain [0,durationSeconds]; LowerWindow accepts any finite signed closed
///     source-time window and retains an optional clock declaration without applying it. Original
///     negative/outside-window knots still influence sampling. Native next-knot selection and repeated-knot jumps
///     are preserved; adjacent Float32 boundary pairs have LINEAR bridges with no representable interior time.
///     Outside the returned window the destination must hold its endpoints; original unbounded extrapolation is
///     not claimed. Ordinary polynomial spans have an analytic Bernstein-control storage-error certificate, bounded
///     by 1e-6 times max(1, the component's source cubic-control envelope). Typed Granny 1 and Granny 2 SRT sources
///     require
///     separate native-arithmetic conversion and are explicitly refused here. This is neither bitwise sampler parity
///     nor a bound on source/native evaluation arithmetic, additional destination Bezier-handle storage, frame
///     mapping, matrix conditioning or vertex motion. The certificate covers the returned Float32 values and derivatives.
///     The destination must retain the returned Float32 times and use each optional segment interpolation override.
/// </remarks>
public static class SceneMatrixComponentConversion
{
    /// <summary>The maximum source or emitted key count; exceeding it refuses the complete conversion.</summary>
    public const int MaximumKeys = 65_536;

    /// <summary>The conservative source, derived and transient storage allowance, in bytes.</summary>
    public const long MaximumWorkingBytes = 128L * 1024 * 1024;

    /// <summary>The maximum added polynomial-storage error relative to max(1, the source component/control envelope).</summary>
    public const double MaximumNormalizedComponentError = 0.000001;

    /// <summary>Preserves the source selector and derives exact-real linear or quadratic component polynomials.</summary>
    /// <param name="track">Immutable finite affine matrix keys with no controller clock.</param>
    /// <param name="durationSeconds">Finite nonnegative end of the playback window, independent of the source curve duration.</param>
    /// <param name="cancellationToken">Cancels validation, boundary construction, certification and publication.</param>
    /// <returns>
    ///     STEP/LINEAR values contain sixteen row-major components per key. CUBICSPLINE contains sixteen
    ///     incoming derivatives, sixteen values and sixteen outgoing derivatives per key. Optional overrides have
    ///     Times.Length-1 entries; a LINEAR override ignores the corresponding cubic tangents. Source data is unchanged.
    /// </returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The playback duration is nonfinite or negative.</exception>
    /// <exception cref="InvalidDataException">The source matrix curve is malformed.</exception>
    /// <exception cref="NotSupportedException">
    ///     A clock, extent, nonfinite sampled value, unrepresentable derivative,
    ///     or unprovable polynomial-storage error prevents complete conversion.
    /// </exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled; no partial curve is returned.</exception>
    public static (float[] Times, float[] Values, SceneInterpolation Interpolation,
        SceneInterpolation[]? SegmentInterpolations) Lower(SceneMatrixTrack track, float durationSeconds,
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(track);
        if (!float.IsFinite(durationSeconds) || durationSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        }

        if (track.Clock is not null)
        {
            throw new NotSupportedException("Matrix component conversion requires an unclocked source track.");
        }

        var result = ConvertWindow(track, 0, durationSeconds, false, cancellationToken);
        return (result.Times, result.Values, result.Interpolation, result.SegmentInterpolations);
    }

    /// <summary>Converts a finite signed source-time window and reports the admitted polynomial-storage error.</summary>
    /// <param name="track">Immutable finite affine source keys; its optional clock is retained and never executed here.</param>
    /// <param name="startSeconds">The finite inclusive source-time start, including negative values.</param>
    /// <param name="stopSeconds">The finite inclusive source-time stop, at least the start.</param>
    /// <param name="cancellationToken">Cancels validation, boundary construction, certification and publication.</param>
    /// <returns>
    ///     The same row-major scalar key layouts and optional segment overrides as Lower, followed by the actual
    ///     maximum normalized component-storage bound, maximum absolute component-storage bound, and
    ///     max(1, absolute lowered key-value components). Magnitude excludes all tangent fields and is a fixed reference
    ///     for a separately declared aggregate clock-error domain; the original per-component/span admission still applies.
    /// </returns>
    /// <remarks>
    ///     The sampler receives source time directly, including terminal extrapolation and native repeated-knot
    ///     selection. No clip or track clock is executed. The per-component normalized bound uses each original analytic
    ///     source-control envelope, exactly as Lower. The absolute bound can be divided by Magnitude to charge this prior
    ///     conversion in a distinct fixed global clock domain. Float32-adjacent bridges have no representable interior time;
    ///     STEP and singleton output has zero added polynomial-storage error. No TRS decomposition or new source convention
    ///     is introduced. Document and destination time validation are separate from this numeric source-window operation.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The window is nonfinite or reversed.</exception>
    /// <exception cref="InvalidDataException">The source matrix curve is malformed.</exception>
    /// <exception cref="NotSupportedException">
    ///     An extent, sampled component, derivative or polynomial-storage proof is
    ///     unrepresentable.
    /// </exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled; no partial curve is returned.</exception>
    public static (float[] Times, float[] Values, SceneInterpolation Interpolation, SceneInterpolation[]?
        SegmentInterpolations,
        double MaximumNormalizedComponentError, double MaximumAbsoluteComponentError, double Magnitude)
        LowerWindow(SceneMatrixTrack track, float startSeconds, float stopSeconds,
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(track);
        if (!float.IsFinite(startSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds));
        }

        if (!float.IsFinite(stopSeconds) || stopSeconds < startSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(stopSeconds));
        }

        return ConvertWindow(track, startSeconds, stopSeconds, true, cancellationToken);
    }

    /// <summary>Shares source-window boundary handling, coefficient generation and the existing admission gate.</summary>
    private static (float[] Times, float[] Values, SceneInterpolation Interpolation, SceneInterpolation[]?
        SegmentInterpolations,
        double MaximumNormalizedComponentError, double MaximumAbsoluteComponentError, double Magnitude)
        ConvertWindow(SceneMatrixTrack track, float startSeconds, float stopSeconds, bool allowSignedSourceTimes,
            CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (track.Granny2Srt is not null || track.Interpolation == SceneMatrixInterpolation.Granny2Srt)
        {
            throw new NotSupportedException(
                "Granny 2 source channels require explicit native arithmetic lowering; ordinary matrix-key conversion cannot represent them.");
        }

        if (track.GrannySrt is not null || track.Interpolation == SceneMatrixInterpolation.Granny1Srt)
        {
            throw new NotSupportedException(
                "Granny 1 SRT matrix channels require certified native arithmetic lowering; ordinary matrix control conversion cannot represent them.");
        }

        CheckBudget(track.Times.Count, 1);
        // SceneMatrixCurve's internal context flag admits signed source knots. Sample itself never maps clocks.
        var sampler = new SceneMatrixCurve(track, allowSignedSourceTimes, cancellationToken);
        var step = track.Matrices.Count == 1 || startSeconds == stopSeconds ||
                   track.Interpolation is SceneMatrixInterpolation.PreviousKey or SceneMatrixInterpolation.NextKey;
        var interpolation = step
            ? SceneInterpolation.Step
            : track.Interpolation == SceneMatrixInterpolation.QuadraticGranny2
                ? SceneInterpolation.CubicSpline
                : SceneInterpolation.Linear;
        var times = Times(track, startSeconds, stopSeconds, !step, cancellationToken);
        if (track.Matrices.Count == 1 || startSeconds == stopSeconds)
        {
            times = [startSeconds];
        }

        CheckBudget(track.Times.Count, times.Length);
        var stride = interpolation == SceneInterpolation.CubicSpline ? 48 : 16;
        var values = new float[checked(times.Length * stride)];
        var valueOffset = stride == 48 ? 16 : 0;
        var magnitude = 1d;
        for (var key = 0; key < times.Length; key++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matrix = Sample(sampler, times[key]);
            for (var component = 0; component < 16; component++)
            {
                var value = Component(matrix, component);
                values[key * stride + valueOffset + component] = value;
                magnitude = Math.Max(magnitude, Math.Abs((double)value));
            }
        }

        var segments = stride == 48 ? new SceneInterpolation[times.Length - 1] : null;
        var hasOverrides = false;
        var normalizedError = 0d;
        var absoluteError = 0d;
        Span<Bounds> reference = stackalloc Bounds[4];
        Span<Bounds> represented = stackalloc Bounds[4];
        for (var key = 0; !step && key < times.Length - 1; key++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var start = times[key];
            var stop = times[key + 1];
            if (MathF.BitIncrement(start) == stop)
            {
                // Both endpoints are actual source samples; there is no Float32 input between them.
                if (segments is not null)
                {
                    segments[key] = SceneInterpolation.Linear;
                    hasOverrides = true;
                }

                continue;
            }

            if (segments is not null)
            {
                segments[key] = SceneInterpolation.CubicSpline;
            }

            var polynomial = new Polynomial(track, start, stop);
            var width = Bounds.Exact(stop) - Bounds.Exact(start);
            for (var component = 0; component < 16; component++)
            {
                polynomial.Controls(component, reference);
                var first = Bounds.Exact(values[key * stride + valueOffset + component]);
                var last = Bounds.Exact(values[(key + 1) * stride + valueOffset + component]);
                represented[0] = first;
                represented[3] = last;
                if (stride == 48)
                {
                    var outgoing = Derivative((reference[1] - reference[0]) * Bounds.Exact(3) / width);
                    var incoming = Derivative((reference[3] - reference[2]) * Bounds.Exact(3) / width);
                    values[key * stride + 32 + component] = outgoing;
                    values[(key + 1) * stride + component] = incoming;
                    represented[1] = first + Bounds.Exact(outgoing) * width / Bounds.Exact(3);
                    represented[2] = last - Bounds.Exact(incoming) * width / Bounds.Exact(3);
                }
                else
                {
                    represented[1] = (first * Bounds.Exact(2) + last) / Bounds.Exact(3);
                    represented[2] = (first + last * Bounds.Exact(2)) / Bounds.Exact(3);
                }

                var certificate = Certify(reference, represented);
                normalizedError = Math.Max(normalizedError, certificate.NormalizedError);
                absoluteError = Math.Max(absoluteError, certificate.AbsoluteError);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return (times, values, interpolation, hasOverrides ? segments : null, normalizedError, absoluteError,
            magnitude);
    }

    /// <summary>
    ///     Retains window boundaries and each distinct source boundary with an explicit predecessor for continuous
    ///     policies.
    /// </summary>
    private static float[] Times(SceneMatrixTrack track, float start, float stop, bool continuous,
        CancellationToken token)
    {
        var times = new SortedSet<float> { start, stop };
        if (continuous && stop > start)
        {
            times.Add(MathF.BitDecrement(stop));
        }

        foreach (var time in track.Times)
        {
            token.ThrowIfCancellationRequested();
            if (time > start && time < stop)
            {
                times.Add(time);
                if (continuous)
                {
                    times.Add(MathF.BitDecrement(time));
                }

                CheckBudget(track.Times.Count, times.Count);
            }
        }

        CheckBudget(track.Times.Count, times.Count);
        return [.. times];
    }

    /// <summary>Checks source, boundary-set and two derived-array copies before output-sized allocation.</summary>
    private static void CheckBudget(int sourceKeys, int outputKeys)
    {
        if (sourceKeys > MaximumKeys || outputKeys > MaximumKeys)
        {
            throw new NotSupportedException("Matrix component conversion exceeds 65,536 source or output keys.");
        }

        if (68L * sourceKeys + 512L * outputKeys > MaximumWorkingBytes)
        {
            throw new NotSupportedException("Matrix component conversion exceeds its 128 MiB working allowance.");
        }
    }

    /// <summary>Samples exact boundary ownership and turns a finite-output failure into explicit export refusal.</summary>
    private static Matrix4x4 Sample(SceneMatrixCurve sampler, float seconds)
    {
        try
        {
            return sampler.Sample(seconds);
        }
        catch (ArithmeticException error)
        {
            throw new NotSupportedException("Matrix playback produces an unrepresentable finite component.", error);
        }
    }

    /// <summary>Chooses a finite Float32 derivative only when its nonzero magnitude remains representable.</summary>
    private static float Derivative(Bounds value)
    {
        // Exact zero slopes can acquire a tiny enclosure through cancellation of full controls.
        // Choosing zero avoids introducing a spurious native handle; Certify still checks the whole span.
        if (value.ContainsZero)
        {
            return 0;
        }

        var center = value.Center;
        var result = (float)center;
        if (!double.IsFinite(center) || !float.IsFinite(result) || (center != 0 && result == 0))
        {
            throw new NotSupportedException("A matrix component derivative cannot be represented as Float32.");
        }

        return result;
    }

    /// <summary>Uses the Bernstein convex-hull property to bound the whole represented polynomial span.</summary>
    private static (double NormalizedError, double AbsoluteError) Certify(ReadOnlySpan<Bounds> source,
        ReadOnlySpan<Bounds> represented)
    {
        var scale = 1d;
        var error = 0d;
        for (var control = 0; control < 4; control++)
        {
            scale = Math.Max(scale, source[control].Magnitude);
            error = Math.Max(error, (source[control] - represented[control]).Magnitude);
        }

        if (!double.IsFinite(scale) || !double.IsFinite(error) ||
            error > Math.BitDecrement(MaximumNormalizedComponentError * scale))
        {
            throw new NotSupportedException(
                "Matrix polynomial storage cannot certify the normalized 1e-6 component bound.");
        }

        // The accepted fixed gate is an independent upper bound if the final quotient rounds one ulp above it.
        var normalized = error == 0 ? 0 : Math.Min(MaximumNormalizedComponentError, Math.BitIncrement(error / scale));
        return (normalized, error);
    }

    /// <summary>Reads a complete row-major matrix component without losing affine column identity.</summary>
    private static float Component(Matrix4x4 matrix, int component)
    {
        return component switch
        {
            0 => matrix.M11, 1 => matrix.M12, 2 => matrix.M13, 3 => matrix.M14,
            4 => matrix.M21, 5 => matrix.M22, 6 => matrix.M23, 7 => matrix.M24,
            8 => matrix.M31, 9 => matrix.M32, 10 => matrix.M33, 11 => matrix.M34,
            12 => matrix.M41, 13 => matrix.M42, 14 => matrix.M43, 15 => matrix.M44,
            _ => throw new ArgumentOutOfRangeException(nameof(component))
        };
    }

    /// <summary>Finds the first source knot strictly later than a boundary, including complete equal-knot runs.</summary>
    private static int UpperBound(IReadOnlyList<float> times, float seconds)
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

    /// <summary>Represents a + (b-a)X(u) + (c-b)Y(u), with quadratic weights in normalized output-segment time.</summary>
    private readonly struct Polynomial
    {
        private readonly Matrix4x4 _a, _b, _c;
        private readonly Bounds _x0, _x1, _x2, _y0, _y1, _y2;

        /// <summary>Derives one source-selector polynomial analytically, retaining native terminal and zero-denominator rules.</summary>
        internal Polynomial(SceneMatrixTrack track, float start, float stop)
        {
            _x0 = _x1 = _x2 = _y0 = _y1 = _y2 = Bounds.Exact(0);
            var next = UpperBound(track.Times, start);
            var knot = Math.Min(next, track.Times.Count - 1);
            var previous = Math.Max(0, knot - 1);
            var earlier = Math.Max(0, knot - 2);
            _a = _b = _c = track.Matrices[0];
            if (track.Interpolation != SceneMatrixInterpolation.QuadraticGranny2)
            {
                if (next == 0)
                {
                    return;
                }

                if (next == track.Times.Count && track.Interpolation == SceneMatrixInterpolation.LinearClamped)
                {
                    _a = _b = _c = track.Matrices[^1];
                    return;
                }

                _a = track.Matrices[previous];
                _b = _c = track.Matrices[knot];
                var delta = (double)track.Times[knot] - track.Times[previous];
                if (delta != 0)
                {
                    _x0 = (Bounds.Exact(start) - Bounds.Exact(track.Times[previous])) / Bounds.Exact(delta);
                    _x1 = (Bounds.Exact(stop) - Bounds.Exact(start)) / Bounds.Exact(delta);
                }

                return;
            }

            _a = track.Matrices[earlier];
            _b = track.Matrices[previous];
            _c = track.Matrices[knot];
            double t2 = track.Times[earlier], t1 = track.Times[previous], t0 = track.Times[knot];
            double nextTime = track.Times[(knot + 1) % track.Times.Count];
            if (nextTime < t0)
            {
                nextTime += track.CurveDurationSeconds > 0 ? track.CurveDurationSeconds : track.Times[^1];
            }

            var width = Bounds.Exact(stop) - Bounds.Exact(start);
            var l0 = Level(start, t1, t0 - t1);
            var d0 = Slope(width, t0 - t1);
            var la = Level(start, t2, t0 - t2);
            var da = Slope(width, t0 - t2);
            var lb = Level(start, t1, nextTime - t1);
            var db = Slope(width, nextTime - t1);
            _x0 = la + l0 - l0 * la;
            _x1 = da + d0 - l0 * da - d0 * la;
            _x2 = Bounds.Exact(0) - d0 * da;
            _y0 = l0 * lb;
            _y1 = l0 * db + d0 * lb;
            _y2 = d0 * db;
        }

        /// <summary>Elevates an exact-real quadratic component to four cubic Bernstein controls.</summary>
        internal void Controls(int component, Span<Bounds> destination)
        {
            // The source sampler forces the affine column rather than blending it through large cancelling weights.
            if (component is 3 or 7 or 11 or 15)
            {
                destination.Fill(Bounds.Exact(component == 15 ? 1 : 0));
                return;
            }

            var a = Bounds.Exact(Component(_a, component));
            var b = Bounds.Exact(Component(_b, component));
            var c = Bounds.Exact(Component(_c, component));
            if (Component(_a, component) == Component(_b, component) &&
                Component(_b, component) == Component(_c, component))
            {
                destination.Fill(a);
                return;
            }

            var p0 = a + (b - a) * _x0 + (c - b) * _y0;
            var p1 = (b - a) * _x1 + (c - b) * _y1;
            var p2 = (b - a) * _x2 + (c - b) * _y2;
            destination[0] = p0;
            destination[1] = p0 + p1 / Bounds.Exact(3);
            destination[2] = p0 + (p1 * Bounds.Exact(2) + p2) / Bounds.Exact(3);
            destination[3] = p0 + p1 + p2;
        }

        /// <summary>Retains the native zero-denominator convention for a level's initial value.</summary>
        private static Bounds Level(float start, double origin, double delta)
        {
            return delta == 0
                ? Bounds.Exact(0)
                : (Bounds.Exact(start) - Bounds.Exact(origin)) / Bounds.Exact(delta);
        }

        /// <summary>Retains the native zero-denominator convention for a level's normalized-time slope.</summary>
        private static Bounds Slope(Bounds width, double delta)
        {
            return delta == 0 ? Bounds.Exact(0) : width / Bounds.Exact(delta);
        }
    }

    /// <summary>Provides outward-rounded interval operations for the finite polynomial storage certificate.</summary>
    private readonly struct Bounds
    {
        private readonly double _lower;
        private readonly double _upper;

        /// <summary>Retains already outward-rounded bounds.</summary>
        private Bounds(double lower, double upper)
        {
            _lower = lower;
            _upper = upper;
        }

        /// <summary>The midpoint used only to choose stored Float32 derivatives; admission checks the whole enclosure.</summary>
        internal double Center => _lower + (_upper - _lower) / 2;

        /// <summary>Whether zero is a possible slope, allowing the full-span certificate to test that exact candidate.</summary>
        internal bool ContainsZero => _lower <= 0 && _upper >= 0;

        /// <summary>The outward absolute envelope of every enclosed value.</summary>
        internal double Magnitude => Math.BitIncrement(Math.Max(Math.Abs(_lower), Math.Abs(_upper)));

        /// <summary>Retains one exact widened Float32 or runtime Double scalar.</summary>
        internal static Bounds Exact(double value)
        {
            return new Bounds(value, value);
        }

        /// <summary>Encloses a sum.</summary>
        public static Bounds operator +(Bounds a, Bounds b)
        {
            return new Bounds(Math.BitDecrement(a._lower + b._lower), Math.BitIncrement(a._upper + b._upper));
        }

        /// <summary>Encloses a difference.</summary>
        public static Bounds operator -(Bounds a, Bounds b)
        {
            return new Bounds(Math.BitDecrement(a._lower - b._upper), Math.BitIncrement(a._upper - b._lower));
        }

        /// <summary>Encloses all signed products.</summary>
        public static Bounds operator *(Bounds a, Bounds b)
        {
            var x = a._lower * b._lower;
            var y = a._lower * b._upper;
            var z = a._upper * b._lower;
            var w = a._upper * b._upper;
            return new Bounds(Math.BitDecrement(Math.Min(Math.Min(x, y), Math.Min(z, w))),
                Math.BitIncrement(Math.Max(Math.Max(x, y), Math.Max(z, w))));
        }

        /// <summary>Encloses division only after excluding a zero-containing denominator.</summary>
        public static Bounds operator /(Bounds a, Bounds b)
        {
            if (b._lower <= 0 && b._upper >= 0)
            {
                throw new NotSupportedException("A matrix polynomial denominator cannot be certified away from zero.");
            }

            return a * new Bounds(Math.BitDecrement(1 / b._upper), Math.BitIncrement(1 / b._lower));
        }
    }
}
