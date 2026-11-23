// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Enumerates original noncycling Granny 2 knot windows without resampling or allocating a complete curve.</summary>
/// <remarks>
/// Spans describe the ideal polynomial before native coefficient stores, lane arithmetic and quaternion
/// normalization. They are not a certificate of source-runtime or destination fidelity. Original controls remain
/// immutable. Quaternion boundary sign selection uses the existing native sampler and the requested precision.
/// Playback-clock mapping and Keep, Negate or RestRelative binding contributions belong to the caller.
/// </remarks>
public static class SceneGranny2CurveSegments
{
    /// <summary>Returns bounded descriptors covering the requested range, retaining inclusive upper-knot ownership.</summary>
    /// <param name="curve">The immutable degree-zero, linear or quadratic source.</param>
    /// <param name="startSeconds">Finite first source time; a singleton accepts any finite range.</param>
    /// <param name="endSeconds">Finite last source time, at least startSeconds.</param>
    /// <param name="precision">PC24 or PC53, including the padded quaternion sign comparison.</param>
    /// <param name="quaternion">Whether four-component controls use the native quaternion boundary policy.</param>
    /// <param name="cancellationToken">Cancels validation and subsequent enumeration.</param>
    /// <returns>Lazy source-owned spans, including a distinct initial instant when the range starts on an interior knot.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">Quaternion controls do not have four components.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The range or precision is invalid.</exception>
    /// <exception cref="NotSupportedException">Repeated knots cannot be represented by this strict-knot conversion.</exception>
    /// <exception cref="OperationCanceledException">Validation or enumeration is canceled.</exception>
    /// <remarks>
    /// Every span owns its end. Except for the first admitted time, an ordinary span excludes its start:
    /// degree zero holds the upper control on (previous knot, upper knot], not on the following interval.
    /// An initial instant preserves that value when the requested start is an interior knot. A STEP writer
    /// must preserve this convention or separately account for its own endpoint convention; blindly writing
    /// Blender/glTF left-held STEP keys changes the source at discontinuities. Quaternion padded windows can
    /// likewise have different raw endpoint signs. IncludesStart and IsInstant make these cases explicit.
    /// Validation is O(control count), enumeration is O(returned spans), and auxiliary storage is O(1).
    /// Legacy CurveDurationSeconds and KnotSelection do not replace the explicit Granny 2 policy.
    /// </remarks>
    public static IEnumerable<SceneGranny2CurveSpan> Enumerate(SceneGrannyCurve curve, float startSeconds,
        float endSeconds, SceneGranny2Precision precision, bool quaternion = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (quaternion && curve.ComponentCount != 4)
        {
            throw new ArgumentException("A quaternion curve requires four components.", nameof(curve));
        }
        var selected = SceneGranny2CurveWindow.Select(curve, startSeconds, precision);
        _ = SceneGranny2CurveWindow.Select(curve, endSeconds, precision);
        if (endSeconds < startSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(endSeconds), "The source range must be ordered.");
        }
        for (var index = 1; index < curve.ControlPointCount; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (curve.Times[index] <= curve.Times[index - 1])
            {
                throw new NotSupportedException(
                    "Original Granny 2 Bernstein spans require strictly increasing knots; retain the native sampler for repeated knots.");
            }
        }
        return EnumerateCore(curve, startSeconds, endSeconds, selected, precision, quaternion, cancellationToken);
    }

    /// <summary>Retains the immutable source and advances one original upper-control window per descriptor.</summary>
    private static IEnumerable<SceneGranny2CurveSpan> EnumerateCore(SceneGrannyCurve curve, float start,
        float end, int selected, SceneGranny2Precision precision, bool quaternion, CancellationToken cancellationToken)
    {
        var includesStart = true;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var stop = curve.ControlPointCount == 1 ? end : Math.Min(end, curve.Times[selected]);
            yield return new SceneGranny2CurveSpan(curve, start, stop, selected, includesStart, precision, quaternion);
            if (stop >= end)
            {
                yield break;
            }
            start = stop;
            includesStart = false;
            selected++;
        }
    }
}
