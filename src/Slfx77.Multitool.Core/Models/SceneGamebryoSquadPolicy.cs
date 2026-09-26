// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Models;

/// <summary>Identifies the engine normalization performed after each nested Gamebryo SQUAD interpolation.</summary>
public enum SceneGamebryoSquadPolicy
{
    /// <summary>Uses the verified PC Blow FastNormalize operations in Float32, matching GECK x87 precision 24.</summary>
    /// <remarks>This does not claim the unknown runtime x87 precision mode or final sequence-normalization last bits.</remarks>
    PcFloat32,

    /// <summary>Retains the Xbox 360 VMX128 reciprocal-square-root estimate policy, whose hardware table is unverified.</summary>
    /// <remarks>Sampling is explicitly unsupported. PC FastNormalize and exact normalization are not substitutes.</remarks>
    Xbox360Estimate
}
