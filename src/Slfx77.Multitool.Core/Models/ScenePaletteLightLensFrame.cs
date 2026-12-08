// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>The environment and uncorrected camera for a palette-light lens evaluation.</summary>
/// <param name="EnvironmentId">The active lighting environment's ID.</param>
/// <param name="Eye">The world-space eye before applying the depth scale.</param>
/// <param name="Forward">The normalized world-space viewing direction.</param>
/// <param name="IsPerspective">Whether the draw uses a perspective projection.</param>
public readonly record struct ScenePaletteLightLensFrame(string EnvironmentId, Vector3 Eye, Vector3 Forward,
    bool IsPerspective);
