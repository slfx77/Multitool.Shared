// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>What a writer's visual time tier admitted in one retimed channel.</summary>
/// <param name="TimeBoundSeconds">
///     The tier's largest admitted source-time error (the policy's
///     <see cref="SceneClockPrecision.VisualTimeSeconds" />), or zero without a tier.
/// </param>
/// <param name="TimeErrorSeconds">
///     The largest certified source-time error over the spans the tier admitted, zero when it
///     admitted none. It bounds how far the exported affine time can be from the engine's rounded Float32 clock.
/// </param>
/// <param name="ValueError">
///     The largest clock-induced channel error over those spans in the precision's domain: each
///     touched segment's derivative hull times that span's certified time error, excluding the prior conversion.
/// </param>
/// <param name="ValueBound">
///     The same spans' channel error at the tier's full time bound, in the same domain; never
///     below <paramref name="ValueError" />.
/// </param>
/// <param name="Spans">The number of affine spans the tier admitted.</param>
/// <remarks>
///     Spans admitted within the channel allowance are not counted here; their error is the retiming's ordinary
///     value error. A tier span is one that no narrower affine span could certify within the allowance (one source-key
///     segment in one Float32 spacing of source time, or a span at the held-step floor) and that would otherwise have been
///     emitted as exact held steps or refused.
/// </remarks>
public readonly record struct SceneClockTimeTier(
    double TimeBoundSeconds,
    double TimeErrorSeconds,
    double ValueError,
    double ValueBound,
    int Spans)
{
    /// <summary>Whether the tier admitted at least one span, so the channel carries a time approximation.</summary>
    public bool Used => Spans > 0;
}
