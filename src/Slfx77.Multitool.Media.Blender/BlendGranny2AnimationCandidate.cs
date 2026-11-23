// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains original native samples and independently prepared Blender matrix channels.</summary>
/// <param name="Samples">Source-owned native frame samples, without an interpolation-error assertion.</param>
/// <param name="Destination">Actual emitted buffers and their Blender evaluation bounds.</param>
/// <remarks>
///     Candidate preparation does not authorize export. Complete source/world/skin comparison and
///     retained original metadata remain required before publishing any raw native animation.
/// </remarks>
internal sealed record BlendGranny2AnimationCandidate(
    SceneGranny2AnimationSamples Samples,
    BlendMatrixDestinationResult Destination);
