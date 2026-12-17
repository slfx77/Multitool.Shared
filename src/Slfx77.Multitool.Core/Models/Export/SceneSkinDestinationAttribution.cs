// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Attributes one skinned point's destination error bound to the independently evaluated terms that formed it.</summary>
/// <remarks>
///     Diagnostic only. Every value is a local already evaluated by the position proof, copied before the per-axis minima
///     are published; no bound, admission, work charge or output changes with it. The original bound is the certificate's
///     destination bound over full-error palette nodes, which already includes inherited joint-world error, palette
///     rounding, weight conversion and point rounding. The refined bound is the sum of the inherited terms, split into
///     the selected hierarchy term and the completed palette rounding weighted by source weight, the weight conversion
///     and the selected point rounding. Slots beyond the fourth are counted but not identified.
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

    /// <summary>
    ///     The certificate's destination bound before refinement: the larger of the weighted-point and grouped schedules
    ///     over full-error palettes.
    /// </summary>
    public SceneAxisTriple OriginalBound { get; init; }

    /// <summary>The refined destination bound: inherited terms plus weight conversion plus the selected point rounding.</summary>
    public SceneAxisTriple RefinedBound { get; init; }

    /// <summary>Whether the refined bound is strictly smaller than the original and therefore published.</summary>
    public SceneAxisFlags RefinedWins { get; init; }

    /// <summary>The source-weighted sum of each joint's contracted destination error.</summary>
    public SceneAxisTriple Inherited { get; init; }

    /// <summary>
    ///     The source-weighted sum of the selected hierarchy terms, contracted through the exact bind-space point where
    ///     that won.
    /// </summary>
    public SceneAxisTriple HierarchyContraction { get; init; }

    /// <summary>The source-weighted sum of the completed palette multiplication rounding terms.</summary>
    public SceneAxisTriple PaletteRoundoff { get; init; }

    /// <summary>The number of active slots whose contracted hierarchy candidate won on at least one axis.</summary>
    public int ContractedSlots { get; init; }

    /// <summary>
    ///     For a single unit influence, the winning cut step per axis: minus one for the full traversal, minus two when
    ///     absent.
    /// </summary>
    public SceneAxisIndices SingleUnitCutDepth { get; init; }

    /// <summary>
    ///     The completed single unit influence's hierarchy candidate per axis, or None when unavailable or not single
    ///     unit.
    /// </summary>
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

    /// <summary>
    ///     Which rounding was selected per axis: zero weighted-point, one grouped-matrix, two single-unit; minus one when
    ///     unset.
    /// </summary>
    public SceneAxisIndices PointRoundingSource { get; init; }

    /// <summary>Copies the original bound and slot identities before refinement begins.</summary>
    /// <param name="influences">The retained ordered influences.</param>
    /// <param name="originalDestination">The certificate's three destination lanes before any minimum.</param>
    [SuppressMessage("Sonar", "S1244", Justification =
        "An exactly zero written weight identifies an inactive slot; a tolerance would miscount active slots.")]
    internal static SceneSkinDestinationAttribution Start(SceneSkinPositionInfluences influences,
        ReadOnlySpan<double> originalDestination)
    {
        var indices = influences.JointIndices;
        var weights = influences.DestinationWeights;
        var active = 0;
        foreach (var weight in weights)
        {
            if (!weight.Equals(0f))
            {
                active++;
            }
        }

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
    internal SceneSkinDestinationAttribution Complete(in SceneSkinRefinementTerms terms)
    {
        return this with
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
    }

    /// <summary>Identifies one retained slot, or the absent identity beyond the influence count.</summary>
    private static SceneSkinSlotIdentity Slot(ReadOnlySpan<int> indices, ReadOnlySpan<float> weights, int slot)
    {
        return slot < indices.Length
            ? new SceneSkinSlotIdentity(indices[slot], weights[slot])
            : SceneSkinSlotIdentity.None;
    }
}
