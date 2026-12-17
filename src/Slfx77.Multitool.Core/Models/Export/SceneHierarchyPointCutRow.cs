// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Copies one row's independent operands from a winning signed ancestor cut.</summary>
/// <param name="Point">The exact-real descendant point coefficient interval.</param>
/// <param name="Runtime">The completed actual destination-world component interval.</param>
/// <param name="Reference">The identical owner's authoritative reference component interval.</param>
/// <param name="ComponentError">The admitted symmetric component bound intersected with Runtime minus Reference.</param>
/// <remarks>Diagnostic values only. Zero point coefficients still retain their original admitted operands.</remarks>
public readonly record struct SceneHierarchyPointCutRow(
    SceneClockInterval Point,
    SceneClockInterval Runtime,
    SceneClockInterval Reference,
    double ComponentError);
