// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Maps one exact source component to an independent component of a packed numeric sampler.</summary>
/// <param name="Curve">The borrowed immutable source curve, with clocks already lowered.</param>
/// <param name="SourceComponent">The original zero-based component in that curve.</param>
/// <param name="OutputComponent">The unique zero-based destination component in the packed sampler.</param>
internal readonly record struct ModelGltfNumericComponent(
    ModelGltfNumericCurve Curve,
    int SourceComponent,
    int OutputComponent);
