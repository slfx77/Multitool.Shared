namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Per-axis terms of one joint's destination-only point error before and after optional hierarchy contraction.</summary>
/// <remarks>
///     Diagnostic only. The owner publishes the same per-axis minimum whether or not the split is requested;
///     the split copies the locals that formed it and is never retained.
/// </remarks>
internal readonly record struct SceneSkinBindDestinationSplit
{
    /// <summary>The inherited joint-world term through the exact bind coefficients without ancestor contraction.</summary>
    internal SceneAxisTriple UncontractedHierarchy { get; init; }

    /// <summary>The completed palette multiplication rounding weighted by the point magnitudes.</summary>
    internal SceneAxisTriple PaletteRoundoff { get; init; }

    /// <summary>The ancestor-contracted hierarchy term before palette rounding, or positive infinity when unavailable.</summary>
    internal SceneAxisTriple ContractedHierarchy { get; init; }

    /// <summary>Whether the contracted candidate was strictly smaller than the uncontracted lane.</summary>
    internal SceneAxisFlags ContractionUsed { get; init; }

    /// <summary>
    ///     The winning cut's traversal step per axis, minus one for the full traversal, minus two when no contraction
    ///     completed.
    /// </summary>
    internal SceneAxisIndices CutDepth { get; init; }

    /// <summary>The completed hierarchy candidate per axis, or None when optional contraction did not complete.</summary>
    internal SceneHierarchyPointAttribution HierarchyAttribution { get; init; }

    /// <summary>The hierarchy term behind the published lane.</summary>
    /// <param name="axis">Zero through two.</param>
    internal double SelectedHierarchy(int axis)
    {
        return ContractionUsed[axis] ? ContractedHierarchy[axis] : UncontractedHierarchy[axis];
    }
}
