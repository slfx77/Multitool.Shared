// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The declared composition order for independently sampled Euler rotation axes.</summary>
public enum SceneEulerOrder
{
    /// <summary>Applies X, then Y, then Z using positive angles in radians and the Hamilton product qZ(z) * qY(y) * qX(x).</summary>
    Xyz
}
