// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>The geometric form of a world scene light.</summary>
public enum WorldLightKind
{
    /// <summary>Uniform light with no position or direction.</summary>
    Ambient,

    /// <summary>Parallel light travelling along one direction, such as the sun.</summary>
    Directional,

    /// <summary>Light radiating from a position in every direction.</summary>
    Point,

    /// <summary>Light radiating from a position within a cone around a direction.</summary>
    Spot
}
