// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Adapts the source-signed Gamebryo counter-warp to native component curves.</summary>
internal static class BlendAnimationGamebryoCurves
{
    /// <summary>Identifies the measured counter-warp policy independently of ordinary spherical rotation and Squad.</summary>
    /// <param name="curve">The source channel retaining its declared policy.</param>
    /// <returns>Whether native analytic Gamebryo conversion applies.</returns>
    internal static bool IsGamebryo(BlendAnimationCurve curve)
    {
        return curve.Property == "Rotation" &&
               curve.State == SceneAnimationChannelState.Keyed &&
               curve.Interpolation == SceneInterpolation.GamebryoCounterWarpedNlerp;
    }

    /// <summary>Checks native storage and amplitude bounds before allocating the shared converter's derived buffers.</summary>
    /// <param name="curve">The original Gamebryo transform curve.</param>
    /// <param name="token">Cancels bounded proof work and unpublished conversion.</param>
    /// <returns>Original times and derived raw cubic components, or a singleton raw held value.</returns>
    /// <exception cref="NotSupportedException">
    ///     Native payload, amplitude or the continuous angular bound cannot be
    ///     established.
    /// </exception>
    /// <exception cref="InvalidOperationException">The channel lost its original source declaration.</exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled before returning complete buffers.</exception>
    internal static (IReadOnlyList<float> Times, IReadOnlyList<float> Values, SceneInterpolation Interpolation,
        IReadOnlyList<SceneInterpolation>? SegmentInterpolations) Lower(BlendAnimationCurve curve,
            CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var count = curve.Times.Count;
        var numericBytes = count * (1L + 4 * (count == 1 ? 1L : 3L)) * sizeof(float);
        var nativeBytes = count * 4L * 80;
        if (count > SceneGamebryoComponentConversion.MaximumKeys || numericBytes + nativeBytes > 128L * 1024 * 1024)
        {
            throw new NotSupportedException(
                "A Blender Gamebryo curve exceeds the bounded native payload before conversion.");
        }

        var track = SourceTrack(curve);
        var analysis = SceneGamebryoComponentConversion.Analyze(track, token);
        if (Math.BitDecrement(analysis.MinimumNorm - analysis.MaximumComponentError) < .125 ||
            Math.BitIncrement(analysis.MaximumNorm + analysis.MaximumComponentError) > 8)
        {
            throw new NotSupportedException(
                "A Blender Gamebryo curve exceeds the native raw-component amplitude domain [1/8,8].");
        }

        var lowered = SceneGamebryoComponentConversion.Lower(track, token);
        return (lowered.Times, lowered.Values, lowered.Interpolation, null);
    }

    /// <summary>Separates source-time conversion from clock execution without replacing the retained original declaration.</summary>
    /// <param name="curve">A counter-warped channel carrying its original transform declaration.</param>
    /// <returns>
    ///     The original track, or a clock-free copy; Squad channels use
    ///     <see cref="BlendAnimationGamebryoSquadCurves.SourceTrack" />,
    ///     which also retains the Squad policy.
    /// </returns>
    internal static SceneTransformTrack SourceTrack(BlendAnimationCurve curve)
    {
        var track = curve.TransformTrack ??
                    throw new InvalidOperationException(
                        "A Gamebryo curve requires its original transform declaration.");
        return track.Clock is null
            ? track
            : new SceneTransformTrack(track.NodeIndex, track.Property, track.Times, track.Values,
                track.Interpolation, state: track.State, staticValue: track.StaticValue,
                sourcePolicy: track.SourcePolicy);
    }
}
