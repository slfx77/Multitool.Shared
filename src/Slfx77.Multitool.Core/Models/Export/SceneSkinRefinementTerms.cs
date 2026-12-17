namespace Slfx77.Multitool.Core.Models.Export;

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
