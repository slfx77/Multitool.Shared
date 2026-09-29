// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     One pose at which <see cref="SceneSkinLaneDisplacement" /> measures skinned positions: the document's rest
///     pose, or one clip sampled at one clip-local input time.
/// </summary>
/// <param name="ClipIndex">The original animation index, or null for the rest pose.</param>
/// <param name="Seconds">
///     The finite nonnegative clip-local input time, before the clip's and tracks' explicit clocks,
///     exactly as <see cref="ScenePoseEvaluator.EvaluateClip(ScenePoseWorkspace, int, float, CancellationToken)" /> takes
///     it;
///     ignored for the rest pose.
/// </param>
public readonly record struct SceneSkinPoseSample(int? ClipIndex, float Seconds);
