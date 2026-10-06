// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Three per-axis diagnostic values in comparison-space X, Y, Z order.</summary>
/// <param name="X">The X lane.</param><param name="Y">The Y lane.</param><param name="Z">The Z lane.</param>
public readonly record struct SceneAxisTriple(double X, double Y, double Z)
{
    /// <summary>Reads one lane by comparison-space axis index.</summary>
    /// <param name="axis">Zero through two.</param>
    public double this[int axis] => axis switch
    {
        0 => X,
        1 => Y,
        2 => Z,
        _ => throw new ArgumentOutOfRangeException(nameof(axis))
    };

    /// <summary>Copies the three lanes into a new array for serialization.</summary>
    /// <returns>X, Y and Z in order.</returns>
    public double[] ToArray() => [X, Y, Z];

    /// <summary>Copies three caller-owned lanes.</summary>
    internal static SceneAxisTriple From(ReadOnlySpan<double> lanes) => new(lanes[0], lanes[1], lanes[2]);
}

/// <summary>Three per-axis diagnostic flags in comparison-space X, Y, Z order.</summary>
/// <param name="X">The X lane.</param><param name="Y">The Y lane.</param><param name="Z">The Z lane.</param>
public readonly record struct SceneAxisFlags(bool X, bool Y, bool Z)
{
    /// <summary>Reads one lane by comparison-space axis index.</summary>
    /// <param name="axis">Zero through two.</param>
    public bool this[int axis] => axis switch
    {
        0 => X,
        1 => Y,
        2 => Z,
        _ => throw new ArgumentOutOfRangeException(nameof(axis))
    };

    /// <summary>Whether any lane is set.</summary>
    public bool Any => X || Y || Z;

    /// <summary>Copies the three lanes into a new array for serialization.</summary>
    /// <returns>X, Y and Z in order.</returns>
    public bool[] ToArray() => [X, Y, Z];
}

/// <summary>Three per-axis diagnostic selections in comparison-space X, Y, Z order.</summary>
/// <param name="X">The X lane.</param><param name="Y">The Y lane.</param><param name="Z">The Z lane.</param>
public readonly record struct SceneAxisIndices(int X, int Y, int Z)
{
    /// <summary>Reads one lane by comparison-space axis index.</summary>
    /// <param name="axis">Zero through two.</param>
    public int this[int axis] => axis switch
    {
        0 => X,
        1 => Y,
        2 => Z,
        _ => throw new ArgumentOutOfRangeException(nameof(axis))
    };

    /// <summary>Copies the three lanes into a new array for serialization.</summary>
    /// <returns>X, Y and Z in order.</returns>
    public int[] ToArray() => [X, Y, Z];

    /// <summary>Copies three caller-owned lanes.</summary>
    internal static SceneAxisIndices From(ReadOnlySpan<int> lanes) => new(lanes[0], lanes[1], lanes[2]);
}

/// <summary>One retained influence slot's palette identity and actual written weight.</summary>
/// <param name="Joint">The palette joint index, or minus one for an absent slot.</param>
/// <param name="WrittenWeight">The exact written weight, widened to a double.</param>
public readonly record struct SceneSkinSlotIdentity(int Joint, double WrittenWeight)
{
    /// <summary>The identity of a slot beyond the retained influence count.</summary>
    public static SceneSkinSlotIdentity None => new(-1, 0);
}

/// <summary>Per-axis terms of one joint's destination-only point error before and after optional hierarchy contraction.</summary>
/// <remarks>Diagnostic only. The owner publishes the same per-axis minimum whether or not the split is requested;
/// the split copies the locals that formed it and is never retained.</remarks>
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
    /// <summary>The winning cut's traversal step per axis, minus one for the full traversal, minus two when no contraction completed.</summary>
    internal SceneAxisIndices CutDepth { get; init; }
    /// <summary>The completed hierarchy candidate per axis, or None when optional contraction did not complete.</summary>
    internal SceneHierarchyPointAttribution HierarchyAttribution { get; init; }

    /// <summary>The hierarchy term behind the published lane.</summary>
    /// <param name="axis">Zero through two.</param>
    internal double SelectedHierarchy(int axis) => ContractionUsed[axis] ? ContractedHierarchy[axis] : UncontractedHierarchy[axis];
}

/// <summary>Attributes one skinned point's destination error bound to the independently evaluated terms that formed it.</summary>
/// <remarks>
/// Diagnostic only. Every value is a local already evaluated by the position proof, copied before the per-axis minima
/// are published; no bound, admission, work charge or output changes with it. The original bound is the certificate's
/// destination bound over full-error palette nodes, which already includes inherited joint-world error, palette
/// rounding, weight conversion and point rounding. The refined bound is the sum of the inherited terms, split into
/// the selected hierarchy term and the completed palette rounding weighted by source weight, the weight conversion
/// and the selected point rounding. Slots beyond the fourth are counted but not identified.
/// </remarks>
public readonly record struct SceneSkinDestinationAttribution
{
    /// <summary>Whether the refinement completed; otherwise the original bound stands and the refined terms are unset.</summary>
    public bool RefinementRan { get; init; }
    /// <summary>The retained ordered influence count, including duplicate and zero slots.</summary>
    public int InfluenceCount { get; init; }
    /// <summary>The number of slots with a nonzero written weight.</summary>
    public int ActiveCount { get; init; }
    /// <summary>Whether exactly one slot carries an unchanged positive unit weight while every other slot is zero.</summary>
    public bool HasSingleUnitInfluence { get; init; }
    /// <summary>The first retained slot.</summary>
    public SceneSkinSlotIdentity Slot0 { get; init; }
    /// <summary>The second retained slot.</summary>
    public SceneSkinSlotIdentity Slot1 { get; init; }
    /// <summary>The third retained slot.</summary>
    public SceneSkinSlotIdentity Slot2 { get; init; }
    /// <summary>The fourth retained slot.</summary>
    public SceneSkinSlotIdentity Slot3 { get; init; }
    /// <summary>The certificate's destination bound before refinement: the larger of the weighted-point and grouped schedules over full-error palettes.</summary>
    public SceneAxisTriple OriginalBound { get; init; }
    /// <summary>The refined destination bound: inherited terms plus weight conversion plus the selected point rounding.</summary>
    public SceneAxisTriple RefinedBound { get; init; }
    /// <summary>Whether the refined bound is strictly smaller than the original and therefore published.</summary>
    public SceneAxisFlags RefinedWins { get; init; }
    /// <summary>The source-weighted sum of each joint's contracted destination error.</summary>
    public SceneAxisTriple Inherited { get; init; }
    /// <summary>The source-weighted sum of the selected hierarchy terms, contracted through the exact bind-space point where that won.</summary>
    public SceneAxisTriple HierarchyContraction { get; init; }
    /// <summary>The source-weighted sum of the completed palette multiplication rounding terms.</summary>
    public SceneAxisTriple PaletteRoundoff { get; init; }
    /// <summary>The number of active slots whose contracted hierarchy candidate won on at least one axis.</summary>
    public int ContractedSlots { get; init; }
    /// <summary>For a single unit influence, the winning cut step per axis: minus one for the full traversal, minus two when absent.</summary>
    public SceneAxisIndices SingleUnitCutDepth { get; init; }
    /// <summary>The completed single unit influence's hierarchy candidate per axis, or None when unavailable or not single unit.</summary>
    public SceneHierarchyPointAttribution SingleUnitHierarchyAttribution { get; init; }
    /// <summary>The weight conversion allowance supplied by the certificate.</summary>
    public SceneAxisTriple WeightConversion { get; init; }
    /// <summary>The arithmetic-only weighted-point rounding over actual palette domains.</summary>
    public SceneAxisTriple WeightedPointRounding { get; init; }
    /// <summary>The arithmetic-only grouped-matrix rounding over actual palette domains.</summary>
    public SceneAxisTriple GroupedMatrixRounding { get; init; }
    /// <summary>The single unit influence's stored-dot rounding, or zero when no such influence exists.</summary>
    public SceneAxisTriple SingleUnitRounding { get; init; }
    /// <summary>The point rounding term selected for the refined bound.</summary>
    public SceneAxisTriple PointRounding { get; init; }
    /// <summary>Which rounding was selected per axis: zero weighted-point, one grouped-matrix, two single-unit; minus one when unset.</summary>
    public SceneAxisIndices PointRoundingSource { get; init; }

    /// <summary>Copies the original bound and slot identities before refinement begins.</summary>
    /// <param name="influences">The retained ordered influences.</param>
    /// <param name="originalDestination">The certificate's three destination lanes before any minimum.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "An exactly zero written weight identifies an inactive slot; a tolerance would miscount active slots.")]
    internal static SceneSkinDestinationAttribution Start(SceneSkinPositionInfluences influences, ReadOnlySpan<double> originalDestination)
    {
        var indices = influences.JointIndices;
        var weights = influences.DestinationWeights;
        var active = 0;
        foreach (var weight in weights)
            if (!weight.Equals(0f)) active++;
        return new SceneSkinDestinationAttribution
        {
            InfluenceCount = indices.Length,
            ActiveCount = active,
            Slot0 = Slot(indices, weights, 0),
            Slot1 = Slot(indices, weights, 1),
            Slot2 = Slot(indices, weights, 2),
            Slot3 = Slot(indices, weights, 3),
            OriginalBound = SceneAxisTriple.From(originalDestination),
            SingleUnitCutDepth = new SceneAxisIndices(-2, -2, -2),
            PointRoundingSource = new SceneAxisIndices(-1, -1, -1)
        };
    }

    /// <summary>Copies the completed refinement terms; the caller publishes the unchanged minima afterwards.</summary>
    /// <param name="terms">The evaluated refinement terms.</param>
    internal SceneSkinDestinationAttribution Complete(in SceneSkinRefinementTerms terms) => this with
    {
        RefinementRan = true,
        HasSingleUnitInfluence = terms.HasSingleUnitInfluence,
        RefinedBound = terms.Refined,
        RefinedWins = new SceneAxisFlags(terms.Refined.X < OriginalBound.X, terms.Refined.Y < OriginalBound.Y,
            terms.Refined.Z < OriginalBound.Z),
        Inherited = terms.Inherited,
        HierarchyContraction = terms.Hierarchy,
        PaletteRoundoff = terms.Palette,
        ContractedSlots = terms.ContractedSlots,
        SingleUnitCutDepth = terms.SingleUnitCutDepth,
        SingleUnitHierarchyAttribution = terms.SingleUnitHierarchyAttribution,
        WeightConversion = terms.WeightConversion,
        WeightedPointRounding = terms.WeightedPointRounding,
        GroupedMatrixRounding = terms.GroupedMatrixRounding,
        SingleUnitRounding = terms.SingleUnitRounding,
        PointRounding = terms.PointRounding,
        PointRoundingSource = terms.PointRoundingSource
    };

    /// <summary>Identifies one retained slot, or the absent identity beyond the influence count.</summary>
    private static SceneSkinSlotIdentity Slot(ReadOnlySpan<int> indices, ReadOnlySpan<float> weights, int slot) =>
        slot < indices.Length ? new SceneSkinSlotIdentity(indices[slot], weights[slot]) : SceneSkinSlotIdentity.None;
}

/// <summary>The evaluated terms of one completed destination refinement, gathered for a single attribution copy.</summary>
internal readonly record struct SceneSkinRefinementTerms
{
    /// <summary>Whether a sole unchanged positive unit influence was found.</summary>
    internal bool HasSingleUnitInfluence { get; init; }
    /// <summary>The refined destination bound per axis.</summary>
    internal SceneAxisTriple Refined { get; init; }
    /// <summary>The source-weighted inherited destination terms.</summary>
    internal SceneAxisTriple Inherited { get; init; }
    /// <summary>The source-weighted selected hierarchy terms.</summary>
    internal SceneAxisTriple Hierarchy { get; init; }
    /// <summary>The source-weighted completed palette rounding terms.</summary>
    internal SceneAxisTriple Palette { get; init; }
    /// <summary>Active slots whose contracted candidate won on at least one axis.</summary>
    internal int ContractedSlots { get; init; }
    /// <summary>The single unit influence's winning cut per axis.</summary>
    internal SceneAxisIndices SingleUnitCutDepth { get; init; }
    /// <summary>The completed single unit influence's hierarchy attribution; default is None for all other cases.</summary>
    internal SceneHierarchyPointAttribution SingleUnitHierarchyAttribution { get; init; }
    /// <summary>The certificate's weight conversion allowance.</summary>
    internal SceneAxisTriple WeightConversion { get; init; }
    /// <summary>The arithmetic-only weighted-point rounding.</summary>
    internal SceneAxisTriple WeightedPointRounding { get; init; }
    /// <summary>The arithmetic-only grouped-matrix rounding.</summary>
    internal SceneAxisTriple GroupedMatrixRounding { get; init; }
    /// <summary>The single unit influence's rounding, or zero.</summary>
    internal SceneAxisTriple SingleUnitRounding { get; init; }
    /// <summary>The selected point rounding.</summary>
    internal SceneAxisTriple PointRounding { get; init; }
    /// <summary>The selected rounding's source per axis.</summary>
    internal SceneAxisIndices PointRoundingSource { get; init; }
}
