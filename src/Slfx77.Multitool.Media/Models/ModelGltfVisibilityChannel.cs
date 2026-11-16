// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains one lowered node-visibility channel separately from the strict scene document's geometry channels.</summary>
/// <param name="SourceAnimation">Original clip ordinal, including metadata-only clips.</param>
/// <param name="OutputNode">
///     The prepared node ordinal before layer-instance fanout; an emitted copy carries its exact mapped output
///     ordinal. Numeric lowering appends helpers after the original nodes without renumbering their source domain.
/// </param>
/// <param name="Curve">Width-one STEP keys whose values are exactly zero or one, clocks already applied.</param>
internal sealed record ModelGltfVisibilityChannel(int SourceAnimation, int OutputNode, ModelGltfNumericCurve Curve);
