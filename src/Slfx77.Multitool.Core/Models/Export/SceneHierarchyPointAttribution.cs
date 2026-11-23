// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Three completed hierarchy point diagnostics in comparison-space X, Y, Z order.</summary>
/// <param name="X">The X-axis proof.</param>
/// <param name="Y">The Y-axis proof.</param>
/// <param name="Z">The Z-axis proof.</param>
public readonly record struct SceneHierarchyPointAttribution(
    SceneHierarchyPointAxisAttribution X,
    SceneHierarchyPointAxisAttribution Y,
    SceneHierarchyPointAxisAttribution Z)
{
    /// <summary>Reads one comparison-space axis diagnostic.</summary>
    /// <param name="axis">Zero through two.</param>
    /// <exception cref="ArgumentOutOfRangeException">The axis is outside zero through two.</exception>
    public SceneHierarchyPointAxisAttribution this[int axis] => axis switch
    {
        0 => X,
        1 => Y,
        2 => Z,
        _ => throw new ArgumentOutOfRangeException(nameof(axis))
    };

    /// <summary>Copies three completed caller-owned lanes without retaining their storage.</summary>
    /// <param name="lanes">Exactly three axis diagnostics in X, Y, Z order.</param>
    /// <returns>The corresponding immutable diagnostic value.</returns>
    internal static SceneHierarchyPointAttribution From(ReadOnlySpan<SceneHierarchyPointAxisAttribution> lanes)
    {
        return new SceneHierarchyPointAttribution(lanes[0], lanes[1], lanes[2]);
    }
}
