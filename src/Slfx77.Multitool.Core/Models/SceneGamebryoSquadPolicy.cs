// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Identifies the engine normalization performed after each nested Gamebryo SQUAD interpolation.</summary>
public enum SceneGamebryoSquadPolicy
{
    /// <summary>Uses the verified PC Blow FastNormalize operations in Float32, matching GECK x87 precision 24.</summary>
    /// <remarks>This does not claim the unknown runtime x87 precision mode or final sequence-normalization last bits.</remarks>
    PcFloat32,

    /// <summary>Retains the Xbox 360 VMX128 reciprocal-square-root estimate policy, whose hardware table is unverified.</summary>
    /// <remarks>
    ///     Sampling publishes the unit-normalization center: the RE-24 Float32 operations with each FastNormalize factor
    ///     replaced by the exactly rounded <c>1f / MathF.Sqrt(s)</c>, the middle of the set the hardware estimate can reach
    ///     under its
    ///     architected relative error of at most 2^-12. The PC Blow FastNormalize is not a substitute. Certified conversion
    ///     charges
    ///     the distance from the center to that set as a separate term
    ///     (<see cref="Slfx77.Multitool.Core.Models.Export.SceneGamebryoSquadCertificate.Xbox360EstimateRelativeError" />).
    /// </remarks>
    Xbox360Estimate
}
