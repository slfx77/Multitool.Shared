// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The packet reciprocal outcomes that a Blender inverse enclosure admits.</summary>
/// <remarks>
///     Eigen 8a1083e9's InverseSize4 kernel computes one reciprocal of the broadcast determinant. Builds
///     without FMA vectorization use packet division; FMA builds use RCPPS plus one fused Newton step.
/// </remarks>
internal enum BlendInverseReciprocalSchedule
{
    /// <summary>Either compiled schedule: an outward relative hull of eight Float32 units around the reciprocal.</summary>
    Admitted = 0,

    /// <summary>Only correctly rounded packet division, as measured for one exact executable.</summary>
    Division = 1
}
