// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Copies one predecessor row without retaining any proof owner or mutable buffer.</summary>
/// <param name="Point">The point coefficient before the predecessor edge.</param>
/// <param name="Written0">Column zero of that edge's written local L.</param>
/// <param name="Written1">Column one of that edge's written local L.</param>
/// <param name="Written2">Column two of that edge's written local L.</param>
/// <param name="Written3">The affine-border column of that edge's written local L.</param>
/// <param name="Native0">Column zero of that same edge's admitted native local N.</param>
/// <param name="Native1">Column one of that same edge's admitted native local N.</param>
/// <param name="Native2">Column two of that same edge's admitted native local N.</param>
/// <param name="Native3">The exact affine-border column of that same native local N.</param>
/// <param name="Runtime">The parent runtime R component in the selected output column.</param>
/// <param name="Reference">The shared parent reference C component in the selected output column.</param>
[SuppressMessage("Sonar", "S107", Justification =
    "Fixed value-only diagnostic rows preserve the original point, two full local rows and one parent column without arrays or owners.")]
public readonly record struct SceneHierarchyPointNativePredecessorRow(
    SceneClockInterval Point,
    SceneClockInterval Written0,
    SceneClockInterval Written1,
    SceneClockInterval Written2,
    SceneClockInterval Written3,
    SceneClockInterval Native0,
    SceneClockInterval Native1,
    SceneClockInterval Native2,
    SceneClockInterval Native3,
    SceneClockInterval Runtime,
    SceneClockInterval Reference);
