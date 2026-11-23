// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>How QuadraticFalloff combines its lights.</summary>
public enum ScenePaletteLightAccumulation
{
    /// <summary>Sums (intensity - slope d^2) + sum in float32 over the lights in range, then truncates the sum toward zero.</summary>
    SumThenTruncate,

    /// <summary>
    ///     Adds each light's truncated (intensity - slope d^2) to the running light value, saturating at the row's
    ///     Maximum when one is declared.
    /// </summary>
    TruncateEach
}
