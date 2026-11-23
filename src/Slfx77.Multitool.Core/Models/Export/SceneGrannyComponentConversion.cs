// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Lowers retained Granny numeric controls through the existing certified matrix-component implementation.</summary>
/// <remarks>
///     One through four independent components occupy non-affine-column carrier lanes; no transform decomposition,
///     quaternion normalization, sign adjustment or clock mapping occurs. The carrier's other components are constant
///     zero or one. Its sixteen-component error certificate is conservative for the retained numeric lanes.
///     Bounds describe added Float32 polynomial storage, not source-sampler arithmetic, destination evaluation,
///     destination Bezier-handle storage, clock mapping or quaternion angular error. Adjacent Float32 boundary bridges
///     have no representable interior source time and require their returned segment policies. Outside the requested
///     interval the destination holds its endpoints; unbounded source extrapolation is not claimed.
///     Inclusive degree-zero selection is exact at finite Float32 source times. Its destination STEP transitions
///     occur at the successor of each original knot, which can delay a continuous-time transition by the reported
///     MaximumBoundaryShiftSeconds. Zero component-storage error does not claim equality between those Float32 times.
/// </remarks>
public static class SceneGrannyComponentConversion
{
    /// <summary>The unchanged maximum source or derived key count of the reused matrix lowerer.</summary>
    public const int MaximumKeys = SceneMatrixComponentConversion.MaximumKeys;

    /// <summary>The complete conservative working reservation, including carrier creation and compact numeric output.</summary>
    public const long MaximumWorkingBytes = SceneMatrixComponentConversion.MaximumWorkingBytes;

    /// <summary>The maximum component-storage error relative to max(1, the source component/control envelope).</summary>
    public const double MaximumNormalizedComponentError =
        SceneMatrixComponentConversion.MaximumNormalizedComponentError;

    /// <summary>Lowers the closed playback interval from zero to the requested end without changing source controls.</summary>
    /// <param name="curve">The immutable numeric source; four-component values remain raw numeric components.</param>
    /// <param name="durationSeconds">The finite nonnegative playback end, independent of the source curve duration.</param>
    /// <param name="cancellationToken">Cancels admission, carrier construction, certification and output compaction.</param>
    /// <returns>The same compact numeric keys, segment policies and storage certificate as <see cref="LowerWindow" />.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The duration is nonfinite or negative.</exception>
    /// <exception cref="NotSupportedException">A key, storage, finite-output or polynomial-certification limit is exceeded.</exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled; no partial result is returned.</exception>
    public static (int ComponentCount, float[] Times, float[] Values, SceneInterpolation Interpolation,
        SceneInterpolation[]? SegmentInterpolations, double MaximumNormalizedComponentError,
        double MaximumAbsoluteComponentError, double Magnitude, double MaximumBoundaryShiftSeconds) Lower(
            SceneGrannyCurve curve, float durationSeconds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (!float.IsFinite(durationSeconds) || durationSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        }

        return LowerWindow(curve, 0, durationSeconds, cancellationToken);
    }

    /// <summary>Derives analytic component keys over a signed source interval, retaining repeated-knot and terminal rules.</summary>
    /// <param name="curve">The immutable degree-zero, degree-one or degree-two numeric source.</param>
    /// <param name="startSeconds">The finite inclusive source-time start.</param>
    /// <param name="stopSeconds">The finite inclusive source-time stop, at least the start.</param>
    /// <param name="cancellationToken">Cancels admission, carrier construction, certification and output compaction.</param>
    /// <returns>
    ///     The original scalar width, owned times, compact key-major values and interpolation. CUBICSPLINE keys contain
    ///     incoming/value/outgoing tuples of that width; STEP and LINEAR keys contain one tuple. Optional segment policies
    ///     have Times.Length-1 entries. The normalized and absolute bounds conservatively include all carrier lanes.
    ///     Magnitude is max(1, absolute numeric key values), excluding tangent fields. Source payloads remain unchanged.
    ///     MaximumBoundaryShiftSeconds bounds delayed inclusive STEP transitions within the requested source window;
    ///     it is zero for the existing strict-next, linear and quadratic policies. This time-domain bound is separate
    ///     from component storage and must remain available to destination fidelity reporting.
    /// </returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The interval is nonfinite or reversed.</exception>
    /// <exception cref="NotSupportedException">A key, storage, finite-output or polynomial-certification limit is exceeded.</exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled; no partial result is returned.</exception>
    public static (int ComponentCount, float[] Times, float[] Values, SceneInterpolation Interpolation,
        SceneInterpolation[]? SegmentInterpolations, double MaximumNormalizedComponentError,
        double MaximumAbsoluteComponentError, double Magnitude, double MaximumBoundaryShiftSeconds) LowerWindow(
            SceneGrannyCurve curve, float startSeconds, float stopSeconds,
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (!float.IsFinite(startSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds));
        }

        if (!float.IsFinite(stopSeconds) || stopSeconds < startSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(stopSeconds));
        }

        ReserveWorkingSet(curve.ControlPointCount);
        var policy = curve.Degree switch
        {
            0 => SceneMatrixInterpolation.NextKey,
            1 => SceneMatrixInterpolation.LinearExtrapolatedEnd,
            _ => SceneMatrixInterpolation.QuadraticGranny2
        };
        var timeline = CarrierTimeline(curve, startSeconds, stopSeconds, cancellationToken);
        var carrier = new SceneMatrixTrack(0, timeline.Times, CarrierKeys(curve, timeline.KeyCount, cancellationToken),
            policy,
            curve.CurveDurationSeconds);
        var lowered = SceneMatrixComponentConversion.LowerWindow(carrier, startSeconds, stopSeconds, cancellationToken);
        var tuples = lowered.Interpolation == SceneInterpolation.CubicSpline ? 3 : 1;
        var width = curve.ComponentCount;
        var values = new float[checked(lowered.Times.Length * tuples * width)];
        for (var key = 0; key < lowered.Times.Length; key++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var tuple = 0; tuple < tuples; tuple++)
            {
                for (var component = 0; component < width; component++)
                {
                    var lane = component < 3 ? component : 4;
                    values[(key * tuples + tuple) * width + component] =
                        lowered.Values[(key * tuples + tuple) * 16 + lane];
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return (width, lowered.Times, values, lowered.Interpolation, lowered.SegmentInterpolations,
            lowered.MaximumNormalizedComponentError, lowered.MaximumAbsoluteComponentError, lowered.Magnitude,
            timeline.MaximumBoundaryShiftSeconds);
    }

    /// <summary>Emulates inclusive STEP ownership on finite Float32 times without changing source controls or knots.</summary>
    /// <param name="curve">The original validated payload, already admitted against the untrimmed source-key budget.</param>
    /// <param name="start">The inclusive source-time window start.</param>
    /// <param name="stop">The inclusive source-time window stop.</param>
    /// <param name="token">Cancellation observed before allocation and for every derived knot.</param>
    /// <returns>Surrogate knots, their control-prefix count and an outward bound on relevant delayed transitions in seconds.</returns>
    /// <remarks>
    ///     For finite Float32 t and k below MaxValue, BitIncrement(k) &gt; t exactly when k &gt;= t.
    ///     The first MaxValue control becomes the final clamped surrogate. Later duplicate MaxValue controls are
    ///     unreachable at finite source times and are omitted only from this derived carrier, never from the source.
    ///     No transition follows a singleton, a unique last knot, or MaxValue. The bound otherwise includes even
    ///     equal-valued transitions conservatively, without inferring whether component values happen to match.
    /// </remarks>
    private static (IReadOnlyList<float> Times, int KeyCount, double MaximumBoundaryShiftSeconds) CarrierTimeline(
        SceneGrannyCurve curve, float start, float stop, CancellationToken token)
    {
        if (curve.KnotSelection != SceneGrannyKnotSelection.FirstAtOrAfter || curve.ControlPointCount == 1)
        {
            return (curve.Times, curve.ControlPointCount, 0);
        }

        token.ThrowIfCancellationRequested();
        var times = new float[curve.ControlPointCount];
        var count = times.Length;
        var maximumShift = 0d;
        for (var key = 0; key < times.Length; key++)
        {
            token.ThrowIfCancellationRequested();
            var source = curve.Times[key];
            // Validated finite values at this ceiling have no finite successor.
            if (source >= float.MaxValue)
            {
                times[key] = source;
                count = key + 1;
                break;
            }

            var successor = MathF.BitIncrement(source);
            times[key] = successor;
            if (key < times.Length - 1 && source >= start && source < stop)
            {
                maximumShift = Math.Max(maximumShift, Math.BitIncrement((double)successor - source));
            }
        }

        return (new ArraySegment<float>(times, 0, count), count, maximumShift);
    }

    /// <summary>Admits original controls and worst-case bounded output before allocating any carrier payload.</summary>
    /// <param name="sourceKeys">The complete original key count; unreachable derived controls cannot bypass admission.</param>
    /// <exception cref="NotSupportedException">Source count or conservative peak working bytes exceed the shared limits.</exception>
    private static void ReserveWorkingSet(int sourceKeys)
    {
        if (sourceKeys > MaximumKeys)
        {
            throw new NotSupportedException("Granny component conversion exceeds 65,536 source keys.");
        }

        // Retain the matrix lowerer's full reservation, then charge two carrier/time copies and the largest compact
        // four-component tangent output separately. Reserving MaximumKeys avoids an output-sized planning allocation.
        var matrixReservation = checked(68L * sourceKeys + 512L * MaximumKeys);
        var carrierReservation = checked((2L * 16 * sizeof(float) + 2L * sizeof(float)) * sourceKeys);
        var compactReservation = checked(3L * 4 * sizeof(float) * MaximumKeys);
        var peakBytes = checked(matrixReservation + carrierReservation + compactReservation + 4096);
        if (peakBytes > MaximumWorkingBytes)
        {
            throw new NotSupportedException("Granny component conversion exceeds its 128 MiB working allowance.");
        }
    }

    /// <summary>Places raw scalar tuples into independent matrix lanes while keeping the affine column fixed.</summary>
    /// <param name="curve">The original validated numeric payload.</param>
    /// <param name="keyCount">The admitted carrier prefix; only unreachable trailing maximum-knot duplicates may be omitted.</param>
    /// <param name="token">Cancellation observed for every carrier key before its publication.</param>
    /// <returns>Affine carriers with numeric lanes M11, M12, M13 and M21 and no additional authored components.</returns>
    private static IEnumerable<Matrix4x4> CarrierKeys(SceneGrannyCurve curve, int keyCount, CancellationToken token)
    {
        var width = curve.ComponentCount;
        for (var key = 0; key < keyCount; key++)
        {
            token.ThrowIfCancellationRequested();
            var offset = key * width;
            yield return new Matrix4x4(curve.ControlPoints[offset], width > 1 ? curve.ControlPoints[offset + 1] : 0,
                width > 2 ? curve.ControlPoints[offset + 2] : 0, 0,
                width > 3 ? curve.ControlPoints[offset + 3] : 0, 0, 0, 0,
                0, 0, 0, 0, 0, 0, 0, 1);
        }
    }
}
