// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains local-source and clock evidence for one matrix chord before helper factoring.</summary>
/// <param name="SourceSegmentIndex">Original local segment index, or minus one after clock retiming.</param>
/// <param name="Interpolation">The required matrix interpolation before factorization.</param>
/// <param name="MaximumAbsoluteComponentError">Prior ordinary local and clock error.</param>
/// <param name="MaximumAbsoluteBridgeError">Complete separately disclosed selector-transition error.</param>
/// <param name="MaximumBoundaryShiftSeconds">Output transition width, excluding separately retained source-time evidence.</param>
/// <param name="ReferenceMagnitude">Conservative original analytic component magnitude, at least one.</param>
/// <param name="LinearBridge">Whether this interval deliberately smooths a selector transition.</param>
internal sealed record ModelGltfAnimatedAffineInputSegment(int SourceSegmentIndex,
    SceneInterpolation Interpolation, double MaximumAbsoluteComponentError, double MaximumAbsoluteBridgeError,
    double MaximumBoundaryShiftSeconds, double ReferenceMagnitude, bool LinearBridge)
{
    /// <summary>Whether the original held selector policy is still required.</summary>
    internal bool IsSelectorBridge => Interpolation == SceneInterpolation.Step;
}
