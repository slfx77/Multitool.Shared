// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains one immutable source context and its fully prepared result without merging clip metadata.</summary>
/// <param name="Curve">The source track, clocks and exact duration used for conversion.</param>
/// <param name="Result">Completed source/destination buffers and their separate error evidence.</param>
/// <param name="Bytes">Conservative retained memory charge.</param>
internal sealed record BlendGrannySrtPreparationEntry(
    BlendAnimationCurve Curve,
    BlendGrannySrtDestinationResult Result,
    long Bytes)
    : BlendAnimationPreparationEntry(Curve, Bytes)
{
    /// <summary>Requires the same immutable track and clocks and bit-identical playback duration.</summary>
    /// <param name="curve">A new view of a source track; labels and track indices are deliberately not cache keys.</param>
    /// <returns>Whether both views prepare exactly the same source window and destination timeline.</returns>
    internal override bool Matches(BlendAnimationCurve curve)
    {
        return ReferenceEquals(Curve.MatrixTrack, curve.MatrixTrack) &&
               Curve.Width == curve.Width &&
               ReferenceEquals(Curve.ClipClock, curve.ClipClock) &&
               ReferenceEquals(Curve.TrackClock, curve.TrackClock) &&
               BitConverter.SingleToInt32Bits(Curve.PlaybackDurationSeconds) ==
               BitConverter.SingleToInt32Bits(curve.PlaybackDurationSeconds);
    }
}
