// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The frame QuadraticFalloff measures distances in.</summary>
public enum ScenePaletteLightFrame
{
    /// <summary>The light set's engine-frame lights against the engine-frame evaluation point.</summary>
    World,

    /// <summary>The placement record's mesh-frame lights against a mesh-frame position input, in engine units.</summary>
    Placement
}
