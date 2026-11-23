// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Converts ordinary quaternion sampling to normalized component STEP or LINEAR interpolation.</summary>
/// <remarks>
///     This is an angular approximation of Core's ordinary .NET 10 Quaternion.Slerp followed by normalization,
///     not a change to the source keys. LINEAR retains authored quaternion amplitudes; normalizing its endpoints
///     first would change the source curve. A destination must interpolate all four components at the same time
///     and normalize the resulting quaternion. Components are XYZW; destination-specific reordering is external.
///     The continuous certificate assumes IEEE Float32 arithmetic, .NET 10 Slerp's dot/sign/near-coincident branch,
///     and MathF.Sin with at most four ulps of error on [0, pi/2 + 0.001]. It uses the actual Float32 Acos result,
///     not an assumed exact transcendental angle. The source and destination interpolation fractions must differ
///     from their exact fractions by at most four Float32 unit roundoffs. This includes Core's double-time quotient
///     rounded to float and ordinary Float32 component interpolation at the same representable input time.
///     Key times are exact retained Float32 values; inserted keys are sampled at their actual rounded times.
///     Any frame mapping or playback-input quantization is the destination writer's separate responsibility.
///     Signed source seconds are accepted by this numeric helper. Document validation separately requires an
///     explicit clock for signed ordinary source tracks; numeric conversion does not relax that structural rule.
/// </remarks>
public static class SceneQuaternionComponentConversion
{
    /// <summary>The inclusive continuous SO(3) angular error bound, in degrees, under the documented runtime premises.</summary>
    public const double MaximumAngularErrorDegrees = 0.1;

    /// <summary>The maximum source or emitted key count; conversion refuses instead of truncating a curve.</summary>
    public const int MaximumKeys = 65_536;

    private const int MaximumWork = 2 * MaximumKeys;
    private const int MaximumDepth = 32;
    private const double UnitRoundoff = 1d / 16_777_216;
    private const double NormalizationError = 1d / 524_288;

    /// <summary>Bounds raw .NET 10 SLERP against the exact linear chord of its sign-aligned raw endpoints.</summary>
    /// <param name="first">Finite nonzero original first quaternion, with length in [0.5, 2].</param>
    /// <param name="last">Finite nonzero original last quaternion, with length in [0.5, 2].</param>
    /// <returns>A conservative Euclidean four-vector error over the complete normalized parameter interval.</returns>
    /// <exception cref="ArgumentException">An endpoint is nonfinite or zero.</exception>
    /// <exception cref="NotSupportedException">An endpoint magnitude or trigonometric coefficient leaves the qualified domain.</exception>
    /// <remarks>
    ///     The chord uses the original first value and negates the last value exactly when their Float32 dot product is
    ///     negative, matching Quaternion.Slerp. The same SourceSpan certificate used by Lower charges the sine-reference
    ///     curvature divided by eight and its complete runtime/endpoint rounding radius. The retained 320u radius already
    ///     includes the nonzero sine-reference endpoint residual caused by rounded Acos and reciprocal Sin; it is not
    ///     treated as a curve that exactly reaches the raw endpoints. No endpoint is normalized.
    ///     The class's .NET 10, four-ulp MathF.Sin and at-most-four-unit-roundoff parameter premises apply. This is not
    ///     an arbitrary glTF implementation guarantee, a quaternion normalization bound, or an angular bound.
    ///     Work and auxiliary storage are constant; no output keys are allocated.
    /// </remarks>
    public static double RawRuntimeChordError(Quaternion first, Quaternion last)
    {
        if (!Finite(first) || !Finite(last) || !(Length(first) > 0) || !(Length(last) > 0))
        {
            throw new ArgumentException("Quaternion endpoints must be finite and nonzero.");
        }

        if (Length(first) is < .5 or > 2 || Length(last) is < .5 or > 2)
        {
            throw new NotSupportedException(
                "The qualified raw SLERP certificate requires endpoint lengths in [0.5,2].");
        }

        if (Quaternion.Dot(first, last) < 0)
        {
            last = -last;
        }

        var span = new SourceSpan(0, 1, first, last);
        return Up(Up(span.SecondDerivative / 8) + span.RoundingRadius);
    }

    /// <summary>Returns the maximum continuous angular bound of the same admitted leaves used by Lower.</summary>
    /// <param name="times">Immutable finite, strictly increasing Float32 seconds, including signed times; at least one key.</param>
    /// <param name="values">Immutable key-major XYZW components, with four finite components per nonzero quaternion.</param>
    /// <param name="interpolation">Ordinary STEP or shortest-path LINEAR quaternion interpolation.</param>
    /// <param name="cancellationToken">Cancels validation and every bounded proof traversal step.</param>
    /// <returns>
    ///     The conservative maximum admitted-leaf angular error in degrees, bounded by 0.1 under the class's
    ///     runtime premises. STEP and singleton curves return zero. No output-sized key arrays are allocated.
    /// </returns>
    /// <exception cref="ArgumentNullException">A required input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Interpolation is outside STEP and LINEAR.</exception>
    /// <exception cref="ArgumentException">Key shape, times or finite nonzero quaternion values are invalid.</exception>
    /// <exception cref="NotSupportedException">
    ///     The same source, output-key, work, runtime or Float32-time bounds as Lower
    ///     cannot be met.
    /// </exception>
    /// <exception cref="OperationCanceledException">Analysis was canceled; no partial certificate is returned.</exception>
    public static double Analyze(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(times, values, interpolation, cancellationToken);
        var output = new Output(null, null);
        Traverse(times, values, times.Count == 1 ? SceneInterpolation.Step : interpolation, output, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (output.MaximumErrorRadians == 0)
        {
            return 0;
        }

        var degrees = Up(Up(output.MaximumErrorRadians * 180) / Math.BitDecrement(Math.PI));
        // Each accepted leaf independently proves the inclusive fixed limit. Intersect that existing
        // certificate with the outward degree conversion, whose last rounding can exceed it by one ulp.
        return Math.Min(MaximumAngularErrorDegrees, degrees);
    }

    /// <summary>Creates independent component keys with a conservative analytic angular certificate.</summary>
    /// <param name="times">
    ///     Immutable finite, strictly increasing Float32 source seconds, including signed times; at least one
    ///     key.
    /// </param>
    /// <param name="values">Immutable key-major XYZW components, with four finite components per nonzero quaternion.</param>
    /// <param name="interpolation">Ordinary STEP or shortest-path LINEAR quaternion interpolation.</param>
    /// <param name="cancellationToken">Cancels validation, proof traversal and publication.</param>
    /// <returns>
    ///     Independent times and components; singleton and STEP values are safely normalized and preserve signs.
    ///     Multi-key LINEAR retains amplitudes, chooses continuous equivalent signs and may insert keys.
    /// </returns>
    /// <exception cref="ArgumentNullException">A required input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Interpolation is outside STEP and LINEAR.</exception>
    /// <exception cref="ArgumentException">Key shape, times or finite nonzero quaternion values are invalid.</exception>
    /// <exception cref="NotSupportedException">
    ///     A multi-key LINEAR quaternion length is outside [0.5,2], runtime
    ///     arithmetic leaves the proved domain, keys exceed 65,536, or Float32 time precision cannot prove the bound.
    /// </exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled; no partial result is returned.</exception>
    /// <remarks>
    ///     Proof visits at most 131,072 subdivision nodes per pass, with depth at most 32. A counting pass
    ///     precedes allocation; returned numeric storage is at most 1.25 MiB. No dense sampling establishes admission.
    /// </remarks>
    public static (float[] Times, float[] Values, SceneInterpolation Interpolation) Lower(
        IReadOnlyList<float> times, IReadOnlyList<float> values, SceneInterpolation interpolation,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(times, values, interpolation, cancellationToken);
        var effective = times.Count == 1 ? SceneInterpolation.Step : interpolation;
        var count = new Output(null, null);
        Traverse(times, values, effective, count, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var resultTimes = new float[count.Count];
        var resultValues = new float[checked(count.Count * 4)];
        var output = new Output(resultTimes, resultValues);
        Traverse(times, values, effective, output, cancellationToken);
        if (count.Count != output.Count)
        {
            throw new InvalidOperationException("Quaternion conversion inputs changed during traversal.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return (resultTimes, resultValues, effective);
    }

    /// <summary>Checks complete immutable inputs and bounded extents before either proof pass.</summary>
    private static void Validate(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(values);
        if (interpolation is not (SceneInterpolation.Step or SceneInterpolation.Linear))
        {
            throw new ArgumentOutOfRangeException(nameof(interpolation));
        }

        if (times.Count == 0 || (long)times.Count * 4 != values.Count)
        {
            throw new ArgumentException("Quaternion times and XYZW values require complete nonempty keys.",
                nameof(values));
        }

        if (times.Count > MaximumKeys)
        {
            throw KeyLimit();
        }

        for (var key = 0; key < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(times[key]) || (key > 0 && times[key] <= times[key - 1]))
            {
                throw new ArgumentException("Quaternion times must be finite and strictly increasing.", nameof(times));
            }

            var value = Read(values, key);
            var norm = Length(value);
            if (!Finite(value) || !(norm > 0))
            {
                throw new ArgumentException("Quaternion values must be finite and nonzero.", nameof(values));
            }

            if (times.Count > 1 && interpolation == SceneInterpolation.Linear && (norm < .5 || norm > 2))
            {
                throw new NotSupportedException(
                    "Certified component LINEAR conversion requires quaternion lengths in [0.5,2]; authored amplitudes are not discarded.");
            }
        }
    }

    /// <summary>Counts or emits the same deterministic proof tree, retaining exact original boundaries.</summary>
    private static void Traverse(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation, Output output, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var first = Read(values, 0);
        var originalFirst = first;
        var sign = 1;
        output.Add(times[0], interpolation == SceneInterpolation.Step ? Normalize(first) : first);
        var work = 0;
        for (var key = 1; key < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            var last = Read(values, key);
            var originalLast = last;
            if (interpolation == SceneInterpolation.Step)
            {
                output.Add(times[key], Normalize(last));
            }
            else
            {
                // Resolve zero-dot ties from the authored pair before applying the running equivalent sign.
                // A previously negated first key must not select the opposite orthogonal source arc.
                if (Quaternion.Dot(originalFirst, originalLast) < 0)
                {
                    sign = -sign;
                }

                if (sign < 0)
                {
                    last = -last;
                }

                var span = new SourceSpan(times[key - 1], times[key], first, last);
                Emit(span, span.Start, span.Stop, last, 0, output, ref work, token);
            }

            first = last;
            originalFirst = originalLast;
        }
    }

    /// <summary>Admits a complete continuous span or subdivides at an actually representable source time.</summary>
    private static void Emit(SourceSpan source, float start, float stop, Quaternion endpoint, int depth,
        Output output, ref int work, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (++work > MaximumWork)
        {
            throw new NotSupportedException("Quaternion conversion exceeds its bounded subdivision work.");
        }

        var numerator = Up((double)stop - start);
        var denominator = Math.BitDecrement((double)source.Stop - source.Start);
        var width = Up(numerator / denominator);
        // For r''=-omega^2*r, linear interpolation differs from r by at most sup|r''|*h^2/8.
        // Both reference and rounded curves have a common positive projection >= min(endpoint lengths)/2.
        // Integrating the derivative of normalization along their connecting segment bounds SO(3) by 2D/floor.
        var deviation = Up(Up(Up(source.SecondDerivative * width) * width) / 8);
        var distance = Up(deviation + source.RoundingRadius);
        var error = Up(Up(2 * distance / source.NormFloor) + 2 * NormalizationError);
        var limit = Math.BitDecrement(MaximumAngularErrorDegrees * Math.BitDecrement(Math.PI) / 180);
        if (error <= limit)
        {
            output.Add(stop, endpoint, error);
            return;
        }

        var middle = (float)(((double)start + stop) / 2);
        if (depth >= MaximumDepth || !(middle > start && middle < stop))
        {
            throw new NotSupportedException(
                "Float32 quaternion key times cannot certify the continuous 0.1-degree component interpolation bound.");
        }

        var amount = (float)(((double)middle - source.Start) / ((double)source.Stop - source.Start));
        var value = Quaternion.Slerp(source.First, source.Last, amount);
        if (!Finite(value) || !(Length(value) >= source.NormFloor))
        {
            throw new NotSupportedException(
                "Quaternion Slerp evaluation left the certified finite nonzero runtime domain.");
        }

        Emit(source, start, middle, value, depth + 1, output, ref work, token);
        Emit(source, middle, stop, endpoint, depth + 1, output, ref work, token);
    }

    /// <summary>Reads an authored quaternion without changing its magnitude or sign.</summary>
    private static Quaternion Read(IReadOnlyList<float> values, int key)
    {
        return new Quaternion(values[key * 4], values[key * 4 + 1], values[key * 4 + 2], values[key * 4 + 3]);
    }

    /// <summary>Checks component finiteness without Float32 squared-length overflow.</summary>
    private static bool Finite(Quaternion value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) && float.IsFinite(value.W);
    }

    /// <summary>Computes a safe double norm for every finite Float32 vector, including subnormal keys.</summary>
    private static double Length(Quaternion value)
    {
        return Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y +
                         (double)value.Z * value.Z + (double)value.W * value.W);
    }

    /// <summary>Matches Core's double-length normalization for held quaternion values.</summary>
    private static Quaternion Normalize(Quaternion value)
    {
        var norm = Length(value);
        return new Quaternion((float)(value.X / norm), (float)(value.Y / norm), (float)(value.Z / norm),
            (float)(value.W / norm));
    }

    /// <summary>Rounds a nonnegative certificate operation outward.</summary>
    private static double Up(double value)
    {
        return Math.BitIncrement(value);
    }

    /// <summary>Reports the shared source/output bound without returning truncated keys.</summary>
    private static NotSupportedException KeyLimit()
    {
        return new NotSupportedException("Quaternion component conversion exceeds 65,536 source or output keys.");
    }

    /// <summary>Retains an original source segment and conservative continuous arithmetic bounds.</summary>
    private readonly struct SourceSpan
    {
        /// <summary>Derives analytic curvature, positive normalization floor and Float32 error allowance.</summary>
        internal SourceSpan(float start, float stop, Quaternion first, Quaternion last)
        {
            Start = start;
            Stop = stop;
            First = first;
            Last = last;
            var firstNorm = Length(first);
            var lastNorm = Length(last);
            // The 1e-12 margin dominates the bounded double norm evaluation error.
            var maximum = Up(Math.Max(firstNorm, lastNorm) * (1 + 1e-12));
            NormFloor = Math.BitDecrement(Math.Min(firstNorm, lastNorm) * (1 - 1e-12) / 2);
            var cosine = Quaternion.Dot(first, last);
            SecondDerivative = 0;
            if (!(cosine > 1f - 1e-6f))
            {
                var omega = MathF.Acos(cosine);
                var inverseSine = 1 / MathF.Sin(omega);
                var endpointScale = Math.Sin(omega) * inverseSine;
                if (!float.IsFinite(omega) || omega <= 0 || omega > Math.PI / 2 + .001 ||
                    !float.IsFinite(inverseSine) || endpointScale < .99999 || endpointScale > 1.00001)
                {
                    throw new NotSupportedException(
                        "Quaternion Slerp coefficients leave the certified trigonometric domain.");
                }

                // Positive sine weights sum to less than 2, so |r| <= 2*maximum and |r''| <= omega^2*2*maximum.
                SecondDerivative = Up(Up((double)omega * omega) * Up(2 * maximum));
            }

            // Each source evaluation (including time/argument/trig/product rounding) has vector radius <=128u*M.
            // Rounded endpoints cost another 128u*M; destination Float32 lerp costs <=64u*M. Four-ulp sine
            // error is relative (with subnormal absolute rounding), and omega/sin(omega)<1.572 in this domain.
            // The 320u total also covers original endpoints differing from the sine reference's endpoint scale.
            // Dot rounding can only put aligned endpoints within 8u of a common hemisphere, whose unit bisector
            // projection exceeds 0.7. These radii and a length ratio <=4 keep every projection above NormFloor.
            RoundingRadius = Up(320 * UnitRoundoff * maximum);
        }

        /// <summary>The unchanged Float32 source start.</summary>
        internal float Start { get; }

        /// <summary>The unchanged Float32 source stop.</summary>
        internal float Stop { get; }

        /// <summary>The original first quaternion with the running equivalent sign.</summary>
        internal Quaternion First { get; }

        /// <summary>The original last quaternion with the source-selected equivalent sign.</summary>
        internal Quaternion Last { get; }

        /// <summary>A lower bound on the common projection throughout normalized comparison.</summary>
        internal double NormFloor { get; }

        /// <summary>An upper bound on the raw reference's second derivative in original segment units.</summary>
        internal double SecondDerivative { get; }

        /// <summary>A raw-vector radius for source evaluation, emitted endpoints and destination evaluation.</summary>
        internal double RoundingRadius { get; }
    }

    /// <summary>Counts or publishes complete keys with identical allocation and ordering guards.</summary>
    private sealed class Output(float[]? times, float[]? values)
    {
        private float _lastTime;

        /// <summary>The completed key count.</summary>
        internal int Count { get; private set; }

        /// <summary>The maximum bound of the admitted predecessor intervals, zero for held keys.</summary>
        internal double MaximumErrorRadians { get; private set; }

        /// <summary>Adds one complete key only after its continuous predecessor has been admitted.</summary>
        internal void Add(float time, Quaternion value, double errorRadians = 0)
        {
            if (Count >= MaximumKeys)
            {
                throw KeyLimit();
            }

            if (Count != 0 && time <= _lastTime)
            {
                throw new NotSupportedException("Quaternion component keys are not strictly increasing Float32 times.");
            }

            if (times is not null && values is not null)
            {
                if (Count >= times.Length)
                {
                    throw new InvalidOperationException("Quaternion conversion inputs changed during traversal.");
                }

                times[Count] = time;
                values[4 * Count] = value.X;
                values[4 * Count + 1] = value.Y;
                values[4 * Count + 2] = value.Z;
                values[4 * Count + 3] = value.W;
            }

            Count++;
            _lastTime = time;
            MaximumErrorRadians = Math.Max(MaximumErrorRadians, errorRadians);
        }
    }
}
