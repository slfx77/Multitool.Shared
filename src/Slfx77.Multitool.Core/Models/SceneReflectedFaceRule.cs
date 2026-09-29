// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares which side of a single-sided face the source draws after a reflection.</summary>
public enum SceneReflectedFaceRule
{
    /// <summary>The authored front remains front through a reflected transform, including a reflected skin deformation.</summary>
    AuthoredFront,

    /// <summary>The source culls from final drawn winding without compensating for reflected transforms or deformation.</summary>
    DrawnWinding
}
