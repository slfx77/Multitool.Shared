// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns an unqualified direct-action candidate, preserving source, requested rest and actual stored rest.</summary>
/// <remarks>Projection residuals and the anchored helper translation are diagnostics, not whole-clip bounds.
/// A writer must independently qualify the resulting geometry, native evaluation, and output storage.</remarks>
internal sealed record BlendDirectRigActions(ModelDocument Source, int SkinIndex,
    IReadOnlyList<Matrix4x4> RequestedRest, IReadOnlyList<Matrix4x4> ActualRest,
    IReadOnlyList<int> ParentJoints, IReadOnlyList<BlendDirectRigPose> RestLocal,
    IReadOnlyList<BlendDirectRigAction> Actions,
    double MaximumBasisProjectionResidual, double MaximumAnchoredHelperTranslation,
    double MaximumOmittedStaticDifference)
{
    /// <summary>Actual converter-owned source/map/channel correspondences for optional ideal conversion bounds.</summary>
    /// <remarks>An empty collection supplies no such proof. These owners never replace runtime qualification.</remarks>
    internal IReadOnlyList<BlendDirectRigConversionTrack> ConversionTracks { get; init; } = [];
}
