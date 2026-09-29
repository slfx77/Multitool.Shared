// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains a deterministic two-TRS factorization without changing the original node's identity.</summary>
/// <param name="HelperNodeIndex">The appended parent index before coordinate wrappers are added.</param>
/// <param name="Child">The rotation stored on the original node.</param>
/// <param name="Parent">The signed scale, rotation and translation stored on its helper parent.</param>
/// <param name="MaximumElementError">The measured absolute local-matrix error after float32 component storage.</param>
/// <param name="RelativeElementError">The element error divided by the largest absolute source linear component.</param>
internal sealed record ModelGltfAffineNode(
    int HelperNodeIndex,
    SceneTrs Child,
    SceneTrs Parent,
    double MaximumElementError,
    double RelativeElementError);
