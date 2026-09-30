// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Converts qualified Granny SRT expressions into sixteen native matrix lanes without decomposition.</summary>
internal static class BlendAnimationGrannySrtCurves
{
    /// <summary>Certifies the complete source window reached by this clip and its optional clocks.</summary>
    /// <param name="curve">The exact source track, clip identity and playback context.</param>
    /// <param name="token">Cancels reached-range discovery and bounded analytic conversion.</param>
    /// <returns>Owned keys with separate runtime, storage, approximation and selector-bridge bounds.</returns>
    /// <exception cref="NotSupportedException">The source expression or bounded conversion cannot be certified.</exception>
    internal static SceneGranny1SrtComponentConversionResult Source(BlendAnimationCurve curve, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var source = curve.MatrixTrack?.GrannySrt ??
                     throw new InvalidOperationException("Granny SRT conversion requires its retained source expression.");
        var range = BlendAnimationClockCurves.HasClock(curve)
            ? SceneClockSampling.ReachedRange(curve.ClipClock, curve.TrackClock,
                curve.PlaybackDurationSeconds, SceneGranny1SrtComponentConversion.MaximumKeys, token)
            : (Minimum: 0f, Maximum: curve.PlaybackDurationSeconds);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, range.Minimum, range.Maximum, token);
        if (result.MaximumBoundaryShiftSeconds > SceneClockPrecision.ImperceptibleTimeSeconds)
            throw new NotSupportedException("A Granny SRT selector bridge exceeds the supported source-time allowance.");
        return result;
    }

    /// <summary>Copies the converter's outgoing policies, including STEP selector bridges, without inferring them from values.</summary>
    /// <param name="source">The complete bounded conversion.</param>
    /// <param name="token">Cancels the bounded policy copy.</param>
    /// <returns>One interpolation policy for every adjacent pair, including an empty array for a held point.</returns>
    internal static SceneInterpolation[] Segments(SceneGranny1SrtComponentConversionResult source, CancellationToken token)
    {
        var result = new SceneInterpolation[source.Segments.Count];
        for (var index = 0; index < result.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            result[index] = source.Segments[index].Interpolation;
        }
        return result;
    }

    /// <summary>Retimes the same full matrix keys while charging prior local error before clock and native-handle error.</summary>
    /// <param name="curve">The original typed matrix declaration with explicit output window and clocks.</param>
    /// <param name="token">Cancels source certification, retiming and native precision admission.</param>
    /// <returns>Private native keys and existing clock evidence; selector bridge error remains separately reported.</returns>
    /// <exception cref="NotSupportedException">Aggregate ordinary-span precision or bounded work cannot be admitted.</exception>
    internal static (float[] Times, float[] Values, SceneInterpolation Interpolation, double KeyErrorUlp,
        double ValueError, SceneClockPrecision Precision, SceneInterpolation[]? SegmentInterpolations,
        SceneClockTimeTier TimeTier) LowerClock(BlendAnimationCurve curve, CancellationToken token)
    {
        var source = Source(curve, token);
        var factor = Math.BitIncrement(1 / source.Magnitude);
        var prior = source.MaximumAbsoluteComponentError > 0
            ? Math.BitIncrement(source.MaximumAbsoluteComponentError * factor) : 0;
        var precision = new SceneClockPrecision(SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError,
            "local Granny SRT matrix components / max(1, certified source envelope and lowered keys)",
            "ratio", factor, false, false, prior);
        var output = BlendAnimationClockCurves.Retime(curve, source.Times, source.Values,
            SceneInterpolation.Linear, Segments(source, token), precision, token);
        var error = BlendAnimationMatrixNativePrecision.Apply(output.Times, output.Values,
            output.Interpolation, output.SegmentInterpolations, precision, output.ValueError, token, out var nativeError);
        var tier = output.TimeTier;
        if (tier.Used && nativeError > 0)
            tier = tier with
            {
                ValueError = Math.BitIncrement(tier.ValueError + nativeError),
                ValueBound = Math.BitIncrement(tier.ValueBound + nativeError)
            };
        return (output.Times, output.Values, output.Interpolation, output.KeyErrorUlp,
            error, precision, output.SegmentInterpolations, tier);
    }
}
