// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Composes source matrix selection and shared numeric clock conversion without decomposing affine transforms.</summary>
internal static class BlendAnimationMatrixClockCurves
{
    /// <summary>Converts only the reached signed source hull before retiming its mixed component segments.</summary>
    /// <param name="curve">The immutable matrix declaration, source clocks and explicit output window.</param>
    /// <param name="token">Cancels reached-range discovery, polynomial admission, clock and native tangent conversion.</param>
    /// <returns>
    ///     Private output buffers, retained outgoing interpolation and separately scoped precision evidence. The
    ///     native tangent conversion error joins both the value error and the time tier's value error and bound, because
    ///     it applies to every span.
    /// </returns>
    /// <exception cref="NotSupportedException">Source conversion, clock precision or bounded work cannot be admitted.</exception>
    internal static (float[] Times, float[] Values, SceneInterpolation Interpolation, double KeyErrorUlp,
        double ValueError, SceneClockPrecision Precision, SceneInterpolation[]? SegmentInterpolations,
        SceneClockTimeTier TimeTier)
        Lower(BlendAnimationCurve curve, CancellationToken token)
    {
        var track = curve.MatrixTrack ??
                    throw new InvalidOperationException("A matrix clock requires its source declaration.");
        var range = SceneClockSampling.ReachedRange(curve.ClipClock, curve.TrackClock,
            curve.PlaybackDurationSeconds, SceneMatrixComponentConversion.MaximumKeys, token);
        var source = SceneMatrixComponentConversion.LowerWindow(track, range.Minimum, range.Maximum, token);
        var factor = Math.BitIncrement(1 / source.Magnitude);
        var prior = source.MaximumAbsoluteComponentError > 0
            ? Math.BitIncrement(source.MaximumAbsoluteComponentError * factor)
            : 0;
        var precision = new SceneClockPrecision(.000001,
            "local matrix components / max(1, lowered source key magnitude)", "ratio", factor, false, false, prior);
        var output = BlendAnimationClockCurves.Retime(curve, source.Times, source.Values,
            source.Interpolation, source.SegmentInterpolations, precision, token);
        var valueError = BlendAnimationMatrixNativePrecision.Apply(output.Times, output.Values,
            output.Interpolation, output.SegmentInterpolations, precision, output.ValueError, token,
            out var nativeError);
        var tier = output.TimeTier;
        if (tier.Used && nativeError > 0)
        {
            tier = tier with
            {
                ValueError = Math.BitIncrement(tier.ValueError + nativeError),
                ValueBound = Math.BitIncrement(tier.ValueBound + nativeError)
            };
        }

        return (output.Times, output.Values, output.Interpolation, output.KeyErrorUlp,
            valueError, precision, output.SegmentInterpolations, tier);
    }
}
