// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The original Granny 2 local-pose quaternion contribution sign policy.</summary>
/// <remarks>These values describe source behavior; they do not select animation layers or playback clocks.</remarks>
public enum SceneGranny2QuaternionMode
{
    /// <summary>Keep the sampled quaternion sign.</summary>
    Keep = 0,

    /// <summary>Reverse all four sampled component signs.</summary>
    Negate = 1,

    /// <summary>Reverse the sampled sign only when its ordered dot product with the bone's rest quaternion is negative.</summary>
    RestRelative = 2
}
