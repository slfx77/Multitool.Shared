// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>One immutable native preparation retained by the export owner's shared byte and entry limits.</summary>
/// <param name="Curve">The original channel context, borrowed from the immutable source document.</param>
/// <param name="Bytes">Conservative owned-buffer charge, excluding borrowed source controls.</param>
internal abstract record BlendAnimationPreparationEntry(BlendAnimationCurve Curve, long Bytes)
{
    /// <summary>Checks all source and playback identities required by this native preparation family.</summary>
    /// <param name="curve">The requested channel context.</param>
    /// <returns>Whether this completed entry can be reused.</returns>
    internal abstract bool Matches(BlendAnimationCurve curve);
}
