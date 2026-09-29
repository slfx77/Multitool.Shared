// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains one lowered node-visibility channel separately from the strict scene document's geometry channels.</summary>
/// <param name="SourceAnimation">Original clip ordinal, including metadata-only clips.</param>
/// <param name="OutputNode">
///     The output node ordinal, equal to the source node index: lowering appends coordinate and
///     helper nodes after the source nodes and never renumbers them.
/// </param>
/// <param name="Curve">Width-one STEP keys whose values are exactly zero or one, clocks already applied.</param>
internal sealed record ModelGltfVisibilityChannel(int SourceAnimation, int OutputNode, ModelGltfNumericCurve Curve);
