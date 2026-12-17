// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     The four semi-transparency equations of the PlayStation GPU (the draw mode's ABR bits), on frame-buffer values:
///     B is the pixel behind, F the front pixel.
/// </summary>
public enum ScenePs1GpuBlendRate
{
    /// <summary>B / 2 + F / 2.</summary>
    Average = 0,

    /// <summary>B + F, clamped.</summary>
    Add = 1,

    /// <summary>B - F, clamped at zero.</summary>
    Subtract = 2,

    /// <summary>B + F / 4, clamped.</summary>
    AddQuarter = 3
}
