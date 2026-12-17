// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Adapts certified raw quaternion component polynomials to native Blender F-curves.</summary>
internal static class BlendAnimationQuaternionCurves
{
    /// <summary>Identifies keyed raw component policies independently of shortest-path spherical interpolation.</summary>
    /// <param name="curve">The source channel, including its explicit driven state.</param>
    /// <returns>Whether the channel uses cubic quaternion component interpolation.</returns>
    internal static bool IsPolynomial(BlendAnimationCurve curve)
    {
        return curve.Property == "Rotation" &&
               curve.State == SceneAnimationChannelState.Keyed &&
               curve.Interpolation is SceneInterpolation.CubicSpline or SceneInterpolation.Hermite;
    }

    /// <summary>
    ///     Whether the package declares the channel <c>ComponentPolynomial</c>: a raw quaternion spline, cubic or
    ///     Hermite polynomial, or Gamebryo counter-warp, whose component amplitudes the importer proves instead of the
    ///     ordinary nonnegative-hemisphere rule.
    /// </summary>
    /// <param name="curve">The source channel, including its explicit driven state.</param>
    /// <returns>Whether the channel's lowered keys are raw component polynomial controls.</returns>
    internal static bool IsComponentPolynomial(BlendAnimationCurve curve)
    {
        return curve.Property == "Rotation" &&
               (curve.Spline is not null || IsPolynomial(curve) || BlendAnimationGamebryoCurves.IsGamebryo(curve));
    }

    /// <summary>Preserves raw component amplitudes and signs while converting only tangent units.</summary>
    /// <param name="curve">A validated keyed cubic or Hermite quaternion channel.</param>
    /// <param name="token">Cancels bounded proof work and unpublished derivative conversion.</param>
    /// <returns>Original times and raw cubic components, or a singleton held raw value.</returns>
    /// <exception cref="NotSupportedException">
    ///     Payload bounds, conditioning or native amplitude requirements cannot be
    ///     established.
    /// </exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled before returning a complete channel.</exception>
    internal static (IReadOnlyList<float> Times, IReadOnlyList<float> Values, SceneInterpolation Interpolation,
        IReadOnlyList<SceneInterpolation>? SegmentInterpolations) Lower(BlendAnimationCurve curve,
            CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var count = curve.Times.Count;
        var numericBytes = count *
                           (1L + 4 * (count == 1 && curve.Interpolation != SceneInterpolation.CubicSpline ? 1L : 3L)) *
                           sizeof(float);
        var nativeBytes = count * 4L * 80;
        if (count > SceneQuaternionPolynomialAdmission.MaximumKeys || numericBytes + nativeBytes > 128L * 1024 * 1024)
        {
            throw new NotSupportedException(
                "A Blender quaternion polynomial exceeds the bounded native payload before conversion.");
        }

        var analysis =
            SceneQuaternionPolynomialAdmission.Analyze(curve.Times, curve.Values, curve.Interpolation, token);
        if (Math.BitDecrement(analysis.MinimumNorm - analysis.MaximumComponentError) < .125 ||
            Math.BitIncrement(analysis.MaximumNorm + analysis.MaximumComponentError) > 8)
        {
            throw new NotSupportedException(
                "A Blender quaternion polynomial exceeds the native raw-component amplitude domain [1/8,8].");
        }

        if (curve.Interpolation == SceneInterpolation.CubicSpline)
        {
            return (curve.Times, curve.Values, SceneInterpolation.CubicSpline, null);
        }

        var lowered = SceneSourceCurveConversion.Lower(curve.Times, curve.Values, 4, curve.Interpolation,
            curve.TbcParameters, curve.TbcEndpoints, token);
        return (curve.Times, lowered.Values, lowered.Interpolation, null);
    }
}
