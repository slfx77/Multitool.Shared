// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains derived Float32 factors and the exact matrix-chord enclosure they must reproduce.</summary>
/// <param name="Seconds">The exact stored source-time key.</param>
/// <param name="Child">A proper rotation with identity scale and zero translation.</param>
/// <param name="Parent">Signed scale, proper rotation and translation.</param>
/// <param name="Reference">Sixteen owned row-major enclosures of the original certified matrix chord.</param>
/// <param name="MaximumError">Maximum element error of the mathematically normalized stored factors.</param>
internal sealed record ModelGltfAnimatedAffineEndpoint(
    float Seconds,
    SceneTrs Child,
    SceneTrs Parent,
    SceneClockInterval[] Reference,
    double MaximumError);
