// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The explicitly selected x87 significand policy for qualified Granny 2 curve sampling.</summary>
/// <remarks>
///     These round-to-nearest policies do not change the process floating-point environment.
///     They model finite intermediates within the portable evaluator's binary64 exponent range.
/// </remarks>
public enum SceneGranny2Precision
{
    /// <summary>Rounds each arithmetic operation to 24 significand bits, retaining intermediate exponent range.</summary>
    Pc24,

    /// <summary>Uses 53 significand bits between the independently required Float32 stores.</summary>
    Pc53
}
