// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>One evaluated layer-stack surface, rounded once to single precision from double intermediates.</summary>
/// <param name="BaseColor">Linear base color; alpha is layer 0's base color alpha and is not coverage.</param>
/// <param name="TangentNormal">
///     The tangent-space normal: decoded X and Y with Z as the encoding and the blends define it; not
///     normalized unless the last normal operator normalized it.
/// </param>
/// <param name="Opacity">Coverage: the coverage declaration's weight, or the accumulated Opacity channel.</param>
/// <param name="Roughness">Roughness.</param>
/// <param name="Metalness">Metalness.</param>
/// <param name="Occlusion">Ambient occlusion.</param>
/// <param name="Emissive">Linear emitted color.</param>
/// <param name="Transmission">Surface transmission.</param>
/// <param name="Height">Height.</param>
public readonly record struct SceneMaterialLayerSurface(
    Vector4 BaseColor,
    Vector3 TangentNormal,
    float Opacity,
    float Roughness,
    float Metalness,
    float Occlusion,
    Vector3 Emissive,
    float Transmission,
    float Height);
