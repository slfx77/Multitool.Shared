// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares how one local affine matrix composes with its already evaluated parent.</summary>
public enum SceneWorldComposition
{
    /// <summary>Uses the existing System.Numerics row-vector matrix multiplication.</summary>
    Standard,

    /// <summary>Uses the qualified Granny 1.2b PC53 reduction order and explicit Float32 stores.</summary>
    /// <remarks>
    ///     This selects parent arithmetic only, including rest and undriven poses. It does not supply a
    ///     source curve, native skinning, layer blending, or defer an ancestor's presentation/basis transform.
    /// </remarks>
    Granny1Pc53
}
