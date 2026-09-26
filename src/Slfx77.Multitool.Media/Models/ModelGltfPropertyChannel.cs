// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains a lowered pointer channel separately from the strict scene document's geometry channels.</summary>
/// <param name="SourceAnimation">Original clip ordinal, including metadata-only clips.</param>
/// <param name="OutputMaterial">Exact compacted material ordinal.</param>
/// <param name="Curve">Complete RGBA keys with clocks already applied.</param>
internal sealed record ModelGltfPropertyChannel(int SourceAnimation, int OutputMaterial, ModelGltfNumericCurve Curve);
