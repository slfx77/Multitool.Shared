// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Identifies the complete hierarchy proof behind one published point-error lane.</summary>
public enum SceneHierarchyPointBoundKind
{
    /// <summary>No completed hierarchy query has supplied this diagnostic.</summary>
    None,
    /// <summary>The complete original unsigned local traversal supplied the lane.</summary>
    OriginalTraversal,
    /// <summary>The complete traversal with optional signed local contractions supplied the lane.</summary>
    SignedLocalTraversal,
    /// <summary>A completed component-error cut supplied the remaining ancestor tail.</summary>
    ComponentCut,
    /// <summary>A completed signed destination-image cut supplied the remaining ancestor tail.</summary>
    SignedCut,
    /// <summary>A qualified destination path was compared directly through a completed ancestor runtime image.</summary>
    DestinationPath,
    /// <summary>A qualified destination path was compared directly after its full root and optional ideal output.</summary>
    DestinationRoot,
    /// <summary>Signed native descendant defects and a completed signed ancestor cut were combined before magnitude,
    /// with descendant world rounding separate.</summary>
    NativeSignedPrefixCut,
    /// <summary>A complete last native edge and its parent cut were contracted jointly, with the preceding signed
    /// prefix and all descendant world rounding retained. Ordinary signed-cut operand capture is unavailable.</summary>
    NativeJointEdgeCut
}
