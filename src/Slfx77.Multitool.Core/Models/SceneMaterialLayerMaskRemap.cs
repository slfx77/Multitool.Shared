// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>A linear window mapping a mask value m to (m - Low) / Width.</summary>
/// <param name="Low">The value mapped to zero.</param>
/// <param name="Width">The positive distance mapped to one.</param>
/// <remarks>
///     The window keeps its width rather than its high bound because an engine's narrow window cannot round-trip
///     through two nearby single-precision bounds: Starfield's PositionContrast window at position 1 is
///     [0.999f, 0.999f + 0.001f] in float32, and a width recomputed from the bounds rounded to single precision
///     (1.0f - 0.999f) turns the shader's weight 0.974 into 1.0, the size of error the RE-SF1 verification
///     (2026-10-13) found for decimal constants. Whether the mapped value is clamped to [0, 1] is the declaration's
///     choice: a mask clamps only when it saturates, coverage always clamps.
/// </remarks>
public readonly record struct SceneMaterialLayerMaskRemap(float Low, float Width)
{
    /// <summary>The window that leaves values unchanged: (m - 0) / 1.</summary>
    public static SceneMaterialLayerMaskRemap Identity => new(0f, 1f);
}
