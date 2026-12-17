// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains a lowered pointer channel separately from the strict scene document's geometry channels.</summary>
/// <param name="SourceAnimation">Original clip ordinal, including metadata-only clips.</param>
/// <param name="OutputMaterial">Exact compacted material ordinal.</param>
/// <param name="Binding">Exact ordinary property path and backing-object requirements.</param>
/// <param name="Curve">Complete numeric keys with clocks and source-layer algebra already applied.</param>
internal sealed record ModelGltfPropertyChannel(
    int SourceAnimation,
    int OutputMaterial,
    ModelGltfPropertyBinding Binding,
    ModelGltfNumericCurve Curve);
