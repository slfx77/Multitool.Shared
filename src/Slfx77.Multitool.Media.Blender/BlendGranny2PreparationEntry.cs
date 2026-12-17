// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains raw native candidates without losing their exact original clip and track ownership.</summary>
/// <param name="Curve">The original native channel context.</param>
/// <param name="Result">Completed source samples and independent Blender destination bounds.</param>
/// <param name="Bytes">Conservative retained-buffer charge.</param>
internal sealed record BlendGranny2PreparationEntry(
    BlendAnimationCurve Curve,
    BlendGranny2AnimationCandidate Result,
    long Bytes)
    : BlendAnimationPreparationEntry(Curve, Bytes)
{
    /// <summary>Requires exact original ownership and executable channel shape before reusing native samples.</summary>
    /// <param name="curve">The new view; display labels never substitute for source identities.</param>
    /// <returns>Whether the original clip, track, clocks, binding and playback extent are unchanged.</returns>
    internal override bool Matches(BlendAnimationCurve curve)
    {
        return ReferenceEquals(Curve.SourceAnimation, curve.SourceAnimation) &&
               ReferenceEquals(Curve.MatrixTrack, curve.MatrixTrack) &&
               ReferenceEquals(Curve.ClipClock, curve.ClipClock) &&
               ReferenceEquals(Curve.TrackClock, curve.TrackClock) &&
               Curve.SourceDomain == curve.SourceDomain && Curve.SourceTrack == curve.SourceTrack &&
               Curve.Node == curve.Node && Curve.Property == curve.Property &&
               Curve.ComponentOffset == curve.ComponentOffset && Curve.Width == curve.Width &&
               BitConverter.SingleToInt32Bits(Curve.PlaybackDurationSeconds) ==
               BitConverter.SingleToInt32Bits(curve.PlaybackDurationSeconds);
    }
}
