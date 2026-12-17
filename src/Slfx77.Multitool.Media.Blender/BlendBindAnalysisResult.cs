// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>What the bind-pose analysis established for one inverse-bind skin.</summary>
/// <param name="Singular">Whether any inverse bind matrix has no inverse and therefore no bind pose.</param>
/// <param name="Rigid">Whether every inverse bind is a rotation and translation within float32 tolerance.</param>
/// <param name="MaximumResidual">
///     The largest rest-pose position residual of the helper decomposition over every
///     influenced vertex, in source units; zero when every bind is rigid or no vertex is influenced.
/// </param>
internal readonly record struct BlendBindAnalysisResult(bool Singular, bool Rigid, double MaximumResidual);
