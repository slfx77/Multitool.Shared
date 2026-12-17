// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The exact per-channel operators Shared defines for mixing a layer L onto the accumulation a by weight w.</summary>
/// <remarks>
///     <para>
///         Each scalar operator applies per component; on the Normal channel it applies to the tangent X and Y and
///         Z is then re-derived as sqrt(1 - clamp(x^2 + y^2, 0, 1)), with no renormalization. A channel blend's
///         optional result clamp to [0, 1] follows the operator. The weight w is the blend mask's weight as its window
///         maps it; only <see cref="LerpSaturated" /> clamps it, and a mask clamps it only when it saturates.
///     </para>
///     <para>
///         These are Shared's definitions. Whether they equal an engine's arithmetic is what each blend's rule
///         declares. Starfield's layered shader (RE-SF1, verified 2026-10-13) maps as: LerpSat = LerpSaturated;
///         LerpRaw(W) = Lerp under a saturating PositionContrast mask; AddUnclamped = Add; MultiplyTowardOne = Multiply
///         with scale 1; OverlaySat = Multiply with scale 2 and the result clamp; SplitBurnDodge = SplitBurnDodge; RNM =
///         NormalReoriented; XYLerp = Lerp or LerpSaturated on the Normal channel; the per-component normal variants =
///         the scalar operators on the Normal channel.
///     </para>
/// </remarks>
public enum SceneMaterialLayerBlendOperation
{
    /// <summary>a + (L - a) w, with the weight as the mask gives it.</summary>
    Lerp = 0,

    /// <summary>a + (L - a) clamp(w, 0, 1).</summary>
    LerpSaturated = 1,

    /// <summary>a + L w, unclamped unless the channel blend clamps its result.</summary>
    Add = 2,

    /// <summary>a - L w.</summary>
    Subtract = 3,

    /// <summary>
    ///     a (1 + w (s L - 1)) = a + (a L s - a) w, with s the channel blend's scale; scale 2 with the result clamp is
    ///     the overlay clamp(2 a (0.5 + w (L - 0.5)), 0, 1).
    /// </summary>
    Multiply = 4,

    /// <summary>
    ///     a + (c - a) w with c = clamp(L &lt; 0.5 ? a + L - 1 : a + L, 0, 1): a linear burn for L below one half and a
    ///     linear dodge from one half (Starfield's unnamed eighth operator).
    /// </summary>
    SplitBurnDodge = 5,

    /// <summary>
    ///     Reoriented normal mapping of L onto a, then a weighted step from a toward it, renormalized; Normal channel
    ///     only. With b = (a.x, a.y, za) and l = (L.x, L.y, zl), each z = sqrt(1 - clamp(x^2 + y^2, 0, 1)):
    ///     t = (b.x, b.y, b.z + 1), u = (-l.x, -l.y, l.z), r = normalize(t (t . u) / t.z - u),
    ///     n = normalize(b + (r - b) w); the result keeps n.x and n.y and re-derives Z.
    /// </summary>
    NormalReoriented = 6
}
