// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Supplies the lens state for a palette-light draw with a depth scale.</summary>
/// <remarks>A live view and an offscreen capture may evaluate the same control concurrently.
/// Implementations must be pure, thread-safe and allocation-free. Exceptions propagate to the calling draw.</remarks>
public interface IScenePaletteLightLensControl
{
    /// <summary>Reads the control at the world-space camera supplied by the renderer.</summary>
    ScenePaletteLightLensState Evaluate(in ScenePaletteLightLensFrame frame);
}
