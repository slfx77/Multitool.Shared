// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>The clock-invariant quantities of one clock's exactness proof, scaled once to exact integers.</summary>
/// <remarks>
///     Clock lowering proves the same clip and track clocks on every span it visits, up to four times the piece
///     budget, so <see cref="SceneClockMap" /> builds each clock's basis once per enumeration through
///     <see cref="SceneClockExactness.Basis" /> and every proof reuses it. Only the quantities that depend on the proven
///     range (its cycle cell, the intermediates and the input products) are computed per proof. Every scaled value is the
///     exact quantity times 2^350.
/// </remarks>
/// <param name="Clock">The clock the quantities belong to.</param>
/// <param name="Phase">The clock phase, scaled.</param>
/// <param name="Start">The clock interval start, scaled.</param>
/// <param name="Stop">The clock interval stop, scaled.</param>
/// <param name="Length">
///     The binary64 interval length that <see cref="SceneAnimationClock.Map" /> itself computes, which
///     rounds when the interval spans more than 53 bits, scaled.
/// </param>
/// <param name="FrequencyBit">The exponent of the frequency's lowest set bit.</param>
internal sealed record SceneClockExactnessBasis(
    SceneAnimationClock Clock,
    BigInteger Phase,
    BigInteger Start,
    BigInteger Stop,
    BigInteger Length,
    long FrequencyBit);
