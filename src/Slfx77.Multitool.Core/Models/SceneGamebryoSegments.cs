// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Derives continuous reference cubics for normalized Gamebryo rotation export.</summary>
/// <remarks>
///     The reference uses the sampler's actual Float32 correction coefficient and exact-real
///     arithmetic thereafter. Source Float32 evaluation and normalization errors are separate from
///     the analytic control enclosures. No shortest-path sign change or source-key mutation occurs.
/// </remarks>
public static class SceneGamebryoSegments
{
    /// <summary>Bounds the Euclidean difference between the reference and the unnormalized Float32 sampler.</summary>
    /// <remarks>
    ///     For validated unit keys and a correction in [0,2], normalized-time rounding and the
    ///     counter-warp/component operations contribute at most 128 Float32 unit roundoffs per component.
    ///     Four components give 256 roundoffs, or 2^-16. This is a vector radius, not an angular bound.
    /// </remarks>
    public const double SourceRoundingRadius = 1d / 65536;

    /// <summary>Bounds angular error in radians from the sampler's final double-length/Float32 normalization.</summary>
    /// <remarks>
    ///     This 2^-19 allowance applies to a nonzero sampled quaternion. A consumer must separately
    ///     prove the reference norm exceeds SourceRoundingRadius before converting that radius to angle.
    /// </remarks>
    public const double NormalizedRoundingErrorRadians = 1d / 524288;

    /// <summary>Publishes four control-major quaternion cubic controls and their exact-real arithmetic enclosures.</summary>
    /// <param name="track">A keyed Gamebryo rotation track; only the requested adjacent keys are read.</param>
    /// <param name="segmentIndex">The first key index of a nonempty source segment.</param>
    /// <param name="controlPoints">At least sixteen doubles in X, Y, Z, W order; trailing elements are untouched.</param>
    /// <param name="absoluteErrors">Sixteen absolute error bounds in separate, nonoverlapping storage.</param>
    /// <param name="cancellationToken">Cancels before either destination is published.</param>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The requested segment does not exist.</exception>
    /// <exception cref="ArgumentException">The output buffers are too short or overlap.</exception>
    /// <exception cref="InvalidDataException">The source layout, adjacent times or unit keys are invalid.</exception>
    /// <exception cref="NotSupportedException">The coefficient lies outside the proven rounding domain.</exception>
    /// <exception cref="OperationCanceledException">The operation is canceled; destinations remain unchanged.</exception>
    /// <remarks>
    ///     For correction k the warp is (1+k)t - 3kt² + 2kt³ over the whole segment,
    ///     including the sampler's mirrored half. Its scalar Bernstein controls are 0, (1+k)/3,
    ///     (2-k)/3, 1. Time and auxiliary space are O(1); the track and source clocks are unchanged.
    ///     Signed source times are allowed here; output-format clock admission is a separate concern.
    /// </remarks>
    public static void GetCubicBezierSpan(SceneTransformTrack track, int segmentIndex,
        Span<double> controlPoints, Span<double> absoluteErrors, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(track);
        if (track.Property != SceneTransformProperty.Rotation || track.State != SceneAnimationChannelState.Keyed ||
            track.Interpolation != SceneInterpolation.GamebryoCounterWarpedNlerp || track.Spline is not null ||
            track.TbcParameters is not null || track.TbcEndpoints is not null ||
            (long)track.Times.Count * 4 != track.Values.Count)
        {
            throw new InvalidDataException("Analytic Gamebryo controls require ordinary keyed quaternion components.");
        }

        if (segmentIndex < 0 || segmentIndex >= track.Times.Count - 1)
        {
            throw new ArgumentOutOfRangeException(nameof(segmentIndex));
        }

        if (controlPoints.Length < 16 || absoluteErrors.Length < 16 ||
            controlPoints[..16].Overlaps(absoluteErrors[..16]))
        {
            throw new ArgumentException("Analytic controls and error bounds require separate sixteen-element buffers.");
        }

        var start = track.Times[segmentIndex];
        var stop = track.Times[segmentIndex + 1];
        if (!float.IsFinite(start) || !float.IsFinite(stop) || stop <= start)
        {
            throw new InvalidDataException("Gamebryo source segment times must be finite and increasing.");
        }

        var first = ReadKey(track, segmentIndex);
        var second = ReadKey(track, segmentIndex + 1);
        var correction = SceneGamebryoRotation.GetCorrection(first, second);
        if (!float.IsFinite(correction) || correction < 0 || correction > 2)
        {
            throw new NotSupportedException("Gamebryo rotation correction exceeds the proven rounding domain.");
        }

        Span<double> result = stackalloc double[16];
        Span<double> errors = stackalloc double[16];
        var correctionBounds = SceneBSplineInterval.Exact(correction);
        var one = SceneBSplineInterval.Exact(1);
        var two = SceneBSplineInterval.Exact(2);
        for (var component = 0; component < 4; component++)
        {
            var p = (double)track.Values[segmentIndex * 4 + component];
            var q = (double)track.Values[(segmentIndex + 1) * 4 + component];
            var pBounds = SceneBSplineInterval.Exact(p);
            var difference = SceneBSplineInterval.Exact(q) - pBounds;
            result[component] = p;
            result[4 + component] = p + (1d + correction) / 3 * (q - p);
            result[8 + component] = p + (2d - correction) / 3 * (q - p);
            result[12 + component] = q;
            errors[component] = 0;
            errors[4 + component] =
                (pBounds + (one + correctionBounds) / 3 * difference).AbsoluteError(result[4 + component]);
            errors[8 + component] =
                (pBounds + (two - correctionBounds) / 3 * difference).AbsoluteError(result[8 + component]);
            errors[12 + component] = 0;
        }

        cancellationToken.ThrowIfCancellationRequested();
        result.CopyTo(controlPoints);
        errors.CopyTo(absoluteErrors);
    }

    /// <summary>Reads a source key without altering its components and checks the sampler's unit-key precondition.</summary>
    /// <param name="track">The track with an already checked component-array length.</param>
    /// <param name="key">The adjacent key to inspect.</param>
    /// <returns>The unchanged unit quaternion.</returns>
    /// <exception cref="InvalidDataException">The key is nonfinite or outside the accepted unit tolerance.</exception>
    private static Quaternion ReadKey(SceneTransformTrack track, int key)
    {
        var offset = key * 4;
        var value = new Quaternion(track.Values[offset], track.Values[offset + 1], track.Values[offset + 2],
            track.Values[offset + 3]);
        if (!SceneAnimationValidation.IsUnitRotation(value))
        {
            throw new InvalidDataException("Gamebryo analytic controls require finite unit source keys.");
        }

        return value;
    }
}
