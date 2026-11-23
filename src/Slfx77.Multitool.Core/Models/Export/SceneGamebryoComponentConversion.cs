// SPDX-License-Identifier: 0BSD

using System.Numerics;
using static Slfx77.Multitool.Core.Models.Export.SceneQuaternionNormProof;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Certifies and lowers original counter-warped Gamebryo rotation intervals to raw component cubics.</summary>
/// <remarks>
///     The exact-real reference and its arithmetic enclosures come exclusively from <see cref="SceneGamebryoSegments" />.
///     Original Float32 key times, unit key values and authored quaternion signs are retained. Analytic controls become
///     Float32 derivatives per second; no samples, hemisphere substitutions, input normalization or synthetic keys are
///     used.
///     MaximumComponentError bounds the continuous Euclidean difference of the stored raw cubic and that reference.
///     It includes control construction, derivative calculation/storage and multiplication by the exact-real Float32-key
///     duration, including subtraction roundoff. It excludes the separately declared source Float32 sampling radius.
///     The angular certificate adds <see cref="SceneGamebryoSegments.SourceRoundingRadius" /> to that coefficient error,
///     uses the outward continuous source norm proof and 4E/minimumNorm radians, then adds
///     <see cref="SceneGamebryoSegments.NormalizedRoundingErrorRadians" /> for final source normalization. Each
///     perturbation
///     is less than half the proved source norm; the angular triangle inequality bounds their combined orientation error.
///     Native Bézier-handle storage, time/frame mapping, destination evaluation/normalization arithmetic and
///     world-transform
///     amplification are excluded and need separate qualification. Signed source times are mathematically allowed here;
///     document and destination time admission remain separate. Controller clocks and Squad are not lowered by this
///     helper.
///     Analysis has bounded work and constant auxiliary storage; allocation occurs only after complete admission in Lower.
/// </remarks>
public static class SceneGamebryoComponentConversion
{
    /// <summary>The maximum number of original keys admitted before source traversal or output allocation.</summary>
    public const int MaximumKeys = 1_048_576;

    /// <summary>The maximum certified combined source and coefficient rotation error, in degrees.</summary>
    public const double MaximumAngularErrorDegrees = SceneQuaternionNormProof.MaximumAngularErrorDegrees;

    /// <summary>Validates every source key and certifies the exact continuous source and stored component representation.</summary>
    /// <param name="track">An immutable clock-free keyed GamebryoCounterWarpedNlerp rotation with finite unit keys.</param>
    /// <param name="cancellationToken">Cancels validation, source extraction and every norm-proof node.</param>
    /// <returns>
    ///     The original key count, outward raw reference norm bounds, coefficient-only component error and
    ///     combined angular error in degrees. Norm bounds describe raw analytic reference amplitudes and need not be tight.
    /// </returns>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="InvalidDataException">The immediate track layout, finite increasing times or unit keys are invalid.</exception>
    /// <exception cref="NotSupportedException">
    ///     A clock or another policy is present, a budget is exceeded, derivatives
    ///     cannot be represented, or the continuous norm and combined angular allowance cannot be certified.
    /// </exception>
    /// <exception cref="OperationCanceledException">Analysis was canceled; no partial result is published.</exception>
    public static (int KeyCount, double MinimumNorm, double MaximumNorm, double MaximumComponentError,
        double MaximumAngularErrorDegrees) Analyze(SceneTransformTrack track,
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(track, cancellationToken);
        Span<double> centers = stackalloc double[16];
        Span<double> errors = stackalloc double[16];
        Span<Bounds> controls = stackalloc Bounds[16];
        var coefficientError = 0d;
        for (var span = 0; span < track.Times.Count - 1; span++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SceneGamebryoSegments.GetCubicBezierSpan(track, span, centers, errors, cancellationToken);
            coefficientError = Math.Max(coefficientError, SpanError(track, span, centers, errors));
        }

        var combinedError = track.Times.Count == 1
            ? 0
            : Up(coefficientError + SceneGamebryoSegments.SourceRoundingRadius);
        var minimum = double.PositiveInfinity;
        var maximum = 0d;
        var nodes = 0;
        for (var span = 0; span < Math.Max(1, track.Times.Count - 1); span++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (track.Times.Count == 1)
            {
                for (var point = 0; point < 4; point++)
                for (var component = 0; component < 4; component++)
                {
                    controls[point * 4 + component] = Bounds.Exact(track.Values[component]);
                }
            }
            else
            {
                SceneGamebryoSegments.GetCubicBezierSpan(track, span, centers, errors, cancellationToken);
                for (var index = 0; index < 16; index++)
                {
                    controls[index] = Bounds.Around(centers[index], errors[index]);
                }
            }

            var result = Visit(controls, combinedError, 0, ref nodes, cancellationToken);
            minimum = Math.Min(minimum, result.Minimum);
            maximum = Math.Max(maximum, result.Maximum);
        }

        var normalizedDegrees = Up(Up(SceneGamebryoSegments.NormalizedRoundingErrorRadians * 180) / Down(Math.PI));
        var degrees = Up(AngularDegrees(combinedError, minimum) + normalizedDegrees);
        if (!double.IsFinite(degrees) || degrees > MaximumAngularErrorDegrees)
        {
            throw new NotSupportedException(
                "Gamebryo source and component conversion exceed the 0.1-degree angular allowance.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return (track.Times.Count, minimum, maximum, coefficientError, degrees);
    }

    /// <summary>Emits admitted raw derivative triples using the exact original keys, or a raw held singleton.</summary>
    /// <param name="track">An immutable ordinary source track accepted by Analyze.</param>
    /// <param name="cancellationToken">Cancels admission, allocation and emission before publishing output.</param>
    /// <returns>
    ///     Independent original times and raw XYZW cubic triples, or one raw STEP value for a singleton.
    ///     Unused first incoming and final outgoing derivatives are zero; consumers normalize held orientations.
    /// </returns>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="InvalidDataException">The immediate source layout, times or unit keys are invalid.</exception>
    /// <exception cref="NotSupportedException">The source cannot be continuously certified or represented within its bounds.</exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled; no partial output is returned.</exception>
    public static (float[] Times, float[] Values, SceneInterpolation Interpolation) Lower(SceneTransformTrack track,
        CancellationToken cancellationToken = default)
    {
        var analysis = Analyze(track, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var singleton = analysis.KeyCount == 1;
        var times = new float[analysis.KeyCount];
        var values = new float[checked(analysis.KeyCount * (singleton ? 4 : 12))];
        for (var key = 0; key < analysis.KeyCount; key++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            times[key] = track.Times[key];
            for (var component = 0; component < 4; component++)
            {
                values[singleton ? component : key * 12 + 4 + component] = track.Values[key * 4 + component];
            }
        }

        Span<double> centers = stackalloc double[16];
        Span<double> errors = stackalloc double[16];
        for (var span = 0; span < analysis.KeyCount - 1; span++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SceneGamebryoSegments.GetCubicBezierSpan(track, span, centers, errors, cancellationToken);
            var duration = (double)track.Times[span + 1] - track.Times[span];
            for (var component = 0; component < 4; component++)
            {
                values[span * 12 + 8 + component] = Derivative(centers[component], centers[4 + component], duration);
                values[(span + 1) * 12 + component] =
                    Derivative(centers[8 + component], centers[12 + component], duration);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return (times, values, singleton ? SceneInterpolation.Step : SceneInterpolation.CubicSpline);
    }

    /// <summary>Checks the complete immediate owned payload before any coefficient conversion or allocation.</summary>
    private static void Validate(SceneTransformTrack track, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.Clock is not null || track.Interpolation != SceneInterpolation.GamebryoCounterWarpedNlerp)
        {
            throw new NotSupportedException(
                "Gamebryo component conversion requires an unclocked counter-warped rotation policy.");
        }

        if (track.Times.Count > MaximumKeys)
        {
            throw new NotSupportedException("Gamebryo component conversion exceeds its source-key bound.");
        }

        if (track.NodeIndex < 0 || track.Property != SceneTransformProperty.Rotation ||
            track.State != SceneAnimationChannelState.Keyed || track.Times.Count == 0 || track.Spline is not null ||
            track.TbcParameters is not null || track.TbcEndpoints is not null ||
            track.GamebryoSquadPolicy is not null ||
            (long)track.Times.Count * 4 != track.Values.Count)
        {
            throw new InvalidDataException(
                "Gamebryo component conversion requires complete ordinary keyed quaternion components.");
        }

        for (var key = 0; key < track.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(track.Times[key]) || (key > 0 && track.Times[key] <= track.Times[key - 1]))
            {
                throw new InvalidDataException("Gamebryo source times must be finite and strictly increasing.");
            }

            ValidateKey(track.Values, key * 4);
        }

        if (track.StaticValue is not null)
        {
            if (track.StaticValue.Count != 4)
            {
                throw new InvalidDataException("A keyed rotation fallback requires four components.");
            }

            var squared = 0d;
            for (var component = 0; component < 4; component++)
            {
                var value = track.StaticValue[component];
                if (!float.IsFinite(value))
                {
                    throw new InvalidDataException("A keyed rotation fallback must be finite.");
                }

                squared += (double)value * value;
            }

            if (squared == 0)
            {
                throw new InvalidDataException("A keyed rotation fallback must be nonzero.");
            }
        }

        token.ThrowIfCancellationRequested();
    }

    /// <summary>Uses the same minimum finite unit-key condition as source analytic extraction and document validation.</summary>
    private static void ValidateKey(IReadOnlyList<float> values, int offset)
    {
        var value = new Quaternion(values[offset], values[offset + 1], values[offset + 2], values[offset + 3]);
        if (!SceneAnimationValidation.IsUnitRotation(value))
        {
            throw new InvalidDataException("Gamebryo component conversion requires finite unit source keys.");
        }
    }

    /// <summary>
    ///     Compares destination and source Bézier controls using exact-key-duration intervals and original source
    ///     enclosures.
    /// </summary>
    private static double SpanError(SceneTransformTrack track, int span, ReadOnlySpan<double> centers,
        ReadOnlySpan<double> errors)
    {
        var roundedDuration = (double)track.Times[span + 1] - track.Times[span];
        var duration = Bounds.Subtract(Bounds.Exact(track.Times[span + 1]), Bounds.Exact(track.Times[span]));
        Span<Bounds> firstError = stackalloc Bounds[4];
        Span<Bounds> lastError = stackalloc Bounds[4];
        for (var component = 0; component < 4; component++)
        {
            var outgoing = Derivative(centers[component], centers[4 + component], roundedDuration);
            var incoming = Derivative(centers[8 + component], centers[12 + component], roundedDuration);
            var first = Bounds.Add(Bounds.Exact(track.Values[span * 4 + component]),
                Bounds.Divide(Bounds.Multiply(Bounds.Exact(outgoing), duration), 3));
            var last = Bounds.Subtract(Bounds.Exact(track.Values[(span + 1) * 4 + component]),
                Bounds.Divide(Bounds.Multiply(Bounds.Exact(incoming), duration), 3));
            firstError[component] =
                Bounds.Subtract(first, Bounds.Around(centers[4 + component], errors[4 + component]));
            lastError[component] = Bounds.Subtract(last, Bounds.Around(centers[8 + component], errors[8 + component]));
        }

        return Math.Max(UpperNorm(firstError), UpperNorm(lastError));
    }

    /// <summary>
    ///     Rounds a double analytic-control tangent directly to a per-second Float32 derivative, once for proof and
    ///     output.
    /// </summary>
    /// <remarks>
    ///     Unlike normalized Hermite Float32 fields, these tangents are double control differences. Passing them
    ///     through SceneSourceCurveConversion would introduce an extra Float32 quantization, so this path shares its own
    ///     single implementation between analysis and emission; SpanError encloses all of its arithmetic against the source.
    /// </remarks>
    private static float Derivative(double first, double last, double duration)
    {
        var tangent = 3 * (last - first);
        var derivative = (float)(tangent / duration);
#pragma warning disable S1244 // Exact zero detects nonzero underflow without discarding valid small derivatives.
        if (!float.IsFinite(derivative) || (tangent != 0 && derivative == 0))
        {
            throw new NotSupportedException(
                "An analytic Gamebryo tangent cannot be represented in Float32 per-second units.");
        }
#pragma warning restore S1244
        return derivative;
    }
}
