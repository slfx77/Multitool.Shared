// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>A sampled material's independent factors, without rewriting its immutable source layers or render state.</summary>
/// <param name="BaseColor">Linear RGB and independent alpha, retaining finite signed or HDR source values.</param>
/// <param name="SpecularColor">The independent specular RGB factor.</param>
/// <param name="AmbientColor">The ambient RGB factor, or null when an unknown authored rest contribution remains.</param>
/// <param name="EmissiveColor">The emission RGB factor before its separate multiplier.</param>
/// <param name="EmissiveStrength">The independent emission multiplier.</param>
/// <remarks>Sampling does not clamp factors, derive lighting behavior, or establish renderer support.</remarks>
public readonly record struct SceneMaterialPose(
    Vector4 BaseColor,
    Vector3 SpecularColor,
    Vector3? AmbientColor,
    Vector3 EmissiveColor,
    float EmissiveStrength);
