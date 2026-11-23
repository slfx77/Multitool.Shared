// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains the Granny 2.4.0.10 transform flags used to select native matrix operations.</summary>
/// <remarks>
///     All combinations of these three bits are valid. Flags select operations; they do not repair
///     inconsistent component values or authorize nonfinite components.
/// </remarks>
[Flags]
public enum SceneGranny2TransformComponents
{
    /// <summary>The world builder copies the parent matrix without applying local components.</summary>
    None = 0,

    /// <summary>Identifies a translation contribution; this bit alone selects translation-only composition.</summary>
    Translation = 1,

    /// <summary>Identifies a quaternion contribution without imposing unit length.</summary>
    Rotation = 2,

    /// <summary>Selects complete quaternion, scale/shear and translation matrix composition.</summary>
    ScaleShear = 4
}
